using Arkki.Pdf.Barcodes;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>PDF417: the standard's worked examples, the three compaction modes, and the symbol's shape.</summary>
internal static class Pdf417Tests
{
    public static void Run()
    {
        // ISO/IEC 15438's worked example: "PDF417" at error correction level 1 is the length 5, four text
        // codewords and the Reed-Solomon codewords 452 327 657 619.
        Equal("pdf417 worked example", "5 453 178 121 239 452 327 657 619", Codewords(new Pdf417 { ErrorCorrectionLevel = 1, Columns = 3 }, "PDF417"));
        // The standard's numeric example: 000213298174000 is 1 624 434 632 282 200 in base 900, after the latch 902.
        Equal("pdf417 numeric example", "902 1 624 434 632 282 200", Codewords(new Pdf417(), "000213298174000", skip: 1, take: 7));
        // The standard's byte example: the six bytes of "alcool" are 163 238 432 766 244.
        var bytes = new List<int>();
        Pdf417.Bytes("alcool", bytes);
        Equal("pdf417 byte example", "163 238 432 766 244", string.Join(' ', bytes));

        // Text sub-modes: A, latch to lower, b c, latch to mixed, 1; a shifted punctuation mark; a latch for two of them.
        Equal("pdf417 text sub-modes", $"{0 * 30 + 27} {1 * 30 + 2} {28 * 30 + 1}", Codewords(new Pdf417(), "Abc1", skip: 1, take: 3));
        Equal("pdf417 punctuation shift", $"{0 * 30 + 29} {10 * 30 + 1}", Codewords(new Pdf417(), "A!B", skip: 1, take: 2));
        Equal("pdf417 punctuation latch", $"{28 * 30 + 1} {25 * 30 + 10} {25 * 30 + 29}", Codewords(new Pdf417(), "1!?", skip: 1, take: 3));
        // One byte among text is shifted in with 913 and the text goes on in lower case without a latch.
        Equal("pdf417 byte shift", $"{27 * 30 + 0} 913 233 {1 * 30 + 29}", Codewords(new Pdf417(), "aéb", skip: 1, take: 4));
        // Six bytes take the latch 924, five the latch 901 and a codeword each.
        Equal("pdf417 six bytes", "924", Codewords(new Pdf417(), "éééééé", skip: 1, take: 1));
        Equal("pdf417 five bytes", "901 233 233 233 233 233", Codewords(new Pdf417(), "ééééé", skip: 1, take: 6));
        // Twelve digits stay text; thirteen are worth the numeric latch.
        Check("pdf417 twelve digits are text", Codewords(new Pdf417(), "123456789012", skip: 1, take: 1) == $"{28 * 30 + 1}");
        Check("pdf417 thirteen digits are numeric", Codewords(new Pdf417(), "1234567890123", skip: 1, take: 1) == "902");
        Check("pdf417 goes back to text after numbers", Codewords(new Pdf417(), "1234567890123AB", skip: 1, take: 8).EndsWith($" 900 {0 * 30 + 1}", StringComparison.Ordinal));

        // The shape: start and stop patterns on every row, rows three modules high, the level from the data length.
        var small = new Pdf417();
        BarcodeMatrix m = small.Encode("PDF417");
        small.Codewords("PDF417", out int rows, out int columns, out int level);
        Equal("pdf417 level for little data", 2, level);
        Equal("pdf417 columns", 17 * columns + 69, m.Columns);
        Equal("pdf417 rows are three modules high", 3 * rows, m.Rows);
        Equal("pdf417 quiet zone", 2, m.QuietZone);
        Check("pdf417 is wider than high", m.Columns >= 3 * m.Rows);
        bool edges = true, repeated = true;
        for (int y = 0; y < m.Rows; y++)
        {
            string row = Row(m, y);
            edges &= row.StartsWith("11111111010101000", StringComparison.Ordinal) && row.EndsWith("111111101000101001", StringComparison.Ordinal);
            repeated &= row == Row(m, y / 3 * 3);
        }
        Check("pdf417 start and stop patterns", edges);
        Check("pdf417 row modules repeat", repeated);

        Equal("pdf417 level 3 from 41 codewords", 3, Level(new string('A', 80)));
        Equal("pdf417 level 2 up to 40 codewords", 2, Level(new string('A', 78)));
        Equal("pdf417 level 4 from 161 codewords", 4, Level(new string('A', 320)));
        Equal("pdf417 level 5 from 321 codewords", 5, Level(new string('A', 640)));
        // 1800 letters are 900 codewords: level 5's 64 do not fit in 928 with them, level 3's 16 do.
        Equal("pdf417 lowers the level to fit", 3, Level(new string('A', 1800)));
        Throws<ArgumentException>("pdf417 rejects text that does not fit", () => new Pdf417().Encode(new string('A', 1852)));
        Equal("pdf417 holds 925 codewords at level 0", 0, Level(new string('A', 1848)));
        Throws<ArgumentException>("pdf417 rejects text that does not fit the given level", () => new Pdf417 { ErrorCorrectionLevel = 5 }.Encode(new string('A', 1800)));

        new Pdf417 { Columns = 6 }.Codewords(new string('A', 200), out rows, out columns, out _);
        Equal("pdf417 keeps the given columns", 6, columns);
        Equal("pdf417 rows for the given columns", (1 + 100 + 16 + 5) / 6, rows);
        new Pdf417 { Columns = 30 }.Codewords("A", out rows, out _, out _);
        Equal("pdf417 has at least three rows", 3, rows);
        Throws<ArgumentException>("pdf417 rejects text that needs more columns", () => new Pdf417 { Columns = 1 }.Encode(new string('A', 400)));
        Throws<ArgumentOutOfRangeException>("pdf417 rejects 0 columns", () => new Pdf417 { Columns = 0 });
        Throws<ArgumentOutOfRangeException>("pdf417 rejects 31 columns", () => new Pdf417 { Columns = 31 });
        Throws<ArgumentOutOfRangeException>("pdf417 rejects level 9", () => new Pdf417 { ErrorCorrectionLevel = 9 });
        Throws<ArgumentOutOfRangeException>("pdf417 rejects a negative level", () => new Pdf417 { ErrorCorrectionLevel = -1 });
        Throws<ArgumentException>("pdf417 rejects an empty text", () => new Pdf417().Encode(""));
        Throws<ArgumentException>("pdf417 rejects characters outside Latin-1", () => new Pdf417().Encode("5 €"));
        Throws<ArgumentNullException>("pdf417 rejects null", () => new Pdf417().Encode(null!));

        // Any Latin-1 text of a size that fits encodes, to the same symbol each time, with codewords below 929.
        var random = new Random(417);
        int failures = 0;
        for (int i = 0; i < 400; i++)
        {
            var chars = new char[1 + random.Next(i < 300 ? 120 : 600)];
            for (int k = 0; k < chars.Length; k++)
                chars[k] = random.Next(4) switch { 0 => (char)('0' + random.Next(10)), 1 => (char)random.Next(256), _ => (char)(' ' + random.Next(95)) };
            string text = new(chars);
            try
            {
                int[] codewords = new Pdf417().Codewords(text, out rows, out columns, out level);
                if (codewords.Length != rows * columns || codewords[0] != codewords.Length - (2 << level) || codewords.Any(c => c is < 0 or > 928)) failures++;
                if (Row(new Pdf417().Encode(text), 0) != Row(new Pdf417().Encode(text), 0)) failures++;
            }
            catch (ArgumentException) when (chars.Length > 400) { }
        }
        Equal("pdf417 random texts that fail", 0, failures);

        // The pattern table: every codeword is four bars and four spaces of 1 to 6 modules in 17, and the bar
        // widths put it in its row's cluster (ISO/IEC 15438: (b1 − b2 + b3 − b4 + 9) mod 9).
        int bad = 0;
        var seen = new HashSet<int>();
        for (int i = 0; i < 3 * 929; i++)
        {
            int pattern = Pdf417.Patterns[i] << 1;
            var widths = new List<int>();
            for (int bit = 16, run = 0; bit >= 0; bit--)
            {
                run++;
                if (bit == 0 || (pattern >> bit & 1) != (pattern >> (bit - 1) & 1)) { widths.Add(run); run = 0; }
            }
            bool ok = pattern >> 16 == 1 && widths.Count == 8 && widths.All(w => w is >= 1 and <= 6)
                && (widths[0] - widths[2] + widths[4] - widths[6] + 9) % 9 == i / 929 * 3 && seen.Add(i / 929 << 17 | pattern);
            if (!ok) bad++;
        }
        Equal("pdf417 pattern table size", 3 * 929, Pdf417.Patterns.Length);
        Equal("pdf417 patterns that break the standard's rules", 0, bad);
    }

    private static string Codewords(Pdf417 symbology, string text, int skip = 0, int take = int.MaxValue) =>
        string.Join(' ', symbology.Codewords(text, out _, out _, out _).Skip(skip).Take(take));

    private static int Level(string text)
    {
        new Pdf417().Codewords(text, out _, out _, out int level);
        return level;
    }

    private static string Row(BarcodeMatrix m, int y)
    {
        var chars = new char[m.Columns];
        for (int x = 0; x < m.Columns; x++) chars[x] = m[x, y] ? '1' : '0';
        return new string(chars);
    }
}
