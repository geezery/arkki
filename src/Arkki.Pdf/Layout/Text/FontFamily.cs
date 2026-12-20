namespace Arkki.Pdf.Layout;

/// <summary>The faces of one typeface. A missing italic face falls back to the upright one.</summary>
public sealed record FontFamily(PdfFont Regular, PdfFont Bold, PdfFont? Italic = null, PdfFont? BoldItalic = null)
{
    private static readonly IReadOnlyList<FontFamily> None = [];
    private readonly IReadOnlyList<FontFamily> _fallbacks = None;

    /// <summary>
    /// Families to try, in order, for a character this family's face has no glyph for: a Cyrillic name in a Latin
    /// font, a check mark, an arrow. The fallback face has the same weight and slant. Only these families are
    /// tried, not their own fallbacks. The choice is made character by character and nothing is reshaped, so this
    /// does not make right-to-left or complex scripts work.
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
