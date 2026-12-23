using Arkki.Pdf;

namespace Arkki.Samples.Showcase;

/// <summary>Curves and fills that the canvas draws from its simple paths.</summary>
internal static class Shapes
{
    /// <summary>A ring segment; angles in turns, clockwise from twelve o'clock.</summary>
    public static void Ring(PdfCanvas c, double cx, double cy, double outer, double inner, double from, double to, Color color)
    {
        c.SetFillColor(color);
        Arc(c, cx, cy, outer, from, to, start: true);
        Arc(c, cx, cy, inner, to, from, start: false);
        c.ClosePath();
        c.Fill();
    }

    /// <summary>Adds an arc to the current path, joined to it by a line unless it starts the path.</summary>
    public static void Arc(PdfCanvas c, double cx, double cy, double r, double from, double to, bool start)
    {
        // A cubic curve follows a circle to within a thousandth of its radius for up to an eighth of a turn and more.
        int parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(to - from) * 8 - 1e-9));
        double step = (to - from) / parts * 2 * Math.PI, k = 4.0 / 3 * Math.Tan(step / 4), a = from * 2 * Math.PI;
        (double X, double Y) p = (cx + r * Math.Sin(a), cy - r * Math.Cos(a));
        if (start) c.MoveTo(p.X, p.Y);
        else c.LineTo(p.X, p.Y);
        for (int i = 0; i < parts; i++)
        {
            double b = a + step;
            (double X, double Y) q = (cx + r * Math.Sin(b), cy - r * Math.Cos(b));
            c.CurveTo(p.X + k * r * Math.Cos(a), p.Y + k * r * Math.Sin(a), q.X - k * r * Math.Cos(b), q.Y - k * r * Math.Sin(b), q.X, q.Y);
            (a, p) = (b, q);
        }
    }

    /// <summary>A smooth line through the points.</summary>
    public static void Smooth(PdfCanvas c, IReadOnlyList<(double X, double Y)> p, bool start = true)
    {
        if (start) c.MoveTo(p[0].X, p[0].Y);
        else c.LineTo(p[0].X, p[0].Y);
        for (int i = 0; i + 1 < p.Count; i++)
        {
            var before = p[Math.Max(0, i - 1)];
            var after = p[Math.Min(p.Count - 1, i + 2)];
            c.CurveTo(p[i].X + (p[i + 1].X - before.X) / 6, p[i].Y + (p[i + 1].Y - before.Y) / 6,
                p[i + 1].X - (after.X - p[i].X) / 6, p[i + 1].Y - (after.Y - p[i].Y) / 6, p[i + 1].X, p[i + 1].Y);
        }
    }

    /// <summary>A gradient from top to bottom, as bands that each reach to the bottom so that no seam shows between them.</summary>
    public static void Gradient(PdfCanvas c, double x, double y, double w, double h, Color top, Color bottom, int bands = 72)
    {
        for (int i = 0; i < bands; i++)
        {
            c.SetFillColor(Mix(top, bottom, i / (double)(bands - 1)));
            c.FillRect(x, y + h * i / bands, w, h - h * i / bands);
        }
    }

    public static Color Mix(Color a, Color b, double t) => new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Hills behind hills under a sky, darker the nearer they are: a picture for a cover that weighs a few kilobytes.</summary>
    public static void Landscape(PdfCanvas c, double x, double y, double w, double h, Color sky, Color horizon, Color near, int ridges = 6, uint seed = 7)
    {
        c.Save();
        c.ClipRect(x, y, w, h);
        Gradient(c, x, y, w, h * 0.72, sky, horizon);
        c.SetFillColor(horizon);
        c.FillRect(x, y + h * 0.7, w, h * 0.3);
        c.SetFillColor(Mix(horizon, Color.White, 0.55));
        c.FillEllipse(x + w * 0.66, y + h * 0.36, w * 0.13, w * 0.13);
        for (int r = 0; r < ridges; r++)
        {
            double t = (r + 1.0) / ridges, level = y + h * (0.5 + 0.42 * r / ridges), height = h * (0.13 - 0.05 * t);
            var line = new List<(double X, double Y)>();
            int steps = 9 + 2 * r;
            for (int i = 0; i <= steps; i++)
            {
                seed = seed * 1664525 + 1013904223;
                line.Add((x - 10 + (w + 20) * i / steps, level - height * ((seed >> 16) % 1000) / 1000.0));
            }
            c.SetFillColor(Mix(horizon, near, t));
            Smooth(c, line);
            c.LineTo(x + w + 10, y + h + 10);
            c.LineTo(x - 10, y + h + 10);
            c.ClosePath();
            c.Fill();
        }
        c.Restore();
    }
}
