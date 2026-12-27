using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Rendering;

// Pictures, forms, groups and masks, and annotations.
internal sealed partial class PageRenderer
{
    private const long MostKeptPictures = 128 * 1024 * 1024;

    private readonly Dictionary<PdfStream, RenderImage> _pictures = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfStream, string> _badPictures = new(ReferenceEqualityComparer.Instance);
    private long _picturesSize;

    private void DrawObject(PdfStream x)
    {
        if (x.Get("OC") is { } layer && !_layers.Shows(layer)) return;
        switch ((_reader.Resolve(x.Get("Subtype")) as PdfName)?.Decoded)
        {
            case "Image": DrawImage(x); break;
            case "Form": DrawForm(x); break;
            default: LeftOut("A drawing that is neither a picture nor a form, such as one in PostScript, is not drawn."); break;
        }
    }

    // ---- Pictures ----

    private RenderImage? Picture(PdfStream image)
    {
        if (_pictures.TryGetValue(image, out RenderImage? known)) return known;
        if (_badPictures.TryGetValue(image, out string? why)) { _report.Add(PdfRenderIssueKind.ImageNotDrawn, why); return null; }
        _budget.Spend(image.Data.Length * 4L);
        try
        {
            RenderImage picture = RenderImage.Read(_spaces, image, _resources);
            _budget.Spend(picture.Size);
            if ((_picturesSize += picture.Size) > MostKeptPictures) { _pictures.Clear(); _picturesSize = picture.Size; }
            return _pictures[image] = picture;
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            _badPictures[image] = e.Message;
            _report.Add(PdfRenderIssueKind.ImageNotDrawn, e.Message);
            return null;
        }
    }

    private void DrawImage(PdfStream image)
    {
        if (_hidden > 0 || _s.Clip.Box.IsEmpty || Picture(image) is not { } picture || _colorsLocked && !picture.IsStencil) return;
        if (picture.IsCut) _report.Add(PdfRenderIssueKind.ImageNotDrawn, "A picture's data ends before its last row; the rows that are missing are left empty.");
        Affine m = _s.Ctm;
        var corners = new[] { m.Apply(0, 0), m.Apply(1, 0), m.Apply(1, 1), m.Apply(0, 1) };
        if (corners.Any(c => !(Math.Abs(c.X) < 1e8 && Math.Abs(c.Y) < 1e8))) return;
        double across = Math.Sqrt(m.A * m.A + m.B * m.B), down = Math.Sqrt(m.C * m.C + m.D * m.D), near = 1e-3 * Math.Max(across, down);
        bool upright = Math.Abs(m.B) <= near && Math.Abs(m.C) <= near, turned = Math.Abs(m.A) <= near && Math.Abs(m.D) <= near;
        PixelBox box = PixelBox.Around([.. corners.Select(c => (c.X, c.Y))]);
        if (box.Intersect(_s.Clip.Box).IsEmpty) return;
        Paint paint;
        FlatPath? shape = null;
        if (upright || turned)
        {
            // The picture takes whole pixels, so the strips that a scan can be cut in meet without a line between them.
            paint = Placed(picture, box, upright ? m.A < 0 : m.B < 0, upright ? m.D > 0 : m.C > 0, turned);
            if (picture.Mask is not null) paint = new MaskedPaint(paint, Placed(picture.Mask, box, upright ? m.A < 0 : m.B < 0, upright ? m.D > 0 : m.C > 0, turned));
        }
        else
        {
            if (!Geom.TryInvert(m, out Affine back)) return;
            paint = Turned(picture, back, across, down);
            if (picture.Mask is not null) paint = new MaskedPaint(paint, Turned(picture.Mask, back, across, down));
            shape = new FlatPath();
            shape.Parts.Add((0, true));
            foreach (Pt c in corners) shape.Points.Add((c.X, c.Y));
        }
        Clip clip = _s.Clip;
        if (picture.IsStencil)
        {
            if (PaintFor(_s.Fill, box.Intersect(clip.Box)) is not var (color, within)) return;
            (paint, clip) = (new MaskedPaint(color, paint), within);
        }
        if (shape is null) PaintBox(box, paint, clip, _s.FillAlpha);
        else Fill(shape, false, paint, clip, _s.FillAlpha);
    }

