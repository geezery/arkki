using System.Text;

namespace Arkki.Pdf.Barcodes;

/// <summary>
/// GS1 element strings as people write them, <c>(01)09506000134352(10)ABC123</c>, turned into the
/// data a symbol carries: the application identifiers and their values in a row, with a separator
/// after every element whose length is not fixed by its identifier.
/// </summary>
internal static class Gs1ElementString
{
    /// <summary>Stands for FNC1 in the returned data; ASCII 29, which GS1 data itself never contains.</summary>
    public const char Separator = '\u001D';

    /// <summary>
    /// The data for <paramref name="text"/>, with <see cref="Separator"/> where the symbol needs FNC1
    /// between elements. The FNC1 that opens a GS1 symbol is not included.
    /// </summary>
    public static string Parse(string text, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(text, parameterName);
        if (IdentifierLength(text, 0) == 0)
            throw new ArgumentException("GS1 data starts with an application identifier in parentheses, as in (01)09506000134352(10)ABC123.", parameterName);

        var data = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length;)
        {
            int idLength = IdentifierLength(text, i);
            string id = text.Substring(i + 1, idLength);
            int start = i + idLength + 2, end = start;
            while (end < text.Length && IdentifierLength(text, end) == 0) end++;
            string value = text[start..end];

            if (value.Length == 0) throw new ArgumentException($"GS1 application identifier ({id}) has no value.", parameterName);
            foreach (char c in value)
                if (c is < '!' or > '~')
                    throw new ArgumentException($"GS1 application identifier ({id}) holds a character outside printable ASCII, or a space.", parameterName);
            int total = FixedLength(id);
            if (total != 0 && id.Length + value.Length != total)
                throw new ArgumentException($"GS1 application identifier ({id}) needs {total - id.Length} characters, not {value.Length}.", parameterName);

            data.Append(id).Append(value);
            if (total == 0 && end < text.Length) data.Append(Separator);
            i = end;
        }
        return data.ToString();
    }

    /// <summary>The number of digits in the identifier that starts at <paramref name="i"/> with a parenthesis; 0 when none does.</summary>
    private static int IdentifierLength(string s, int i)
    {
        if (i >= s.Length || s[i] != '(') return 0;
        int n = 0;
        while (n < 4 && i + 1 + n < s.Length && char.IsAsciiDigit(s[i + 1 + n])) n++;
        return n >= 2 && i + 1 + n < s.Length && s[i + 1 + n] == ')' ? n : 0;
    }

    /// <summary>
    /// The length of identifier and value together for the identifiers whose length is predefined
    /// (GS1 General Specifications, "Element strings with predefined length using GS1 Application
    /// Identifiers"); 0 for the others, which end with a separator.
    /// </summary>
    private static int FixedLength(string id) => id[..2] switch
    {
        "00" => 20,
        "01" or "02" or "03" => 16,
        "04" => 18,
        "11" or "12" or "13" or "14" or "15" or "16" or "17" or "18" or "19" => 8,
        "20" => 4,
        "31" or "32" or "33" or "34" or "35" or "36" => 10,
        "41" => 16,
        _ => 0,
    };
}
