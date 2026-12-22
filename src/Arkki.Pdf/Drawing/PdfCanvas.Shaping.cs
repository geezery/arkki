namespace Arkki.Pdf;

public sealed partial class PdfCanvas
{
    /// <summary>
    /// Draws text with pair kerning, standard ligatures or both, its baseline starting at (x, y). The layout engine
    /// uses this for styles that ask for them; <see cref="Text(PdfFont, double, double, double, ReadOnlySpan{char})"/>
    /// never kerns, because forms are measured with <see cref="PdfFont.Width(ReadOnlySpan{char}, double)"/>.
    /// </summary>
    internal void ShapedText(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, bool kerning, bool ligatures)
    {
        if (!kerning && !ligatures) { Text(font, size, x, y, text); return; }
        FontSize(size); F(x); F(y);
        if (text.IsEmpty) return;
        font.Require(text);
        Mark(font, size, x, y, text);
        BeginText(font, size);
        _b.Ascii("1 0 0 -1 ").Num(x).Sp().Num(y).Ascii(" Tm ");
        font.EncodeShaped(text, kerning, ligatures, _b);
        _b.Ascii(" ET\n");
    }
}
