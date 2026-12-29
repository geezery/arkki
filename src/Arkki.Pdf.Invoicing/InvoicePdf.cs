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
    /// Makes a PDF of an invoice a hybrid one: attaches the same invoice as XML, marks it as another form of the document (for the
    /// two profiles without lines, as data beside it), says so in the metadata, and makes the file PDF/A-3. The document may be one from <see cref="Render"/> or of your own layout, as long as it
    /// is new and holds nothing that PDF/A forbids.
    /// </summary>
    /// <param name="document">The document that shows the invoice.</param>
    /// <param name="invoice">The same invoice.</param>
    /// <param name="format">
    /// <see cref="InvoiceFormat.FacturX"/> (the default, the profile EN 16931), another profile of Factur-X (<see cref="InvoiceFormat.FacturXMinimum"/>,
    /// <see cref="InvoiceFormat.FacturXBasicWl"/>, <see cref="InvoiceFormat.FacturXBasic"/>, <see cref="InvoiceFormat.FacturXExtended"/>), or
    /// <see cref="InvoiceFormat.XRechnungCii"/> for a ZUGFeRD file in the profile XRechnung.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is not one that goes inside a PDF.</exception>
    /// <exception cref="InvalidOperationException"><see cref="InvoiceXml.Check"/> finds errors in the invoice.</exception>
    public static void Embed(PdfDocument document, Invoice invoice, InvoiceFormat format = InvoiceFormat.FacturX)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Specifications.ProfileName(format) is not { } level) throw new ArgumentOutOfRangeException(nameof(format), format, "Only Factur-X in one of its profiles and XRechnung in CII go inside a PDF.");
        byte[] xml = InvoiceXml.Write(invoice, format);
        string name = format == InvoiceFormat.XRechnungCii ? "xrechnung.xml" : "factur-x.xml";
        if (document.PdfA is not (PdfAProfile.A3a or PdfAProfile.A3b or PdfAProfile.A3u)) document.PdfA = PdfAProfile.A3b;
        // The two smallest profiles are not the whole invoice, so their XML is data that goes with the PDF and not another form of it.
        document.Attach(name, xml, "text/xml", "Factur-X invoice").Relationship =
            format is InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl ? PdfAttachmentRelationship.Data : PdfAttachmentRelationship.Alternative;
        document.AddXmpSchema(Namespace, "fx", "Factur-X PDFA Extension Schema")
            .Set("DocumentType", "INVOICE", "The type of the hybrid document in capital letters, e.g. INVOICE or ORDER")
            .Set("DocumentFileName", name, "The name of the embedded XML document")
            .Set("Version", format == InvoiceFormat.XRechnungCii ? "3.0" : "1.0", "The actual version of the standard applying to the embedded XML document")
            .Set("ConformanceLevel", level, "The conformance level of the embedded XML document");
    }
}
