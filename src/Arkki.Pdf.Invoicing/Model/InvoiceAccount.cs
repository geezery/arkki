namespace Arkki.Pdf.Invoicing;

/// <summary>An account the invoice can be paid to.</summary>
/// <param name="Number">The IBAN, or the number of an account that has none, such as a Swedish bankgiro. Spaces do not matter.</param>
/// <param name="Bic">The BIC of the bank; Finvoice lists the account of the seller only with it. For a bankgiro, <c>SE:BANKGIRO</c>.</param>
/// <param name="Name">The holder of the account, when it is not the seller.</param>
public sealed record InvoiceAccount(string Number, string? Bic = null, string? Name = null);
