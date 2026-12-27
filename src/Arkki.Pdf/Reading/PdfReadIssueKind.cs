namespace Arkki.Pdf.Reading;

/// <summary>What a <see cref="PdfReadIssue"/> is about.</summary>
public enum PdfReadIssueKind
{
    /// <summary>Characters whose font does not say what they are. They are U+FFFD in the text.</summary>
    UnknownCharacters,

    /// <summary>A part of the page's content that could not be decoded. Its text is missing.</summary>
    UnreadableContent,
}
