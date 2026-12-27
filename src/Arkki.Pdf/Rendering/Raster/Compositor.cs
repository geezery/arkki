namespace Arkki.Pdf.Rendering;

/// <summary>What is painted with: a colour, or a picture, pattern or shading that has one for each pixel.</summary>
internal abstract class Paint
{
    /// <summary>The colours of a row of pixels, multiplied by their opacity.</summary>
    public abstract void Row(int x, int y, Span<byte> pixels);
}

/// <summary>One colour.</summary>
internal sealed class SolidPaint(byte r, byte g, byte b) : Paint
{
    public byte R => r;
    public byte G => g;
    public byte B => b;

    public override void Row(int x, int y, Span<byte> pixels)
    {
        for (int i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (r, g, b, 255);
    }
}

/// <summary>The pixels of a surface, such as a finished group; nothing outside it.</summary>
internal sealed class SurfacePaint(Surface surface) : Paint
{
    public override void Row(int x, int y, Span<byte> pixels)
    {
        pixels.Clear();
        PixelBox box = surface.Box;
        int from = Math.Max(x, box.X0), to = Math.Min(x + pixels.Length / 4, box.X1);
        if (y < box.Y0 || y >= box.Y1 || from >= to) return;
        surface.Row(from, y, to - from).CopyTo(pixels[((from - x) * 4)..]);
    }
}

/// <summary>A mask that a page lays over what it paints: a share for each pixel of a box, and one for all others.</summary>
internal sealed record SoftMask(PixelBox Box, byte[] Values, byte Outside)
{
    public int At(int x, int y) => Box.Contains(x, y) ? Values[(y - Box.Y0) * Box.Width + x - Box.X0] : Outside;
}

/// <summary>How what is painted lies on what is there.</summary>
internal readonly record struct Effects(byte Alpha, BlendMode Mode, SoftMask? Mask)
{
    public static readonly Effects None = new(255, BlendMode.Normal, null);
    public bool IsPlain => Alpha == 255 && Mode == BlendMode.Normal && Mask is null;
}

/// <summary>Lays paint on a surface.</summary>
internal sealed class Compositor
{
    private byte[] _paint = [];

    /// <summary>Paints a row of pixels, each by its coverage, within the clip.</summary>
    public void Row(Surface surface, Clip clip, Paint paint, Effects effects, int x, int y, ReadOnlySpan<byte> coverage)
    {
        int from = Math.Max(x, Math.Max(clip.Box.X0, surface.Box.X0)), to = Math.Min(x + coverage.Length, Math.Min(clip.Box.X1, surface.Box.X1));
        if (from >= to || y < clip.Box.Y0 || y >= clip.Box.Y1 || y < surface.Box.Y0 || y >= surface.Box.Y1) return;
        int count = to - from;
        coverage = coverage.Slice(from - x, count);
        ReadOnlySpan<byte> mask = clip.Mask is null ? default : clip.Row(from, y, count);
        Span<byte> under = surface.Row(from, y, count);
        if (paint is SolidPaint solid && effects.Mode == BlendMode.Normal)
        {
            Solid(under, solid, coverage, mask, effects, from, y);
            return;
        }
        if (_paint.Length < count * 4) _paint = new byte[count * 4];
        Span<byte> over = _paint.AsSpan(0, count * 4);
        paint.Row(from, y, over);
        for (int i = 0, p = 0; i < count; i++, p += 4)
        {
            int share = coverage[i];
            if (share == 0) continue;
            if (!mask.IsEmpty) share = Pixels.Times(share, mask[i]);
            if (effects.Alpha != 255) share = Pixels.Times(share, effects.Alpha);
            if (effects.Mask is { } soft) share = Pixels.Times(share, soft.At(from + i, y));
            int a = Pixels.Times(over[p + 3], share);
            if (a == 0) continue;
            int r = Pixels.Times(over[p], share), g = Pixels.Times(over[p + 1], share), b = Pixels.Times(over[p + 2], share);
            if (effects.Mode != BlendMode.Normal) Blend(surface, effects.Mode, from + i, y, a, ref r, ref g, ref b);
            if (a == 255) (under[p], under[p + 1], under[p + 2], under[p + 3]) = ((byte)r, (byte)g, (byte)b, 255);
            else
            {
                int rest = 255 - a;
                under[p] = (byte)Math.Min(255, r + Pixels.Times(under[p], rest));
                under[p + 1] = (byte)Math.Min(255, g + Pixels.Times(under[p + 1], rest));
                under[p + 2] = (byte)Math.Min(255, b + Pixels.Times(under[p + 2], rest));
                under[p + 3] = (byte)(a + Pixels.Times(under[p + 3], rest));
            }
        }
    }

