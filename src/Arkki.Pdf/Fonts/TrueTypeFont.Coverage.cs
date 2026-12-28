using System.Text;

namespace Arkki.Pdf.Fonts;

// Which characters a font can draw, asked before a document is built.
public sealed partial class TrueTypeFont
{
    /// <summary>
    /// The characters of <paramref name="text"/> this font has no glyph for, each once, in the order they first occur.
    /// Line breaks, tabs and other control characters are left out, since text layout never draws them. An empty list
    /// means every character can be drawn. Use it to choose a font, or a fallback family
    /// (<see cref="Layout.FontFamily.Fallbacks"/>), before the text reaches a page, where a missing character shows as
    /// the font's empty box.
    /// </summary>
    /// <param name="text">The text to check, such as a customer's name or a whole template's data.</param>
    public IReadOnlyList<Rune> MissingCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var missing = new List<Rune>();
        var seen = new HashSet<int>();
        bool steered = BidiText.Needed(text); // joiners and direction marks are not drawn then
        foreach (Rune r in text.EnumerateRunes())
            if (!Rune.IsControl(r) && !HasGlyph(r.Value) && !(steered && RightToLeftShaper.IsUnseen(r.Value)) && seen.Add(r.Value)) missing.Add(r);
        return missing;
    }
}
