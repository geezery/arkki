namespace Arkki.Pdf.Invoicing;

/// <summary>A person or an office to ask about the invoice.</summary>
public sealed class InvoiceContact
{
    /// <summary>The name of the person or office.</summary>
    public string? Name { get; set; }
    /// <summary>The telephone number.</summary>
    public string? Phone { get; set; }
    /// <summary>The email address.</summary>
    public string? Email { get; set; }
}
