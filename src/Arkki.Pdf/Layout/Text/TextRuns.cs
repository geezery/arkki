using System.Text;
using Arkki.Pdf.Fonts;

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
        // A vowel sign goes with its letter, and what only steers the text with what is around it, whichever font has it:
        // in a font of its own it would lose its place.
        bool marks = BidiText.Needed(text);
        foreach (Rune r in text.EnumerateRunes())
        {
            PdfFont font = marks && current is not null && GoesWithText(r, current) ? current : family.Select(style.Bold, style.Italic, r.Value);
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

    private static bool GoesWithText(Rune r, PdfFont font) => RightToLeftShaper.IsUnseen(r.Value)
        || (r.Value >= 0x590 && Rune.GetUnicodeCategory(r) == System.Globalization.UnicodeCategory.NonSpacingMark && font.Face.HasGlyph(r.Value));

    /// <summary>The font for one character of the style.</summary>
    public static PdfFont FontFor(TextStyle style, int codePoint) => style.Family.Select(style.Bold, style.Italic, codePoint);

    /// <summary>Width of text drawn with <paramref name="font"/> in the style, at the size the style draws at.</summary>
    public static double Width(PdfFont font, TextStyle style, ReadOnlySpan<char> text) =>
        style.Shaped ? font.Width(text, style.InkSize, style.Kerning, style.Ligatures) : font.Width(text, style.InkSize);

    /// <summary>As above, for a stretch whose direction is known.</summary>
    public static double Width(PdfFont font, TextStyle style, ReadOnlySpan<char> text, bool rightToLeft) =>
        font.Width(text, style.InkSize, style.Kerning, style.Ligatures, rightToLeft);

    /// <summary>Draws text with <paramref name="font"/> in the style, its baseline starting at (x, y), raised or lowered as the style says.</summary>
    public static void Draw(PdfCanvas canvas, PdfFont font, TextStyle style, double x, double y, ReadOnlySpan<char> text, bool? rightToLeft = null)
    {
        if (style.Position != TextPosition.Normal) y -= style.Rise;
        if (style.Shaped || rightToLeft is not null) canvas.ShapedText(font, style.InkSize, x, y, text, style.Kerning, style.Ligatures, rightToLeft);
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

    /// <summary>Draws a short text, such as a list's marker, as a line of its own that runs from right to left.</summary>
    public static void DrawRightToLeft(PdfCanvas canvas, TextStyle style, double x, double y, string text)
    {
        canvas.SetFillColor(style.InkColor);
        byte[] levels = BidiText.Levels(text, 1);
        var runs = new List<(string Text, PdfFont Font)>();
        Split(style, text, runs);
        var parts = new List<(string Text, PdfFont Font, byte Level)>();
        int at = 0;
        foreach (var (part, font) in runs)
            for (int end = at + part.Length; at < end;)
            {
                int from = at++;
                while (at < end && levels[at] == levels[from]) at++;
                parts.Add((text[from..at], font, levels[from]));
            }
        foreach (int i in BidiText.VisualOrder([.. parts.Select(p => p.Level)]))
        {
            var (part, font, level) = parts[i];
            bool right = (level & 1) == 1;
            Draw(canvas, font, style, x, y, part, right);
            x += Width(font, style, part, right);
        }
    }
}