    /// <summary>A picture that stands straight, in the pixels it takes; only those that show are made.</summary>
    private SurfacePaint Placed(PixelSource picture, PixelBox box, bool mirrored, bool upwards, bool turned)
    {
        PixelBox seen = box.Intersect(_s.Clip.Box);
        // Where the part that shows lies in the picture as it is stored: from its first pixel and first row.
        int wide = turned ? box.Height : box.Width, high = turned ? box.Width : box.Height;
        var (a0, a1) = turned ? (seen.Y0 - box.Y0, seen.Y1 - box.Y0) : (seen.X0 - box.X0, seen.X1 - box.X0);
        var (d0, d1) = turned ? (seen.X0 - box.X0, seen.X1 - box.X0) : (seen.Y0 - box.Y0, seen.Y1 - box.Y0);
        // The first row of a picture is its top, which lies at 1 of the page's y: at the start of the box unless the picture goes down.
        bool flipped = upwards;
        if (mirrored) (a0, a1) = (wide - a1, wide - a0);
        if (flipped) (d0, d1) = (high - d1, high - d0);
        _budget.Spend(seen.Area * 2);
        Surface part = picture.Resample(wide, high, new PixelBox(a0, d0, a1, d1), _budget.Spend);
        if (!mirrored && !flipped && !turned) return new SurfacePaint(new Surface(seen, part.Data));
        var placed = new Surface(seen);
        for (int y = seen.Y0; y < seen.Y1; y++)
        {
            Span<byte> row = placed.Row(seen.X0, y, seen.Width);
            for (int x = seen.X0; x < seen.X1; x++)
            {
                int a = turned ? y - box.Y0 : x - box.X0, d = turned ? x - box.X0 : y - box.Y0;
                part.Row(mirrored ? wide - 1 - a : a, flipped ? high - 1 - d : d, 1).CopyTo(row[((x - seen.X0) * 4)..]);
            }
        }
        return new SurfacePaint(placed);
    }

    /// <summary>A picture that lies turned: first in about as many pixels as it takes on the page, then read between them.</summary>
    private TurnedPaint Turned(PixelSource picture, Affine back, double across, double down)
    {
        // Not more than the page could show of it, however large it is drawn.
        int most = 2 * Math.Max(_surface.Box.Width, _surface.Box.Height) + 16;
        int wide = Math.Clamp((int)Math.Ceiling(across), 1, Math.Min(picture.Width, most)), high = Math.Clamp((int)Math.Ceiling(down), 1, Math.Min(picture.Height, most));
        _budget.Spend((long)wide * high * 2);
        Surface small = picture.Resample(wide, high, new PixelBox(0, 0, wide, high), _budget.Spend);
        return new TurnedPaint(small, back.Then(new Affine(wide, 0, 0, -high, 0, high)));
    }

    // ---- Forms and groups ----

    private void DrawForm(PdfStream form)
    {
        if (_hidden > 0) return;
        // What a viewer would draw without end, or what no real page asks for, is left out and told of.
        if (_active.Contains(form)) { LeftOut("A form that draws itself is not drawn inside itself."); return; }
        if (_depth >= ReaderLimits.FormDepth) { LeftOut("Forms inside forms are drawn twelve deep; those deeper are left out."); return; }
        if (++_paintings > ReaderLimits.FormPaintings) { LeftOut("The page draws forms more than 100 000 times; the rest are left out."); return; }
        if (Decode(form) is not { } content) return;
        _budget.Spend(content.Length / 4);
        _active.Add(form);
        _depth++;
        GraphicsState state = _s;
        _s = _s.Copy();
        EnterForm(form);
        var resources = _reader.Resolve(form.Get("Resources")) as PdfDict ?? _resources;
        if (_reader.Resolve(form.Get("Group")) is PdfDict group && _reader.Resolve(group.Get("S")) is PdfName { Decoded: "Transparency" } && NeedsGroup(group))
        {
            Clip clip = _s.Clip;
            byte alpha = _s.FillAlpha;
            GraphicsState outer = _s;
            bool isolated = _reader.Resolve(group.Get("I")) is PdfBool { Value: true };
            if (!clip.Box.IsEmpty)
            {
                Surface whole = Apart(clip.Box, isolated ? null : _surface, () => { _s = outer.Copy(); _s.StartGroup(clip.Box); Run(content, resources); });
                _s = outer;
                PaintBox(clip.Box, new SurfacePaint(whole), clip, alpha);
            }
        }
        else Run(content, resources);
        _s = state;
        _depth--;
        _active.Remove(form);
    }