    /// <summary>The same for one colour laid on plainly, which is most of any page: its letters and lines.</summary>
    private static void Solid(Span<byte> under, SolidPaint paint, ReadOnlySpan<byte> coverage, ReadOnlySpan<byte> mask, Effects effects, int x, int y)
    {
        for (int i = 0, p = 0; i < coverage.Length; i++, p += 4)
        {
            int a = coverage[i];
            if (a == 0) continue;
            if (!mask.IsEmpty) a = Pixels.Times(a, mask[i]);
            if (effects.Alpha != 255) a = Pixels.Times(a, effects.Alpha);
            if (effects.Mask is { } soft) a = Pixels.Times(a, soft.At(x + i, y));
            if (a == 255) (under[p], under[p + 1], under[p + 2], under[p + 3]) = (paint.R, paint.G, paint.B, 255);
            else if (a != 0)
            {
                int rest = 255 - a;
                under[p] = (byte)Math.Min(255, Pixels.Times(paint.R, a) + Pixels.Times(under[p], rest));
                under[p + 1] = (byte)Math.Min(255, Pixels.Times(paint.G, a) + Pixels.Times(under[p + 1], rest));
                under[p + 2] = (byte)Math.Min(255, Pixels.Times(paint.B, a) + Pixels.Times(under[p + 2], rest));
                under[p + 3] = (byte)(a + Pixels.Times(under[p + 3], rest));
            }
        }
    }

    /// <summary>Fills whole pixels with one colour that hides what is under it.</summary>
    public static void Fill(Surface surface, PixelBox box, SolidPaint paint)
    {
        box = box.Intersect(surface.Box);
        for (int y = box.Y0; y < box.Y1; y++)
        {
            Span<byte> row = surface.Row(box.X0, y, box.Width);
            (row[0], row[1], row[2], row[3]) = (paint.R, paint.G, paint.B, 255);
            // What is filled is copied on, twice as much each time.
            for (int done = 4; done < row.Length; done *= 2) row[..Math.Min(done, row.Length - done)].CopyTo(row[done..]);
        }
    }

    /// <summary>The colour that takes the place of the paint: mixed with what is under it, as far as something is.</summary>
    private static void Blend(Surface surface, BlendMode mode, int x, int y, int a, ref int r, ref int g, ref int b)
    {
        var under = surface.Under(x, y);
        if (under.A == 0) return;
        static int Whole(int c, int alpha) => Math.Min(255, (c * 255 + alpha / 2) / alpha);
        var mixed = Blending.Mix(mode, (Whole(under.R, under.A), Whole(under.G, under.A), Whole(under.B, under.A)), (Whole(r, a), Whole(g, a), Whole(b, a)));
        int rest = 255 - under.A;
        r = Pixels.Times(r, rest) + Pixels.Times(Pixels.Times(mixed.R, a), under.A);
        g = Pixels.Times(g, rest) + Pixels.Times(Pixels.Times(mixed.G, a), under.A);
        b = Pixels.Times(b, rest) + Pixels.Times(Pixels.Times(mixed.B, a), under.A);
    }
}
