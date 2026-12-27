namespace Arkki.Pdf.Reading;

/// <summary>What a <see cref="PdfReadIssue"/> is about.</summary>
public enum PdfReadIssueKind
{
    /// <summary>Characters whose font does not say what they are. They are U+FFFD in the text.</summary>
    UnknownCharacters,

    /// <summary>A part of the page's content that could not be decoded. Its text is missing.</summary>
    UnreadableContent,

    /// <summary>
    /// A picture in a coding Arkki does not decode, such as JBIG2, JPEG 2000 or a progressive JPEG. The text is not
    /// affected; the picture is kept as it is, and redaction removes it whole where an area touches it.
    /// </summary>
    UnreadableImage,
}
