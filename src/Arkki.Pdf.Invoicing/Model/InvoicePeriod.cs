namespace Arkki.Pdf.Invoicing;

/// <summary>The time an invoice or a line is for. One of the ends may be open.</summary>
/// <param name="Start">The first day.</param>
/// <param name="End">The last day.</param>
public sealed record InvoicePeriod(DateOnly? Start, DateOnly? End);
