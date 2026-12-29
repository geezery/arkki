namespace Arkki.Pdf.Invoicing;

/// <summary>One row of an invoice.</summary>
public sealed class InvoiceLine
{
    /// <summary>The number of the row; null (the default) numbers them from one.</summary>
    public string? Id { get; set; }
    /// <summary>What is sold.</summary>
    public string Name { get; set; } = "";
    /// <summary>More about what is sold.</summary>
    public string? Description { get; set; }
    /// <summary>A remark on the row.</summary>
    public string? Note { get; set; }
    /// <summary>The seller's number for the item.</summary>
    public string? SellerItemId { get; set; }
    /// <summary>The buyer's number for the item.</summary>
    public string? BuyerItemId { get; set; }
    /// <summary>The item's number in a common list; for a GTIN (EAN) the scheme is 0160.</summary>
    public InvoiceIdentifier? StandardItemId { get; set; }
    /// <summary>The row of the order this is for.</summary>
    public string? OrderLine { get; set; }
    /// <summary>The time the row is for.</summary>
    public InvoicePeriod? Period { get; set; }
    /// <summary>How many or how much. Negative on a row that takes back something.</summary>
    public decimal Quantity { get; set; } = 1;
    /// <summary>The unit as a code of UN/ECE Recommendation 20: C62 one (the default), HUR hour, DAY day, KGM kilogram, MTR metre, LTR litre.</summary>
    public string? Unit { get; set; } = "C62";
    /// <summary>The unit as people write it, such as "h" or "kpl"; null uses what is common for the code. Printed, and sent in Finvoice and TEAPPSXML.</summary>
    public string? UnitText { get; set; }
    /// <summary>The price without tax, for <see cref="PriceQuantity"/> units, after any discount that is in the price. Not negative.</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>How many units the price is for, such as 1000 for screws.</summary>
    public decimal PriceQuantity { get; set; } = 1;
    /// <summary>Discounts and charges of this row.</summary>
    public List<InvoiceAllowance> Allowances { get; } = [];
    /// <summary>The kind of tax.</summary>
    public VatCategory VatCategory { get; set; }
    /// <summary>The rate of tax as a percentage, such as 25.5; zero in every category but the standard one.</summary>
    public decimal VatRate { get; set; }
    /// <summary>The amount of the row without tax. Null (the default) calculates it; a message that was read has the amount it said.</summary>
    public decimal? NetAmount { get; set; }

    /// <summary>The quantity times the price, with the discounts and charges, to the cent.</summary>
    /// <exception cref="InvalidOperationException">The price is for no units at all, or the numbers are too large.</exception>
    public decimal CalculateNet()
    {
        if (PriceQuantity <= 0) throw new InvalidOperationException($"The price of '{Name}' is for {PriceQuantity} units; it must be for more than none.");
        try { return Invoice.Round(Quantity * UnitPrice / PriceQuantity + Allowances.Sum(a => a.Signed)); }
        catch (OverflowException e) { throw new InvalidOperationException($"The numbers of '{Name}' are too large to calculate with.", e); }
    }

    internal decimal Net => NetAmount ?? CalculateNet();
}
