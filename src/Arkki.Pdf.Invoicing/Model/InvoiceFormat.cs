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
}
