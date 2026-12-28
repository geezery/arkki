namespace Arkki.Pdf.Reading;

/// <summary>
/// What of a document's text and pictures could not be read. Made by <see cref="PdfReader.GetReadReport()"/>. Look at it before you
/// trust the text of a file from outside: a character that cannot be identified is U+FFFD in the text, never a guess.
/// </summary>
public sealed class PdfReadReport
{
    internal PdfReadReport(IReadOnlyList<PdfReadIssue> issues) => Issues = issues;

    /// <summary>Everything found, page by page.</summary>
    public IReadOnlyList<PdfReadIssue> Issues { get; }

    /// <summary>True when nothing was found: all content could be decoded, every character identified, and every picture is in a coding Arkki reads.</summary>
    public bool IsComplete => Issues.Count == 0;

    /// <summary>True when the text is whole, whatever the pictures are: all content could be decoded and every character identified. Words in a picture are not text and are not reported.</summary>
    public bool IsTextComplete => Issues.All(i => i.Kind == PdfReadIssueKind.UnreadableImage);
}
