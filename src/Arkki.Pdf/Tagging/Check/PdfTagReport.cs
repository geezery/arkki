namespace Arkki.Pdf.Reading;

/// <summary>
/// What a program can find wrong with the tags of a file, the structure a screen reader reads it by. Made by
/// <see cref="PdfReader.GetTagReport"/>. An empty report does not make a document accessible: whether a description says
/// what its picture shows, and whether the order of the tags is the order a person would read in, takes a person to say.
/// </summary>
public sealed class PdfTagReport
{
    internal PdfTagReport(bool isTagged, IReadOnlyList<PdfTagIssue> issues, bool isComplete, int? pdfUAPart) =>
        (IsTagged, Issues, IsComplete, PdfUAPart) = (isTagged, issues, isComplete, pdfUAPart);

    /// <summary>True when the file has tags that hold something of its pages.</summary>
    public bool IsTagged { get; }

    /// <summary>Everything found: first what is about the whole document, then the elements in the order of the tags, then the pages.</summary>
    public IReadOnlyList<PdfTagIssue> Issues { get; }

    /// <summary>True when all of the file could be looked at; false when a page's content could not be decoded, so more may be wrong than is listed.</summary>
    public bool IsComplete { get; }

    /// <summary>The part of PDF/UA the file's metadata says it follows, such as 1; null when it makes no such claim. The claim is the file's own and is not proven by an empty report.</summary>
    public int? PdfUAPart { get; }

    /// <summary>True when the file is tagged, all of it could be looked at and nothing was found.</summary>
    public bool IsClean => IsTagged && IsComplete && Issues.Count == 0;
}