    private void EnterForm(PdfDict form)
    {
        if (PdfFunction.Numbers(_reader, form.Get("Matrix")) is { Length: 6 } m) _s.Ctm = new Affine(m[0], m[1], m[2], m[3], m[4], m[5]).Then(_s.Ctm);
        if (_reader.ReadRect(form.Get("BBox")) is { } box) ClipTo(box);
    }

    private void ClipTo(double[] box)
    {
        var path = new Outline();
        path.Rectangle(box[0], box[1], box[2] - box[0], box[3] - box[1]);
        SetClip(new FlatPath(path, _s.Ctm), false);
    }

    /// <summary>A group that is laid on the page plainly gives the same picture when its parts are painted one by one, which costs less.</summary>
    private bool NeedsGroup(PdfDict group)
    {
        if (_reader.Resolve(group.Get("K")) is PdfBool { Value: true }) _report.Add(PdfRenderIssueKind.Simplified, "The parts of a knockout group are laid on each other.");
        return _s.FillAlpha != 255 || _s.Blend != BlendMode.Normal || _s.Mask is not null || _reader.Resolve(group.Get("I")) is PdfBool { Value: true };
    }

    /// <summary>Draws on a surface of its own instead of the page.</summary>
    private Surface Apart(PixelBox box, Surface? backdrop, Action draw)
    {
        _budget.Spend(box.Area * 2);
        long bytes = box.Area * 4;
        _budget.Keep(_s.Kept + (_surfaces += bytes));
        Surface outer = _surface, own = new(box, backdrop);
        _surface = own;
        draw();
        _surface = outer;
        _surfaces -= bytes;
        return own;
    }

    /// <summary>The mask of a graphics state (ISO 32000-1, 11.6.5.3): a group whose opacity, or lightness, says how much shows.</summary>
    private SoftMask? MakeMask(PdfDict mask)
    {
        PixelBox box = _s.Clip.Box;
        if (box.IsEmpty) return null;
        if (_reader.Resolve(mask.Get("G")) is not PdfStream form || _depth >= ReaderLimits.FormDepth || _active.Contains(form) || Decode(form) is not { } content)
        {
            if (_hidden == 0) _report.Add(PdfRenderIssueKind.Simplified, "A soft mask cannot be read; what it would hide in part is drawn whole.");
            return null;
        }
        bool light = _reader.Resolve(mask.Get("S")) is PdfName { Decoded: "Luminosity" };
        PdfFunction? transfer = _reader.Resolve(mask.Get("TR")) is PdfDict function ? PdfFunction.Read(_reader, function, _budget.Spend) : null;
        _budget.Spend(256 * (transfer?.Cost ?? 0));
        var (r, g, b) = ((byte)0, (byte)0, (byte)0);
        if (light && PdfFunction.Numbers(_reader, mask.Get("BC")) is { } color
            && _spaces.Read((_reader.Resolve(form.Get("Group")) as PdfDict)?.Get("CS"), _resources) is { Under: null } space && space.Components == color.Length) (r, g, b) = space.ToRgb(color);

        _active.Add(form);
        _depth++;
        GraphicsState state = _s;
        bool locked = _colorsLocked;
        _colorsLocked = false;
        Surface group = Apart(box, null, () =>
        {
            _s = _s.Copy();
            _s.StartGroup(box);
            (_s.Fill, _s.Stroke) = (Brush.Black, Brush.Black);
            EnterForm(form);
            Run(content, _reader.Resolve(form.Get("Resources")) as PdfDict ?? _resources);
        });
        (_s, _colorsLocked) = (state, locked);
        _depth--;
        _active.Remove(form);

        var through = new byte[256];
        Span<double> result = stackalloc double[Math.Max(1, transfer?.Outputs ?? 1)];
        for (int i = 0; i < 256; i++)
        {
            if (transfer is null) { through[i] = (byte)i; continue; }
            transfer.Evaluate([i / 255.0], result);
            through[i] = Pixels.FromUnit(result[0]);
        }
        static int Lightness(int r, int g, int b) => (77 * r + 151 * g + 28 * b + 128) >> 8;
        var values = new byte[box.Width * box.Height];
        for (int i = 0, p = 0; i < values.Length; i++, p += 4)
        {
            int a = group.Data[p + 3], rest = 255 - a;
            values[i] = through[light
                ? Math.Min(255, Lightness(group.Data[p] + Pixels.Times(r, rest), group.Data[p + 1] + Pixels.Times(g, rest), group.Data[p + 2] + Pixels.Times(b, rest)))
                : a];
        }
        return new SoftMask(box, values, through[light ? Lightness(r, g, b) : 0]);
    }

