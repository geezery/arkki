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

    /// <summary>How many characters, how many pieces of content, or how many different pictures.</summary>
    public required int Count { get; init; }

    /// <summary>The font of the characters, without the letters that mark a subset; null for content and pictures, and when the font has no name.</summary>
    public string? FontName { get; init; }

    /// <summary>Why content or a picture could not be decoded, in words; null for characters.</summary>
    public string? Detail { get; init; }

    /// <summary>The finding in words, for a log.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"page index {PageIndex}: {Count} ") + Kind switch
    {
        PdfReadIssueKind.UnknownCharacters => $"unidentified character(s) in font {FontName ?? "(no name)"}",
        PdfReadIssueKind.UnreadableImage => $"picture(s) not read: {Detail}",
        _ => $"piece(s) of content not read: {Detail}",
    };
}
