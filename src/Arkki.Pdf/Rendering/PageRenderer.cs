using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Draws the content of a page on a surface: it goes through the operators and keeps the graphics state. This file has
/// the page, the state and the colours; paths, text, pictures and groups are in the other parts.
/// </summary>
internal sealed partial class PageRenderer
{
    private const long PerOperator = 30;

    private readonly PdfReader _reader;
    private readonly RenderReport _report;
    private readonly RenderBudget _budget;
    private readonly OptionalContent _layers;
    private readonly ColorSpaces _spaces;
    private readonly Rasterizer _rasterizer;
    private readonly Compositor _compositor = new();
    private readonly HashSet<PdfDict> _active = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfStream, byte[]?> _decoded = new(ReferenceEqualityComparer.Instance);
    private long _decodedSize;

    private Surface _surface;
    private GraphicsState _s;
    private PdfDict? _resources;
    private Affine _base = Affine.Identity; // the space of the content's patterns
    private int _depth, _paintings, _hidden;
    private long _surfaces;                 // the bytes of the surfaces that groups, masks and patterns are being drawn on
    private bool _colorsLocked;             // in a pattern or glyph that takes the colour it is painted with

    public PageRenderer(PdfReader reader, Surface surface, RenderReport report, Func<string, byte[]?>? findFont, CancellationToken cancellation)
    {
        (_reader, _surface, _report, _findFont) = (reader, surface, report, findFont);
        _budget = new RenderBudget(surface.Box.Area, cancellation);
        _rasterizer = new Rasterizer(_budget.Spend);
        _spaces = new ColorSpaces(reader, _budget.Spend);
        _layers = new OptionalContent(reader);
        _textFonts = new TextFonts(reader);
        _s = new GraphicsState { Clip = new Clip(surface.Box) };
    }

    public void DrawPage(ReaderPage page, Affine toPixels, bool annotations)
    {
        _s.Ctm = toPixels;
        var content = new MemoryStream();
        PdfValue? contents = _reader.Resolve(page.Dict.Get("Contents"));
        foreach (PdfValue? part in contents is PdfArray list ? list.Items : [contents!])
        {
            if (_reader.Resolve(part) is not PdfStream stream) continue;
            // The parts of a page are one stream; between two there is at least a space.
            if (Decode(stream) is { } data) { content.Write(data); content.WriteByte((byte)'\n'); }
            if (content.Length > ReaderLimits.DecodedStreamBytes) throw new InvalidDataException("A page's content streams hold more than 256 MB together; it is refused.");
        }
        Run(content.ToArray(), _reader.Resolve(page.Resources) as PdfDict);
        if (annotations) DrawAnnotations(page, toPixels);
    }

    /// <summary>A stream's data; null, and a finding in the report, when it cannot be decoded.</summary>
    private byte[]? Decode(PdfStream stream)
    {
        if (_decoded.TryGetValue(stream, out byte[]? known)) return known;
        byte[]? data = null;
        try { data = _reader.Decode(stream); }
        catch (Exception e) when (IsUnreadable(e)) { _report.Add(PdfRenderIssueKind.ContentNotDrawn, e.Message); }
        _budget.Spend(stream.Data.Length + (data?.Length ?? 0));
        if ((_decodedSize += data?.Length ?? 0) < 64 * 1024 * 1024) _decoded[stream] = data;
        return data;
    }

