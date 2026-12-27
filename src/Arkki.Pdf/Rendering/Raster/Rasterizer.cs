namespace Arkki.Pdf.Rendering;

/// <summary>What a rasterizer gives for a row: how much of each pixel from <paramref name="x"/> on is covered.</summary>
internal delegate void CoverageRow(int x, int y, ReadOnlySpan<byte> coverage);

/// <summary>
/// Finds how much of each pixel a path covers. Every line adds the exact area it leaves on its right in each pixel it
/// passes, and a running sum along the row gives the cover: no samples, so edges are smooth at every angle.
/// </summary>
/// <param name="charge">Counts the work: a row for each row a line passes, and a pixel for each it crosses in them.</param>
internal sealed class Rasterizer(Action<long> charge)
{
    private readonly record struct Edge(double X0, double Y0, double X1, double Y1, int Sign);

    // Kept from one path to the next: a page of text fills thousands of small ones.
    private readonly List<Edge> _edges = [], _active = [];
    private Edge[] _sorted = [];
    private int[] _starts = [], _next = [];
    private double[] _sums = [];
    private byte[] _row = [];
    private int _low, _high;

    /// <summary>Gives the cover of a path row by row. Only the rows and pixels the path can touch within <paramref name="clip"/> are looked at.</summary>
    public void Fill(FlatPath path, bool evenOdd, PixelBox clip, CoverageRow paint)
    {
        if (!path.IsSound) return;
        clip = clip.Intersect(PixelBox.Around(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(path.Points)));
        if (clip.IsEmpty) return;
        int width = clip.Width, height = clip.Height;
        List<Edge> edges = _edges;
        charge(Edges(path, clip, edges));
        if (edges.Count == 0) return;
        if (_sums.Length < width + 2) { _sums = new double[width + 2]; _row = new byte[width + 2]; }
        if (_starts.Length < height + 1) { _starts = new int[height + 1]; _next = new int[height + 1]; }
        if (_sorted.Length < edges.Count) _sorted = new Edge[Math.Max(edges.Count, 2 * _sorted.Length)];

        // The edges in the order of the row they start in.
        int[] starts = _starts, next = _next;
        Edge[] sorted = _sorted;
        Array.Clear(starts, 0, height + 1);
        foreach (Edge e in edges) starts[(int)e.Y0 + 1 <= height ? (int)e.Y0 + 1 : height]++;
        for (int i = 1; i <= height; i++) starts[i] += starts[i - 1];
        Array.Copy(starts, next, height + 1);
        foreach (Edge e in edges) sorted[next[Math.Min((int)e.Y0, height - 1)]++] = e;

        List<Edge> active = _active;
        active.Clear();
        for (int y = 0; y < height; y++)
        {
            for (int i = starts[y], end = y + 1 <= height ? starts[y + 1] : edges.Count; i < end; i++) active.Add(sorted[i]);
            if (active.Count == 0) continue;
            (_low, _high) = (width, -1);
            int kept = 0;
            for (int i = 0; i < active.Count; i++)
            {
                Edge e = active[i];
                double from = Math.Max(e.Y0, y), to = Math.Min(e.Y1, y + 1);
                if (to > from)
                {
                    double slope = (e.X1 - e.X0) / (e.Y1 - e.Y0);
                    double xa = from == e.Y0 ? e.X0 : e.X0 + (from - e.Y0) * slope, xb = to == e.Y1 ? e.X1 : e.X0 + (to - e.Y0) * slope;
                    Line(xa, xb, (to - from) * e.Sign, width);
                }
                if (e.Y1 > y + 1) active[kept++] = e;
            }
            active.RemoveRange(kept, active.Count - kept);
            if (_high < _low) continue;
            Sweep(evenOdd, width, clip.X0, clip.Y0 + y, paint);
        }
    }

