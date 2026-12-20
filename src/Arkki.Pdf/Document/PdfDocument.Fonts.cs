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
}