    // ---- Annotations ----

    private void DrawAnnotations(ReaderPage page, Affine toPixels)
    {
        const int Hidden = 2, NoView = 32;
        if (_reader.Resolve(page.Dict.Get("Annots")) is not PdfArray list) return;
        foreach (PdfValue item in list.Items.Take(ReaderLimits.AnnotationsPerPage))
        {
            _budget.Spend(PerOperator);
            if (_reader.Resolve(item) is not PdfDict a) continue;
            string kind = (_reader.Resolve(a.Get("Subtype")) as PdfName)?.Decoded ?? "";
            int flags = _reader.Resolve(a.Get("F")) is PdfNumber f ? f.IntValue : 0;
            if (kind is "Popup" or "Link" && a.Get("AP") is null || (flags & (Hidden | NoView)) != 0 || !_layers.Shows(a.Get("OC"))) continue;
            PdfValue? look = _reader.Resolve((_reader.Resolve(a.Get("AP")) as PdfDict)?.Get("N"));
            // A tick box has a look for each of its states.
            if (look is PdfDict states and not PdfStream) look = _reader.Resolve(a.Get("AS")) is PdfName state ? _reader.Resolve(states.Find(state.Decoded)) : null;
            if (look is not PdfStream form)
            {
                if (a.Get("AP") is null && (kind != "Widget" || HasValue(a))) _report.Add(PdfRenderIssueKind.ContentNotDrawn, $"An annotation of kind {kind} does not say how it looks.");
                continue;
            }
            if (_reader.ReadRect(a.Get("Rect")) is not { } rect || _reader.ReadRect(form.Get("BBox")) is not { } box) continue;
            Affine m = PdfFunction.Numbers(_reader, form.Get("Matrix")) is { Length: 6 } n ? new(n[0], n[1], n[2], n[3], n[4], n[5]) : Affine.Identity;
            Rect from = Rect.Around([m.Apply(box[0], box[1]), m.Apply(box[2], box[1]), m.Apply(box[2], box[3]), m.Apply(box[0], box[3])]);
            double wide = from.X1 - from.X0, high = from.Y1 - from.Y0;
            if (!(wide > 0 && high > 0)) continue;
            double x = Math.Min(rect[0], rect[2]), y = Math.Min(rect[1], rect[3]), sx = Math.Abs(rect[2] - rect[0]) / wide, sy = Math.Abs(rect[3] - rect[1]) / high;
            GraphicsState before = _s;
            _s = _s.Copy();
            _s.Ctm = new Affine(sx, 0, 0, sy, x - from.X0 * sx, y - from.Y0 * sy).Then(toPixels);
            DrawForm(form);
            _s = before;
        }
    }

    private bool HasValue(PdfDict field)
    {
        for (int up = 0; up < ReaderLimits.FieldDepth; up++)
        {
            if (_reader.Resolve(field.Get("V")) is PdfString { Bytes.Length: > 0 }) return true;
            if (_reader.Resolve(field.Get("Parent")) is not PdfDict parent) return false;
            field = parent;
        }
        return false;
    }
}
