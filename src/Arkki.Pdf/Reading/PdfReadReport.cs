namespace Arkki.Pdf.Reading;

/// <summary>
/// What of a document's text could not be read. Made by <see cref="PdfReader.GetReadReport()"/>. Look at it before you
/// trust the text of a file from outside: a character that cannot be identified is U+FFFD in the text, never a guess.
/// </summary>
public sealed class PdfReadReport
{
    internal PdfReadReport(IReadOnlyList<PdfReadIssue> issues) => Issues = issues;

    /// <summary>Everything found, page by page.</summary>
    public IReadOnlyList<PdfReadIssue> Issues { get; }

    /// <summary>True when every character was identified and all content could be decoded. A picture of text is not text and is not reported.</summary>
    public bool IsComplete => Issues.Count == 0;
}
