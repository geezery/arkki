using Arkki.Pdf.Barcodes;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Data Matrix ECC 200: the standard's worked example, the sizes, the finder edges and GS1 data.</summary>
internal static class DataMatrixTests
{
    public static void Run()
    {
        // ISO/IEC 16022's worked example: "123456" is three digit pairs and five Reed-Solomon codewords in 10 × 10.
        Equal("data matrix worked example", "142 164 186 114 25 5 88 102", string.Join(' ', new DataMatrix().Codewords("123456")));
        BarcodeMatrix example = new DataMatrix().Encode("123456");
        // The symbol as zxing-cpp reads it back, kept here so that a change to the placement shows.
        string[] expected =
        [
            "1010101010",
            "1100101101",
            "1100000100",
            "1100011101",
            "1100001000",
            "1000001111",
            "1110110000",
            "1111011001",
            "1001110100",
            "1111111111",
        ];
        Equal("data matrix worked example symbol", string.Join('\n', expected), string.Join('\n', Enumerable.Range(0, example.Rows).Select(y => Row(example, y))));
        Equal("data matrix quiet zone", 1, example.QuietZone);

        // One pad is plain; the next is scrambled by its position (149 × 3 mod 253 + 1 + 129 − 254 = 70).
        Equal("data matrix padding", "66 129 70", string.Join(' ', new DataMatrix().Codewords("A")[..3]));
        Equal("data matrix shifts Latin-1", "235 106", string.Join(' ', new DataMatrix().Codewords("é")[..2]));
        Equal("data matrix keeps an odd digit apart", "142 52", string.Join(' ', new DataMatrix().Codewords("123")[..2]));

        // Every square size by its data capacity: full, and one codeword over, which takes the next size.
        (int Modules, int Data)[] sizes =
        [
            (10, 3), (12, 5), (14, 8), (16, 12), (18, 18), (20, 22), (22, 30), (24, 36), (26, 44), (32, 62), (36, 86), (40, 114),
            (44, 144), (48, 174), (52, 204), (64, 280), (72, 368), (80, 456), (88, 576), (96, 696), (104, 816), (120, 1050),
            (132, 1304), (144, 1558),
        ];
        int[] ec = [5, 7, 10, 12, 14, 18, 20, 24, 28, 36, 42, 48, 56, 68, 84, 112, 144, 192, 224, 272, 336, 408, 496, 620];
        for (int i = 0; i < sizes.Length; i++)
        {
            (int modules, int data) = sizes[i];
            BarcodeMatrix full = new DataMatrix().Encode(new string('A', data));
            Equal($"data matrix {modules}: size for {data} codewords", modules, full.Columns);
            Equal($"data matrix {modules}: is square", modules, full.Rows);
            Equal($"data matrix {modules}: codewords", data + ec[i], new DataMatrix().Codewords(new string('A', data)).Length);
            Check($"data matrix {modules}: finder edges", HasFinderEdges(full));
            if (i + 1 < sizes.Length)
                Equal($"data matrix {modules}: one more takes the next size", sizes[i + 1].Modules, new DataMatrix().Encode(new string('A', data + 1)).Columns);
        }
        Equal("data matrix holds twice as many digits", 144, new DataMatrix().Encode(new string('7', 3116)).Columns);
        Throws<ArgumentException>("data matrix rejects text that does not fit", () => new DataMatrix().Encode(new string('A', 1559)));
        Throws<ArgumentException>("data matrix rejects an empty text", () => new DataMatrix().Encode(""));
        Throws<ArgumentException>("data matrix rejects characters outside Latin-1", () => new DataMatrix().Encode("5 €"));
        Throws<ArgumentNullException>("data matrix rejects null", () => new DataMatrix().Encode(null!));

        // Any Latin-1 text encodes into the size its codewords need, with the finder edges in place.
        var random = new Random(16022);
        int failures = 0;
        for (int i = 0; i < 300; i++)
        {
            var chars = new char[1 + random.Next(i < 250 ? 100 : 700)];
            for (int k = 0; k < chars.Length; k++) chars[k] = random.Next(3) == 0 ? (char)('0' + random.Next(10)) : (char)random.Next(256);
            BarcodeMatrix m = new DataMatrix().Encode(new string(chars));
            int length = new DataMatrix().Codewords(new string(chars)).Length;
            int index = Array.FindIndex(sizes, s => s.Modules == m.Columns);
            if (index < 0 || length != sizes[index].Data + ec[index] || !HasFinderEdges(m)) failures++;
        }
        Equal("data matrix random texts that fail", 0, failures);

        // GS1: FNC1 first; the fixed-length (01) and (17) run on, the variable (10) ends with FNC1 unless it is last.
        var gs1 = new DataMatrix { Gs1 = true };
        Equal("gs1 data matrix codewords", "232 131 139 180 190 130 143 173 182 140 66 50 67 51 232 147 157 142 161",
            string.Join(' ', gs1.Codewords("(01)09506000134352(10)A1B2(17)271231")[..19]));
        Equal("gs1 data matrix: no separator at the end", "232 131 139 180 190 130 143 173 182 147 157 142 161 140 66 50 67 51",
            string.Join(' ', gs1.Codewords("(01)09506000134352(17)271231(10)A1B2")[..18]));
        Equal("gs1 data matrix: a parenthesis that opens no identifier is data", "232 140 66 41 50 42 67",
            string.Join(' ', gs1.Codewords("(10)A(1)B")[..7]));
        Throws<ArgumentException>("gs1 data matrix needs an identifier first", () => gs1.Encode("0109506000134352"));
        Throws<ArgumentException>("gs1 data matrix checks a fixed length", () => gs1.Encode("(01)0950600013435"));
        Throws<ArgumentException>("gs1 data matrix rejects an empty value", () => gs1.Encode("(10)(17)271231"));
        Throws<ArgumentException>("gs1 data matrix rejects a space", () => gs1.Encode("(10)A B"));
        Throws<ArgumentException>("gs1 data matrix rejects an empty text", () => gs1.Encode(""));
        Check("plain data matrix takes parentheses as text", new DataMatrix().Codewords("(10)A")[0] == '(' + 1);
    }

    /// <summary>Every data region has a solid left and bottom edge and alternating top and right edges.</summary>
    private static bool HasFinderEdges(BarcodeMatrix m)
    {
        int regions = m.Columns switch { <= 26 => 1, <= 52 => 2, <= 104 => 4, _ => 6 };
        int size = m.Columns / regions;
        for (int ry = 0; ry < regions; ry++)
            for (int rx = 0; rx < regions; rx++)
                for (int i = 0; i < size; i++)
                {
                    int x0 = rx * size, y0 = ry * size;
                    if (!m[x0, y0 + i] || !m[x0 + i, y0 + size - 1]) return false;
                    if (m[x0 + i, y0] != (i % 2 == 0) || m[x0 + size - 1, y0 + i] != (i % 2 == 1)) return false;
                }
        return true;
    }

    private static string Row(BarcodeMatrix m, int y)
    {
        var chars = new char[m.Columns];
        for (int x = 0; x < m.Columns; x++) chars[x] = m[x, y] ? '1' : '0';
        return new string(chars);
    }
}
