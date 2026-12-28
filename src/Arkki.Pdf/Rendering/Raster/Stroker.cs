using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>How a line is drawn. Lengths are in the units of the path.</summary>
internal sealed record StrokeStyle(double Width, int Cap, int Join, double MiterLimit, double[] Dash, double DashStart);

/// <summary>
/// Turns a line into the area its pen covers: a rectangle for each piece, a wedge at each corner, and the caps. All go
/// around the same way, so that where they lie over one another nothing is cut out.
/// </summary>
internal sealed class Stroker
{
    private const int MostDashes = 200_000, MostPoints = 8_000_000;

    private readonly FlatPath _area = new();
    private readonly double _half;
    private readonly StrokeStyle _style;
    private readonly int _roundness; // how many times a half circle is halved

    private Stroker(StrokeStyle style, double scale)
    {
        // A line is never thinner than a pixel: a hairline would fade away.
        _half = Math.Max(style.Width / 2, scale > 0 ? 0.5 / scale : 0);
        _style = style;
        double radius = _half * scale;
        _roundness = radius < 1 ? 2 : radius < 5 ? 3 : radius < 25 ? 4 : radius < 100 ? 5 : 7;
    }

    /// <summary>The area in pixels, to be filled by the nonzero rule.</summary>
    public static FlatPath Stroke(Outline path, StrokeStyle style, Affine m)
    {
        var flat = new FlatPath(path, m, toPixels: false);
        double scale = Math.Sqrt(Math.Abs(m.A * m.D - m.B * m.C));
        var stroker = new Stroker(style, scale);
        if (!flat.IsSound || !double.IsFinite(stroker._half)) return stroker._area;
        double[]? dash = Dashes(style, scale);
        for (int part = 0; part < flat.Parts.Count; part++)
        {
            var points = new List<(double X, double Y)>();
            for (int i = flat.Parts[part].Start; i < flat.EndOf(part); i++)
                if (points.Count == 0 || Apart(points[^1], flat.Points[i])) points.Add(flat.Points[i]);
            bool closed = flat.Parts[part].Closed;
            if (closed && points.Count > 1 && !Apart(points[^1], points[0])) points.RemoveAt(points.Count - 1);
            if (dash is null || points.Count < 2) stroker.Line(points, closed);
            else stroker.Dashed(points, closed, dash);
        }
        stroker._area.Transform(m);
        return stroker._area;
    }

    private static bool Apart((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) > 1e-9;

    /// <summary>The dashes and gaps; null for a whole line, which dashes too short to see are too.</summary>
    private static double[]? Dashes(StrokeStyle style, double scale)
    {
        double sum = 0;
        foreach (double d in style.Dash)
        {
            if (!(d >= 0 && d < 1e9)) return null;
            sum += d;
        }
        if (sum * scale < 0.2) return null;
        return style.Dash.Length % 2 == 0 ? style.Dash : [.. style.Dash, .. style.Dash];
    }

    private void Dashed(List<(double X, double Y)> points, bool closed, double[] dash)
    {
        if (closed) points = [.. points, points[0]];
        double whole = 0, length = 0;
        foreach (double d in dash) whole += d;
        for (int i = 1; i < points.Count; i++) length += Length(points[i - 1], points[i]);
        if (length / whole * dash.Length > MostDashes) { Line(points, false); return; }

        double left = _style.DashStart - Math.Floor(_style.DashStart / whole) * whole;
        if (!double.IsFinite(left)) left = 0;
        int at = 0;
        while (left >= dash[at] && left > 0) { left -= dash[at]; at = (at + 1) % dash.Length; }
        left = dash[at] - left;
        var piece = new List<(double X, double Y)>();
        if (at % 2 == 0) piece.Add(points[0]);
        for (int i = 1; i < points.Count; i++)
        {
            var (from, to) = (points[i - 1], points[i]);
            double segment = Length(from, to), done = 0;
            while (segment - done > left)
            {
                done += left;
                double t = done / segment;
                (double X, double Y) here = (from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
                if (at % 2 == 0)
                {
                    if (piece.Count > 0 && Apart(piece[^1], here)) piece.Add(here);
                    // A dash of no length is a dot, which stands along the line.
                    if (piece.Count == 1) Dot(piece[0], Direction(from, to));
                    else Line(piece, false);
                    piece.Clear();
                }
                at = (at + 1) % dash.Length;
                left = dash[at];
                if (at % 2 == 0) piece.Add(here);
            }
            left -= segment - done;
            if (at % 2 == 0 && (piece.Count == 0 || Apart(piece[^1], to))) piece.Add(to);
        }
        if (piece.Count > 1) Line(piece, false);
    }

    private void Line(List<(double X, double Y)> p, bool closed)
    {
        if (p.Count == 0) return;
        if (p.Count == 1) { Dot(p[0], (1, 0)); return; }
        int segments = closed ? p.Count : p.Count - 1;
        var directions = new (double X, double Y)[segments];
        for (int i = 0; i < segments; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]);
            (double X, double Y) d = directions[i] = Direction(a, b);
            double nx = -d.Y * _half, ny = d.X * _half;
            Area([(a.X + nx, a.Y + ny), (a.X - nx, a.Y - ny), (b.X - nx, b.Y - ny), (b.X + nx, b.Y + ny)]);
        }
        for (int i = closed ? 0 : 1; i < segments; i++) Join(p[i], directions[(i + segments - 1) % segments], directions[i]);
        if (closed) return;
        Cap(p[0], (-directions[0].X, -directions[0].Y));
        Cap(p[^1], directions[^1]);
    }

