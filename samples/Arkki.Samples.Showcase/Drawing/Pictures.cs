using System.Buffers.Binary;
using System.IO.Compression;
using Arkki.Pdf;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Pictures made in code, so that the sample carries none: each is encoded as a PNG file and loaded as one from disk
/// would be. Only the four operations of arithmetic are used, which give the same pixels on every processor.
/// </summary>
internal static class Pictures
{
    /// <summary>A room for a product to stand in: a lit wall over a floor.</summary>
    public static PdfImage Studio(int width, int height, Color wall, Color floor, double lightX, double lightY)
    {
        double edge = 0.74;
        return Load(width, height, alpha: false, (u, v) =>
        {
            double dx = u - lightX, dy = v - lightY, light = 1 / (1 + 5 * (dx * dx + dy * dy));
            Color c = v < edge ? wall : Shapes.Mix(floor, Color.Black, 0.22 * (1 - (v - edge) / (1 - edge)));
            return (Shapes.Mix(c, Color.White, v < edge ? 0.62 * light : 0.35 * light), 1);
        });
    }

    /// <summary>A round glow that fades to nothing: transparency becomes a soft mask in the file.</summary>
    public static PdfImage Glow(int size, Color color) => Load(size, size, alpha: true, (u, v) =>
    {
        double dx = u - 0.5, dy = v - 0.5, d = Math.Max(0, 1 - 4 * (dx * dx + dy * dy));
        return (color, d * d * 0.85);
    });

    /// <summary>A company mark: three arches in a disc.</summary>
    public static PdfImage Badge(int size, Color color) => Load(size, size, alpha: true, (u, v) =>
    {
        // How far inside each edge a point lies, in pixels, gives smooth edges.
        double Inside(double dx, double dy, double r) => Math.Clamp((r - Math.Sqrt(dx * dx + dy * dy)) * size + 0.5, 0, 1);
        double arch = 0;
        for (int i = 0; i < 3 && v < 0.68; i++) arch += Inside(u - 0.5, v - 0.68, 0.36 - i * 0.12) - Inside(u - 0.5, v - 0.68, 0.30 - i * 0.12);
        return (Shapes.Mix(color, Color.White, Math.Clamp(arch, 0, 1)), Inside(u - 0.5, v - 0.5, 0.49));
    });

    /// <summary>A pen stroke of ink on nothing, as the file a scanner or a signature pad would give.</summary>
    public static byte[] Pen(int width, int height, Color ink) => Png(width, height, alpha: true, (u, v) =>
    {
        // A cubic wave that grows calmer to the right, thick where the pen goes down.
        double t = u * 4 % 2 - 1, wave = 0.5 + (t * t * t - t) * 0.95 * (1 - 0.7 * u), d = Math.Abs(v - wave), thick = 0.045 + 0.03 * (t > 0 ? t : 0);
        return (ink, Math.Clamp((thick - d) * height * 0.8 + 0.5, 0, 1));
    });

    private static PdfImage Load(int width, int height, bool alpha, Func<double, double, (Color Color, double Alpha)> pixel) =>
        PdfImage.Load(Png(width, height, alpha, pixel));

    private static byte[] Png(int width, int height, bool alpha, Func<double, double, (Color Color, double Alpha)> pixel)
    {
        int size = alpha ? 4 : 3;
        var raw = new byte[height * (1 + width * size)];
        for (int y = 0, at = 0; y < height; y++)
        {
            raw[at++] = 0;
            for (int x = 0; x < width; x++)
            {
                var (c, a) = pixel((x + 0.5) / width, (y + 0.5) / height);
                raw[at++] = Level(c.R);
                raw[at++] = Level(c.G);
                raw[at++] = Level(c.B);
                if (alpha) raw[at++] = Level(a);
            }
        }
        using var data = new MemoryStream();
        using (var z = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = (byte)(alpha ? 6 : 2);
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR"u8, header);
        Chunk(png, "IDAT"u8, data.ToArray());
        Chunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static byte Level(double v) => (byte)Math.Clamp(v * 255 + 0.5, 0, 255);

    private static void Chunk(MemoryStream png, ReadOnlySpan<byte> type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        byte[] body = [.. type, .. data];
        png.Write(body);
        uint crc = 0xFFFFFFFF;
        foreach (byte b in body)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        png.Write(number);
    }
}
