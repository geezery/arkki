namespace Arkki.Pdf.Rendering;

/// <summary>
/// Writes a baseline JPEG file (ITU-T T.81) with the tables of its annex K and colours at full resolution, which keeps
/// coloured text clean. All arithmetic is on whole numbers, so every machine writes the same file.
/// </summary>
internal sealed class JpegWriter
{
    private static readonly byte[] ZigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    private static readonly byte[] LumaSteps =
    [
        16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92, 49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly byte[] ChromaSteps =
    [
        17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99, 24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    ];

    private static readonly byte[] DcLumaCounts = [0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0], DcChromaCounts = [0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0];
    private static readonly byte[] DcValues = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
    private static readonly byte[] AcLumaCounts = [0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7D], AcChromaCounts = [0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77];

    private static readonly byte[] AcLumaValues = Convert.FromHexString(
        "01020300041105122131410613516107227114328191A1082342B1C11552D1F02433627282090A161718191A25262728292A3435363738393A434445464748494A"
        + "535455565758595A636465666768696A737475767778797A838485868788898A92939495969798999AA2A3A4A5A6A7A8A9AAB2B3B4B5B6B7B8B9BAC2C3C4C5C6C7"
        + "C8C9CAD2D3D4D5D6D7D8D9DAE1E2E3E4E5E6E7E8E9EAF1F2F3F4F5F6F7F8F9FA");

    private static readonly byte[] AcChromaValues = Convert.FromHexString(
        "0001020311040521310612415107617113223281081442" + "91A1B1C109233352F0156272D10A162434E125F11718191A262728292A35363738393A434445464748494A"
        + "535455565758595A636465666768696A737475767778797A82838485868788898A92939495969798999AA2A3A4A5A6A7A8A9AAB2B3B4B5B6B7B8B9BAC2C3C4C5C6"
        + "C7C8C9CAD2D3D4D5D6D7D8D9DAE2E3E4E5E6E7E8E9EAF2F3F4F5F6F7F8F9FA");

    // cos((2x + 1) u pi / 16) / 2, and 1 / (2 sqrt 2) for u = 0, in parts of 8192.
    private static readonly int[] Cosines = MakeCosines();

    private readonly MemoryStream _file = new();
    private uint _bits;
    private int _count;

    /// <param name="rgba">Four bytes for each pixel; opacity is not kept, the colours are laid on white.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="dpi">How many pixels an inch has.</param>
    /// <param name="quality">From 1 to 100.</param>
    public static byte[] Write(byte[] rgba, int width, int height, double dpi, int quality)
    {
        var writer = new JpegWriter();
        writer.Run(rgba, width, height, (int)Math.Clamp(Math.Round(dpi), 1, 65535), quality);
        return writer._file.ToArray();
    }

    private static int[] MakeCosines()
    {
        // The four numbers of the transform, written out so that no machine's cosine is asked.
        int[] first = [8035, 7568, 6811, 5793, 4551, 3135, 1598]; // 8192 * cos(k pi / 16), k = 1 to 7
        var table = new int[64];
        for (int u = 0; u < 8; u++)
            for (int x = 0; x < 8; x++)
            {
                int k = (2 * x + 1) * u % 32;
                int sign = k is > 8 and < 24 ? -1 : 1;
                k = k > 16 ? 32 - k : k;
                k = k > 8 ? 16 - k : k;
                table[u * 8 + x] = u == 0 ? 5793 / 2 : k == 8 ? 0 : sign * (k == 0 ? 8192 : first[k - 1]) / 2;
            }
        return table;
    }

    private void Run(byte[] rgba, int width, int height, int dpi, int quality)
    {
        int scale = quality < 50 ? 5000 / quality : 200 - 2 * quality;
        int[] luma = Scaled(LumaSteps, scale), chroma = Scaled(ChromaSteps, scale);
        _file.Write([0xFF, 0xD8, 0xFF, 0xE0, 0, 16, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 1, (byte)(dpi >> 8), (byte)dpi, (byte)(dpi >> 8), (byte)dpi, 0, 0]);
        Segment(0xDB, [0, .. ZigZag.Select(z => (byte)luma[z]), 1, .. ZigZag.Select(z => (byte)chroma[z])]);
        Segment(0xC0, [8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 3, 1, 0x11, 0, 2, 0x11, 1, 3, 0x11, 1]);
        Segment(0xC4, [0, .. DcLumaCounts, .. DcValues, 0x10, .. AcLumaCounts, .. AcLumaValues, 1, .. DcChromaCounts, .. DcValues, 0x11, .. AcChromaCounts, .. AcChromaValues]);
        Segment(0xDA, [3, 1, 0, 2, 0x11, 3, 0x11, 0, 63, 0]);
        var dc = new[] { Codes(DcLumaCounts, DcValues), Codes(DcChromaCounts, DcValues) };
        var ac = new[] { Codes(AcLumaCounts, AcLumaValues), Codes(AcChromaCounts, AcChromaValues) };
        var before = new int[3];
        var blocks = new[] { new int[64], new int[64], new int[64] };
        for (int by = 0; by < height; by += 8)
            for (int bx = 0; bx < width; bx += 8)
            {
                for (int i = 0; i < 64; i++)
                {
                    // Beyond the picture's edge its last pixels go on.
                    int at = (Math.Min(by + i / 8, height - 1) * width + Math.Min(bx + i % 8, width - 1)) * 4, a = rgba[at + 3];
                    int r = rgba[at], g = rgba[at + 1], b = rgba[at + 2];
                    if (a != 255) (r, g, b) = (White(r, a), White(g, a), White(b, a));
                    blocks[0][i] = (19595 * r + 38470 * g + 7471 * b + 32768 >> 16) - 128;
                    blocks[1][i] = -11056 * r - 21712 * g + 32768 * b + 32767 >> 16;
                    blocks[2][i] = 32768 * r - 27440 * g - 5328 * b + 32767 >> 16;
                }
                for (int c = 0; c < 3; c++)
                {
                    int table = c == 0 ? 0 : 1;
                    Block(blocks[c], table == 0 ? luma : chroma, dc[table], ac[table], ref before[c]);
                }
            }
        while (_count != 0) Bits(1, 1);
        _file.Write([0xFF, 0xD9]);

        static int White(int c, int alpha) => (c * alpha + 255 * (255 - alpha) + 127) / 255;
    }

    private static int[] Scaled(byte[] steps, int scale) => [.. steps.Select(s => Math.Clamp((s * scale + 50) / 100, 1, 255))];

    private void Segment(byte marker, byte[] data)
    {
        int length = data.Length + 2;
        _file.Write([0xFF, marker, (byte)(length >> 8), (byte)length]);
        _file.Write(data);
    }

    private static (int Code, int Length)[] Codes(byte[] counts, byte[] values)
    {
        var codes = new (int, int)[256];
        int code = 0, at = 0;
        for (int length = 1; length <= 16; length++, code <<= 1)
            for (int n = 0; n < counts[length - 1]; n++) codes[values[at++]] = (code++, length);
        return codes;
    }

    private void Block(int[] samples, int[] steps, (int Code, int Length)[] dc, (int Code, int Length)[] ac, ref int before)
    {
        Span<int> half = stackalloc int[64], whole = stackalloc int[64];
        for (int y = 0; y < 8; y++)
            for (int u = 0; u < 8; u++)
            {
                int sum = 0;
                for (int x = 0; x < 8; x++) sum += samples[y * 8 + x] * Cosines[u * 8 + x];
                half[y * 8 + u] = sum + 32 >> 6; // seven bits of the thirteen are kept
            }
        for (int u = 0; u < 8; u++)
            for (int v = 0; v < 8; v++)
            {
                long sum = 0;
                for (int y = 0; y < 8; y++) sum += (long)half[y * 8 + u] * Cosines[v * 8 + y];
                long step = (long)steps[v * 8 + u] << 20, size = Math.Abs(sum);
                int level = (int)((size + step / 2) / step);
                whole[v * 8 + u] = sum < 0 ? -level : level;
            }
        int difference = whole[0] - before;
        before = whole[0];
        int bits = Size(difference);
        Bits(dc[bits].Code, dc[bits].Length);
        Value(difference, bits);
        int zeros = 0;
        for (int i = 1; i < 64; i++)
        {
            int v = whole[ZigZag[i]];
            if (v == 0) { zeros++; continue; }
            for (; zeros > 15; zeros -= 16) Bits(ac[0xF0].Code, ac[0xF0].Length);
            bits = Size(v);
            var (code, length) = ac[zeros << 4 | bits];
            Bits(code, length);
            Value(v, bits);
            zeros = 0;
        }
        if (zeros > 0) Bits(ac[0].Code, ac[0].Length);
    }

    private static int Size(int v) => 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)Math.Abs(v));

    private void Value(int v, int bits)
    {
        if (bits > 0) Bits(v < 0 ? v + (1 << bits) - 1 : v, bits);
    }

    private void Bits(int value, int length)
    {
        _bits = _bits << length | (uint)value;
        _count += length;
        while (_count >= 8)
        {
            byte b = (byte)(_bits >> _count - 8);
            _file.WriteByte(b);
            if (b == 0xFF) _file.WriteByte(0);
            _count -= 8;
        }
        _bits &= (1u << _count) - 1;
    }
}
