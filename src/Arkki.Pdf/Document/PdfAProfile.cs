namespace Arkki.Pdf;

/// <summary>
/// The kind of archival file <see cref="PdfDocument.PdfA"/> asks for: a part of the PDF/A standard (2 or 3) and a level
/// of conformance in it. Part 3 is part 2 that also allows attachments of any type, such as an invoice's XML.
/// </summary>
public enum PdfAProfile
{
    /// <summary>An ordinary PDF.</summary>
    None,
    /// <summary>PDF/A-2b: the pages look the same for ever. No attachments.</summary>
    A2b,
    /// <summary>PDF/A-2u: as <see cref="A2b"/>, and every drawn character can be searched and copied. No attachments.</summary>
    A2u,
    /// <summary>PDF/A-3b: the pages look the same for ever. XML attachments are allowed.</summary>
    A3b,
    /// <summary>PDF/A-3u: as <see cref="A3b"/>, and every drawn character can be searched and copied.</summary>
    A3u,
}
