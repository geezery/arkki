using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>A path whose curves have become short lines, close enough that a pixel does not tell them from the curve.</summary>
internal sealed class FlatPath
{
    // A tenth of a pixel, and what no number on a page reaches: such a path is not drawn.
    private const double Tolerance = 0.1, Largest = 1e9;
    private const int MostSteps = 500;

    public List<(double X, double Y)> Points { get; } = [];
    public List<(int Start, bool Closed)> Parts { get; } = [];

    public int EndOf(int part) => part + 1 < Parts.Count ? Parts[part + 1].Start : Points.Count;

    /// <param name="path">The path.</param>
    /// <param name="m">Takes the path to pixels.</param>
    /// <param name="toPixels">True to give the points in pixels; false to leave them where they are, for a stroke whose pen <paramref name="m"/> may squeeze.</param>
    public FlatPath(Outline path, Affine m, bool toPixels = true)
    {
        IReadOnlyList<double> p = path.Points;
        double x0 = 0, y0 = 0, startX = 0, startY = 0;
        int at = 0;
        bool open = false;
        for (int i = 0; i < path.Verbs.Count; i++)
        {
            Outline.Verb verb = path.Verbs[i];
            if (verb == Outline.Verb.Close)
            {
                if (open) Parts[^1] = (Parts[^1].Start, true);
                open = false;
                (x0, y0) = (startX, startY);
                continue;
            }
            if (verb == Outline.Verb.Move)
            {
                (startX, startY) = (x0, y0) = (p[at], p[at + 1]);
                at += 2;
                Begin();
                continue;
            }
            // A line after a closed part goes on from where that part began.
            if (!open) { (startX, startY) = (x0, y0); Begin(); }
            if (verb == Outline.Verb.Line)
            {
                (x0, y0) = (p[at], p[at + 1]);
                at += 2;
                Add(x0, y0);
                continue;
            }
            double x1 = p[at], y1 = p[at + 1], x2 = p[at + 2], y2 = p[at + 3], x3 = p[at + 4], y3 = p[at + 5];
            at += 6;
            double bend = Math.Max(Size(x0 - 2 * x1 + x2, y0 - 2 * y1 + y2), Size(x1 - 2 * x2 + x3, y1 - 2 * y2 + y3));
            int steps = !(bend < Largest) ? MostSteps : Math.Clamp((int)Math.Ceiling(Math.Sqrt(bend * 0.75 / Tolerance)), 1, MostSteps);
            for (int k = 1; k < steps; k++)
            {
                double t = (double)k / steps, s = 1 - t, a = s * s * s, b = 3 * s * s * t, c = 3 * s * t * t, d = t * t * t;
                Add(a * x0 + b * x1 + c * x2 + d * x3, a * y0 + b * y1 + c * y2 + d * y3);
            }
            Add(x3, y3);
            (x0, y0) = (x3, y3);
        }

        void Begin()
        {
            // A place moved to and left again draws nothing.
            if (Parts.Count > 0 && !Parts[^1].Closed && Parts[^1].Start == Points.Count - 1) { Points.RemoveAt(Points.Count - 1); Parts.RemoveAt(Parts.Count - 1); }
            Parts.Add((Points.Count, false));
            open = true;
            Add(x0, y0);
        }

        void Add(double x, double y) => Points.Add(toPixels ? (m.A * x + m.C * y + m.E, m.B * x + m.D * y + m.F) : (x, y));

        double Size(double x, double y)
        {
            double dx = m.A * x + m.C * y, dy = m.B * x + m.D * y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }

    /// <summary>An empty path, for the parts a stroke is made of.</summary>
    public FlatPath() { }

    /// <summary>Moves every point.</summary>
    public void Transform(Affine m)
    {
        for (int i = 0; i < Points.Count; i++)
        {
            var (x, y) = Points[i];
            Points[i] = (m.A * x + m.C * y + m.E, m.B * x + m.D * y + m.F);
        }
    }

    /// <summary>True when every number can be worked with.</summary>
    public bool IsSound
    {
        get
        {
            foreach (var (x, y) in Points) if (!(Math.Abs(x) < Largest && Math.Abs(y) < Largest)) return false;
            return true;
        }
    }

    /// <summary>The path's corners when it is one rectangle that stands straight; null for any other.</summary>
    public (double X0, double Y0, double X1, double Y1)? AsRectangle()
    {
        if (Parts.Count != 1) return null;
        int n = Points.Count;
        if (n == 5 && Points[4] == Points[0]) n = 4;
        if (n != 4) return null;
        var (a, b, c, d) = (Points[0], Points[1], Points[2], Points[3]);
        const double Near = 1e-6;
        static bool Same(double p, double q) => Math.Abs(p - q) < Near;
        bool straight = Same(a.Y, b.Y) && Same(b.X, c.X) && Same(c.Y, d.Y) && Same(d.X, a.X) || Same(a.X, b.X) && Same(b.Y, c.Y) && Same(c.X, d.X) && Same(d.Y, a.Y);
        return straight ? (Math.Min(a.X, c.X), Math.Min(a.Y, c.Y), Math.Max(a.X, c.X), Math.Max(a.Y, c.Y)) : null;
    }
}
