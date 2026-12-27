namespace Arkki.Pdf.Rendering;

/// <summary>A picture whose rows are made when they are asked for: colours multiplied by their opacity, four bytes a pixel.</summary>
internal abstract class PixelSource
{
    public abstract int Width { get; }
    public abstract int Height { get; }
    public abstract void Row(int y, Span<byte> pixels);

    /// <summary>
    /// The picture, or the part of it between two shares of its width and height, in another number of pixels. Each new
    /// pixel is the mean of the part of the picture it covers, so nothing of a large scan is skipped.
    /// </summary>
    /// <param name="width">How many pixels the whole picture would take across.</param>
    /// <param name="height">How many it would take down.</param>
    /// <param name="part">Which of those are wanted.</param>
    /// <param name="charge">Counts the pixels read.</param>
    public Surface Resample(int width, int height, PixelBox part, Action<long> charge)
    {
        var result = new Surface(part);
        if (part.IsEmpty) return result;
        int count = part.Width, sources = Width;
        // Which of the picture's pixels each new one covers, and how much of the first and last.
        var across = new (int From, int To, float First, float Last)[count];
        for (int i = 0; i < count; i++) across[i] = Span(part.X0 + i, width, sources);
        var row = new byte[sources * 4];
        var shrunk = new float[count * 4];
        var sums = new float[count * 4];
        int have = -1;
        for (int y = part.Y0; y < part.Y1; y++)
        {
            var (from, to, first, last) = Span(y, height, Height);
            Array.Clear(sums);
            float total = 0;
            for (int s = from; s <= to; s++)
            {
                if (s != have)
                {
                    charge(sources);
                    Row(s, row);
                    Shrink(row, across, shrunk);
                    have = s;
                }
                float share = s == from ? first : s == to ? last : 1;
                total += share;
                for (int k = 0; k < sums.Length; k++) sums[k] += share * shrunk[k];
            }
            Span<byte> output = result.Row(part.X0, y, count);
            for (int k = 0; k < sums.Length; k++) output[k] = (byte)(sums[k] / total + 0.5f);
        }
        return result;
    }

    private static (int From, int To, float First, float Last) Span(int i, int pixels, int sources)
    {
        // In whole numbers, so that no rounding moves an edge.
        long a = (long)i * sources, b = a + sources;
        int from = (int)(a / pixels), to = (int)((b - 1) / pixels);
        if (from == to) return (from, to, 1, 1);
        return (from, to, (float)((long)(from + 1) * pixels - a) / pixels, (float)(b - (long)to * pixels) / pixels);
    }

    private static void Shrink(byte[] row, (int From, int To, float First, float Last)[] across, float[] to)
    {
        for (int i = 0, o = 0; i < across.Length; i++, o += 4)
        {
            var (from, last, first, end) = across[i];
            int p = from * 4;
            if (from == last)
            {
                (to[o], to[o + 1], to[o + 2], to[o + 3]) = (row[p], row[p + 1], row[p + 2], row[p + 3]);
                continue;
            }
            float r = first * row[p], g = first * row[p + 1], b = first * row[p + 2], a = first * row[p + 3], total = first + end + (last - from - 1);
            int wholeR = 0, wholeG = 0, wholeB = 0, wholeA = 0;
            for (int s = from + 1; s < last; s++)
            {
                p = s * 4;
                wholeR += row[p]; wholeG += row[p + 1]; wholeB += row[p + 2]; wholeA += row[p + 3];
            }
            p = last * 4;
            to[o] = (r + wholeR + end * row[p]) / total;
            to[o + 1] = (g + wholeG + end * row[p + 1]) / total;
            to[o + 2] = (b + wholeB + end * row[p + 2]) / total;
            to[o + 3] = (a + wholeA + end * row[p + 3]) / total;
        }
    }
}

/// <summary>A picture that lies turned or slanted on the page: each pixel is taken from between the four nearest of the picture.</summary>
internal sealed class TurnedPaint(Surface picture, Reading.Affine toPicture) : Paint
{
    public override void Row(int x, int y, Span<byte> pixels)
    {
        int width = picture.Box.Width, height = picture.Box.Height;
        byte[] data = picture.Data;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            double px = x + i / 4 + 0.5, py = y + 0.5;
            double u = Math.Clamp(toPicture.A * px + toPicture.C * py + toPicture.E - 0.5, 0, width - 1), v = Math.Clamp(toPicture.B * px + toPicture.D * py + toPicture.F - 0.5, 0, height - 1);
            int u0 = (int)u, v0 = (int)v, right = u0 + 1 < width ? 4 : 0, down = v0 + 1 < height ? width * 4 : 0, at = (v0 * width + u0) * 4;
            double fu = u - u0, fv = v - v0;
            for (int k = 0; k < 4; k++, at++)
                pixels[i + k] = (byte)((1 - fv) * ((1 - fu) * data[at] + fu * data[at + right]) + fv * ((1 - fu) * data[at + down] + fu * data[at + down + right]) + 0.5);
        }
    }
}

/// <summary>A paint that shows as far as a picture is opaque: a colour through a stencil, or a picture through its mask.</summary>
internal sealed class MaskedPaint(Paint paint, Paint mask) : Paint
{
    private byte[] _shares = [];

    public override void Row(int x, int y, Span<byte> pixels)
    {
        paint.Row(x, y, pixels);
        if (_shares.Length < pixels.Length) _shares = new byte[pixels.Length];
        Span<byte> shares = _shares.AsSpan(0, pixels.Length);
        mask.Row(x, y, shares);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = (byte)Pixels.Times(pixels[i], shares[i | 3]);
    }
}
