using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

// Paths: lines and shapes, filled, stroked or kept as a clip.
internal sealed partial class PageRenderer
{
    // Two million points, as numbers: a path is in memory several times over while it is drawn.
    private const int MostPathPoints = 4_000_000;

    private Outline _path = new();
    private bool? _pendingClip; // whether the clip after W or W* counts even and odd

    private bool PathOperator(string op, List<PdfValue> o)
    {
        switch (op)
        {
            case "m": _path.MoveTo(Num(o, 0), Num(o, 1)); break;
            case "l": _path.LineTo(Num(o, 0), Num(o, 1)); break;
            case "c": _path.CurveTo(Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3), Num(o, 4), Num(o, 5)); break;
            case "v": var (x, y) = _path.Current; _path.CurveTo(x, y, Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3)); break;
            case "y": _path.CurveTo(Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3), Num(o, 2), Num(o, 3)); break;
            case "h": _path.Close(); break;
            case "re": _path.Rectangle(Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3)); break;
            case "S": Paint(null, true); break;
            case "s": _path.Close(); Paint(null, true); break;
            case "f" or "F": Paint(false, false); break;
            case "f*": Paint(true, false); break;
            case "B": Paint(false, true); break;
            case "B*": Paint(true, true); break;
            case "b": _path.Close(); Paint(false, true); break;
            case "b*": _path.Close(); Paint(true, true); break;
            case "n": Paint(null, false); break;
            case "W": _pendingClip = false; break;
            case "W*": _pendingClip = true; break;
            default: return false;
        }
        if (_path.Length > MostPathPoints) throw ReaderLimit.Refused("The page has a path of more points than any real page has; it is refused.");
        return true;
    }

    /// <summary>Ends the path: fills it, by even and odd or not, strokes it, and takes it as a clip if that was asked.</summary>
    private void Paint(bool? evenOdd, bool stroke)
    {
        if (!_path.IsEmpty)
        {
            FlatPath? shape = evenOdd is not null || _pendingClip is not null ? new FlatPath(_path, _s.Ctm) : null;
            if (evenOdd is { } rule) Fill(shape!, rule, _s.Fill, _s.FillAlpha, snap: true);
            if (stroke) Stroke(_path, _s.Ctm);
            if (_pendingClip is { } clip) SetClip(shape!, clip);
        }
        else if (_pendingClip is not null) _s.Clip = new Clip(PixelBox.Empty);
        _pendingClip = null;
        _path = new Outline();
    }

    private void SetClip(FlatPath shape, bool evenOdd)
    {
        _budget.Spend(shape.Points.Count + (shape.AsRectangle() is null ? _s.Clip.Box.Area : 0));
        _s.Clip = _s.Clip.Within(shape, evenOdd, _rasterizer);
        _budget.Keep(_s.Kept + _surfaces);
    }

    /// <summary>Fills a path of pixels with a colour or a pattern.</summary>
    /// <param name="shape">The path.</param>
    /// <param name="evenOdd">How its inside is told.</param>
    /// <param name="brush">What it is filled with.</param>
    /// <param name="alpha">How opaque that is.</param>
    /// <param name="snap">True to give a rectangle whole pixels, so that its edges are sharp and two that meet leave no line between them.</param>
    private void Fill(FlatPath shape, bool evenOdd, Brush brush, byte alpha, bool snap = false)
    {
        _budget.Spend(shape.Points.Count * 4L);
        if (_hidden > 0 || _s.Clip.Box.IsEmpty || shape.Points.Count == 0 || !shape.IsSound) return;
        PixelBox box = PixelBox.Around(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shape.Points));
        if (snap && shape.AsRectangle() is { } r)
        {
            var (x0, x1) = Snap(r.X0, r.X1);
            var (y0, y1) = Snap(r.Y0, r.Y1);
            PaintBox(new PixelBox(x0, y0, x1, y1), brush, alpha);
            return;
        }
        box = box.Intersect(_s.Clip.Box);
        if (box.IsEmpty || PaintFor(brush, box) is not var (paint, clip)) return;
        Fill(shape, evenOdd, paint, clip, alpha);
    }

    private static (int, int) Snap(double from, double to)
    {
        int a = PixelBox.Whole(Math.Floor(from + 0.5)), b = PixelBox.Whole(Math.Floor(to + 0.5));
        // A thing thinner than a pixel is still seen, where most of it lies.
        return b > a ? (a, b) : (PixelBox.Whole(Math.Floor((from + to) / 2)), PixelBox.Whole(Math.Floor((from + to) / 2)) + 1);
    }

    private void Fill(FlatPath shape, bool evenOdd, Paint paint, Clip clip, byte alpha)
    {
        var effects = new Effects(alpha, _s.Blend, _s.Mask);
        _rasterizer.Fill(shape, evenOdd, clip.Box, (x, y, coverage) =>
        {
            _budget.Spend(coverage.Length);
            _compositor.Row(_surface, clip, paint, effects, x, y, coverage);
        });
    }

    /// <summary>Paints whole pixels.</summary>
    private void PaintBox(PixelBox box, Brush brush, byte alpha)
    {
        box = box.Intersect(_s.Clip.Box);
        if (_hidden > 0 || box.IsEmpty || PaintFor(brush, box) is not var (paint, clip)) return;
        PaintBox(box, paint, clip, alpha);
    }

    private void PaintBox(PixelBox box, Paint paint, Clip clip, byte alpha)
    {
        box = box.Intersect(clip.Box);
        if (_hidden > 0 || box.IsEmpty) return;
        _budget.Spend(box.Area);
        if (paint is SolidPaint solid && alpha == 255 && _s.Blend == BlendMode.Normal && _s.Mask is null && clip.Mask is null)
        {
            Compositor.Fill(_surface, box, solid);
            return;
        }
        var full = new byte[box.Width];
        Array.Fill(full, (byte)255);
        var effects = new Effects(alpha, _s.Blend, _s.Mask);
        for (int y = box.Y0; y < box.Y1; y++) _compositor.Row(_surface, clip, paint, effects, box.X0, y, full);
    }

    private void Stroke(Outline path, Affine m)
    {
        if (_hidden > 0 || _s.Clip.Box.IsEmpty) return;
        _budget.Spend(path.Length * 20L);
        double scale = Math.Sqrt(Math.Abs(m.A * m.D - m.B * m.C));
        var style = new StrokeStyle(_s.LineWidth, _s.Cap, _s.Join, _s.MiterLimit, _s.Dash, _s.DashStart);
        FlatPath shape;
        if (Straight(path, m, scale) is { } lines)
            shape = Stroker.Stroke(lines, style with { Width = Math.Max(1, Math.Round(style.Width * scale)), Dash = [.. style.Dash.Select(d => d * scale)], DashStart = style.DashStart * scale }, Affine.Identity);
        else shape = Stroker.Stroke(path, style, m);
        Fill(shape, false, _s.Stroke, _s.StrokeAlpha);
    }

    /// <summary>
    /// The path in pixels when it has only level and upright lines, as the rules of a table are: moved by less than a
    /// pixel so that each line covers whole pixels and is as dark as the others. Null for any other path.
    /// </summary>
    private Outline? Straight(Outline path, Affine m, double scale)
    {
        bool upright = m.B == 0 && m.C == 0, turned = m.A == 0 && m.D == 0;
        if (path.Length > 2000 || path.Verbs.Contains(Outline.Verb.Curve) || !(upright || turned)) return null;
        if (Math.Abs(Math.Abs(upright ? m.A : m.B) - Math.Abs(upright ? m.D : m.C)) > 0.01 * scale) return null;
        var flat = new FlatPath(path, m);
        if (!flat.IsSound) return null;
        bool odd = Math.Max(1, Math.Round(_s.LineWidth * scale)) % 2 == 1;
        double Middle(double v) => odd ? Math.Floor(v) + 0.5 : Math.Round(v);
        var result = new Outline();
        for (int part = 0; part < flat.Parts.Count; part++)
        {
            var (start, closed) = flat.Parts[part];
            int end = flat.EndOf(part);
            for (int i = start + 1; i < end; i++)
                if (Math.Abs(flat.Points[i].X - flat.Points[i - 1].X) > 0.01 && Math.Abs(flat.Points[i].Y - flat.Points[i - 1].Y) > 0.01) return null;
            if (closed && end - start > 1 && Math.Abs(flat.Points[start].X - flat.Points[end - 1].X) > 0.01 && Math.Abs(flat.Points[start].Y - flat.Points[end - 1].Y) > 0.01) return null;
            // A line of its own is moved only to its side, and its ends come to the edges of pixels.
            bool line = !closed && end - start == 2, level = line && Math.Abs(flat.Points[start].Y - flat.Points[start + 1].Y) <= Math.Abs(flat.Points[start].X - flat.Points[start + 1].X);
            for (int i = start; i < end; i++)
            {
                var (x, y) = flat.Points[i];
                (x, y) = !line ? (Middle(x), Middle(y)) : level ? (Math.Round(x), Middle(flat.Points[start].Y)) : (Middle(flat.Points[start].X), Math.Round(y));
                if (i == start) result.MoveTo(x, y); else result.LineTo(x, y);
            }
            if (closed) result.Close();
        }
        return result;
    }
}
