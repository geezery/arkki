namespace Arkki.Pdf.Invoicing;

/// <summary>Something wrong with an invoice, or something to know, for one message format.</summary>
/// <param name="Rule">The rule by its name in the standard, such as BR-CO-10 of EN 16931, PEPPOL-EN16931-R003, BR-DE-15 of XRechnung, or one of Arkki's own that begins with ARKKI.</param>
/// <param name="Message">What is wrong and where.</param>
/// <param name="IsError">True when a receiver would refuse the message; false for a warning.</param>
public sealed record InvoiceIssue(string Rule, string Message, bool IsError = true)
{
    /// <summary>The rule and the message on one line.</summary>
    public override string ToString() => $"{(IsError ? "" : "warning ")}{Rule}: {Message}";
}
