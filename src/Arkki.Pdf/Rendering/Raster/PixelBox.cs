namespace Arkki.Pdf.Rendering;

/// <summary>A rectangle of whole pixels, without its right and bottom edges.</summary>
internal readonly record struct PixelBox(int X0, int Y0, int X1, int Y1)
{
    public static readonly PixelBox Empty = new(0, 0, 0, 0);

    public int Width => Math.Max(0, X1 - X0);
    public int Height => Math.Max(0, Y1 - Y0);
    public bool IsEmpty => X1 <= X0 || Y1 <= Y0;
    public long Area => (long)Width * Height;

    public PixelBox Intersect(PixelBox o)
    {
        var box = new PixelBox(Math.Max(X0, o.X0), Math.Max(Y0, o.Y0), Math.Min(X1, o.X1), Math.Min(Y1, o.Y1));
        return box.IsEmpty ? Empty : box;
    }

    public bool Contains(int x, int y) => x >= X0 && x < X1 && y >= Y0 && y < Y1;

    /// <summary>The pixels that points touch.</summary>
    public static PixelBox Around(ReadOnlySpan<(double X, double Y)> points)
    {
        double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
        foreach (var (x, y) in points)
        {
            x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
        }
        return !(x0 <= x1 && y0 <= y1) ? Empty : new(Whole(Math.Floor(x0 + 1e-6)), Whole(Math.Floor(y0 + 1e-6)), Whole(Math.Ceiling(x1 - 1e-6)), Whole(Math.Ceiling(y1 - 1e-6)));
    }

    /// <summary>A pixel's number from a place that can be far outside any picture.</summary>
    public static int Whole(double v) => (int)Math.Clamp(v, -1e8, 1e8);
}
