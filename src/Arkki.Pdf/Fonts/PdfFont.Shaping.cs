using System.Text;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

// Kerned and ligated text, and what happens to a character the font has no glyph for.
public sealed partial class PdfFont
{
    private SortedDictionary<int, string>? _ligatures; // glyph id -> the letters it stands for

    /// <summary>Width of the text in points with pair kerning, standard ligatures or both applied.</summary>
    internal double Width(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures)
    {
        if (BidiText.Needed(text)) return WidthOfMixed(text, size, kerning, ligatures);
        return !kerning && !ligatures ? Width(text, size) : WidthOfShaped(text, size, kerning, ligatures);
    }

    private double WidthOfShaped(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures)
    {
        long units = 0;
        foreach (ShapedGlyph g in GlyphShaper.Shape(Face, text, kerning, ligatures, LocalForms())) units += Face.Advance(g.Glyph) + g.Kern;
        return units * _scale * size;
    }

    /// <summary>
    /// Appends the shaped text and the operator that shows it: glyph ids with the kerning between them (TJ), or one
    /// string (Tj) when nothing is kerned. A ligature is recorded with its letters, so the text can still be
    /// searched and copied.
    /// </summary>
    internal void EncodeShaped(ReadOnlySpan<char> text, bool kerning, bool ligatures, ByteBuf b)
    {
        List<ShapedGlyph> glyphs = GlyphShaper.Shape(Face, text, kerning, ligatures, LocalForms());
        bool kerned = false;
        for (int i = 0; i + 1 < glyphs.Count; i++) kerned |= glyphs[i].Kern != 0;
        b.Ascii(kerned ? "[<" : "<");
        for (int i = 0; i < glyphs.Count; i++)
        {
            ShapedGlyph g = glyphs[i];
            if (g.Glyph == 0) Missing(g.CodePoint);
            else
            {
                _used.TryAdd(g.Glyph, g.CodePoint);
                if (g.Characters > 1) (_ligatures ??= []).TryAdd(g.Glyph, text.Slice(g.Start, g.Length).ToString());
            }
            b.Hex16(g.Glyph);
            // TJ moves left by thousandths of the font size, so tighter kerning is a positive number.
            if (g.Kern != 0 && i + 1 < glyphs.Count) b.Ascii("> ").Num(-g.Kern * 1000.0 * _scale).Ascii(" <");
        }
        b.Ascii(kerned ? ">] TJ" : "> Tj");
    }

    /// <summary>
    /// Fails for a character the font has no glyph for when the document asks for that
    /// (<see cref="PdfDocument.ThrowOnMissingGlyph"/>). Called before anything is written to a page, so a caller
    /// that catches the exception still has a sound page.
    /// </summary>
    internal void Require(ReadOnlySpan<char> text)
    {
        if (_document?.ThrowOnMissingGlyph != true) return;
        bool steered = BidiText.Needed(text);
        foreach (Rune r in text.EnumerateRunes())
            if (Face.GlyphIndex(r.Value) == 0 && !(steered && RightToLeftShaper.IsUnseen(r.Value))) Missing(r.Value);
    }

    private void Missing(int codePoint)
    {
        if (_document?.ThrowOnMissingGlyph == true)
        {
            // A control character has no shape to show in a message; its number says which it is.
            string shown = codePoint < 0x20 || codePoint is >= 0x7F and < 0xA0 || codePoint is >= 0xD800 and < 0xE000 ? "" : $"'{char.ConvertFromUtf32(codePoint)}' ";
            throw new ArgumentException(
                $"The font '{Face.PostScriptName}' has no glyph for the character {shown}(U+{codePoint:X4}). " +
                "Use a font that has it, or give the font family a fallback family that does.");
        }
        if (Rune.IsValid(codePoint)) _missing.Add(codePoint);
        else _missing.Add(0xFFFD);
    }
}
