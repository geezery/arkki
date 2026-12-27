using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Rendering;

// Patterns and shadings: paint that is not one colour.
internal sealed partial class PageRenderer
{
    private const int MostTiles = 256, MostTileSide = 2048;

    /// <summary>What a brush paints with, and the clip it stays in; null when it paints nothing.</summary>
    /// <param name="brush">The colour or pattern.</param>
    /// <param name="box">The pixels that will be asked for.</param>
    private (Paint Paint, Clip Clip)? PaintFor(Brush brush, PixelBox box)
    {
        if (brush.Space is ColorSpace.TintSpace { IsNone: true }) return null;
        if (brush.Pattern is not { } pattern) return (brush.Space.Under is null ? brush.Solid : Brush.Black.Solid, _s.Clip);
        if (_depth >= ReaderLimits.FormDepth || !_active.Add(pattern))
        {
            LeftOut("A pattern that is painted with itself, or patterns inside patterns twelve deep, are not painted.");
            return null;
        }
        _depth++;
        GraphicsState state = _s;
        _s = _s.Copy();
        Affine m = PdfFunction.Numbers(_reader, pattern.Get("Matrix")) is { Length: 6 } n ? new Affine(n[0], n[1], n[2], n[3], n[4], n[5]).Then(_base) : _base;
        _s.Ctm = m;
        try
        {
            if (_reader.Resolve(pattern.Get("PatternType")) is PdfNumber { IntValue: 2 })
            {
                if (_reader.Resolve(pattern.Get("Shading")) is PdfDict shading && ShadingFor(shading, m, box, true) is { } paint) return (paint, _s.Clip);
            }
            else if (pattern is PdfStream cell && Tiles(cell, brush, m, box) is { } tiles) return (tiles, _s.Clip);
            return null;
        }
        finally
        {
            _s = state;
            _depth--;
            _active.Remove(pattern);
        }
    }

    /// <summary>Paints a shading over all that the clip shows.</summary>
    private void PaintShading(PdfDict shading)
    {
        if (_hidden > 0 || _colorsLocked || _s.Clip.Box.IsEmpty) return;
        GraphicsState state = _s;
        _s = _s.Copy();
        if (ShadingFor(shading, _s.Ctm, _s.Clip.Box, false) is { } paint) PaintBox(_s.Clip.Box, paint, _s.Clip, _s.FillAlpha);
        _s = state;
    }

    private Paint? ShadingFor(PdfDict shading, Affine m, PixelBox box, bool withBackground)
    {
        int type = _reader.Resolve(shading.Get("ShadingType")) is PdfNumber n ? n.IntValue : 0;
        ColorSpace? space = _spaces.Read(shading.Get("ColorSpace"), _resources);
        Paint? paint = null;
        if (space is { Under: null })
        {
            (byte, byte, byte)? background = withBackground && PdfFunction.Numbers(_reader, shading.Get("Background")) is { } color && color.Length == space.Components ? space.ToRgb(color) : null;
            if (_reader.ReadRect(shading.Get("BBox")) is { } bounds) ClipTo(bounds);
            _budget.Spend(box.Area * 4);
            if (type is >= 1 and <= 3) paint = ShadingPaint.Read(_reader, shading, type, space, m, background, _budget.Spend);
            else if (type is >= 4 and <= 7 && shading is PdfStream stream && MeshShading.Draw(_reader, stream, type, space, m, box, _budget.Spend) is { } mesh)
            {
                if (background is var (r, g, b))
                    for (int i = 0; i < mesh.Data.Length; i += 4)
                        if (mesh.Data[i + 3] == 0) (mesh.Data[i], mesh.Data[i + 1], mesh.Data[i + 2], mesh.Data[i + 3]) = (r, g, b, 255);
                paint = new SurfacePaint(mesh);
            }
        }
        if (paint is null) _report.Add(PdfRenderIssueKind.ContentNotDrawn, "A shading cannot be read.");
        return paint;
    }

