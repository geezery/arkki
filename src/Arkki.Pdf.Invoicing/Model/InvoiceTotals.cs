namespace Arkki.Pdf.Invoicing;

/// <summary>The sums of an invoice.</summary>
public sealed record InvoiceTotals
{
    /// <summary>The rows together, without tax.</summary>
    public decimal Lines { get; init; }
    /// <summary>The discounts on the whole invoice.</summary>
    public decimal Allowances { get; init; }
    /// <summary>The charges on the whole invoice.</summary>
    public decimal Charges { get; init; }
    /// <summary>The invoice without tax.</summary>
    public decimal Net { get; init; }
    /// <summary>The tax.</summary>
    public decimal Vat { get; init; }
    /// <summary>The invoice with tax.</summary>
    public decimal Gross { get; init; }
    /// <summary>What is left to pay: the invoice with tax, less what is paid already, rounded as the invoice says.</summary>
    public decimal Payable { get; init; }
    /// <summary>The tax by category and rate, the highest rate first.</summary>
    public IReadOnlyList<VatSubtotal> VatBreakdown { get; init; } = [];
}
