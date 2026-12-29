namespace Arkki.Pdf.Invoicing;

/// <summary>
/// A document that goes with the invoice, such as a list of hours: inside the message, or behind a link. Finvoice sends attachments
/// in a message of their own, so it carries none. TEAPPSXML names a file and carries it beside the message; one read from there has
/// its name and no content.
/// </summary>
/// <param name="Id">What the document is called or numbered.</param>
/// <param name="Description">What it is, in words.</param>
public sealed record InvoiceAttachment(string Id, string? Description = null)
{
    /// <summary>The name of the file, when it is inside the message.</summary>
    public string? FileName { get; init; }
    /// <summary>The kind of the file. Peppol takes application/pdf, image/png, image/jpeg, text/csv and the spreadsheets of Excel and OpenDocument.</summary>
    public string? MediaType { get; init; }
    /// <summary>The file itself.</summary>
    public byte[]? Content { get; init; }
    /// <summary>The address where the document is, when it is not inside. Arkki never opens it.</summary>
    public string? Link { get; init; }
}
