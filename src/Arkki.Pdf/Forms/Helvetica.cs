namespace Arkki.Pdf;

/// <summary>The advance widths of Helvetica, the standard font every viewer has, for fitting text without the font file.</summary>
internal static class Helvetica
{
    // Characters 32 to 126, in thousandths of the font size (Adobe's Helvetica metrics).
    private static readonly short[] Ascii =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
    ];

    public static double Width(string text, double size)
    {
        double units = 0;
        foreach (char c in text)
        {
            // Accented letters are as wide as their base letters: capitals about 667, the rest 556.
            units += c is >= ' ' and <= '~' ? Ascii[c - 32] : char.IsUpper(c) ? 667 : 556;
        }
        return units * size / 1000;
    }
}