    private void Dot((double X, double Y) at, (double X, double Y) along)
    {
        if (_style.Cap == 0) return;
        Cap(at, along);
        Cap(at, (-along.X, -along.Y));
    }

    private void Cap((double X, double Y) at, (double X, double Y) d)
    {
        double nx = -d.Y * _half, ny = d.X * _half;
        if (_style.Cap == 2)
        {
            double ex = d.X * _half, ey = d.Y * _half;
            Area([(at.X + nx, at.Y + ny), (at.X + nx + ex, at.Y + ny + ey), (at.X - nx + ex, at.Y - ny + ey), (at.X - nx, at.Y - ny)]);
        }
        else if (_style.Cap == 1)
        {
            var points = new List<(double X, double Y)>();
            Arc(points, at, (-d.Y, d.X), d, _roundness);
            Arc(points, at, d, (d.Y, -d.X), _roundness);
            points.Add((at.X - nx, at.Y - ny));
            Area([.. points]);
        }
    }

    private void Join((double X, double Y) at, (double X, double Y) a, (double X, double Y) b)
    {
        double cross = a.X * b.Y - a.Y * b.X, dot = a.X * b.X + a.Y * b.Y;
        if (Math.Abs(cross) < 1e-9 && dot > 0) return;
        // The corner is open on the side the line turns away from.
        double side = cross > 0 ? -1 : 1;
        (double X, double Y) from = (-a.Y * side, a.X * side), to = (-b.Y * side, b.X * side);
        (double X, double Y) p = (at.X + from.X * _half, at.Y + from.Y * _half), q = (at.X + to.X * _half, at.Y + to.Y * _half);
        if (_style.Join == 1)
        {
            var points = new List<(double X, double Y)> { at };
            // Where the line turns right back, the half circle goes around by the way it came.
            if (dot < -0.999999) { Arc(points, at, from, a, _roundness); Arc(points, at, a, to, _roundness); }
            else Arc(points, at, from, to, _roundness);
            points.Add(q);
            Area([.. points]);
            return;
        }
        // The tip is 1/sin(angle/2) half widths away, and the limit is on that.
        double half = (1 + dot) / 2;
        if (_style.Join == 0 && half > 1e-9 && 1 / half <= _style.MiterLimit * _style.MiterLimit)
        {
            double k = _half / (1 + dot);
            Area([at, p, (at.X + (from.X + to.X) * k, at.Y + (from.Y + to.Y) * k), q]);
        }
        else Area([at, p, q]);
    }

    /// <summary>Points of a circle from one direction towards another, less than a half turn away, by halving; the last is left out.</summary>
    private void Arc(List<(double X, double Y)> points, (double X, double Y) centre, (double X, double Y) from, (double X, double Y) to, int times)
    {
        double mx = from.X + to.X, my = from.Y + to.Y, length = Math.Sqrt(mx * mx + my * my);
        if (times == 0 || length < 1e-9) { points.Add((centre.X + from.X * _half, centre.Y + from.Y * _half)); return; }
        (double X, double Y) middle = (mx / length, my / length);
        Arc(points, centre, from, middle, times - 1);
        Arc(points, centre, middle, to, times - 1);
    }

    private void Area(ReadOnlySpan<(double X, double Y)> points)
    {
        double area = 0;
        for (int i = 0; i < points.Length; i++)
        {
            var (a, b) = (points[i], points[(i + 1) % points.Length]);
            area += a.X * b.Y - b.X * a.Y;
        }
        // Round corners and caps make a hundred points of one: a long line of them must not fill the memory.
        if (_area.Points.Count > MostPoints) throw ReaderLimit.Refused("A line of the page has more corners and dashes than any real page has; it is refused.");
        _area.Parts.Add((_area.Points.Count, true));
        if (area >= 0) foreach (var p in points) _area.Points.Add(p);
        else for (int i = points.Length - 1; i >= 0; i--) _area.Points.Add(points[i]);
    }

    private static double Length((double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static (double X, double Y) Direction((double X, double Y) a, (double X, double Y) b)
    {
        double length = Length(a, b);
        return ((b.X - a.X) / length, (b.Y - a.Y) / length);
    }
}
