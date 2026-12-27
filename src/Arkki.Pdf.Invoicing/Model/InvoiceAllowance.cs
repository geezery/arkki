namespace Arkki.Pdf.Invoicing;

/// <summary>A discount, or a charge such as freight, on a line or on the whole invoice.</summary>
public sealed class InvoiceAllowance
{
    /// <summary>False for a discount, which is taken off; true for a charge, which is added.</summary>
    public bool IsCharge { get; set; }
    /// <summary>The amount without tax, always positive.</summary>
    public decimal Amount { get; set; }
    /// <summary>What <see cref="Percent"/> is taken of. Give both or neither.</summary>
    public decimal? BaseAmount { get; set; }
    /// <summary>The amount as a percentage of <see cref="BaseAmount"/>.</summary>
    public decimal? Percent { get; set; }
    /// <summary>What it is for. A reason or a code is needed.</summary>
    public string? Reason { get; set; }
    /// <summary>The code of the reason: UNTDID 5189 for a discount (95 discount), UNTDID 7161 for a charge (FC freight).</summary>
    public string? ReasonCode { get; set; }
    /// <summary>The kind of tax. On a line it is the line's own, and this does not count.</summary>
    public VatCategory VatCategory { get; set; }
    /// <summary>The rate of tax as a percentage. On a line it is the line's own, and this does not count.</summary>
    public decimal VatRate { get; set; }

    /// <summary>The amount as it changes the total.</summary>
    internal decimal Signed => IsCharge ? Amount : -Amount;
}
