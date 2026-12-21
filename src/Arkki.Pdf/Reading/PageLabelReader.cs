using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// The label of one page: the numbering style as the file names it (D, R, r, A, a; null for none), the text before the
/// number as stored, and the number.
/// </summary>
internal readonly record struct PageLabel(string? Style, PdfString? Prefix, int Number)
{
    public override string ToString()
    {
        string number = Style switch
        {
            "D" => Number.ToString(CultureInfo.InvariantCulture),
            "R" => Roman(Number),
            "r" => Roman(Number).ToLowerInvariant(),
            "A" => Letters(Number),
            "a" => Letters(Number).ToLowerInvariant(),
            _ => "",
        };
        return Prefix is null ? number : Internal.PdfSerializer.DecodeText(Prefix.Bytes) + number;
    }

    // Both styles grow with the number itself, so a file that starts at two billion would get labels of megabytes.
    // Beyond what anyone can read the number is written in digits.
    private const int MaxRoman = 100_000, MaxLetters = 26 * 100;

    private static string Roman(int n)
    {
        if (n > MaxRoman) return n.ToString(CultureInfo.InvariantCulture);
        ReadOnlySpan<int> values = [1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1];
        string[] signs = ["M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I"];
        var b = new StringBuilder();
        for (int i = 0; i < values.Length; i++)
            for (; n >= values[i]; n -= values[i]) b.Append(signs[i]);
        return b.ToString();
    }

    /// <summary>A to Z, then AA to ZZ, then AAA and so on: the letter is repeated (ISO 32000-2, table 161).</summary>
    private static string Letters(int n) =>
        n > MaxLetters ? n.ToString(CultureInfo.InvariantCulture) : new string((char)('A' + (n - 1) % 26), (n - 1) / 26 + 1);
}

/// <summary>Reads the catalog's /PageLabels: a number tree of ranges, each from a page on until the next begins.</summary>
internal static class PageLabelReader
{
    /// <summary>A longer text before the number is damage: it would be repeated for every page.</summary>
    private const int MaxPrefix = 1000;

    /// <summary>One label for each page; null when the file has none that can be read.</summary>
    public static List<PageLabel>? Read(PdfReader reader)
    {
        if (reader.Catalog?.Get("PageLabels") is not { } root) return null;
        var ranges = new SortedDictionary<int, PdfDict>();
        foreach (var (page, value) in NameTree.ReadNumbers(reader, root))
            if (page >= 0 && page < reader.PageCount && reader.Resolve(value) is PdfDict range) ranges.TryAdd(page, range);
        if (ranges.Count == 0) return null;

        var labels = new List<PageLabel>(reader.PageCount);
        // The first range has to start at the first page; pages before a later one get plain numbers.
        PageLabel next = new("D", null, 1);
        for (int i = 0; i < reader.PageCount; i++)
        {
            if (ranges.TryGetValue(i, out PdfDict? range))
            {
                string? style = reader.Resolve(range.Get("S")) is PdfName { Encoded: "D" or "R" or "r" or "A" or "a" } s ? s.Encoded : null;
                PdfString? prefix = reader.Resolve(range.Get("P")) is PdfString p && p.Bytes.Length is > 0 and <= MaxPrefix ? p : null;
                next = new PageLabel(style, prefix, reader.Resolve(range.Get("St")) is PdfNumber n ? Math.Max(1, n.IntValue) : 1);
            }
            labels.Add(next);
            if (next.Number < int.MaxValue) next = next with { Number = next.Number + 1 };
        }
        return labels;
    }
}
