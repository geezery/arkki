namespace Arkki.Pdf.Reading;

/// <summary>
/// A place in the document that a link leads to, or that a name stands for: a page and where on it.
/// See <see cref="PdfReader.GetNamedDestinations"/> and <see cref="PdfAnnotationInfo.Destination"/>.
/// </summary>
public sealed class PdfDestination
{
    internal PdfDestination(string? name, int? pageIndex, double? left, double? top) { Name = name; PageIndex = pageIndex; Left = left; Top = top; }

    /// <summary>The destination's name, such as "chapter-3"; null when a link gives the place itself.</summary>
    public string? Name { get; }

    /// <summary>The page, counted from zero; null when the file does not say, or names a page or a destination it does not have.</summary>
    public int? PageIndex { get; }

    /// <summary>How far from the left edge of the page the place is, in the page's canvas coordinates; null when not given.</summary>
    public double? Left { get; }

    /// <summary>How far down from the top of the page the place is, in the page's canvas coordinates; null when not given.</summary>
    public double? Top { get; }

    /// <summary>The name and the page, for debugging.</summary>
    public override string ToString() => $"{Name ?? "(place)"} -> page {PageIndex?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unknown"}";
}
