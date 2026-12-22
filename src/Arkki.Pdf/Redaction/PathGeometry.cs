namespace Arkki.Pdf.Redaction;

/// <summary>A straight or cubic segment from the end of the one before it; a line keeps its control points at its ends.</summary>
internal readonly record struct Segment(bool Cubic, Pt C1, Pt C2, Pt End)
{
    public static Segment Line(Pt end) => new(false, end, end, end);
}

/// <summary>A subpath in a page's default space.</summary>
internal sealed class Subpath(Pt start)
{
    public Pt Start { get; } = start;
    public List<Segment> Segments { get; } = [];
    public bool Closed { get; set; }
    public Pt End => Segments.Count > 0 ? Segments[^1].End : Start;
}

/// <summary>
/// Cuts paths at the edges of an area (decision 13). A stroke loses the stretches of its centre line that lie inside;
/// a fill or clip is clipped to the outside of the area, piece by piece against the four convex regions around it.
/// Curves are split where they cross an edge, never flattened, so what stays is painted exactly as before.
/// </summary>
internal static class PathGeometry
{
    /// <summary>True when some stretch of the path lies strictly inside the area: only then is there anything to cut.</summary>
    public static bool AnyInside(List<Subpath> path, Rect area)
    {
        foreach (Subpath sp in path)
        {
            if (sp.Segments.Count == 0 && area.StrictlyContains(sp.Start)) return true;
            Pt from = sp.Start;
            foreach (Segment seg in WithClosing(sp))
            {
                foreach (var piece in Pieces(from, seg, area))
                    if (area.StrictlyContains(Mid(piece.Start, piece.Seg))) return true;
                from = seg.End;
            }
        }
        return false;
    }

    /// <summary>The stroke's centre line with the stretches inside the area taken out. A subpath that is cut opens.</summary>
    public static List<Subpath> CutStroke(List<Subpath> path, Rect area)
    {
        var result = new List<Subpath>();
        foreach (Subpath sp in path)
        {
            if (sp.Segments.Count == 0)
            {
                if (!area.StrictlyContains(sp.Start)) result.Add(sp);
                continue;
            }
            var kept = new List<Subpath>();
            Subpath? current = null;
            bool cut = false;
            Pt from = sp.Start;
            foreach (Segment seg in WithClosing(sp))
            {
                foreach (var (start, piece) in Pieces(from, seg, area))
                {
                    if (area.StrictlyContains(Mid(start, piece)))
                    {
                        cut = true;
                        current = null;
                        continue;
                    }
                    if (current is null || !current.End.Near(start))
                    {
                        current = new Subpath(start);
                        kept.Add(current);
                    }
                    current.Segments.Add(piece);
                }
                from = seg.End;
            }
            if (!cut) result.Add(sp);
            else result.AddRange(kept);
        }
        return result;
    }

    /// <summary>The part of a filled (or clipping) path that lies outside the area, with the same fill under either rule.</summary>
    public static List<Subpath> ClipOutside(List<Subpath> path, Rect area)
    {
        // The outside of the area is four convex regions that share only edges: above, below, and left and right of it
        // between its top and bottom. A closed curve that lies in a convex region winds around no point outside it, so
        // the four clipped paths together paint exactly the original fill minus the area, whichever the rule.
        var regions = new (int Axis, double Value, bool Above)[][]
        {
            [(1, area.Y1, true)],
            [(1, area.Y0, false)],
            [(0, area.X0, false), (1, area.Y0, true), (1, area.Y1, false)],
            [(0, area.X1, true), (1, area.Y0, true), (1, area.Y1, false)],
        };
        var result = new List<Subpath>();
        foreach (var region in regions)
        {
            List<Subpath> part = path;
            foreach (var (axis, value, above) in region) part = ClipHalf(part, axis, value, above);
            result.AddRange(part);
        }
        return result;
    }

    /// <summary>Sutherland–Hodgman against one half-plane, splitting curves where they cross its edge.</summary>
    private static List<Subpath> ClipHalf(List<Subpath> path, int axis, double value, bool above)
    {
        bool Inside(Pt p) => above ? Coord(p, axis) >= value : Coord(p, axis) <= value;
        var result = new List<Subpath>();
        foreach (Subpath sp in path)
        {
            Subpath? output = null;
            Pt from = sp.Start;
            var closed = new List<Segment>(sp.Segments);
            if (!sp.End.Near(sp.Start)) closed.Add(Segment.Line(sp.Start));
            foreach (Segment seg in closed)
            {
                double[] ts = Roots(from, seg, axis, value);
                foreach (var (start, piece) in Split(from, seg, ts))
                {
                    if (Inside(Mid(start, piece)))
                    {
                        if (output is null) output = new Subpath(start);
                        else if (!output.End.Near(start)) output.Segments.Add(Segment.Line(start)); // along the edge
                        output.Segments.Add(piece);
                    }
                }
                from = seg.End;
            }
            if (output is null) continue;
            if (!output.End.Near(output.Start)) output.Segments.Add(Segment.Line(output.Start));
            output.Closed = true;
            result.Add(output);
        }
        return result;
    }

    private static IEnumerable<Segment> WithClosing(Subpath sp)
    {
        foreach (Segment s in sp.Segments) yield return s;
        if (sp.Closed && !sp.End.Near(sp.Start)) yield return Segment.Line(sp.Start);
    }