    private void Sweep(bool evenOdd, int width, int x0, int y, CoverageRow paint)
    {
        double sum = 0;
        int low = _low, high = Math.Min(_high, width - 1);
        for (int x = low; x <= high; x++)
        {
            sum += _sums[x];
            _sums[x] = 0;
            _row[x] = Cover(sum, evenOdd);
        }
        _sums[width] = _sums[width + 1] = 0;
        // Lines beyond the right edge are left out, so what they would have closed goes on to it.
        if (high >= 0 && high < width - 1 && Cover(sum, evenOdd) is > 0 and byte rest)
        {
            _row.AsSpan(high + 1, width - 1 - high).Fill(rest);
            high = width - 1;
        }
        while (low <= high && _row[low] == 0) low++;
        while (high >= low && _row[high] == 0) high--;
        if (low <= high) paint(x0 + low, y, _row.AsSpan(low, high - low + 1));
    }

    private static byte Cover(double sum, bool evenOdd)
    {
        double cover = Math.Abs(sum);
        if (evenOdd)
        {
            cover -= 2 * Math.Floor(cover / 2);
            if (cover > 1) cover = 2 - cover;
        }
        else if (cover > 1) cover = 1;
        return (byte)(cover * 255 + 0.5);
    }

    /// <summary>A line within one row, from <paramref name="xa"/> to <paramref name="xb"/>, over <paramref name="height"/> of it.</summary>
    private void Line(double xa, double xb, double height, int width)
    {
        if (xa > xb) (xa, xb) = (xb, xa);
        if (xb <= 0) { Cell(0, 0, height); return; }
        if (xa >= width) return;
        double run = xb - xa;
        if (run < 1e-12) { Cell(Math.Min((int)xa, width), xa, height); return; }
        if (xa < 0)
        {
            Cell(0, 0, height * (-xa / run));
            height *= xb / run;
            (xa, run) = (0, xb);
        }
        if (xb > width)
        {
            height *= (width - xa) / run;
            run = width - xa;
            xb = width;
        }
        int first = (int)xa, last = Math.Min((int)xb, width - 1);
        if (first >= last) { Cell(first, (xa + xb) / 2, height); return; }
        for (int c = first; c <= last; c++)
        {
            double from = Math.Max(xa, c), to = Math.Min(xb, c + 1);
            if (to > from) Cell(c, (from + to) / 2, height * ((to - from) / run));
        }
    }

    private void Cell(int c, double middle, double height)
    {
        double part = middle - c;
        _sums[c] += height * (1 - part);
        _sums[c + 1] += height * part;
        if (c < _low) _low = c;
        if (c + 1 > _high) _high = c + 1;
    }

    /// <summary>The lines of a path that pass the rows of the clip, cut to them; and the work they will take.</summary>
    private static long Edges(FlatPath path, PixelBox clip, List<Edge> edges)
    {
        edges.Clear();
        double height = clip.Height, width = clip.Width;
        long work = path.Points.Count;
        for (int part = 0; part < path.Parts.Count; part++)
        {
            int start = path.Parts[part].Start, end = path.EndOf(part);
            if (end - start < 2) continue;
            var (px, py) = path.Points[end - 1]; // a fill closes every part
            px -= clip.X0; py -= clip.Y0;
            for (int i = start; i < end; i++)
            {
                double x = path.Points[i].X - clip.X0, y = path.Points[i].Y - clip.Y0;
                if (y != py)
                {
                    var (x0, y0, x1, y1, sign) = y > py ? (px, py, x, y, 1) : (x, y, px, py, -1);
                    if (y1 > 0 && y0 < height)
                    {
                        double slope = (x1 - x0) / (y1 - y0);
                        if (y0 < 0) { x0 -= y0 * slope; y0 = 0; }
                        if (y1 > height) { x1 = x0 + (height - y0) * slope; y1 = height; }
                        if (y1 > y0)
                        {
                            edges.Add(new(x0, y0, x1, y1, sign));
                            work += (long)(Math.Ceiling(y1) - Math.Floor(y0)) + (long)Math.Min(Math.Abs(x1 - x0), width);
                        }
                    }
                }
                (px, py) = (x, y);
            }
        }
        return work;
    }
}
