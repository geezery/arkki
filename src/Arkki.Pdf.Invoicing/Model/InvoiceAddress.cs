namespace Arkki.Pdf.Invoicing;

/// <summary>A postal address.</summary>
public sealed class InvoiceAddress
{
    /// <summary>The street and number, or a post office box.</summary>
    public string? Street { get; set; }
    /// <summary>A second line, such as a floor or a department.</summary>
    public string? Street2 { get; set; }
    /// <summary>A third line.</summary>
    public string? Street3 { get; set; }
    /// <summary>The postal code.</summary>
    public string? PostCode { get; set; }
    /// <summary>The town or city.</summary>
    public string? Town { get; set; }
    /// <summary>A region or state, where the address needs one.</summary>
    public string? Region { get; set; }
    /// <summary>The country as two letters of ISO 3166-1, such as FI. Every message needs it.</summary>
    public string? Country { get; set; }
}
