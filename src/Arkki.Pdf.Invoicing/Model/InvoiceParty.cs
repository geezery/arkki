namespace Arkki.Pdf.Invoicing;

/// <summary>The seller or the buyer.</summary>
public sealed class InvoiceParty
{
    /// <summary>The registered name.</summary>
    public string Name { get; set; } = "";
    /// <summary>The name the business is known by, when it is another.</summary>
    public string? TradingName { get; set; }
    /// <summary>The number in the register of companies, such as a Finnish business ID.</summary>
    public InvoiceIdentifier? CompanyId { get; set; }
    /// <summary>The VAT number, with its country: FI12345671.</summary>
    public string? VatNumber { get; set; }
    /// <summary>The number of a local tax registration, such as the German Steuernummer; in Sweden the words "Godkänd för F-skatt". Of the seller only.</summary>
    public string? TaxRegistration { get; set; }
    /// <summary>More the law wants said of the seller, such as its home town or the register it is in. Of the seller only.</summary>
    public string? LegalInformation { get; set; }
    /// <summary>The electronic address invoices are sent to or from. Peppol and XRechnung need the seller's and the buyer's.</summary>
    public InvoiceIdentifier? ElectronicAddress { get; set; }
    /// <summary>The operator or bank that carries the party's messages in Finland, such as NDEAFIHH. Only Finvoice and TEAPPSXML have it.</summary>
    public string? Operator { get; set; }
    /// <summary>The postal address.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public InvoiceAddress Address { get => field; set => field = value ?? throw new ArgumentNullException(nameof(value)); } = new();
    /// <summary>Who to ask.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public InvoiceContact Contact { get => field; set => field = value ?? throw new ArgumentNullException(nameof(value)); } = new();
}
