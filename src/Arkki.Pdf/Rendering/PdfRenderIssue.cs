using System.Globalization;

namespace Arkki.Pdf.Reading;

/// <summary>One thing that is not in a page's picture as the file has it. See <see cref="PdfPageImage.Issues"/>.</summary>
public sealed class PdfRenderIssue
{
    internal PdfRenderIssue() { }

    /// <summary>What happened.</summary>
    public required PdfRenderIssueKind Kind { get; init; }

    /// <summary>How many characters, or how many times something was painted.</summary>
    public required int Count { get; init; }

    /// <summary>The font of the characters, without the letters that mark a subset; null when the finding is not about a font, or the font has no name.</summary>
    public string? FontName { get; init; }

    /// <summary>The reason in words; null for characters.</summary>
    public string? Detail { get; init; }

    /// <summary>The finding in words, for a log.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Count} ") + Kind switch
    {
        PdfRenderIssueKind.FontReplaced => $"character(s) drawn with letters of another font than {FontName ?? "(no name)"}",
        PdfRenderIssueKind.CharacterNotDrawn => $"character(s) not drawn in font {FontName ?? "(no name)"}",
        PdfRenderIssueKind.ImageNotDrawn => $"picture(s) not drawn: {Detail}",
        PdfRenderIssueKind.ContentNotDrawn => $"part(s) of the page not drawn: {Detail}",
        _ => $"part(s) of the page drawn more simply: {Detail}",
    };
}
