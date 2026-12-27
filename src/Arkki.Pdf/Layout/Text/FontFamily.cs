namespace Arkki.Pdf.Layout;

/// <summary>The faces of one typeface. A missing italic face falls back to the upright one.</summary>
/// <param name="Regular">The upright face of normal weight.</param>
/// <param name="Bold">The upright bold face.</param>
/// <param name="Italic">The italic face; null to use <paramref name="Regular"/>.</param>
/// <param name="BoldItalic">The bold italic face; null to use <paramref name="Bold"/>.</param>
public sealed record FontFamily(PdfFont Regular, PdfFont Bold, PdfFont? Italic = null, PdfFont? BoldItalic = null)
{
    private static readonly IReadOnlyList<FontFamily> None = [];
    private readonly IReadOnlyList<FontFamily> _fallbacks = None;

    /// <summary>
    /// Families to try, in order, for a character this family's face has no glyph for: a Cyrillic name in a Latin
    /// font, a check mark, an arrow. The fallback face has the same weight and slant. Only these families are
    /// tried, not their own fallbacks. The choice is made character by character; a Hebrew or
    /// Arabic vowel sign stays with its letter, and Arabic letters join within one face.
    /// </summary>
    public IReadOnlyList<FontFamily> Fallbacks
    {
        get => _fallbacks;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Fallbacks));
            if (value.Contains(null!)) throw new ArgumentException("A fallback family is null.", nameof(Fallbacks));
            _fallbacks = value;
        }
    }

    /// <summary>
    /// Says how this family would draw <paramref name="text"/> in the given weight and slant: which characters its
    /// fallback families draw and which no family has. Line breaks, tabs and other control characters are left out.
    /// Ask before laying out text from outside, such as names in an address block, to choose fonts or to warn early.
    /// </summary>
    /// <param name="text">The text to check.</param>
    /// <param name="bold">Check the bold face.</param>
    /// <param name="italic">Check the italic face (the upright one when the family has no italic).</param>
    public FontCoverage Coverage(string text, bool bold = false, bool italic = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var fromFallbacks = new List<(System.Text.Rune, PdfFont)>();
        var missing = new List<System.Text.Rune>();
        var seen = new HashSet<int>();
        PdfFont own = Select(bold, italic);
        bool steered = Fonts.BidiText.Needed(text);
        foreach (System.Text.Rune r in text.EnumerateRunes())
        {
            if (System.Text.Rune.IsControl(r) || (steered && Fonts.RightToLeftShaper.IsUnseen(r.Value)) || own.Face.HasGlyph(r.Value) || !seen.Add(r.Value)) continue;
            PdfFont face = Select(bold, italic, r.Value);
            if (face.Face.HasGlyph(r.Value)) fromFallbacks.Add((r, face));
            else missing.Add(r);
        }
        return new FontCoverage(fromFallbacks, missing);
    }

    /// <summary>The face for one character: this family's when it has the glyph, else the first fallback's that has, else this family's.</summary>
    internal PdfFont Select(bool bold, bool italic, int codePoint)
    {
        PdfFont own = Select(bold, italic);
        if (_fallbacks.Count == 0 || own.Face.HasGlyph(codePoint)) return own;
        foreach (FontFamily family in _fallbacks)
        {
            PdfFont face = family.Select(bold, italic);
            if (face.Face.HasGlyph(codePoint)) return face;
        }
        return own;
    }

    /// <summary>The face for the weight and slant; a missing italic falls back to the upright face.</summary>
    public PdfFont Select(bool bold, bool italic) => (bold, italic) switch
    {
        (true, true) => BoldItalic ?? Bold,
        (false, true) => Italic ?? Regular,
        (true, false) => Bold,
        _ => Regular,
    };
}