    /// <summary>A segment split wherever it crosses one of the area's four edge lines.</summary>
    private static List<(Pt Start, Segment Seg)> Pieces(Pt from, Segment seg, Rect area)
    {
        var ts = new List<double>();
        ts.AddRange(Roots(from, seg, 0, area.X0));
        ts.AddRange(Roots(from, seg, 0, area.X1));
        ts.AddRange(Roots(from, seg, 1, area.Y0));
        ts.AddRange(Roots(from, seg, 1, area.Y1));
        ts.Sort();
        return Split(from, seg, [.. ts]);
    }

    private static double Coord(Pt p, int axis) => axis == 0 ? p.X : p.Y;

    private static Pt Mid(Pt start, Segment seg) => seg.Cubic ? Eval(start, seg, 0.5) : Pt.Lerp(start, seg.End, 0.5);

    private static Pt Eval(Pt p0, Segment s, double t)
    {
        double u = 1 - t;
        return p0 * (u * u * u) + s.C1 * (3 * u * u * t) + s.C2 * (3 * u * t * t) + s.End * (t * t * t);
    }

    /// <summary>The parameters strictly between 0 and 1 where the segment's coordinate on the axis equals the value.</summary>
    private static double[] Roots(Pt from, Segment seg, int axis, double value)
    {
        double p0 = Coord(from, axis) - value, p3 = Coord(seg.End, axis) - value;
        if (!seg.Cubic)
        {
            if (p0 * p3 >= 0 || p0 == p3) return [];
            return [p0 / (p0 - p3)];
        }
        double p1 = Coord(seg.C1, axis) - value, p2 = Coord(seg.C2, axis) - value;
        // The polynomial's coefficients, and the points where its derivative is zero: between them it is monotonic, so
        // each sign change holds exactly one root, which bisection finds to the last bit.
        double a = -p0 + 3 * p1 - 3 * p2 + p3, b = 3 * p0 - 6 * p1 + 3 * p2, c = -3 * p0 + 3 * p1, d = p0;
        double F(double t) => ((a * t + b) * t + c) * t + d;
        var cuts = new List<double> { 0 };
        foreach (double t in QuadraticRoots(3 * a, 2 * b, c)) if (t > 0 && t < 1) cuts.Add(t);
        cuts.Add(1);
        cuts.Sort();
        var roots = new List<double>();
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            double lo = cuts[i], hi = cuts[i + 1], flo = F(lo), fhi = F(hi);
            if (flo == 0 || fhi == 0 || (flo < 0) == (fhi < 0)) continue;
            for (int k = 0; k < 80 && hi - lo > 1e-15; k++)
            {
                double mid = (lo + hi) / 2, fm = F(mid);
                if ((fm < 0) == (flo < 0)) { lo = mid; flo = fm; } else hi = mid;
            }
            double root = (lo + hi) / 2;
            if (root > 1e-12 && root < 1 - 1e-12) roots.Add(root);
        }
        return [.. roots];
    }

    private static IEnumerable<double> QuadraticRoots(double a, double b, double c)
    {
        if (Math.Abs(a) < 1e-14)
        {
            if (Math.Abs(b) > 1e-14) yield return -c / b;
            yield break;
        }
        double disc = b * b - 4 * a * c;
        if (disc < 0) yield break;
        double s = Math.Sqrt(disc);
        yield return (-b - s) / (2 * a);
        yield return (-b + s) / (2 * a);
    }

    /// <summary>Splits a segment at increasing parameters, by de Casteljau for a curve.</summary>
    private static List<(Pt Start, Segment Seg)> Split(Pt from, Segment seg, double[] ts)
    {
        var pieces = new List<(Pt, Segment)>();
        Pt start = from;
        Segment rest = seg;
        double done = 0;
        foreach (double t in ts)
        {
            if (t <= done + 1e-12 || t >= 1 - 1e-12) continue;
            double local = (t - done) / (1 - done);
            (Segment left, Segment right) = SplitOne(start, rest, local);
            pieces.Add((start, left));
            start = left.End;
            rest = right;
            done = t;
        }
        pieces.Add((start, rest));
        return pieces;
    }

    private static (Segment, Segment) SplitOne(Pt p0, Segment s, double t)
    {
        if (!s.Cubic)
        {
            Pt m = Pt.Lerp(p0, s.End, t);
            return (Segment.Line(m), s);
        }
        Pt a = Pt.Lerp(p0, s.C1, t), b = Pt.Lerp(s.C1, s.C2, t), c = Pt.Lerp(s.C2, s.End, t);
        Pt d = Pt.Lerp(a, b, t), e = Pt.Lerp(b, c, t), f = Pt.Lerp(d, e, t);
        return (new Segment(true, a, d, f), new Segment(true, e, c, s.End));
    }

    /// <summary>The bounding box of the path's points and control points.</summary>
    public static Rect Bounds(List<Subpath> path)
    {
        var points = new List<Pt>();
        foreach (Subpath sp in path)
        {
            points.Add(sp.Start);
            foreach (Segment s in sp.Segments) { points.Add(s.C1); points.Add(s.C2); points.Add(s.End); }
        }
        return points.Count == 0 ? new Rect(0, 0, 0, 0) : Rect.Around([.. points]);
    }
}
