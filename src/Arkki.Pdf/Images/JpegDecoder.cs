namespace Arkki.Pdf;

/// <summary>
/// Decodes a sequential JPEG to its samples, 8 bits for each component, row by row: what the /DCTDecode filter of a PDF
/// gives (ISO 32000-1, 7.4.8). All arithmetic is on whole numbers, so every machine gets the same samples.
/// </summary>
internal static class JpegDecoder
{
    private static readonly byte[] ZigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    /// <summary>True for a file whose header says a coding <see cref="Decode"/> reads; the picture itself is not looked at.</summary>
    public static bool CanDecode(ReadOnlySpan<byte> jpeg)
    {
        for (int p = 2; p + 4 < jpeg.Length && jpeg[p] == 0xFF;)
        {
            int marker = jpeg[p + 1];
            if (marker == 0xFF) { p++; continue; }
            if (marker is 0xC0 or 0xC1) return jpeg[p + 4] == 8;
            if (marker is >= 0xC2 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC)) return false;
            p += 2 + (jpeg[p + 2] << 8 | jpeg[p + 3]);
        }
        return false;
    }

    /// <param name="jpeg">The file.</param>
    /// <param name="colorTransform">The filter's /ColorTransform, for a file that does not say itself how its colours are coded.</param>
    /// <param name="maxBytes">What the samples may take.</param>
    /// <param name="exceeded">Makes the exception for a picture that takes more.</param>
    /// <exception cref="JpegException">The file is of another coding, or cannot be read exactly.</exception>
    public static byte[] Decode(byte[] jpeg, int? colorTransform, long maxBytes, Func<Exception> exceeded)
    {
        JpegFile file = JpegFile.Read(jpeg, maxBytes, exceeded);
        if (file.Precision != 8) throw new JpegException("A JPEG of 12-bit samples is not decoded.");
        int width = file.Width, height = file.Height, count = file.Components.Length;
        if ((long)width * height * count > maxBytes) throw exceeded();

        int[]?[] tables = QuantizationTables(file.Kept);
        var output = new byte[width * height * count];
        for (int i = 0; i < count; i++)
        {
            JpegFile.Component c = file.Components[i];
            if (c.Quant > 3 || tables[c.Quant] is not { } table) throw new JpegException("A component uses a quantization table never given.");
            byte[] plane = Plane(c, table);
            int stride = c.PaddedWide * 8, hMax = file.HMax, vMax = file.VMax;
            for (int y = 0; y < height; y++)
            {
                int row = y * c.V / vMax * stride, at = y * width * count + i;
                if (c.H == hMax) for (int x = 0; x < width; x++, at += count) output[at] = plane[row + x];
                else for (int x = 0; x < width; x++, at += count) output[at] = plane[row + x * c.H / hMax];
            }
        }
        if (IsLumaChroma(file, colorTransform)) ToRgb(output, count);
        return output;
    }

    private static int[]?[] QuantizationTables(List<byte[]> segments)
    {
        var tables = new int[]?[4];
        foreach (byte[] s in segments)
        {
            if (s[1] != 0xDB) continue;
            for (int i = 4; i < s.Length;)
            {
                int wide = s[i] >> 4, id = s[i] & 15;
                i++;
                if (wide > 1 || id > 3 || i + 64 * (wide + 1) > s.Length) throw new JpegException("A quantization table is malformed.");
                var table = new int[64];
                for (int k = 0; k < 64; k++, i += wide + 1) table[k] = wide == 0 ? s[i] : s[i] << 8 | s[i + 1];
                tables[id] = table;
            }
        }
        return tables;
    }

    /// <summary>Whether the first three components are Y, Cb and Cr: Adobe's segment says, then the filter, then what is usual.</summary>
    private static bool IsLumaChroma(JpegFile file, int? colorTransform)
    {
        int count = file.Components.Length;
        if (count < 3) return false;
        // The segment is FF EE, its length, "Adobe", a version, two flags of two bytes, and the transform.
        if (file.Kept.Find(s => s[1] == 0xEE && s.Length >= 16) is { } adobe) return adobe[15] != 0;
        if (colorTransform is { } said) return said != 0;
        return count == 3 && !(file.Components[0].Id == 'R' && file.Components[1].Id == 'G' && file.Components[2].Id == 'B');
    }

    private static void ToRgb(byte[] samples, int count)
    {
        for (int i = 0; i + 2 < samples.Length; i += count)
        {
            int y = samples[i] << 16, cb = samples[i + 1] - 128, cr = samples[i + 2] - 128;
            byte r = Clamp((y + 91881 * cr + 32768) >> 16), g = Clamp((y - 22554 * cb - 46802 * cr + 32768) >> 16), b = Clamp((y + 116130 * cb + 32768) >> 16);
            // With four components, the three are the complement of cyan, magenta and yellow.
            (samples[i], samples[i + 1], samples[i + 2]) = count == 4 ? ((byte)(255 - r), (byte)(255 - g), (byte)(255 - b)) : (r, g, b);
        }
    }

    private static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);

    private static byte[] Plane(JpegFile.Component c, int[] table)
    {
        int stride = c.PaddedWide * 8;
        var plane = new byte[stride * c.PaddedHigh * 8];
        Span<int> block = stackalloc int[64];
        for (int by = 0; by < c.PaddedHigh; by++)
            for (int bx = 0; bx < c.PaddedWide; bx++)
            {
                ReadOnlySpan<short> coded = c.Coefficients.AsSpan((by * c.PaddedWide + bx) * 64, 64);
                for (int k = 0; k < 64; k++) block[ZigZag[k]] = coded[k] * table[k];
                Inverse(block);
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++) plane[(by * 8 + y) * stride + bx * 8 + x] = Clamp(block[y * 8 + x] + 128);
            }
        return plane;
    }

    /// <summary>The inverse cosine transform by Loeffler, Ligtenberg and Moschytz's method, with 13 bits after the point.</summary>
    private static void Inverse(Span<int> b)
    {
        for (int i = 0; i < 8; i++) Pass(b, i, 8, 11);
        for (int i = 0; i < 64; i += 8) Pass(b, i, 1, 18);
    }

    private static void Pass(Span<int> b, int at, int step, int shift)
    {
        long d0 = b[at], d1 = b[at + step], d2 = b[at + 2 * step], d3 = b[at + 3 * step];
        long d4 = b[at + 4 * step], d5 = b[at + 5 * step], d6 = b[at + 6 * step], d7 = b[at + 7 * step];

        long z = (d2 + d6) * 4433, even2 = z - d6 * 15137, even3 = z + d2 * 6270;
        long even0 = (d0 + d4) << 13, even1 = (d0 - d4) << 13;
        long e0 = even0 + even3, e3 = even0 - even3, e1 = even1 + even2, e2 = even1 - even2;

        long z1 = (d7 + d1) * -7373, z2 = (d5 + d3) * -20995, z3 = d7 + d3, z4 = d5 + d1, z5 = (z3 + z4) * 9633;
        z3 = z3 * -16069 + z5;
        z4 = z4 * -3196 + z5;
        long o0 = d7 * 2446 + z1 + z3, o1 = d5 * 16819 + z2 + z4, o2 = d3 * 25172 + z2 + z3, o3 = d1 * 12299 + z1 + z4;

        long half = 1L << (shift - 1);
        b[at] = (int)((e0 + o3 + half) >> shift); b[at + 7 * step] = (int)((e0 - o3 + half) >> shift);
        b[at + step] = (int)((e1 + o2 + half) >> shift); b[at + 6 * step] = (int)((e1 - o2 + half) >> shift);
        b[at + 2 * step] = (int)((e2 + o1 + half) >> shift); b[at + 5 * step] = (int)((e2 - o1 + half) >> shift);
        b[at + 3 * step] = (int)((e3 + o0 + half) >> shift); b[at + 4 * step] = (int)((e3 - o0 + half) >> shift);
    }
}
