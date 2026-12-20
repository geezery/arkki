using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>Text in one style as the fonts that draw it, and the measuring and drawing every text element shares.</summary>
internal static class TextRuns
{
    /// <summary>
    /// Splits text by the font that has each character: the style's own, or the first of its family's fallbacks
    /// that has the glyph. With no fallbacks the text is one run in the style's font, whatever it lacks.
    /// </summary>
    public static void Split(TextStyle style, string text, List<(string Text, PdfFont Font)> runs)
    {
        FontFamily family = style.Family;
        if (family.Fallbacks.Count == 0) { runs.Add((text, style.Font)); return; }
        PdfFont? current = null;
        int start = 0, at = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            PdfFont font = family.Select(style.Bold, style.Italic, r.Value);
            if (!ReferenceEquals(font, current))
            {
                if (at > start) runs.Add((text[start..at], current!));
                current = font;
                start = at;
            }
            at += r.Value == 0xFFFD ? 1 : r.Utf16SequenceLength;
        }
        if (at > start) runs.Add((text[start..at], current!));
    }

    /// <summary>The font for one character of the style.</summary>
    public static PdfFont FontFor(TextStyle style, int codePoint) => style.Family.Select(style.Bold, style.Italic, codePoint);

    /// <summary>Width of text drawn with <paramref name="font"/> in the style, at the size the style draws at.</summary>
    public static double Width(PdfFont font, TextStyle style, ReadOnlySpan<char> text) =>
        style.Shaped ? font.Width(text, style.InkSize, style.Kerning, style.Ligatures) : font.Width(text, style.InkSize);

    /// <summary>Draws text with <paramref name="font"/> in the style, its baseline starting at (x, y), raised or lowered as the style says.</summary>
    public static void Draw(PdfCanvas canvas, PdfFont font, TextStyle style, double x, double y, ReadOnlySpan<char> text)
    {
        if (style.Position != TextPosition.Normal) y -= style.Rise;
        if (style.Shaped) canvas.ShapedText(font, style.InkSize, x, y, text, style.Kerning, style.Ligatures);
        else canvas.Text(font, style.InkSize, x, y, text);
    }

    /// <summary>Width of a short text in a style, through the family's fallbacks.</summary>
    public static double Width(TextStyle style, string text)
    {
        if (style.Family.Fallbacks.Count == 0) return Width(style.Font, style, text);
        var runs = new List<(string Text, PdfFont Font)>();
        Split(style, text, runs);
        double width = 0;
        foreach (var (part, font) in runs) width += Width(font, style, part);
        return width;
    }

    /// <summary>Draws a short text in a style and its ink colour, through the family's fallbacks.</summary>
    public static void Draw(PdfCanvas canvas, TextStyle style, double x, double y, string text)
    {
        canvas.SetFillColor(style.InkColor);
        if (style.Family.Fallbacks.Count == 0) { Draw(canvas, style.Font, style, x, y, text); return; }
        var runs = new List<(string Text, PdfFont Font)>();
        Split(style, text, runs);
        foreach (var (part, font) in runs)
        {
            Draw(canvas, font, style, x, y, part);
            x += Width(font, style, part);
        }
    }
}
