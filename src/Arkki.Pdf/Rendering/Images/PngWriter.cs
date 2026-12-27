using System.Buffers.Binary;
using System.IO.Compression;

namespace Arkki.Pdf.Rendering;

/// <summary>Writes a PNG file: grey, colour or colour with opacity, whichever the pixels need.</summary>
internal static class PngWriter
{
    private static readonly uint[] Crcs = MakeCrcs();

    /// <param name="rgba">Four bytes for each pixel; the colours are not multiplied by the opacity.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="dpi">How many pixels an inch has, which the file tells a printer.</param>
    public static byte[] Write(byte[] rgba, int width, int height, double dpi)
    {
        bool opaque = true, grey = true;
        for (int i = 0; i < rgba.Length && (opaque || grey); i += 4)
        {
            if (rgba[i + 3] != 255) opaque = false;
            if (rgba[i] != rgba[i + 1] || rgba[i] != rgba[i + 2]) grey = false;
        }
        int channels = !opaque ? 4 : grey ? 1 : 3;
        byte[] samples = rgba;
        if (channels != 4)
        {
            samples = new byte[rgba.Length / 4 * channels];
            for (int i = 0, o = 0; i < rgba.Length; i += 4)
                for (int k = 0; k < channels; k++) samples[o++] = rgba[i + k];
        }

        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), height);
        (head[8], head[9]) = (8, (byte)(channels switch { 1 => 0, 3 => 2, _ => 6 }));
        Chunk(file, "IHDR"u8, head);
        var size = new byte[9];
        BinaryPrimitives.WriteInt32BigEndian(size, (int)Math.Round(dpi / 0.0254));
        size.AsSpan(0, 4).CopyTo(size.AsSpan(4));
        size[8] = 1;
        Chunk(file, "pHYs"u8, size);
        using var data = new MemoryStream();
        using (var z = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true)) z.Write(ImageEncoder.PngPredict(samples, width, height, channels));
        Chunk(file, "IDAT"u8, data.GetBuffer().AsSpan(0, (int)data.Length));
        Chunk(file, "IEND"u8, []);
        return file.ToArray();
    }

    private static void Chunk(MemoryStream file, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        file.Write(number);
        file.Write(type);
        file.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~Crc(Crc(uint.MaxValue, type), data));
        file.Write(number);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = Crcs[(crc ^ b) & 255] ^ crc >> 8;
        return crc;
    }

    private static uint[] MakeCrcs()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
