namespace Arkki.Pdf;

/// <summary>
/// What an attached file is to the document it is attached to (the PDF's /AFRelationship). Programs that read hybrid
/// documents, such as an invoice with its data attached, look at it to tell the data from other attachments.
/// </summary>
public enum PdfAttachmentRelationship
{
    /// <summary>The file the document was made from, such as the text a report was typeset from.</summary>
    Source,
    /// <summary>The data the document shows, such as the figures behind a table.</summary>
    Data,
    /// <summary>The same content in another form, such as an invoice as XML next to its printed pages.</summary>
    Alternative,
    /// <summary>Something that adds to the document, such as a more detailed appendix.</summary>
    Supplement,
    /// <summary>The relationship is not known or fits none of the others.</summary>
    Unspecified,
}
