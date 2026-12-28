namespace Arkki.Pdf;

public sealed partial class PdfCanvas
{
    /// <summary>The direction of the content being drawn, which the fragments of a layout place themselves by; the canvas itself does not.</summary>
    internal Layout.TextDirection Direction { get; set; }

    /// <summary>
    /// Draws text with pair kerning, standard ligatures or both, its baseline starting at (x, y). The layout engine
    /// uses this for styles that ask for them; <see cref="Text(PdfFont, double, double, double, ReadOnlySpan{char})"/>
    /// never kerns, because forms are measured with <see cref="PdfFont.Width(ReadOnlySpan{char}, double)"/>. A direction
    /// is given for a stretch of a line that the layout has put in its place already.
    /// </summary>
    internal void ShapedText(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, bool kerning, bool ligatures, bool? rightToLeft = null)
    {
        if (!kerning && !ligatures && rightToLeft is null) { Text(font, size, x, y, text); return; }
        FontSize(size); F(x); F(y);
        if (text.IsEmpty) return;
        font.Require(text);
        Mark(font, size, x, y, text);
        BeginText(font, size);
        _b.Ascii("1 0 0 -1 ").Num(x).Sp().Num(y).Ascii(" Tm ");
        font.Show(text, size, kerning, ligatures, _b, rightToLeft);
        _b.Ascii(" ET\n");
    }
}
