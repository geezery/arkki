namespace Arkki.Pdf.Invoicing;

/// <summary>An invoice that was read from a message.</summary>
public sealed class InvoiceMessage
{
    internal InvoiceMessage(Invoice invoice, InvoiceFormat? format, string? specification, IReadOnlyList<string> notRead, ReadOnlyMemory<byte> xml) =>
        (Invoice, Format, Specification, NotRead, Xml) = (invoice, format, specification, notRead, xml);

    /// <summary>The invoice, with the sums the message said.</summary>
    public Invoice Invoice { get; }
    /// <summary>The format of the message, or null for UBL or CII of some other specification.</summary>
    public InvoiceFormat? Format { get; }
    /// <summary>What the message says it follows, such as urn:cen.eu:en16931:2017; for Finvoice, TEAPPSXML and the Estonian e-invoice the version.</summary>
    public string? Specification { get; }
    /// <summary>
    /// The elements of the message that have a value and no place in <see cref="Invoicing.Invoice"/>, as paths such as
    /// <c>Invoice/OriginatorDocumentReference/ID</c>. An invoice written again would be without them.
    /// </summary>
    public IReadOnlyList<string> NotRead { get; }
    /// <summary>The XML the invoice was read from; for a hybrid PDF the file inside it.</summary>
    public ReadOnlyMemory<byte> Xml { get; }
}
