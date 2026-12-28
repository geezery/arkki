namespace Arkki.Pdf.Invoicing;

/// <summary>Something wrong with an invoice, or something to know, for one message format.</summary>
/// <param name="Rule">The rule by its name in the standard, such as BR-CO-10 of EN 16931, PEPPOL-EN16931-R003, BR-DE-15 of XRechnung, or one of Arkki's own that begins with ARKKI.</param>
/// <param name="Message">What is wrong and where.</param>
/// <param name="IsError">True when a receiver would refuse the message; false for a warning.</param>
public sealed record InvoiceIssue(string Rule, string Message, bool IsError = true)
{
    /// <summary>
    /// The business term or group of EN 16931 that the finding is about, such as BT-112 (the total with tax) or BG-25 (a line): the
    /// name under which the standard, the formats' own guides and a receiver's validator know the same place. Null when the finding
    /// is about no single term.
    /// </summary>
    public string? Term { get; init; }

    /// <summary>
    /// The member of the <see cref="Invoice"/> to look at, written as in C# with indexes from zero: <c>Lines[2].UnitPrice</c>,
    /// <c>Seller.VatNumber</c>, <c>Totals.VatBreakdown[0].Tax</c>. It is where the finding shows, and the cause may be in what
    /// that value is compared with. Null when the finding is about the invoice as a whole.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>The rule and the message on one line.</summary>
    public override string ToString() => $"{(IsError ? "" : "warning ")}{Rule}: {Message}";
}
