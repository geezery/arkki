namespace Arkki.Pdf.Barcodes;

/// <summary>
/// ITF-14 encoder: a GTIN-14 in Interleaved 2 of 5 (ISO/IEC 16390) with bearer bars, as printed on
/// cartons. Takes 13 digits, or 14 with a check digit that must be right. The digits under the bars
/// are not drawn; set them as text where the layout wants them.
/// </summary>
/// <remarks>
/// The matrix is the whole symbol, so its <see cref="BarcodeMatrix.QuietZone"/> is zero: the light
/// margins of ten narrow bars are inside it, and a bearer bar runs along the top and the bottom, over
/// the margins too. Each bearer bar takes an eighth of the height. A wide bar is 2.5 times a narrow
/// one, the ratio GS1 asks for, so a narrow bar is two modules wide.
/// </remarks>
public sealed class Itf14 : IBarcodeSymbology
{
    // Narrow and wide elements in modules, the light margin on each side (ten narrow elements), and
    // the rows: one bearer bar, six rows of bars, one bearer bar.
    private const int Narrow = 2, Wide = 5, Margin = 10 * Narrow, Rows = 8;

    // Which of a digit's five elements are wide.
    private static readonly string[] Digits = ["00110", "10001", "01001", "11000", "00101", "10100", "01100", "00011", "10010", "01010"];

    /// <inheritdoc />
    public BarcodeMatrix Encode(string text)
    {
        string digits = WithCheckDigit(text);

        // Start: four narrow elements. A pair of digits: the first in five bars, the second in the
        // five spaces between them. Stop: a wide bar, a narrow space, a narrow bar.
        var widths = new List<int>(4 + 7 * 10 + 3) { Narrow, Narrow, Narrow, Narrow };
        for (int i = 0; i < 14; i += 2)
        {
            string bars = Digits[digits[i] - '0'], spaces = Digits[digits[i + 1] - '0'];
            for (int k = 0; k < 5; k++)
            {
                widths.Add(bars[k] == '1' ? Wide : Narrow);
                widths.Add(spaces[k] == '1' ? Wide : Narrow);
            }
        }
        widths.AddRange([Wide, Narrow, Narrow]);

        var m = new BarcodeMatrix(2 * Margin + widths.Sum(), Rows, quietZone: 0);
        for (int x = 0; x < m.Columns; x++) m[x, 0] = m[x, Rows - 1] = true;
        int left = Margin;
        for (int i = 0; i < widths.Count; i++)
        {
            if ((i & 1) == 0)
                for (int x = left; x < left + widths[i]; x++)
                    for (int y = 1; y < Rows - 1; y++) m[x, y] = true;
            left += widths[i];
        }
        return m;
    }

    /// <summary>Returns the 14 digits, computing the check digit when 13 are given.</summary>
    public static string WithCheckDigit(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length is not (13 or 14) || !text.All(char.IsAsciiDigit))
            throw new ArgumentException("ITF-14 needs 13 or 14 digits.", nameof(text));
        int sum = 0;
        for (int i = 0; i < 13; i++) sum += (text[i] - '0') * (i % 2 == 0 ? 3 : 1);
        char check = (char)('0' + (10 - sum % 10) % 10);
        if (text.Length == 14 && text[13] != check) throw new ArgumentException($"ITF-14 check digit should be {check}.", nameof(text));
        return text[..13] + check;
    }
}
