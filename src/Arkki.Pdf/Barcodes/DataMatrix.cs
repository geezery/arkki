namespace Arkki.Pdf.Barcodes;

/// <summary>
/// Data Matrix encoder (ISO/IEC 16022, ECC 200). The smallest square symbol that holds the text is
/// used, from 10 × 10 to 144 × 144 modules. The text may hold ISO 8859-1 (Latin-1) characters;
/// pairs of digits take half the room of other characters.
/// </summary>
public sealed class DataMatrix : IBarcodeSymbology
{
    // Codewords of the ASCII encodation: a pad, a pair of digits (130 + the pair's value), FNC1 and
    // the shift that puts the next codeword in the upper half of Latin-1.
    private const int Pad = 129, DigitPair = 130, Fnc1 = 232, UpperShift = 235;

    /// <summary>A square symbol size: modules on a side, data regions on a side, data and error correction codewords, blocks.</summary>
    private readonly record struct Size(int Modules, int Regions, int Data, int Ec, int Blocks);

    private static readonly Size[] Sizes =
    [
        new(10, 1, 3, 5, 1), new(12, 1, 5, 7, 1), new(14, 1, 8, 10, 1), new(16, 1, 12, 12, 1),
        new(18, 1, 18, 14, 1), new(20, 1, 22, 18, 1), new(22, 1, 30, 20, 1), new(24, 1, 36, 24, 1),
        new(26, 1, 44, 28, 1), new(32, 2, 62, 36, 1), new(36, 2, 86, 42, 1), new(40, 2, 114, 48, 1),
        new(44, 2, 144, 56, 1), new(48, 2, 174, 68, 1), new(52, 2, 204, 84, 2), new(64, 4, 280, 112, 2),
        new(72, 4, 368, 144, 4), new(80, 4, 456, 192, 4), new(88, 4, 576, 224, 4), new(96, 4, 696, 272, 4),
        new(104, 4, 816, 336, 6), new(120, 6, 1050, 408, 6), new(132, 6, 1304, 496, 8), new(144, 6, 1558, 620, 10),
    ];

    /// <summary>
    /// Encodes GS1 data (GS1 DataMatrix), as on a pharmacy pack or a part label. The text is then a
    /// GS1 element string with each application identifier in parentheses, such as
    /// <c>(01)09506000134352(17)271231(10)A1B2</c>. The parentheses are not encoded; the symbol
    /// starts with FNC1, and an element whose length its identifier does not fix ends with FNC1.
    /// </summary>
    public bool Gs1 { get; init; }

    /// <inheritdoc />
    public BarcodeMatrix Encode(string text)
    {
        byte[] codewords = Codewords(text, out Size size);
        return Build(size, codewords);
    }

    /// <summary>The symbol's codewords in the order they are placed: data, padding, error correction.</summary>
    internal byte[] Codewords(string text) => Codewords(text, out _);

    private byte[] Codewords(string text, out Size size)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<byte> data = Encodation(Gs1 ? Gs1ElementString.Parse(text, nameof(text)) : text);

        size = default;
        foreach (Size s in Sizes)
            if (s.Data >= data.Count) { size = s; break; }
        if (size.Modules == 0)
            throw new ArgumentException($"Text is too long for a Data Matrix: it needs {data.Count} codewords and the largest symbol holds {Sizes[^1].Data}.", nameof(text));

        // The first pad is plain; the rest are scrambled by their position so that a run of pads
        // does not print as a regular pattern (the standard's 253-state randomising).
        if (data.Count < size.Data) data.Add(Pad);
        while (data.Count < size.Data)
        {
            int scrambled = Pad + (149 * (data.Count + 1) % 253 + 1);
            data.Add((byte)(scrambled > 254 ? scrambled - 254 : scrambled));
        }

