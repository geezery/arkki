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
    // A picture larger than this many coefficients is removed whole rather than decoded into memory.
    private const long MaxCoefficients = 64L << 20;

    private sealed class Component
    {
        public int Id, H, V, Quant, BlocksWide, BlocksHigh, PaddedWide, PaddedHigh;
        public short[] Coefficients = [];
    }

    private sealed record Scan(byte[] Header, int[] Components, int[] DcTables, int[] AcTables);

    public static byte[]? Blank(byte[] jpeg, int width, int height, List<(int C0, int R0, int C1, int R1)> ranges)
    {
        try { return BlankCore(jpeg, width, height, ranges); }
        catch (JpegException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private static byte[] BlankCore(byte[] jpeg, int width, int height, List<(int C0, int R0, int C1, int R1)> ranges)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) throw new JpegException("Not a JPEG file.");
        var kept = new List<byte[]>();   // DQT and Adobe segments, as they are
        byte[]? frame = null;
        Component[] components = [];
        int precision = 8, restart = 0, x = 0, y = 0, hMax = 1, vMax = 1;
        var dc = new JpegHuffmanTable?[4];
        var ac = new JpegHuffmanTable?[4];
        var scans = new List<Scan>();
        int p = 2;
        while (true)
        {
            while (p < jpeg.Length && jpeg[p] == 0xFF && p + 1 < jpeg.Length && jpeg[p + 1] == 0xFF) p++; // fill bytes
            if (p + 1 >= jpeg.Length || jpeg[p] != 0xFF) throw new JpegException("A marker is missing.");
            int marker = jpeg[p + 1];
            p += 2;
            if (marker == 0xD9) break;
            if (marker is >= 0xD0 and <= 0xD7) continue; // a restart after a scan's last interval: some encoders write one
            if (marker == 0x01) throw new JpegException("A marker stands outside a scan.");
            if (p + 1 >= jpeg.Length) throw new JpegException("A segment is cut short.");
            int length = jpeg[p] << 8 | jpeg[p + 1];
            if (length < 2 || p + length > jpeg.Length) throw new JpegException("A segment is cut short.");
            byte[] segment = jpeg[(p - 2)..(p + length)];
            ReadOnlySpan<byte> body = jpeg.AsSpan(p + 2, length - 2);
            p += length;
            switch (marker)
            {
                case 0xDB: kept.Add(segment); break;
                case 0xEE when body.StartsWith("Adobe"u8): kept.Add(segment); break;
                case >= 0xE0 and <= 0xEF or 0xFE: break; // application data and comments: thumbnails and words
                case 0xDD:
                    if (body.Length < 2) throw new JpegException("A restart interval is cut short.");
                    restart = body[0] << 8 | body[1];
                    break;
                case 0xC4: ReadTables(body, dc, ac); break;
                case 0xC0 or 0xC1:
                    if (frame is not null) throw new JpegException("A file has two frames.");
                    frame = segment;
                    (components, precision, x, y) = ReadFrame(body);
                    hMax = components.Max(c => c.H);
                    vMax = components.Max(c => c.V);
                    Size(components, x, y, hMax, vMax);
                    break;
                case 0xDA:
                {
                    if (frame is null) throw new JpegException("A scan comes before its frame.");
                    Scan scan = ReadScan(segment, body, components);
                    scans.Add(scan);
                    var reader = new JpegBitReader(jpeg, p);
                    Decode(reader, scan, components, dc, ac, restart, x, y, hMax, vMax);
                    p = reader.End();
                    break;
                }
                default:
                    throw new JpegException($"A JPEG of a coding Arkki cannot blank (marker {marker:X2}).");
            }
        }
        if (frame is null || scans.Count == 0) throw new JpegException("A JPEG has no picture.");
        if (x != width || y != height) throw new JpegException("A JPEG's size is not the image's.");
        if (precision is not (8 or 12)) throw new JpegException("A JPEG's precision is not 8 or 12 bits.");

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
        foreach (byte[] s in kept) output.Write(s);
        output.Write(frame);
        if (restart > 0) output.Write([0xFF, 0xDD, 0, 4, (byte)(restart >> 8), (byte)restart]);
        foreach (Scan scan in scans) Encode(output, scan, components, restart, x, y, hMax, vMax);
        output.Write([0xFF, 0xD9]);
        return output.ToArray();
    }

    private static (Component[], int, int, int) ReadFrame(ReadOnlySpan<byte> b)
    {
        if (b.Length < 6) throw new JpegException("A frame header is cut short.");
        int precision = b[0], y = b[1] << 8 | b[2], x = b[3] << 8 | b[4], count = b[5];
        if (y == 0 || x == 0) throw new JpegException("A JPEG whose height comes after its scan is not blanked.");
        if (count is < 1 or > 4 || b.Length < 6 + 3 * count) throw new JpegException("A frame header is malformed.");
        var components = new Component[count];
        for (int i = 0; i < count; i++)
        {
            int h = b[7 + 3 * i] >> 4, v = b[7 + 3 * i] & 15;
            if (h is < 1 or > 4 || v is < 1 or > 4) throw new JpegException("A component's sampling factors are out of range.");
            components[i] = new Component { Id = b[6 + 3 * i], H = h, V = v, Quant = b[8 + 3 * i] };
        }
        return (components, precision, x, y);
    }

    private static void Size(Component[] components, int x, int y, int hMax, int vMax)
    {
        int mcusWide = (x + 8 * hMax - 1) / (8 * hMax), mcusHigh = (y + 8 * vMax - 1) / (8 * vMax);
        long total = 0;
        foreach (Component c in components)
        {
            int samplesWide = (x * c.H + hMax - 1) / hMax, samplesHigh = (y * c.V + vMax - 1) / vMax;
            c.BlocksWide = (samplesWide + 7) / 8;
            c.BlocksHigh = (samplesHigh + 7) / 8;
            c.PaddedWide = mcusWide * c.H;
            c.PaddedHigh = mcusHigh * c.V;
            total += (long)c.PaddedWide * c.PaddedHigh * 64;
        }
        if (total > MaxCoefficients) throw new JpegException("A JPEG is too large to blank.");
        foreach (Component c in components) c.Coefficients = new short[c.PaddedWide * c.PaddedHigh * 64];
    }

    private static void ReadTables(ReadOnlySpan<byte> b, JpegHuffmanTable?[] dc, JpegHuffmanTable?[] ac)
    {
        int i = 0;
        while (i < b.Length)
        {
            if (i + 17 > b.Length) throw new JpegException("A Huffman table is cut short.");
            int kind = b[i] >> 4, id = b[i] & 15;
            if (kind > 1 || id > 3) throw new JpegException("A Huffman table's class or place is out of range.");
            byte[] counts = b.Slice(i + 1, 16).ToArray();
            int total = counts.Sum(c => c);
            if (i + 17 + total > b.Length) throw new JpegException("A Huffman table is cut short.");
            var table = new JpegHuffmanTable(counts, b.Slice(i + 17, total).ToArray());
            (kind == 0 ? dc : ac)[id] = table;
            i += 17 + total;
        }
    }

    private static Scan ReadScan(byte[] segment, ReadOnlySpan<byte> b, Component[] components)
    {
        if (b.Length < 1) throw new JpegException("A scan header is cut short.");
        int count = b[0];
        if (count is < 1 or > 4 || b.Length != 4 + 2 * count) throw new JpegException("A scan header is malformed.");
        if (b[1 + 2 * count] != 0 || b[2 + 2 * count] != 63 || b[3 + 2 * count] != 0)
            throw new JpegException("A scan is not sequential.");
        var index = new int[count];
        var dcIds = new int[count];
        var acIds = new int[count];
        for (int i = 0; i < count; i++)
        {
            int id = b[1 + 2 * i];
            index[i] = Array.FindIndex(components, c => c.Id == id);
            if (index[i] < 0 || Array.IndexOf(index, index[i]) != i) throw new JpegException("A scan names a component the frame has not, or one twice.");
            dcIds[i] = b[2 + 2 * i] >> 4;
            acIds[i] = b[2 + 2 * i] & 15;
            if (dcIds[i] > 3 || acIds[i] > 3) throw new JpegException("A scan names a Huffman table out of range.");
        }
        if (count > 1 && index.Sum(i => components[i].H * components[i].V) > 10) throw new JpegException("A scan's blocks per unit are too many.");
        return new Scan(segment, index, dcIds, acIds);
    }

    /// <summary>The blocks of a scan in their coded order: units of all its components, or one component's blocks alone.</summary>
    private static IEnumerable<(int Slot, Component C, int Bx, int By, bool UnitStart, bool UnitEnd)> Order(Scan scan, Component[] components, int x, int y, int hMax, int vMax)
    {
        if (scan.Components.Length == 1)
        {
            Component c = components[scan.Components[0]];
            for (int by = 0; by < c.BlocksHigh; by++)
                for (int bx = 0; bx < c.BlocksWide; bx++) yield return (0, c, bx, by, true, true);
            yield break;
        }
        int mcusWide = (x + 8 * hMax - 1) / (8 * hMax), mcusHigh = (y + 8 * vMax - 1) / (8 * vMax);
        for (int my = 0; my < mcusHigh; my++)
            for (int mx = 0; mx < mcusWide; mx++)
                for (int s = 0; s < scan.Components.Length; s++)
                {
                    Component c = components[scan.Components[s]];
                    for (int v = 0; v < c.V; v++)
                        for (int h = 0; h < c.H; h++)
                            yield return (s, c, mx * c.H + h, my * c.V + v, s == 0 && v == 0 && h == 0,
                                s == scan.Components.Length - 1 && v == c.V - 1 && h == c.H - 1);
                }
    }

    private static void Decode(JpegBitReader bits, Scan scan, Component[] components, JpegHuffmanTable?[] dc, JpegHuffmanTable?[] ac,
        int restart, int x, int y, int hMax, int vMax)
    {
        var predictors = new int[scan.Components.Length];
        int units = 0, marker = 0;
        foreach (var (slot, c, bx, by, unitStart, unitEnd) in Order(scan, components, x, y, hMax, vMax))
        {
            if (restart > 0 && unitStart && units > 0 && units % restart == 0)
            {
                bits.Restart(marker);
                marker = (marker + 1) & 7;
                Array.Clear(predictors);
                units = 0;
            }
            JpegHuffmanTable dcTable = dc[scan.DcTables[slot]] ?? throw new JpegException("A scan uses a Huffman table never given.");
            JpegHuffmanTable acTable = ac[scan.AcTables[slot]] ?? throw new JpegException("A scan uses a Huffman table never given.");
            Span<short> block = c.Coefficients.AsSpan((by * c.PaddedWide + bx) * 64, 64);
            int size = dcTable.Decode(bits);
            if (size > 15) throw new JpegException("A DC difference is too large.");
            predictors[slot] += Extend(bits.Bits(size), size);
            block[0] = Short(predictors[slot]);
            for (int k = 1; k < 64;)
            {
                int rs = acTable.Decode(bits);
                int run = rs >> 4, s = rs & 15;
                if (s == 0)
                {
                    if (run != 15) break;
                    k += 16;
                    continue;
                }
                k += run;
                if (k > 63) throw new JpegException("A block has more than 64 coefficients.");
                block[k++] = Short(Extend(bits.Bits(s), s));
            }
            if (unitEnd) units++;
        }
    }

    private static short Short(int v) => v is >= short.MinValue and <= short.MaxValue ? (short)v : throw new JpegException("A coefficient is out of range.");

    private static int Extend(int v, int size) => size == 0 ? 0 : v < 1 << (size - 1) ? v - (1 << size) + 1 : v;

    private static int Category(int v)
    {
        int a = Math.Abs(v), n = 0;
        while (a > 0) { n++; a >>= 1; }
        return n;
    }

    private static void Encode(MemoryStream output, Scan scan, Component[] components, int restart, int x, int y, int hMax, int vMax)
    {
        // Two passes: count the symbols, make optimal tables for them, then write.
        int n = scan.Components.Length;
        var dcFreq = new long[4][];
        var acFreq = new long[4][];
        for (int i = 0; i < 4; i++) { dcFreq[i] = new long[256]; acFreq[i] = new long[256]; }
        Walk(scan, components, restart, x, y, hMax, vMax, (slot, symbol, isDc, _, _) => (isDc ? dcFreq : acFreq)[isDc ? scan.DcTables[slot] : scan.AcTables[slot]][symbol]++, null);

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
        Walk(scan, components, restart, x, y, hMax, vMax, (slot, symbol, isDc, extra, extraBits) =>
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
    private static void Walk(Scan scan, Component[] components, int restart, int x, int y, int hMax, int vMax,
        Action<int, int, bool, int, int> symbol, JpegBitWriter? writer)
    {
        var predictors = new int[scan.Components.Length];
        int units = 0, marker = 0;
        foreach (var (slot, c, bx, by, unitStart, unitEnd) in Order(scan, components, x, y, hMax, vMax))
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
