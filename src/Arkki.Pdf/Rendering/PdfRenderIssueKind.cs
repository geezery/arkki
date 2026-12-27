namespace Arkki.Pdf.Reading;

/// <summary>What a <see cref="PdfRenderIssue"/> is about.</summary>
public enum PdfRenderIssueKind
{
    /// <summary>
    /// The file does not have the font, only its name, and letters of a similar one were drawn. The words are the same and
    /// stand in the same places; the shapes of the letters differ. <see cref="PdfRenderOptions.FindFont"/> can give the right one.
    /// </summary>
    FontReplaced,

    /// <summary>Characters that are not in the picture: their font is damaged, or no font at hand has them.</summary>
    CharacterNotDrawn,

    /// <summary>A picture on the page that was left out, because it is in a coding Arkki does not decode, such as JBIG2, JPEG 2000 or a progressive JPEG, or is damaged.</summary>
    ImageNotDrawn,

    /// <summary>A part of the page that was left out: content, a pattern or a shading that could not be read, or an annotation that does not say how it looks.</summary>
    ContentNotDrawn,

    /// <summary>Something that was drawn in a simpler way than the file asks for, such as a group whose parts are to cut each other out.</summary>
    Simplified,
}
