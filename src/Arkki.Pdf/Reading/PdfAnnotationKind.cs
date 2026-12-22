namespace Arkki.Pdf.Reading;

/// <summary>What an annotation is: see <see cref="PdfReader.GetAnnotations"/>.</summary>
public enum PdfAnnotationKind
{
    /// <summary>A kind this list does not name, such as a stamp or a drawing; <see cref="PdfAnnotationInfo.Subtype"/> tells which.</summary>
    Other,
    /// <summary>A note shown as an icon that opens.</summary>
    Text,
    /// <summary>Text written straight on the page.</summary>
    FreeText,
    /// <summary>A link to a web address or a place in the document.</summary>
    Link,
    /// <summary>Text marked with a highlighter.</summary>
    Highlight,
    /// <summary>Underlined text.</summary>
    Underline,
    /// <summary>Text struck out.</summary>
    StrikeOut,
    /// <summary>Text underlined with a wavy line.</summary>
    Squiggly,
    /// <summary>A form field's place on the page; <see cref="PdfReader.GetFormFields"/> gives its value.</summary>
    Widget,
}
