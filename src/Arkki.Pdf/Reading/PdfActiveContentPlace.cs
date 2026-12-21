namespace Arkki.Pdf.Reading;

/// <summary>Where in a document active content was found: see <see cref="PdfReader.GetActiveContent"/>.</summary>
public enum PdfActiveContentPlace
{
    /// <summary>In an object that none of the other places leads to: left over, or put where viewers may not look.</summary>
    Elsewhere,
    /// <summary>What the document does when it is opened.</summary>
    DocumentOpen,
    /// <summary>What the document does when it is closed, saved or printed.</summary>
    DocumentEvent,
    /// <summary>The document's list of named scripts, which run when it is opened.</summary>
    ScriptList,
    /// <summary>The document's list of attachments.</summary>
    Attachments,
    /// <summary>The form as a whole.</summary>
    Form,
    /// <summary>A form field.</summary>
    FormField,
    /// <summary>A page: what it does when it is opened or closed.</summary>
    Page,
    /// <summary>An annotation on a page, such as a link.</summary>
    Annotation,
    /// <summary>A bookmark.</summary>
    Bookmark,
}
