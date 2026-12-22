using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>A point in a page's default space: points, y up.</summary>
internal readonly record struct Pt(double X, double Y)
{
    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);
    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);
    public static Pt operator *(Pt a, double k) => new(a.X * k, a.Y * k);
    public static Pt Lerp(Pt a, Pt b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    public bool Near(Pt other) => Math.Abs(X - other.X) < 1e-9 && Math.Abs(Y - other.Y) < 1e-9;
}

/// <summary>An axis-aligned rectangle in a page's default space, with <see cref="X0"/> &lt;= <see cref="X1"/> and <see cref="Y0"/> &lt;= <see cref="Y1"/>.</summary>
internal readonly record struct Rect(double X0, double Y0, double X1, double Y1)
{
    public static Rect Around(ReadOnlySpan<Pt> points)
    {
        double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
        foreach (Pt p in points) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        return new Rect(x0, y0, x1, y1);
    }

    /// <summary>The rectangle drawn in by <paramref name="margin"/> on every side; a rectangle too small for that becomes its centre.</summary>
    public Rect Shrunk(double margin)
    {
        double cx = (X0 + X1) / 2, cy = (Y0 + Y1) / 2;
        return new Rect(Math.Min(X0 + margin, cx), Math.Min(Y0 + margin, cy), Math.Max(X1 - margin, cx), Math.Max(Y1 - margin, cy));
    }

    /// <summary>True when the two share at least a point (edges count).</summary>
    public bool Meets(Rect o) => X0 <= o.X1 && o.X0 <= X1 && Y0 <= o.Y1 && o.Y0 <= Y1;

    public bool StrictlyContains(Pt p) => p.X > X0 && p.X < X1 && p.Y > Y0 && p.Y < Y1;

    public bool Contains(Pt p) => p.X >= X0 && p.X <= X1 && p.Y >= Y0 && p.Y <= Y1;

    public Rect Intersect(Rect o) => new(Math.Max(X0, o.X0), Math.Max(Y0, o.Y0), Math.Min(X1, o.X1), Math.Min(Y1, o.Y1));
}

internal static class Geom
{
    /// <summary>
    /// How far into an area something must reach to lie in it, in points. Text next to a marked word ends where the
    /// word's box begins, and must not count as inside it.
    /// </summary>
    public const double Margin = 0.01;

    public static Pt Apply(this Affine m, double x, double y) => new(m.A * x + m.C * y + m.E, m.B * x + m.D * y + m.F);

    public static Pt Apply(this Affine m, Pt p) => m.Apply(p.X, p.Y);

    public static bool TryInvert(Affine m, out Affine inverse)
    {
        double det = m.A * m.D - m.B * m.C;
        double scale = Math.Max(Math.Max(Math.Abs(m.A), Math.Abs(m.B)), Math.Max(Math.Abs(m.C), Math.Abs(m.D)));
        if (!double.IsFinite(det) || scale == 0 || Math.Abs(det) <= 1e-12 * scale * scale)
        {
            inverse = Affine.Identity;
            return false;
        }
        double a = m.D / det, b = -m.B / det, c = -m.C / det, d = m.A / det;
        inverse = new Affine(a, b, c, d, -(m.E * a + m.F * c), -(m.E * b + m.F * d));
        return true;
    }

    /// <summary>
    /// True when the convex polygon (a glyph's box, an image's place; it may have collapsed to a segment or a point)
    /// reaches into the area by more than <see cref="Margin"/>: it meets the area drawn in by the margin.
    /// </summary>
    public static bool Overlaps(ReadOnlySpan<Pt> polygon, Rect area)
    {
        Rect r = area.Shrunk(Margin);
        Rect bounds = Rect.Around(polygon);
        if (!bounds.Meets(r)) return false;
        // Separating axes: the rectangle's two are covered by the bounds; the polygon's own edges give the rest. A
        // polygon that collapsed to a segment has that segment's normal as its one axis.
        Span<Pt> corners = [new(r.X0, r.Y0), new(r.X1, r.Y0), new(r.X1, r.Y1), new(r.X0, r.Y1)];
        for (int i = 0; i < polygon.Length; i++)
        {
            Pt edge = polygon[(i + 1) % polygon.Length] - polygon[i];
            if (Math.Abs(edge.X) + Math.Abs(edge.Y) < 1e-12) continue;
            Pt axis = new(-edge.Y, edge.X);
            (double pMin, double pMax) = Project(polygon, axis);
            (double rMin, double rMax) = Project(corners, axis);
            double tolerance = 1e-9 * (Math.Abs(pMin) + Math.Abs(pMax) + Math.Abs(rMin) + Math.Abs(rMax) + 1);
            if (pMax < rMin - tolerance || rMax < pMin - tolerance) return false;
        }
        return true;
    }

    /// <summary>True when every point of the polygon lies in the area.</summary>
    public static bool CoversWholly(ReadOnlySpan<Pt> polygon, Rect area)
    {
        foreach (Pt p in polygon) if (!area.Contains(p)) return false;
        return true;
    }

    private static (double Min, double Max) Project(ReadOnlySpan<Pt> points, Pt axis)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (Pt p in points)
        {
            double v = p.X * axis.X + p.Y * axis.Y;
            min = Math.Min(min, v); max = Math.Max(max, v);
        }
        return (min, max);
    }

    /// <summary>
    /// A number as a content stream writes it: at most six decimals, no exponent and no trailing zeros. Six decimals
    /// keep a cut within a millionth of a unit of the area's edge.
    /// </summary>
    public static string Format(double v)
    {
        if (!double.IsFinite(v)) throw new InvalidDataException("A position on the page is not a finite number.");
        double r = Math.Round(v, 6);
        if (r == 0) return "0";
        string s = r.ToString("0.######", CultureInfo.InvariantCulture);
        return s == "-0" ? "0" : s;
    }
}
