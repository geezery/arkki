using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>
/// How a font family draws a text: which characters come from a fallback family, and which no family has. Returned by
/// <see cref="FontFamily.Coverage"/>.
/// </summary>
public sealed class FontCoverage
{
    internal FontCoverage(IReadOnlyList<(Rune Character, PdfFont Font)> fromFallbacks, IReadOnlyList<Rune> missing)
    {
        FromFallbacks = fromFallbacks;
        Missing = missing;
    }

    /// <summary>
    /// The characters the family's own face lacks and a fallback family draws, each once in the order they first occur,
    /// with the face that draws it.
    /// </summary>
    public IReadOnlyList<(Rune Character, PdfFont Font)> FromFallbacks { get; }

    /// <summary>
    /// The characters neither the family nor any fallback has, each once in the order they first occur. They are drawn
    /// as the face's empty box, or fail when <see cref="PdfDocument.ThrowOnMissingGlyph"/> is set.
    /// </summary>
    public IReadOnlyList<Rune> Missing { get; }

    /// <summary>True when every character is drawn by the family's own face.</summary>
    public bool IsComplete => FromFallbacks.Count == 0 && Missing.Count == 0;
}
