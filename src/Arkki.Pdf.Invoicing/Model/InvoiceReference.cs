namespace Arkki.Pdf.Invoicing;

/// <summary>An earlier invoice, such as the one a credit note is for.</summary>
/// <param name="Number">Its number.</param>
/// <param name="IssueDate">Its date.</param>
public sealed record InvoiceReference(string Number, DateOnly? IssueDate = null);