        return AddErrorCorrection(data, size);
    }

    /// <summary>The ASCII encodation: digit pairs, ASCII characters, shifted Latin-1 characters and, in GS1 data, FNC1.</summary>
    private List<byte> Encodation(string text)
    {
        if (text.Length == 0) throw new ArgumentException("Nothing to encode.", nameof(text));
        var codewords = new List<byte>(text.Length + 1);
        if (Gs1) codewords.Add(Fnc1);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (Gs1 && c == Gs1ElementString.Separator) codewords.Add(Fnc1);
            else if (char.IsAsciiDigit(c) && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]))
                codewords.Add((byte)(DigitPair + (c - '0') * 10 + (text[++i] - '0')));
            else if (c < 128) codewords.Add((byte)(c + 1));
            else if (c < 256)
            {
                codewords.Add(UpperShift);
                codewords.Add((byte)(c - 127));
            }
            else throw new ArgumentException($"Data Matrix holds ISO 8859-1 (Latin-1) characters; '{c}' is not one.", nameof(text));
        }
        return codewords;
    }

    /// <summary>
    /// Appends the Reed-Solomon codewords. With several blocks the data codewords are dealt out to
    /// the blocks in turn, and each block's error correction codewords are stored in turn as well.
    /// </summary>
    private static byte[] AddErrorCorrection(List<byte> data, Size size)
    {
        int blocks = size.Blocks, ecPerBlock = size.Ec / blocks;
        byte[] generator = ReedSolomon.Generator(ecPerBlock);
        var result = new byte[size.Data + size.Ec];
        data.CopyTo(result);
        var block = new List<byte>(size.Data / blocks + 1);
        for (int b = 0; b < blocks; b++)
        {
            block.Clear();
            for (int i = b; i < size.Data; i += blocks) block.Add(data[i]);
            byte[] ec = ReedSolomon.Remainder(block, generator);
            for (int j = 0; j < ecPerBlock; j++) result[size.Data + j * blocks + b] = ec[j];
        }
        return result;
    }

    /// <summary>Places the codewords in the data regions and draws each region's finder and timing edges.</summary>
    private static BarcodeMatrix Build(Size size, byte[] codewords)
    {
        int regionOuter = size.Modules / size.Regions, region = regionOuter - 2;
        int mapping = region * size.Regions;
        bool[,] bits = new Placement(mapping, mapping, codewords).Place();

        var m = new BarcodeMatrix(size.Modules, size.Modules, quietZone: 1);
        for (int y = 0; y < size.Modules; y++)
            for (int x = 0; x < size.Modules; x++)
            {
                int rx = x % regionOuter, ry = y % regionOuter;
                // The left and bottom edges are solid: the "L" a scanner finds the symbol by.
                // The top and right edges alternate and give the module size.
                if (rx == 0 || ry == regionOuter - 1) m[x, y] = true;
                else if (ry == 0) m[x, y] = rx % 2 == 0;
                else if (rx == regionOuter - 1) m[x, y] = ry % 2 == 1;
                else m[x, y] = bits[y - 1 - 2 * (y / regionOuter), x - 1 - 2 * (x / regionOuter)];
            }
        return m;
    }

    /// <summary>
    /// The standard's module placement (ISO/IEC 16022 annex F): each codeword's eight modules form an
    /// L-shaped "utah" laid along diagonals, wrapping at the edges, with four special shapes in the
    /// corners.
    /// </summary>
    private sealed class Placement(int rows, int columns, byte[] codewords)
    {
        private readonly bool[,] _dark = new bool[rows, columns];
        private readonly bool[,] _set = new bool[rows, columns];

        public bool[,] Place()
        {
            int chr = 0, row = 4, col = 0;
            do
            {
                if (row == rows && col == 0) Corner1(chr++);
                if (row == rows - 2 && col == 0 && columns % 4 != 0) Corner2(chr++);
                if (row == rows - 2 && col == 0 && columns % 8 == 4) Corner3(chr++);
                if (row == rows + 4 && col == 2 && columns % 8 == 0) Corner4(chr++);
                do
                {
                    if (row < rows && col >= 0 && !_set[row, col]) Utah(row, col, chr++);
                    row -= 2; col += 2;
                }
                while (row >= 0 && col < columns);
                row += 1; col += 3;
                do
                {
                    if (row >= 0 && col < columns && !_set[row, col]) Utah(row, col, chr++);
                    row += 2; col -= 2;
                }
                while (row < rows && col >= 0);
                row += 3; col += 1;
            }
            while (row < rows || col < columns);

            // Sizes whose last corner no codeword reaches get a fixed pattern there.
            if (!_set[rows - 1, columns - 1]) _dark[rows - 1, columns - 1] = _dark[rows - 2, columns - 2] = true;
            return _dark;
        }

        /// <summary>Sets one module to bit <paramref name="bit"/> (1 is the highest) of a codeword, wrapping around the edges.</summary>
        private void Module(int row, int col, int chr, int bit)
        {
            if (row < 0) { row += rows; col += 4 - (rows + 4) % 8; }
            if (col < 0) { col += columns; row += 4 - (columns + 4) % 8; }
            _dark[row, col] = (codewords[chr] >> (8 - bit) & 1) != 0;
            _set[row, col] = true;
        }

        private void Utah(int row, int col, int chr)
        {
            Module(row - 2, col - 2, chr, 1);
            Module(row - 2, col - 1, chr, 2);
            Module(row - 1, col - 2, chr, 3);
            Module(row - 1, col - 1, chr, 4);
            Module(row - 1, col, chr, 5);
            Module(row, col - 2, chr, 6);
            Module(row, col - 1, chr, 7);
            Module(row, col, chr, 8);
        }

        private void Corner1(int chr)
        {
            Module(rows - 1, 0, chr, 1);
            Module(rows - 1, 1, chr, 2);
            Module(rows - 1, 2, chr, 3);
            Module(0, columns - 2, chr, 4);
            Module(0, columns - 1, chr, 5);
            Module(1, columns - 1, chr, 6);
            Module(2, columns - 1, chr, 7);
            Module(3, columns - 1, chr, 8);
        }

        private void Corner2(int chr)
        {
            Module(rows - 3, 0, chr, 1);
            Module(rows - 2, 0, chr, 2);
            Module(rows - 1, 0, chr, 3);
            Module(0, columns - 4, chr, 4);
            Module(0, columns - 3, chr, 5);
            Module(0, columns - 2, chr, 6);
            Module(0, columns - 1, chr, 7);
            Module(1, columns - 1, chr, 8);
        }

        private void Corner3(int chr)
        {
            Module(rows - 3, 0, chr, 1);
            Module(rows - 2, 0, chr, 2);
            Module(rows - 1, 0, chr, 3);
            Module(0, columns - 2, chr, 4);
            Module(0, columns - 1, chr, 5);
            Module(1, columns - 1, chr, 6);
            Module(2, columns - 1, chr, 7);
            Module(3, columns - 1, chr, 8);
        }

        private void Corner4(int chr)
        {
            Module(rows - 1, 0, chr, 1);
            Module(rows - 1, columns - 1, chr, 2);
            Module(0, columns - 3, chr, 3);
            Module(0, columns - 2, chr, 4);
            Module(0, columns - 1, chr, 5);
            Module(1, columns - 3, chr, 6);
            Module(1, columns - 2, chr, 7);
            Module(1, columns - 1, chr, 8);
        }
    }

    /// <summary>Reed-Solomon over GF(256) with the field polynomial x⁸+x⁵+x³+x²+1 and roots α¹ … αⁿ, as ECC 200 defines it.</summary>
    private static class ReedSolomon
    {
        private static int Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x12D);
                z ^= (y >> i & 1) * x;
            }
            return z;
        }

        /// <summary>The generator polynomial's coefficients from the highest power down, the leading 1 left out.</summary>
        public static byte[] Generator(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 2;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = (byte)Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 2);
            }
            return result;
        }

        public static byte[] Remainder(List<byte> data, byte[] generator)
        {
            var result = new byte[generator.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[^1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= (byte)Multiply(generator[i], factor);
            }
            return result;
        }
    }
}
