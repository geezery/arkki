namespace Arkki.Pdf.Invoicing;

/// <summary>The messages an invoice can be written as.</summary>
public enum InvoiceFormat
{
    /// <summary>Finvoice 3.0, which Finnish banks and operators carry.</summary>
    Finvoice,
    /// <summary>Peppol BIS Billing 3.0 in UBL 2.1, sent in the Peppol network in most of Europe.</summary>
    PeppolBis,
    /// <summary>XRechnung 3.0 in UBL 2.1, for public buyers in Germany.</summary>
    XRechnungUbl,
    /// <summary>XRechnung 3.0 in UN/CEFACT Cross Industry Invoice.</summary>
    XRechnungCii,
    /// <summary>The XML inside a Factur-X or ZUGFeRD PDF, in the profile EN 16931 (in Germany also called Comfort).</summary>
    FacturX,
    /// <summary>
    /// Factur-X or ZUGFeRD in the profile Minimum: the parties, the number, the date and the sums, and nothing else. It helps a buyer
    /// book what the PDF shows; by German law it is not an invoice.
    /// </summary>
    FacturXMinimum,
    /// <summary>Factur-X or ZUGFeRD in the profile Basic WL: the whole invoice without its lines. Like Minimum, a help in booking and not an invoice by German law.</summary>
    FacturXBasicWl,
    /// <summary>Factur-X or ZUGFeRD in the profile Basic: an invoice with its lines, without attachments, contacts and the numbers of items and orders.</summary>
    FacturXBasic,
    /// <summary>Factur-X or ZUGFeRD in the profile Extended: all of EN 16931, and of what the standard has no place for, the interest on late payment.</summary>
    FacturXExtended,
    /// <summary>
    /// The Estonian e-invoice (e-arve, EVS 923), which Estonian operators and banks carry: version 1.2 with the extensions of
    /// EN 16931 (1.2.EN), so that a program that knows only the Estonian elements reads it too.
    /// </summary>
    EstonianEInvoice,
    /// <summary>
    /// TEAPPSXML 3.0, the message of Tietoevry's invoice centre and the other Finnish e-invoice beside Finvoice. It is written in
    /// ISO-8859-1, as its guide wants, and carries its attachments as files beside the message.
    /// </summary>
    TeappsXml,
}