    private static bool IsUnreadable(Exception e) => e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e);

    /// <summary>Runs a content stream in the state as it is, and brings the state back.</summary>
    private void Run(byte[] content, PdfDict? resources)
    {
        var (state, outerResources, outerBase, outerHidden) = (_s, _resources, _base, _hidden);
        (_s, _resources, _base) = (_s.Copy(), resources, _s.Ctm);
        var (outerTm, outerLm, outerPath, outerClip) = (_tm, _lm, _path, _pendingClip);
        (_path, _pendingClip) = (new Outline(), null);
        var saved = new List<GraphicsState>();
        var marks = new List<bool>();
        int unsaved = 0;
        var reader = new ContentReader(content, _reader.Options.MaxNestingDepth);
        try
        {
            while (reader.Next(ComponentsOf) is { } op)
            {
                _budget.Spend(PerOperator + reader.Operands.Count);
                List<PdfValue> o = reader.Operands;
                switch (op)
                {
                    case "q":
                        // Deeper than any real page nests: the state is not kept, and the matching Q restores nothing.
                        if (saved.Count >= ReaderLimits.SavedStates) unsaved++;
                        else { saved.Add(_s); _s = _s.Copy(); }
                        break;
                    case "Q":
                        if (unsaved > 0) unsaved--;
                        else if (saved.Count > 0) { _s = saved[^1]; saved.RemoveAt(saved.Count - 1); }
                        break;
                    case "BMC" or "BDC":
                        bool hides = op == "BDC" && o is [PdfName { Decoded: "OC" }, var layer] && !_layers.Shows(layer is PdfName name ? Resource("Properties", name) : layer);
                        if (marks.Count < 100_000) marks.Add(hides);
                        if (hides) _hidden++;
                        break;
                    case "EMC":
                        if (marks.Count == 0) break;
                        if (marks[^1]) _hidden--;
                        marks.RemoveAt(marks.Count - 1);
                        break;
                    case "BI":
                        if (reader.Inline is { } picture) DrawImage(picture);
                        break;
                    default:
                        if (!PathOperator(op, o) && !TextOperator(op, o)) StateOperator(op, o);
                        break;
                }
            }
        }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { _report.Add(PdfRenderIssueKind.ContentNotDrawn, e.Message); }
        (_s, _resources, _base, _hidden) = (state, outerResources, outerBase, outerHidden);
        (_tm, _lm, _path, _pendingClip) = (outerTm, outerLm, outerPath, outerClip);
    }

    /// <summary>Tells in the report of something that is not in the picture, unless it is in a layer that does not show.</summary>
    private void LeftOut(string what)
    {
        if (_hidden == 0) _report.Add(PdfRenderIssueKind.ContentNotDrawn, what);
    }

    private static double Num(List<PdfValue> o, int i) => i < o.Count && o[i] is PdfNumber n && double.IsFinite(n.Value) ? n.Value : 0;

    /// <summary>What a name stands for in the resources, not resolved, for a layer is known by its number.</summary>
    private PdfValue? Resource(string kind, PdfName name) => (_reader.Resolve(_resources?.Get(kind)) as PdfDict)?.Get(name.Encoded);

    private int ComponentsOf(PdfValue? space) => _spaces.Read(space, _resources)?.Components ?? 0;

    private void StateOperator(string op, List<PdfValue> o)
    {
        switch (op)
        {
            case "cm": if (o.Count >= 6) _s.Ctm = new Affine(Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3), Num(o, 4), Num(o, 5)).Then(_s.Ctm); break;
            case "w": _s.LineWidth = Math.Abs(Num(o, 0)); break;
            case "J": _s.Cap = (int)Num(o, 0); break;
            case "j": _s.Join = (int)Num(o, 0); break;
            case "M": _s.MiterLimit = Num(o, 0); break;
            case "d": SetDash(o.ElementAtOrDefault(0), Num(o, 1)); break;
            case "gs": if (o is [PdfName name, ..] && _reader.Resolve(Resource("ExtGState", name)) is PdfDict gs) SetState(gs); break;
            case "g" or "G": SetDevice(op == "g", ColorSpace.Gray, o); break;
            case "rg" or "RG": SetDevice(op == "rg", ColorSpace.Rgb, o); break;
            case "k" or "K": SetDevice(op == "k", ColorSpace.Cmyk, o); break;
            case "cs" or "CS":
                if (_colorsLocked || o.Count == 0) break;
                var space = _spaces.Read(o[0], _resources);
                if (space is null) _report.Add(PdfRenderIssueKind.Simplified, "A colour space is not known; its colours are drawn as black.");
                SetBrush(op == "cs", space is null ? Brush.Black : new Brush(space, space.Initial));
                break;
            case "sc" or "scn" or "SC" or "SCN": SetColor(op[0] == 's', o); break;
            case "sh":
                if (o is [PdfName shading, ..] && _reader.Resolve(Resource("Shading", shading)) is PdfDict dict) PaintShading(dict);
                else LeftOut("A shading that the page's resources do not have is not painted.");
                break;
            case "Do":
                if (o is [PdfName thing, ..] && _reader.Resolve(Resource("XObject", thing)) is PdfStream x) DrawObject(x);
                else LeftOut("A picture or form that the page's resources do not have is not drawn.");
                break;
            case "d1": _colorsLocked = true; break; // a glyph that is painted in the colour of the text
        }
    }

    private void SetDash(PdfValue? pattern, double start)
    {
        double[] dash = PdfFunction.Numbers(_reader, pattern) ?? [];
        // A pattern of nothing, or with lengths below zero, is no pattern.
        _s.Dash = dash.Length > 1000 || dash.Any(d => d < 0) || dash.All(d => d == 0) ? [] : dash;
        _s.DashStart = start;
    }

    private void SetState(PdfDict gs)
    {
        _budget.Spend(gs.Entries.Count);
        foreach (var (key, value) in gs.Entries)
        {
            PdfValue? v = _reader.Resolve(value);
            double n = v is PdfNumber number && double.IsFinite(number.Value) ? number.Value : 0;
            switch (key)
            {
                case "LW": _s.LineWidth = Math.Abs(n); break;
                case "LC": _s.Cap = (int)n; break;
                case "LJ": _s.Join = (int)n; break;
                case "ML": _s.MiterLimit = n; break;
                case "D": if (v is PdfArray { Items: [var pattern, var start] }) SetDash(pattern, _reader.Resolve(start) is PdfNumber s ? s.Value : 0); break;
                case "ca": _s.FillAlpha = Pixels.FromUnit(n); break;
                case "CA": _s.StrokeAlpha = Pixels.FromUnit(n); break;
                case "BM":
                    // Of a list, the first that is known.
                    _s.Blend = (v is PdfArray modes ? modes.Items.Select(_reader.Resolve) : [v]).OfType<PdfName>().Select(m => Blending.Named(m.Decoded)).FirstOrDefault(m => m is not null) ?? BlendMode.Normal;
                    break;
                case "SMask":
                    _s.Mask = v is PdfDict mask ? MakeMask(mask) : null;
                    _budget.Keep(_s.Kept + _surfaces);
                    break;
                case "Font": if (v is PdfArray { Items: [var font, var size] }) SetFont(_reader.Resolve(font) as PdfDict, _reader.Resolve(size) is PdfNumber points ? points.Value : 0); break;
            }
        }
    }

    private void SetBrush(bool fill, Brush brush)
    {
        _budget.Spend(brush.Space.Cost);
        if (fill) _s.Fill = brush; else _s.Stroke = brush;
    }

    private void SetDevice(bool fill, ColorSpace space, List<PdfValue> o)
    {
        if (_colorsLocked) return;
        var c = new double[space.Components];
        for (int i = 0; i < c.Length; i++) c[i] = Num(o, i);
        SetBrush(fill, new Brush(space, c));
    }

    private void SetColor(bool fill, List<PdfValue> o)
    {
        if (_colorsLocked) return;
        ColorSpace space = (fill ? _s.Fill : _s.Stroke).Space;
        if (o is [.., PdfName name])
        {
            if (_reader.Resolve(Resource("Pattern", name)) is not PdfDict pattern) return;
            SetBrush(fill, new Brush(space, [.. Enumerable.Range(0, o.Count - 1).Select(i => Num(o, i))], pattern));
            return;
        }
        var c = new double[space.Components];
        for (int i = 0; i < c.Length; i++) c[i] = Num(o, i);
        SetBrush(fill, new Brush(space, c));
    }
}
