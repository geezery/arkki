using System.Buffers.Binary;
using System.IO.Compression;

namespace Arkki.Pdf;

// PNG decoding.
public sealed partial class PdfImage
{
    private static PdfImage LoadPng(byte[] d, int maxWidth, int maxHeight)
    {
        int width = 0, height = 0, depth = 0, colorType = 0, interlace = 0;
        byte[]? palette = null, trns = null;
        using var idat = new MemoryStream();
        int pos = 8;
        while (pos + 8 <= d.Length)
        {
            int len = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pos));
            uint type = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pos + 4));
            var chunk = d.AsSpan(pos + 8, len);
            switch (type)
            {
                case 0x49484452: // IHDR
                    width = (int)BinaryPrimitives.ReadUInt32BigEndian(chunk);
                    height = (int)BinaryPrimitives.ReadUInt32BigEndian(chunk[4..]);
                    depth = chunk[8]; colorType = chunk[9]; interlace = chunk[12];
                    break;
                case 0x504C5445: palette = chunk.ToArray(); break; // PLTE
                case 0x74524E53: trns = chunk.ToArray(); break;    // tRNS
                case 0x49444154: idat.Write(chunk); break;         // IDAT
            }
            if (type == 0x49454E44) break; // IEND
            pos += 12 + len;
        }
        if (width <= 0 || height <= 0) throw new InvalidDataException(width == 0 ? "PNG has no IHDR chunk." : "PNG has an invalid size.");
        if (interlace is not (0 or 1)) throw new InvalidDataException("Invalid PNG interlace method.");
        if (depth is not (1 or 2 or 4 or 8 or 16)) throw new InvalidDataException("Invalid PNG bit depth.");

        int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new InvalidDataException("Invalid PNG color type.") };
        int bitsPerPixel = channels * depth;
        int bpp = Math.Max(1, bitsPerPixel / 8);
        long rowBytes = ((long)width * bitsPerPixel + 7) / 8;

        // What the filtered data must hold: one row after another, or the seven passes of an interlaced image.
        long rawLength = 0;
        if (interlace == 0) rawLength = (rowBytes + 1) * height;
        else
            for (int pass = 0; pass < 7; pass++)
            {
                var (pw, ph) = PassSize(pass, width, height);
                if (pw > 0 && ph > 0) rawLength += (((long)pw * bitsPerPixel + 7) / 8 + 1) * ph;
            }
        // Deflate packs at most about 1032 to 1, so a header that asks for more than the data can hold is damage,
        // found before anything is allocated for it.
        if (rawLength > idat.Length * 1100 + 1024 || rowBytes * height > Array.MaxLength)
            throw new InvalidDataException("The PNG header claims more pixels than the file holds.");

        int stride = (int)rowBytes;
        var raw = new byte[rawLength];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.ReadExactly(raw);

        var pixels = new byte[stride * height];
        if (interlace == 0) Unfilter(raw, 0, stride, height, bpp, pixels);
        else Deinterlace(raw, width, height, bitsPerPixel, bpp, pixels, stride);

        bool rgb = colorType is 2 or 3 or 6;
        bool hasAlpha = colorType is 4 or 6 || (colorType == 3 && trns is not null);
        int outChannels = rgb ? 3 : 1;
        var color = new byte[width * height * outChannels];
        byte[]? alpha = hasAlpha ? new byte[width * height] : null;

        for (int y = 0; y < height; y++)
        {
            var row = pixels.AsSpan(y * stride, stride);
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                switch (colorType)
                {
                    case 0:
                        color[i] = Sample(row, x, depth, scale: true);
                        break;
                    case 2:
                        for (int k = 0; k < 3; k++) color[i * 3 + k] = Sample(row, x * 3 + k, depth, scale: true);
                        break;
                    case 3:
                        int index = Sample(row, x, depth, scale: false);
                        if (palette is not null && index * 3 + 2 < palette.Length)
                            palette.AsSpan(index * 3, 3).CopyTo(color.AsSpan(i * 3));
                        if (alpha is not null) alpha[i] = index < trns!.Length ? trns[index] : (byte)255;
                        break;
                    case 4:
                        color[i] = Sample(row, x * 2, depth, scale: true);
                        alpha![i] = Sample(row, x * 2 + 1, depth, scale: true);
                        break;
                    case 6:
                        for (int k = 0; k < 3; k++) color[i * 3 + k] = Sample(row, x * 4 + k, depth, scale: true);
                        alpha![i] = Sample(row, x * 4 + 3, depth, scale: true);
                        break;
                }
            }
        }

        // An alpha channel that is fully opaque carries no information; skip the soft mask.
        if (alpha is not null && alpha.AsSpan().IndexOfAnyExcept((byte)255) < 0) alpha = null;
        (color, alpha, width, height) = ImageEncoder.Downscale(color, alpha, width, height, outChannels, maxWidth, maxHeight);
        ImageEncoder.Encoded body = ImageEncoder.EncodeColor(color, width, height, outChannels);
        ImageEncoder.Encoded? mask = alpha is null ? null : ImageEncoder.EncodeAlpha(alpha, width, height);
        return new PdfImage(width, height, body.Entries, body.Data, mask);
    }

    /// <summary>Undoes the per-row prediction filters of <paramref name="rows"/> rows that start at <paramref name="offset"/>.</summary>
    private static void Unfilter(byte[] raw, int offset, int stride, int rows, int bpp, Span<byte> pixels)
    {
        var prev = new byte[stride];
        for (int y = 0; y < rows; y++)
        {
            int filter = raw[offset + y * (stride + 1)];
            var src = raw.AsSpan(offset + y * (stride + 1) + 1, stride);
            var dst = pixels.Slice(y * stride, stride);
            for (int x = 0; x < stride; x++)
            {
                int a = x >= bpp ? dst[x - bpp] : 0, b = prev[x], c = x >= bpp ? prev[x - bpp] : 0;
                int predictor = filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) >> 1,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException("Invalid PNG filter type."),
                };
                dst[x] = (byte)(src[x] + predictor);
            }
            dst.CopyTo(prev);
        }
    }

    // Adam7: where each of the seven passes starts and how far apart its pixels lie, across and down.
    private static readonly byte[] PassX = [0, 4, 0, 2, 0, 1, 0], PassY = [0, 0, 4, 0, 2, 0, 1];
    private static readonly byte[] PassDx = [8, 8, 4, 4, 2, 2, 1], PassDy = [8, 8, 8, 4, 4, 2, 2];

    private static (int Width, int Height) PassSize(int pass, int width, int height) =>
        ((width - PassX[pass] + PassDx[pass] - 1) / PassDx[pass], (height - PassY[pass] + PassDy[pass] - 1) / PassDy[pass]);

    /// <summary>
    /// Puts an interlaced image's seven passes together. Each pass is a small image of its own, filtered on its own,
    /// holding every eighth, fourth or second pixel; its pixels are copied to their places in the whole.
    /// </summary>
    private static void Deinterlace(byte[] raw, int width, int height, int bitsPerPixel, int bpp, byte[] pixels, int stride)
    {
        int offset = 0;
        for (int pass = 0; pass < 7; pass++)
        {
            var (pw, ph) = PassSize(pass, width, height);
            if (pw <= 0 || ph <= 0) continue;
            int passStride = (int)(((long)pw * bitsPerPixel + 7) / 8);
            var part = new byte[passStride * ph];
            Unfilter(raw, offset, passStride, ph, bpp, part);
            offset += (passStride + 1) * ph;

            for (int py = 0; py < ph; py++)
            {
                var src = part.AsSpan(py * passStride, passStride);
                var dst = pixels.AsSpan((PassY[pass] + py * PassDy[pass]) * stride, stride);
                for (int px = 0; px < pw; px++)
                {
                    int x = PassX[pass] + px * PassDx[pass];
                    if (bitsPerPixel >= 8)
                    {
                        src.Slice(px * bpp, bpp).CopyTo(dst[(x * bpp)..]);
                        continue;
                    }
                    // Pixels narrower than a byte are packed from the high bits down.
                    int from = px * bitsPerPixel, to = x * bitsPerPixel, mask = (1 << bitsPerPixel) - 1;
                    int v = (src[from >> 3] >> (8 - bitsPerPixel - (from & 7))) & mask;
                    dst[to >> 3] |= (byte)(v << (8 - bitsPerPixel - (to & 7)));
                }
            }
        }
    }

    private static byte Sample(ReadOnlySpan<byte> row, int index, int depth, bool scale)
    {
        switch (depth)
        {
            case 8: return row[index];
            case 16: return row[index * 2];
            default:
                int bit = index * depth;
                int v = (row[bit >> 3] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
                return (byte)(scale ? v * 255 / ((1 << depth) - 1) : v);
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
