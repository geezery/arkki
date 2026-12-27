using static Arkki.Pdf.JpegFile;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Sets the 8×8 blocks an area touches flat in a sequential Huffman JPEG (ITU-T T.81 baseline and extended
/// sequential), and codes the scans again. The coefficients of every other block are kept exactly, so the pixels
/// outside the touched blocks decode as before. A flat block has every coefficient zero, mid grey: not even the
/// block's average stays. Application segments and comments are dropped, because an EXIF or JFIF thumbnail shows the
/// picture as it was; only Adobe's segment, which says how the colours are coded, is kept.
/// <para>Progressive, lossless, hierarchical and arithmetic-coded files, and any file that cannot be read exactly
/// (a broken table, a scan cut short, restart markers out of order), give null: the image is removed whole.</para>
/// </summary>
internal static class JpegBlanker
{
    public static byte[]? Blank(byte[] jpeg, int width, int height, List<(int C0, int R0, int C1, int R1)> ranges)
    {
        try { return BlankCore(jpeg, width, height, ranges); }
        catch (JpegException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private static byte[] BlankCore(byte[] jpeg, int width, int height, List<(int C0, int R0, int C1, int R1)> ranges)
    {
        JpegFile file = JpegFile.Read(jpeg);
        var (components, x, y, restart, hMax, vMax) = (file.Components, file.Width, file.Height, file.Restart, file.HMax, file.VMax);
        if (x != width || y != height) throw new JpegException("A JPEG's size is not the image's.");

        foreach (var (c0, r0, c1, r1) in ranges)
            foreach (Component c in components)
            {
                // A component sampled at a lower rate covers more pixels with each block.
                int bx0 = c0 * c.H / hMax / 8, bx1 = c1 * c.H / hMax / 8, by0 = r0 * c.V / vMax / 8, by1 = r1 * c.V / vMax / 8;
                for (int by = by0; by <= by1 && by < c.PaddedHigh; by++)
                    for (int bx = bx0; bx <= bx1 && bx < c.PaddedWide; bx++)
                        Array.Clear(c.Coefficients, (by * c.PaddedWide + bx) * 64, 64);
            }

        var output = new MemoryStream(jpeg.Length);
        output.Write([0xFF, 0xD8]);
        foreach (byte[] s in file.Kept) output.Write(s);
        output.Write(file.Frame);
        if (restart > 0) output.Write([0xFF, 0xDD, 0, 4, (byte)(restart >> 8), (byte)restart]);
        foreach (Scan scan in file.Scans) Encode(output, scan, components, restart, x, y);
        output.Write([0xFF, 0xD9]);
        return output.ToArray();
    }

    private static int Category(int v)
    {
        int a = Math.Abs(v), n = 0;
        while (a > 0) { n++; a >>= 1; }
        return n;
    }

    private static void Encode(MemoryStream output, Scan scan, Component[] components, int restart, int x, int y)
    {
        // Two passes: count the symbols, make optimal tables for them, then write.
        int n = scan.Components.Length;
        var dcFreq = new long[4][];
        var acFreq = new long[4][];
        for (int i = 0; i < 4; i++) { dcFreq[i] = new long[256]; acFreq[i] = new long[256]; }
        Walk(scan, components, restart, x, y, (slot, symbol, isDc, _, _) => (isDc ? dcFreq : acFreq)[isDc ? scan.DcTables[slot] : scan.AcTables[slot]][symbol]++, null);

        var dcTables = new JpegHuffmanTable?[4];
        var acTables = new JpegHuffmanTable?[4];
        var segment = new MemoryStream();
        for (int slot = 0; slot < n; slot++)
        {
            int d = scan.DcTables[slot], a = scan.AcTables[slot];
            if (dcTables[d] is null) { dcTables[d] = JpegHuffmanTable.Optimal(dcFreq[d]); TableSegment(segment, 0, d, dcTables[d]!); }
            if (acTables[a] is null) { acTables[a] = JpegHuffmanTable.Optimal(acFreq[a]); TableSegment(segment, 1, a, acTables[a]!); }
        }
        output.Write(segment.ToArray());
        output.Write(scan.Header);
        var dcCodes = dcTables.Select(t => t?.Encoder()).ToArray();
        var acCodes = acTables.Select(t => t?.Encoder()).ToArray();
        var writer = new JpegBitWriter(output);
        Walk(scan, components, restart, x, y, (slot, symbol, isDc, extra, extraBits) =>
        {
            var (codes, lengths) = (isDc ? dcCodes[scan.DcTables[slot]] : acCodes[scan.AcTables[slot]])!.Value;
            writer.Write(codes[symbol], lengths[symbol]);
            if (extraBits > 0) writer.Write(extra, extraBits);
        }, writer);
        writer.Pad();
    }

    private static void TableSegment(MemoryStream output, int kind, int id, JpegHuffmanTable table)
    {
        int length = 2 + 1 + 16 + table.Symbols.Length;
        output.Write([0xFF, 0xC4, (byte)(length >> 8), (byte)length, (byte)(kind << 4 | id)]);
        output.Write(table.Counts);
        output.Write(table.Symbols);
    }

    /// <summary>Goes through a scan's symbols in coded order; a restart marker is written where the old file had one.</summary>
    private static void Walk(Scan scan, Component[] components, int restart, int x, int y,
        Action<int, int, bool, int, int> symbol, JpegBitWriter? writer)
    {
        var predictors = new int[scan.Components.Length];
        int units = 0, marker = 0;
        foreach (var (slot, c, bx, by, unitStart, unitEnd) in JpegFile.Order(scan, components, x, y))
        {
            if (restart > 0 && unitStart && units > 0 && units % restart == 0)
            {
                writer?.Marker(0xD0 + marker);
                marker = (marker + 1) & 7;
                Array.Clear(predictors);
                units = 0;
            }
            ReadOnlySpan<short> block = c.Coefficients.AsSpan((by * c.PaddedWide + bx) * 64, 64);
            int diff = block[0] - predictors[slot];
            predictors[slot] = block[0];
            int size = Category(diff);
            if (size > 15) throw new JpegException("A difference is too large to code.");
            symbol(slot, size, true, diff < 0 ? diff + (1 << size) - 1 : diff, size);
            int zeros = 0;
            for (int k = 1; k < 64; k++)
            {
                int v = block[k];
                if (v == 0) { zeros++; continue; }
                while (zeros > 15) { symbol(slot, 0xF0, false, 0, 0); zeros -= 16; }
                int s = Category(v);
                if (s > 15) throw new JpegException("A coefficient is too large to code.");
                symbol(slot, zeros << 4 | s, false, v < 0 ? v + (1 << s) - 1 : v, s);
                zeros = 0;
            }
            if (zeros > 0) symbol(slot, 0x00, false, 0, 0);
            if (unitEnd) units++;
        }
    }
}
