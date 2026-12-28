using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Invoicing;

/// <summary>Makes a PDF of an invoice, for people to read, and puts the message for programs inside it (Factur-X, ZUGFeRD).</summary>
public static class InvoicePdf
{
    private const string Namespace = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    /// <summary>
    /// Prints an invoice on as many A4 pages as it needs. The document is new and yours to add to: attach files, or call
    /// <see cref="Embed"/> to make it a hybrid invoice. Its creation time is the date of the invoice, so the same invoice gives the
    /// same file.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="options">The fonts, the language and the looks.</param>
    /// <returns>The document, not yet saved. Its objects are packed (<see cref="PdfDocument.CompressObjects"/>), which makes a tagged invoice a third smaller; set it to false for a receiver that reads PDF 1.4 only.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">The sums of the invoice cannot be calculated.</exception>
    public static PdfDocument Render(Invoice invoice, InvoicePdfOptions options)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(options);
        return new InvoiceRenderer(invoice, options).Render();
    }

    /// <summary>
    /// Makes a PDF of an invoice a hybrid one: attaches the same invoice as XML, marks it as another form of the document, says so in
    /// the metadata, and makes the file PDF/A-3. The document may be one from <see cref="Render"/> or of your own layout, as long as it
    /// is new and holds nothing that PDF/A forbids.
    /// </summary>
    /// <param name="document">The document that shows the invoice.</param>
    /// <param name="invoice">The same invoice.</param>
    /// <param name="format"><see cref="InvoiceFormat.FacturX"/> (the default), or <see cref="InvoiceFormat.XRechnungCii"/> for a ZUGFeRD file in the profile XRechnung.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is not one that goes inside a PDF.</exception>
    /// <exception cref="InvalidOperationException"><see cref="InvoiceXml.Check"/> finds errors in the invoice.</exception>
    public static void Embed(PdfDocument document, Invoice invoice, InvoiceFormat format = InvoiceFormat.FacturX)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (format is not (InvoiceFormat.FacturX or InvoiceFormat.XRechnungCii)) throw new ArgumentOutOfRangeException(nameof(format), format, "Only Factur-X and XRechnung in CII go inside a PDF.");
        byte[] xml = InvoiceXml.Write(invoice, format);
        string name = format == InvoiceFormat.FacturX ? "factur-x.xml" : "xrechnung.xml";
        if (document.PdfA is not (PdfAProfile.A3a or PdfAProfile.A3b or PdfAProfile.A3u)) document.PdfA = PdfAProfile.A3b;
        document.Attach(name, xml, "text/xml", "Factur-X invoice").Relationship = PdfAttachmentRelationship.Alternative;
        document.AddXmpSchema(Namespace, "fx", "Factur-X PDFA Extension Schema")
            .Set("DocumentType", "INVOICE", "The type of the hybrid document in capital letters, e.g. INVOICE or ORDER")
            .Set("DocumentFileName", name, "The name of the embedded XML document")
            .Set("Version", format == InvoiceFormat.FacturX ? "1.0" : "3.0", "The actual version of the standard applying to the embedded XML document")
            .Set("ConformanceLevel", format == InvoiceFormat.FacturX ? "EN 16931" : "XRECHNUNG", "The conformance level of the embedded XML document");
    }

    /// <summary>
    /// Says where the halves of a hybrid invoice (Factur-X, ZUGFeRD 2) do not agree. Errors are what a receiver's program stumbles on:
    /// no invoice inside or one under another name than the standard's, an attachment that does not say what it is to the document,
    /// a file that does not claim to be PDF/A-3, and metadata that lacks the four properties of a hybrid invoice or says another file
    /// name or profile than the XML has. Warnings are what the XML says and the text of the pages does not show: the number of the
    /// invoice, the amount to pay however its thousands and decimals are written, and an account to pay to. An empty list means that
    /// nothing was found. Whether the invoice itself is right is another question: give what <see cref="InvoiceXml.Read"/> finds in
    /// the file to <see cref="InvoiceXml.Check"/>. Each finding is one of Arkki's own rules, named <c>ARKKI-HYBRID-…</c>.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF.</param>
    /// <returns>The errors and the warnings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pdf"/> is null.</exception>
    /// <exception cref="InvalidDataException">The file is not a PDF, or it is broken.</exception>
    /// <exception cref="NotSupportedException">The pages are stored in a way Arkki does not read.</exception>
    /// <exception cref="PdfPasswordException">The PDF needs a password.</exception>
    public static IReadOnlyList<InvoiceIssue> Check(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        return HybridCheck.Check(pdf);
    }
}
