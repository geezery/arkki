namespace Arkki.Pdf;

/// <summary>The redacted file and what was removed to make it.</summary>
public sealed class PdfRedactionResult
{
    internal PdfRedactionResult(byte[] pdf, IReadOnlyList<PdfRedactionAreaReport> areas, IReadOnlyList<string> removedFromDocument,
        int annotationsWithText, int fieldsWithText)
    {
        Pdf = pdf;
        Areas = areas;
        RemovedFromDocument = removedFromDocument;
        AnnotationsWithText = annotationsWithText;
        FieldsWithText = fieldsWithText;
    }

    /// <summary>The new file. It holds none of the source's earlier revisions and is not encrypted.</summary>
    public byte[] Pdf { get; }

    /// <summary>One report for each marked area, in the order the plan marked them; areas of a text follow, page by page.</summary>
    public IReadOnlyList<PdfRedactionAreaReport> Areas { get; }

    /// <summary>
    /// The items of the document the source had and the new file does not, such as "XMP metadata", "Document
    /// information", "Bookmarks", "Named destinations", "Attachments", "Signatures" and "Structure tree".
    /// </summary>
    public IReadOnlyList<string> RemovedFromDocument { get; }

    /// <summary>Annotations removed anywhere in the document because their text holds a text given to <see cref="PdfRedactionPlan.Text"/>.</summary>
    public int AnnotationsWithText { get; }

    /// <summary>Form fields removed with their widgets because their value or names hold a text given to <see cref="PdfRedactionPlan.Text"/>.</summary>
    public int FieldsWithText { get; }
}
