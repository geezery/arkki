using System.Globalization;
using System.IO.Compression;
using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

/// <summary>
/// Draws an SVG file as the objects of a <see cref="PdfGraphic"/>. What the file uses and this does not draw ends in an
/// exception that names it; nothing is left out in silence. Painting (<c>.Paint.cs</c>), gradients and patterns
/// (<c>.Servers.cs</c>), clipping, masks and groups (<c>.Clip.cs</c>), boxes (<c>.Bounds.cs</c>), markers and symbols
/// (<c>.Symbols.cs</c>) and text (<c>.Text.cs</c>) have files of their own.
/// </summary>
internal sealed partial class SvgRenderer
{
    // More than any drawing has. A file can multiply what it holds with <use>, so what is drawn is counted, not what is read.
    private const int MaxElements = 1_000_000, MaxContent = 128 * 1024 * 1024, MaxDepth = 400;

    // Elements that draw nothing where they stand.
    private static readonly HashSet<string> Silent = ["#other", "#text", "defs", "title", "desc", "metadata", "style", "linearGradient", "radialGradient", "stop",
        "pattern", "clipPath", "mask", "marker", "symbol", "filter", "view", "cursor", "color-profile", "font", "font-face"];

    private readonly SvgOptions _options;
    private readonly SvgNode _root;
    private readonly Dictionary<string, SvgNode> _ids = new(StringComparer.Ordinal);
    private readonly List<GraphicPiece?> _pieces = [null];
    private readonly List<Action<PdfWriter, int>> _externals = [];
    private readonly HashSet<SvgNode> _active = []; // being drawn, to find what draws itself
    private readonly Dictionary<SvgNode, SvgPath> _paths = [];
    private SvgStream _out = new();
    private SvgValues.Units _viewport;
    private Rect _region;   // what can be seen, in the space the stream began in
    private long _written;
    private int _elements, _depth;
    private bool _transparent, _cmyk;

    private SvgRenderer(SvgNode root, SvgOptions options)
    {
        (_root, _options) = (root, options);
        foreach (SvgNode n in root.All())
        {
            if (n.Attribute("id") is { } id) _ids.TryAdd(id, n);
            if (n.Name == "script" || n.Attribute("onload") is not null) throw n.Unsupported("a script");
            if (n.Name is "animate" or "animateMotion" or "animateTransform" or "animateColor" or "set") throw n.Unsupported("an animation");
        }
    }

    /// <summary>The finished drawing: its pieces (the form first), its size in points, and what matters to an archive.</summary>
    internal sealed record Result(GraphicPiece[] Pieces, Action<PdfWriter, int>[] Externals, double Width, double Height, bool Transparent, bool Cmyk, PdfFont[] Fonts);

    public static Result Render(TextReader text, SvgOptions options)
    {
        SvgNode root = SvgNode.Parse(text);
        SvgCss.Apply(root);
        var renderer = new SvgRenderer(root, options);
        return renderer.Render();
    }

    private Result Render()
    {
        // A CSS pixel is 3/4 of a point.
        const double point = 0.75;
        Rect? box = SvgValues.ViewBox(_root);
        double Side(string name, double fromBox) => _root.Attribute(name) is { } v && v != "auto" && !v.EndsWith('%') ? SvgValues.Length(_root, v, new(16, 0, 0)) : fromBox;
        double width = Side("width", double.NaN), height = Side("height", double.NaN);
        double ratio = box is { } r ? (r.X1 - r.X0) / (r.Y1 - r.Y0) : double.NaN;
        if (double.IsNaN(width)) width = !double.IsNaN(height) && double.IsFinite(ratio) ? height * ratio : box is { } b ? b.X1 - b.X0 : 300;
        if (double.IsNaN(height)) height = double.IsFinite(ratio) ? width / ratio : 150;
        if (!(width * point is >= 0.01 and <= 1e6 && height * point is >= 0.01 and <= 1e6)) throw _root.Damaged("the drawing has no usable size");
        if (box is { } seen && (seen.X1 <= seen.X0 || seen.Y1 <= seen.Y0)) throw _root.Damaged("the view box has no size");

        double w = Math.Round(width * point, 4), h = Math.Round(height * point, 4);
        _region = new Rect(0, 0, w, h);
        _viewport = new(16, width, height);
        _out.Concat(new Affine(point, 0, 0, -point, 0, h));
        SvgStyle style = new SvgStyle { Current = _options.CurrentColor };
        // The colour behind the whole drawing, which drawing programs write on the root element as a browser shows it.
        if ((_root.Style.GetValueOrDefault("background-color") ?? _root.Style.GetValueOrDefault("background")) is { } behind && behind.Trim() is not ("none" or "transparent" or "inherit" or "initial" or "unset"))
            Paint(_root, SvgPath.Rectangle(0, 0, width, height), style with { Fill = SvgPaint.Parse(_root, behind, style.Of(_root, _viewport).Current) }, fill: true, stroke: false);
        Element(_root, style, () => Inside(_root, style.Of(_root, _viewport), width, height, clip: false));
        // As a group, a drawing that blends fades as a whole when it is drawn with an opacity of its own.
        _pieces[0] = Form(_out, _region, _transparent ? "" : null);
        return new Result([.. _pieces.Select(p => p!)], [.. _externals], w, h, _transparent, _cmyk, [.. _fonts.Values.Select(f => f.Font)]);
    }

