using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

/// <summary>A shape as moves, lines and cubic curves, which is what a PDF draws with.</summary>
internal sealed class SvgPath
{
    /// <summary>One step: M and L go to <paramref name="P"/>, C by way of two control points, and Z closes the shape.</summary>
    internal readonly record struct Step(char Op, Pt C1, Pt C2, Pt P);

    public List<Step> Steps { get; } = [];

    /// <summary>Where the parts of the path as written end: a marker stands at each, and a curve that became several has one.</summary>
    public List<int> Joints { get; } = [];

    private Pt _start, _at;

    public SvgPath Move(double x, double y) => Add(new('M', default, default, _start = new(x, y)));
    public SvgPath Line(double x, double y) => Add(new('L', default, default, new(x, y)));
    public SvgPath Curve(double x1, double y1, double x2, double y2, double x, double y) => Add(new('C', new(x1, y1), new(x2, y2), new(x, y)));
    public SvgPath Close() => Add(new('Z', default, default, _start));

    private SvgPath Add(Step step)
    {
        Steps.Add(step);
        _at = step.P;
        Joints.Add(Steps.Count - 1);
        return this;
    }

    public SvgPath Transformed(Affine m)
    {
        var path = new SvgPath();
        foreach (Step s in Steps) path.Steps.Add(new(s.Op, m.Apply(s.C1), m.Apply(s.C2), m.Apply(s.P)));
        path.Joints.AddRange(Joints);
        return path;
    }

    public static SvgPath Rectangle(double x, double y, double width, double height, double rx = 0, double ry = 0)
    {
        var p = new SvgPath();
        if (rx <= 0 || ry <= 0) return p.Move(x, y).Line(x + width, y).Line(x + width, y + height).Line(x, y + height).Close();
        const double k = 0.5522847498;
        double r = x + width, b = y + height, kx = rx * (1 - k), ky = ry * (1 - k);
        return p.Move(x + rx, y).Line(r - rx, y).Curve(r - kx, y, r, y + ky, r, y + ry).Line(r, b - ry).Curve(r, b - ky, r - kx, b, r - rx, b)
            .Line(x + rx, b).Curve(x + kx, b, x, b - ky, x, b - ry).Line(x, y + ry).Curve(x, y + ky, x + kx, y, x + rx, y).Close();
    }

    public static SvgPath Ellipse(double cx, double cy, double rx, double ry)
    {
        const double k = 0.5522847498;
        double kx = rx * k, ky = ry * k;
        return new SvgPath().Move(cx + rx, cy).Curve(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry).Curve(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy)
            .Curve(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry).Curve(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy).Close();
    }

    /// <summary>Reads the <c>d</c> of a path.</summary>
    public static SvgPath Parse(SvgNode node, string d)
    {
        var p = new SvgPath();
        int at = 0;
        char command = '\0', before = '\0';
        Pt control = default; // the last control point, which S and T mirror
        double N() { SvgValues.Skip(d, ref at); return SvgValues.Number(d, ref at) ?? throw Bad(); }
        bool Flag()
        {
            SvgValues.Skip(d, ref at);
            return at < d.Length && d[at] is '0' or '1' ? d[at++] == '1' : throw Bad(); // flags may stand without a space: 0 01 10
        }
        InvalidDataException Bad() => node.Damaged($"the path data cannot be read at '{SvgNode.Short(d[Math.Min(at, d.Length)..])}'");

        for (SvgValues.Skip(d, ref at); at < d.Length; SvgValues.Skip(d, ref at))
        {
            bool letter = char.IsAsciiLetter(d[at]);
            if (letter) command = d[at++];
            else if (command is '\0' or 'Z' or 'z') throw Bad();
            else if (command is 'M') command = 'L'; // more points after a move are lines
            else if (command is 'm') command = 'l';
            if (p.Steps.Count == 0 && command is not ('M' or 'm')) throw Bad();
            bool relative = char.IsAsciiLetterLower(command);
            Pt from = p._at;
            Pt Point() { double x = N(), y = N(); return relative ? new(from.X + x, from.Y + y) : new(x, y); }
            char op = char.ToUpperInvariant(command);
            switch (op)
            {
                case 'M': { Pt q = Point(); p.Move(q.X, q.Y); break; }
                case 'L': { Pt q = Point(); p.Line(q.X, q.Y); break; }
                case 'H': { double x = N(); p.Line(relative ? from.X + x : x, from.Y); break; }
                case 'V': { double y = N(); p.Line(from.X, relative ? from.Y + y : y); break; }
                case 'C' or 'S':
                {
                    Pt c1 = op == 'C' ? Point() : before is 'C' or 'S' ? from * 2 - control : from;
                    Pt c2 = control = Point(), q = Point();
                    p.Curve(c1.X, c1.Y, c2.X, c2.Y, q.X, q.Y);
                    break;
                }
                case 'Q' or 'T':
                {
                    Pt c = control = op == 'Q' ? Point() : before is 'Q' or 'T' ? from * 2 - control : from;
                    Pt q = Point(), c1 = Pt.Lerp(from, c, 2 / 3.0), c2 = Pt.Lerp(q, c, 2 / 3.0);
                    p.Curve(c1.X, c1.Y, c2.X, c2.Y, q.X, q.Y);
                    break;
                }
                case 'A':
                {
                    double rx = Math.Abs(N()), ry = Math.Abs(N()), turn = N();
                    bool large = Flag(), sweep = Flag();
                    p.Arc(from, rx, ry, turn, large, sweep, Point());
                    break;
                }
                case 'Z': p.Close(); break;
                default: at--; throw Bad();
            }
            before = op;
        }
        return p;
    }

