using System.Globalization;

namespace Arkki.Pdf.Reading;

/// <summary>One thing on a page that could not be read. See <see cref="PdfReader.GetReadReport()"/>.</summary>
public sealed class PdfReadIssue
{
    internal PdfReadIssue() { }

    /// <summary>What could not be read.</summary>
    public required PdfReadIssueKind Kind { get; init; }

    /// <summary>The page, counted from zero.</summary>
    public required int PageIndex { get; init; }

    /// <summary>How many characters, or how many pieces of content.</summary>
    public required int Count { get; init; }

    /// <summary>The font of the characters, without the letters that mark a subset; null for content, and when the font has no name.</summary>
    public string? FontName { get; init; }

    /// <summary>Why content could not be decoded, in words; null for characters.</summary>
    public string? Detail { get; init; }

    /// <summary>The finding in words, for a log.</summary>
    public override string ToString() => Kind == PdfReadIssueKind.UnknownCharacters
        ? string.Create(CultureInfo.InvariantCulture, $"page index {PageIndex}: {Count} unidentified character(s) in font {FontName ?? "(no name)"}")
        : string.Create(CultureInfo.InvariantCulture, $"page index {PageIndex}: {Count} piece(s) of content not read: {Detail}");
}
