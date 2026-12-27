namespace Arkki.Pdf.Rendering;

/// <summary>
/// Pixels being painted: red, green, blue and opacity in a byte each, the colours multiplied by the opacity. A group of a
/// page that is put together before it is laid on the page has a surface of its own, over the <see cref="Backdrop"/>.
/// </summary>
internal sealed class Surface(PixelBox box, byte[] data, Surface? backdrop = null)
{
    public Surface(PixelBox box, Surface? backdrop = null) : this(box, new byte[checked(box.Width * box.Height * 4)], backdrop) { }

    public PixelBox Box { get; } = box;

    public byte[] Data { get; } = data;

    /// <summary>What shows through a group that is not isolated, for blending with; null for one that starts from nothing.</summary>
    public Surface? Backdrop { get; } = backdrop;

    public Span<byte> Row(int x, int y, int count) => Data.AsSpan(((y - Box.Y0) * Box.Width + x - Box.X0) * 4, count * 4);

    /// <summary>The colour under a pixel, with what a group stands on.</summary>
    public (int R, int G, int B, int A) Under(int x, int y)
    {
        if (!Box.Contains(x, y)) return Backdrop?.Under(x, y) ?? default;
        Span<byte> p = Row(x, y, 1);
        if (Backdrop is null || p[3] == 255) return (p[0], p[1], p[2], p[3]);
        var (r, g, b, a) = Backdrop.Under(x, y);
        int rest = 255 - p[3];
        return (p[0] + Pixels.Times(r, rest), p[1] + Pixels.Times(g, rest), p[2] + Pixels.Times(b, rest), p[3] + Pixels.Times(a, rest));
    }
}

/// <summary>Arithmetic on bytes that stand for 0 to 1.</summary>
internal static class Pixels
{
    /// <summary>The product, rounded.</summary>
    public static int Times(int a, int b)
    {
        int t = a * b + 128;
        return (t + (t >> 8)) >> 8;
    }

    public static byte FromUnit(double v) => !(v > 0) ? (byte)0 : v >= 1 ? (byte)255 : (byte)(v * 255 + 0.5);
}