    /// <summary>An arc of an ellipse as curves of at most a quarter each (SVG 2, appendix B.2).</summary>
    private void Arc(Pt from, double rx, double ry, double degrees, bool large, bool sweep, Pt to)
    {
        if (from == to) return;
        if (rx == 0 || ry == 0) { Line(to.X, to.Y); return; }
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        double dx = (from.X - to.X) / 2, dy = (from.Y - to.Y) / 2, x = cos * dx + sin * dy, y = cos * dy - sin * dx;
        double over = x * x / (rx * rx) + y * y / (ry * ry);
        if (over > 1) { rx *= Math.Sqrt(over); ry *= Math.Sqrt(over); }
        double below = rx * rx * y * y + ry * ry * x * x;
        double k = Math.Sqrt(Math.Max(0, (rx * rx * ry * ry - below) / below)) * (large == sweep ? -1 : 1);
        double cx = k * rx * y / ry, cy = -k * ry * x / rx;
        double first = Math.Atan2((y - cy) / ry, (x - cx) / rx), sweepAngle = Math.Atan2((-y - cy) / ry, (-x - cx) / rx) - first;
        if (sweep && sweepAngle < 0) sweepAngle += 2 * Math.PI;
        else if (!sweep && sweepAngle > 0) sweepAngle -= 2 * Math.PI;
        var place = new Affine(cos * rx, sin * rx, -sin * ry, cos * ry, cos * cx - sin * cy + (from.X + to.X) / 2, sin * cx + cos * cy + (from.Y + to.Y) / 2);
        int parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweepAngle) / (Math.PI / 2) - 1e-9));
        double step = sweepAngle / parts, t = 4 / 3.0 * Math.Tan(step / 4);
        int joints = Joints.Count;
        for (int i = 0; i < parts; i++)
        {
            var (s0, c0) = Math.SinCos(first + i * step);
            var (s1, c1) = Math.SinCos(first + (i + 1) * step);
            Pt a = place.Apply(c0 - t * s0, s0 + t * c0), b = place.Apply(c1 + t * s1, s1 - t * c1), end = i == parts - 1 ? to : place.Apply(c1, s1);
            Curve(a.X, a.Y, b.X, b.Y, end.X, end.Y);
        }
        Joints.RemoveRange(joints, Joints.Count - joints - 1);
    }

    /// <summary>The box around the shape itself, not around its control points; null for a path of nothing.</summary>
    public Rect? Bounds()
    {
        if (Steps.Count == 0) return null;
        Rect box = Rect.Around([Steps[0].P]);
        Pt from = default;
        foreach (Step s in Steps)
        {
            box = Union(box, s.P);
            if (s.Op == 'C')
                foreach (double t in Turns(from.X, s.C1.X, s.C2.X, s.P.X).Concat(Turns(from.Y, s.C1.Y, s.C2.Y, s.P.Y)))
                    box = Union(box, Pt.Lerp(Pt.Lerp(Pt.Lerp(from, s.C1, t), Pt.Lerp(s.C1, s.C2, t), t), Pt.Lerp(Pt.Lerp(s.C1, s.C2, t), Pt.Lerp(s.C2, s.P, t), t), t));
            from = s.P;
        }
        return box;
    }

    private static Rect Union(Rect r, Pt p) => new(Math.Min(r.X0, p.X), Math.Min(r.Y0, p.Y), Math.Max(r.X1, p.X), Math.Max(r.Y1, p.Y));

    /// <summary>Where along a curve one of its coordinates turns.</summary>
    private static IEnumerable<double> Turns(double p0, double p1, double p2, double p3)
    {
        double a = p3 - 3 * p2 + 3 * p1 - p0, b = 2 * (p2 - 2 * p1 + p0), c = p1 - p0;
        double[] roots = Math.Abs(a) < 1e-12 ? Math.Abs(b) < 1e-12 ? [] : [-c / b] : b * b - 4 * a * c is >= 0 and var d ? [(-b + Math.Sqrt(d)) / (2 * a), (-b - Math.Sqrt(d)) / (2 * a)] : [];
        return roots.Where(t => t is > 0 and < 1);
    }

    /// <summary>Writes the operators that make the path.</summary>
    public void Write(ByteBuf b)
    {
        foreach (Step s in Steps)
        {
            if (s.Op == 'Z') { b.Ascii("h\n"); continue; }
            if (s.Op == 'C')
            {
                SvgStream.Num(b, s.C1.X); SvgStream.Num(b, s.C1.Y);
                SvgStream.Num(b, s.C2.X); SvgStream.Num(b, s.C2.Y);
            }
            SvgStream.Num(b, s.P.X); SvgStream.Num(b, s.P.Y);
            b.Ascii(s.Op switch { 'M' => "m\n", 'L' => "l\n", _ => "c\n" });
        }
    }
}
