using System.Text;

namespace Arkki.Pdf;

/// <summary>
/// What one font of a document has drawn so far: the characters, the glyphs that will be embedded, and the characters it
/// had no glyph for. Returned by <see cref="PdfDocument.FontUsage"/>.
/// </summary>
public sealed class PdfFontUsage
{
    internal PdfFontUsage(PdfFont font)
    {
        Font = font;
        Characters = font.DrawnCharacters;
        GlyphCount = font.GlyphCount;
        MissingCharacters = font.MissingDrawn;
    }

    /// <summary>The font, as added with <see cref="PdfDocument.AddFont(Fonts.TrueTypeFont)"/>.</summary>
    public PdfFont Font { get; }

    /// <summary>Every character drawn with the font, each once, in code point order.</summary>
    public string Characters { get; }

    /// <summary>
    /// The number of glyphs the font program embedded in the file will hold: a TrueType font is subset to these, and
    /// so is an OpenType font with CFF outlines when <see cref="PdfDocument.SubsetCffFonts"/> or PDF/A asks for it.
    /// </summary>
    public int GlyphCount { get; }

    /// <summary>
    /// True for a font with TrueType outlines, of which only the drawn glyphs are embedded. False for every font with CFF
    /// outlines, also when <see cref="PdfDocument.SubsetCffFonts"/> or PDF/A makes it a subset.
    /// </summary>
    public bool IsSubset => !Font.Face.IsCff;

    /// <summary>
    /// The characters drawn with this font that it has no glyph for, in code point order. They show as the font's empty
    /// box. Empty when every character was found (in the layout engine, a character a fallback family drew counts
    /// against that family's font, not this one).
    /// </summary>
    public IReadOnlyList<Rune> MissingCharacters { get; }

    /// <summary>The font's name and what it drew, for logs.</summary>
    public override string ToString() =>
        $"{Font.Face.PostScriptName}: {Characters.Length} characters, {GlyphCount} glyphs" +
        (MissingCharacters.Count == 0 ? "" : $", missing {string.Join(" ", MissingCharacters.Select(r => $"U+{r.Value:X4}"))}");
}