    /// <summary>The content of an svg element or a symbol, in a viewport of this size.</summary>
    private void Inside(SvgNode node, SvgStyle style, double width, double height, bool clip)
    {
        if (!(width > 0 && height > 0)) return;
        Rect? box = SvgValues.ViewBox(node);
        if (box is { } b && (b.X1 <= b.X0 || b.Y1 <= b.Y0)) return; // a view box without a size draws nothing
        SvgValues.Units outer = _viewport;
        _out.Save();
        if (clip && node.Property("overflow") is not ("visible" or "auto")) Clip(SvgPath.Rectangle(0, 0, width, height), evenOdd: false);
        _out.Concat(SvgValues.Fit(node, box, width, height));
        _viewport = box is { } v ? new(16, v.X1 - v.X0, v.Y1 - v.Y0) : new(16, width, height);
        Children(node, style);
        _viewport = outer;
        _out.Restore();
    }

    private void Children(SvgNode node, SvgStyle style)
    {
        foreach (SvgNode child in node.Children) Element(child, style);
    }

    /// <summary>Draws an element that has <paramref name="around"/> around it.</summary>
    private void Element(SvgNode node, SvgStyle around, Action? draw = null)
    {
        if (Silent.Contains(node.Name) && draw is null) return;
        Count(1);
        if (_written + _out.Out.Length > MaxContent) throw new InvalidDataException("The SVG file draws more than any drawing does.");
        if (_depth > MaxDepth || !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidDataException("The SVG file nests what it draws deeper than any drawing does.");
        if (node.Property("display") == "none") return;
        Refuse(node);
        SvgStyle style = around.Of(node, _viewport);
        Affine place = SvgValues.Transform(node, node.Property("transform"));
        if (!Geom.TryInvert(place, out _)) return; // flattened to a line: nothing is seen
        if (node.Property("opacity") is "inherit") throw node.Unsupported("an opacity taken from the element around");
        double opacity = node.Property("opacity") is { } o ? SvgValues.Share(node, o) : 1;
        if (opacity == 0) return;
        // Dashes measured by a length the file gives for the path, and not by the path's own.
        if (node.Attribute("pathLength") is not null && style.Dash.Length > 0) throw node.Unsupported("dashes by a pathLength");
        if (opacity < 1 && draw is null && OnePaint(node, style))
        {
            // One painting fades by itself; only what lies over something else in the same element needs a group.
            style = style with { FillOpacity = style.FillOpacity * opacity, StrokeOpacity = style.StrokeOpacity * opacity };
            opacity = 1;
        }
        _depth++;
        Scope(node, style, place, opacity, draw ?? (() => Draw(node, style)));
        _depth--;
    }

    private static bool OnePaint(SvgNode node, SvgStyle style) =>
        node.Name is "path" or "rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon"
        && !((style.Fill.Draws || style.Fill.Id is not null) && (style.Stroke.Draws || style.Stroke.Id is not null))
        && style.MarkerStart is null && style.MarkerMid is null && style.MarkerEnd is null;

    /// <summary>Counts work: elements, characters and the steps of paths. A file of a few lines can ask for any amount.</summary>
    private void Count(int work)
    {
        if ((_elements += work) > MaxElements) throw new InvalidDataException("The SVG file draws more than any drawing does.");
    }

    private static void Refuse(SvgNode node)
    {
        if (node.Property("filter") is { } filter && filter != "none") throw node.Unsupported("a filter");
        if (node.Property("mix-blend-mode") is { } blend && blend != "normal") throw node.Unsupported($"the blend mode '{blend}'");
        if (node.Property("transform-origin") is { } origin && node.Property("transform") is not (null or "none") && origin.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any(o => o is not ("0" or "0px" or "0%" or "left" or "top")))
            throw node.Unsupported("a transform-origin");
    }

    private void Draw(SvgNode node, SvgStyle style)
    {
        switch (node.Name)
        {
            case "g" or "a":
                Children(node, style);
                break;
            case "svg":
            {
                double X(string name, double missing) => SvgValues.Length(node, name, _viewport, SvgValues.Side.X, missing);
                double Y(string name, double missing) => SvgValues.Length(node, name, _viewport, SvgValues.Side.Y, missing);
                _out.Save();
                _out.Concat(new Affine(1, 0, 0, 1, X("x", 0), Y("y", 0)));
                Inside(node, style, X("width", _viewport.Width), Y("height", _viewport.Height), clip: true);
                _out.Restore();
                break;
            }
            case "switch":
                // The first that asks for nothing special; what a drawing program put there for itself is passed over.
                if (node.Children.FirstOrDefault(c => c.Name[0] != '#' && c.Name != "foreignObject" && c.Attribute("requiredExtensions") is null && c.Attribute("systemLanguage") is null) is { } first) Element(first, style);
                break;
            case "use":
                Use(node, style);
                break;
            case "image":
                if (style.Visible) Image(node);
                break;
            case "text":
                Text(node, style);
                break;
            case "path" or "rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon":
                if (Shape(node, style) is { Steps.Count: > 0 } path && style.Visible)
                {
                    if (style.StrokeFirst) { Paint(node, path, style, fill: false, stroke: true); Paint(node, path, style, fill: true, stroke: false); }
                    else Paint(node, path, style, fill: node.Name != "line", stroke: true); // a line has nothing inside
                    if (node.Name is "path" or "line" or "polyline" or "polygon") Markers(node, path, style);
                }
                break;
            case "foreignObject":
                throw node.Unsupported("content that is not SVG (foreignObject)");
            default:
                throw node.Unsupported($"the element <{node.Name}>");
        }
    }

    /// <summary>The outline of a shape, or null when it has none.</summary>
    private SvgPath? Shape(SvgNode node, SvgStyle style)
    {
        SvgValues.Units units = _viewport with { FontSize = style.FontSize };
        double X(string name, double missing = 0) => SvgValues.Length(node, name, units, SvgValues.Side.X, missing);
        double Y(string name, double missing = 0) => SvgValues.Length(node, name, units, SvgValues.Side.Y, missing);
        switch (node.Name)
        {
            case "path":
                // Counted at every use, the first too: a path can be drawn, and kept, once for each copy of what holds it.
                if (!_paths.TryGetValue(node, out SvgPath? known) && node.Property("d") is { } d && d != "none")
                    _paths.Add(node, known = SvgPath.Parse(node, d.StartsWith("path(", StringComparison.Ordinal) ? d[5..].TrimEnd(')').Trim('"', '\'') : d));
                if (known is not null) Count(known.Steps.Count / 16);
                return known;
            case "rect":
            {
                double w = X("width"), h = Y("height"), rx = X("rx", double.NaN), ry = Y("ry", double.NaN);
                if (!(w > 0 && h > 0)) return null;
                rx = double.IsNaN(rx) ? double.IsNaN(ry) ? 0 : ry : rx;
                ry = double.IsNaN(ry) ? rx : ry;
                return SvgPath.Rectangle(X("x"), Y("y"), w, h, Math.Min(rx, w / 2), Math.Min(ry, h / 2));
            }
            case "circle":
            {
                double r = SvgValues.Length(node, "r", units, SvgValues.Side.Other, 0);
                return r > 0 ? SvgPath.Ellipse(X("cx"), Y("cy"), r, r) : null;
            }
            case "ellipse":
            {
                double rx = X("rx", double.NaN), ry = Y("ry", double.NaN);
                if (double.IsNaN(rx)) rx = ry;
                if (double.IsNaN(ry)) ry = rx;
                return rx > 0 && ry > 0 ? SvgPath.Ellipse(X("cx"), Y("cy"), rx, ry) : null;
            }
            case "line":
                return new SvgPath().Move(X("x1"), Y("y1")).Line(X("x2"), Y("y2"));
            case "polyline" or "polygon":
            {
                if (node.Attribute("points") is not { } text) return null;
                double[] p = SvgValues.Numbers(node, text);
                Count(p.Length / 32);
                if (p.Length < 2) return null;
                SvgPath path = new SvgPath().Move(p[0], p[1]);
                for (int i = 2; i + 1 < p.Length; i += 2) path.Line(p[i], p[i + 1]);
                return node.Name == "polygon" ? path.Close() : path;
            }
            default:
                return null;
        }
    }

    /// <summary>Makes room for a piece, and returns its number.</summary>
    private int Reserve()
    {
        _pieces.Add(null);
        return _pieces.Count - 1;
    }

    private int Add(GraphicPiece piece)
    {
        _pieces.Add(piece);
        return _pieces.Count - 1;
    }

    private int Add(string body)
    {
        // What is written beside the drawing counts as the drawing does: the function of a gradient can be long, and there is one for each use.
        if ((_written += body.Length) > MaxContent) throw new InvalidDataException("The SVG file draws more than any drawing does.");
        return Add(new GraphicPiece.Builder().Ascii(body).Build());
    }

    /// <summary>A drawing as a form; <paramref name="group"/> is the body of its transparency group, or null for none.</summary>
    private GraphicPiece Form(SvgStream drawing, Rect box, string? group)
    {
        var b = new GraphicPiece.Builder().Ascii($"<< /Type /XObject /Subtype /Form /BBox [{Box(box)}]");
        drawing.WriteResources(b);
        if (group is not null) b.Ascii($" /Group << /S /Transparency{group} >>");
        return b.Build(Pack(drawing.Out.Span, b));
    }

    private static string Box(Rect r)
    {
        var b = new ByteBuf(64);
        foreach (double v in (ReadOnlySpan<double>)[r.X0, r.Y0, r.X1, r.Y1]) SvgStream.Num(b, v);
        return Encoding.ASCII.GetString(b.Span).TrimEnd();
    }

    internal static string Text(double v)
    {
        var b = new ByteBuf(16);
        SvgStream.Num(b, v);
        return Encoding.ASCII.GetString(b.Span).TrimEnd();
    }

    private byte[] Pack(ReadOnlySpan<byte> data, GraphicPiece.Builder b)
    {
        if ((_written += data.Length) > MaxContent) throw new InvalidDataException("The SVG file draws more than any drawing does.");
        if (data.Length > 64)
        {
            using var ms = new MemoryStream(data.Length / 2 + 64);
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
            if (ms.Length < data.Length)
            {
                b.Ascii(" /Filter /FlateDecode");
                return ms.ToArray();
            }
        }
        return data.ToArray();
    }

    /// <summary>What can be seen, in the space drawn in now; a little more, for its rounding.</summary>
    private Rect Seen()
    {
        if (!Geom.TryInvert(_out.Ctm, out Affine back)) return new Rect(0, 0, 1, 1);
        Rect r = Mapped(_region, back);
        double more = Math.Max(r.X1 - r.X0, r.Y1 - r.Y0) * 0.001;
        return new Rect(r.X0 - more, r.Y0 - more, r.X1 + more, r.Y1 + more);
    }

    private static Rect Mapped(Rect r, Affine m) => Rect.Around([m.Apply(r.X0, r.Y0), m.Apply(r.X1, r.Y0), m.Apply(r.X1, r.Y1), m.Apply(r.X0, r.Y1)]);

    /// <summary>The element a link leads to. One that is not there draws nothing, as in a browser.</summary>
    private SvgNode? Find(string? id) => id is not null && _ids.TryGetValue(id, out SvgNode? n) ? n : null;
}
