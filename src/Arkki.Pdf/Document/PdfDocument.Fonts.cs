namespace Arkki.Pdf;

public sealed partial class PdfDocument
{
    /// <summary>
    /// When true, drawing a character that the font has no glyph for throws an <see cref="ArgumentException"/> that
    /// names the character and the font, at the call that draws it. When false (the default) the character is drawn
    /// as the font's empty box. In the layout engine a character is missing only when neither the style's font nor
    /// any of its fallback families (<see cref="Layout.FontFamily.Fallbacks"/>) has it.
    /// </summary>
    public bool ThrowOnMissingGlyph { get; set; }

    /// <summary>
    /// What each font added to this document has drawn so far, in the order the fonts were added: the characters, the
    /// number of glyphs that will be embedded, and the characters the font had no glyph for. Fonts that drew nothing
    /// are left out; they are not embedded either. Read it after the document is laid out (before or after saving) to
    /// log what a document needed, or to catch a missing character without making drawing throw
    /// (<see cref="ThrowOnMissingGlyph"/>). The form's <see cref="PdfForm.FieldFont"/> is not among them.
    /// </summary>
    public IReadOnlyList<PdfFontUsage> FontUsage => [.. _fonts.Where(f => f.IsUsed || f.HasMissingGlyph).Select(f => new PdfFontUsage(f, SubsetsCff))];
}