    /// <summary>A pattern of one drawing over and over.</summary>
    private Paint? Tiles(PdfStream cell, Brush brush, Affine m, PixelBox box)
    {
        double[]? bounds = _reader.ReadRect(cell.Get("BBox"));
        double stepX = Math.Abs(_reader.Resolve(cell.Get("XStep")) is PdfNumber h ? h.Value : 0), stepY = Math.Abs(_reader.Resolve(cell.Get("YStep")) is PdfNumber v ? v.Value : 0);
        if (bounds is null || !(stepX > 1e-6 && stepY > 1e-6) || !Geom.TryInvert(m, out Affine back) || Decode(cell) is not { } content)
        {
            _report.Add(PdfRenderIssueKind.ContentNotDrawn, "A pattern cannot be read.");
            return null;
        }
        if (box.IsEmpty) return null;
        double left = Math.Min(bounds[0], bounds[2]), right = Math.Max(bounds[0], bounds[2]), bottom = Math.Min(bounds[1], bounds[3]), top = Math.Max(bounds[1], bounds[3]);
        bool own = _reader.Resolve(cell.Get("PaintType")) is not PdfNumber { IntValue: 2 };
        var color = own ? Brush.Black : new Brush(brush.Space.Under ?? ColorSpace.Gray, brush.Color.Length > 0 ? brush.Color : [0]);
        if (!own && color.Color.Length != color.Space.Components) color = Brush.Black;
        var resources = _reader.Resolve(cell.Get("Resources")) as PdfDict ?? _resources;
        double[] sides = [left, bottom, right, top];

        void Cell(Affine at, PixelBox pixels)
        {
            GraphicsState state = _s;
            _s = _s.Copy();
            _s.StartGroup(pixels);
            _s.Ctm = at;
            (_s.Fill, _s.Stroke) = (color, color);
            (_s.LineWidth, _s.Dash, _s.Cap, _s.Join, _s.MiterLimit) = (1, [], 0, 0, 10);
            ClipTo(sides);
            bool locked = _colorsLocked;
            _colorsLocked = !own;
            _budget.Spend(content.Length / 4 + 100);
            if (!_s.Clip.Box.IsEmpty) Run(content, resources);
            (_s, _colorsLocked) = (state, locked);
        }

        // Which repeats touch the pixels that are asked for.
        Rect seen = Rect.Around([back.Apply(box.X0, box.Y0), back.Apply(box.X1, box.Y0), back.Apply(box.X1, box.Y1), back.Apply(box.X0, box.Y1)]);
        double i0 = Math.Ceiling((seen.X0 - right) / stepX), i1 = Math.Floor((seen.X1 - left) / stepX), k0 = Math.Ceiling((seen.Y0 - top) / stepY), k1 = Math.Floor((seen.Y1 - bottom) / stepY);
        if (!(i1 >= i0 && k1 >= k0)) return null;
        if ((i1 - i0 + 1) * (k1 - k0 + 1) <= MostTiles)
            return new SurfacePaint(Apart(box, null, () =>
            {
                for (double k = k0; k <= k1; k++)
                    for (double i = i0; i <= i1; i++) Cell(new Affine(1, 0, 0, 1, i * stepX, k * stepY).Then(m), box);
            }));

        // Many small ones: one is drawn, and each pixel finds its place in it.
        double across = Math.Sqrt(m.A * m.A + m.B * m.B) * stepX, down = Math.Sqrt(m.C * m.C + m.D * m.D) * stepY;
        int wide = (int)Math.Clamp(Math.Ceiling(across), 1, MostTileSide), high = (int)Math.Clamp(Math.Ceiling(down), 1, MostTileSide);
        var tile = new PixelBox(0, 0, wide, high);
        var toTile = new Affine(wide / stepX, 0, 0, high / stepY, -left * wide / stepX, -bottom * high / stepY);
        Surface one = Apart(tile, null, () => Cell(toTile, tile));
        return new TilePaint(one, back.Then(toTile));
    }

    private sealed class TilePaint(Surface tile, Affine toTile) : Paint
    {
        public override void Row(int x, int y, Span<byte> pixels)
        {
            int width = tile.Box.Width, height = tile.Box.Height;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                Pt p = toTile.Apply(x + i / 4 + 0.5, y + 0.5);
                double u = p.X - Math.Floor(p.X / width) * width, v = p.Y - Math.Floor(p.Y / height) * height;
                tile.Row(Math.Clamp((int)u, 0, width - 1), Math.Clamp((int)v, 0, height - 1), 1).CopyTo(pixels[i..]);
            }
        }
    }
}
