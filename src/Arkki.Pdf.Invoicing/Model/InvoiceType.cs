namespace Arkki.Pdf.Invoicing;

/// <summary>What kind of invoice it is; each value is the code of UNTDID 1001 that the messages carry.</summary>
public enum InvoiceType
{
    /// <summary>An invoice made in parts, such as for construction work (326).</summary>
    Partial = 326,
    /// <summary>An ordinary invoice (380).</summary>
    Invoice = 380,
    /// <summary>A credit note (381). Its amounts are positive, as EN 16931 has them; Finvoice, TEAPPSXML and the Estonian e-invoice write them negative, and Arkki turns the signs.</summary>
    CreditNote = 381,
    /// <summary>An invoice that corrects an earlier one, which <see cref="Invoicing.Invoice.PrecedingInvoices"/> names (384).</summary>
    Corrected = 384,
    /// <summary>An invoice for a payment in advance (386).</summary>
    Prepayment = 386,
    /// <summary>An invoice the buyer makes on behalf of the seller (389).</summary>
    SelfBilled = 389,
}
