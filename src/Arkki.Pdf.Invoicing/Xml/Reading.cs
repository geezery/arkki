namespace Arkki.Pdf.Invoicing;

/// <summary>What the readers of the messages share.</summary>
internal static class Reading
{
    public static InvoiceType Type(string? code) => int.TryParse(code, out int number) && Enum.IsDefined((InvoiceType)number) ? (InvoiceType)number
        : code is null ? InvoiceType.Invoice : throw new NotSupportedException($"The message is of the type {code}, which is not among the invoices Arkki reads (326, 380, 381, 384, 386 and 389).");

    public static InvoiceIdentifier? Identifier(XmlIn? element, string attribute = "schemeID") => element?.Value is { } value ? new(value, element.Attribute(attribute)) : null;

    public static byte[] Base64(string text)
    {
        try { return Convert.FromBase64String(text); }
        catch (FormatException e) { throw new InvalidDataException("An attachment of the invoice is not in Base64.", e); }
    }

    /// <summary>Adds the reasons why no tax is charged, but not those Arkki would write by itself.</summary>
    public static void Exemption(Invoice invoice, VatCategory category, string? reason, string? code)
    {
        if (reason is null && code is null) return;
        if (Codes.Exemption(invoice, category) is { } own && own.Reason == reason && own.Code == code) return;
        invoice.VatExemptions.Add(new(category, reason, code));
    }

    /// <summary>A payment reference as a message carries it: one of the two kinds a bank reads is written without the spaces a paper has.</summary>
    public static string? Reference(string? reference) =>
        reference is not null && (Iban.IsRf(reference) || Iban.IsFinnishReference(reference)) ? Iban.Compact(reference) : reference;

    public static void Account(Invoice invoice, InvoiceAccount account)
    {
        if (invoice.Accounts.Contains(account)) return;
        // Each is compared with those before it, and no invoice is paid to a thousand accounts.
        if (invoice.Accounts.Count >= 1000) throw new InvalidDataException("The invoice names more accounts to pay to than any invoice does.");
        invoice.Accounts.Add(account);
    }

    /// <summary>The way to pay, unless it is the one Arkki chooses by itself.</summary>
    public static void Means(Invoice invoice, string? code)
    {
        if (code is not null && code != invoice.MeansCode) invoice.PaymentMeans = code;
    }
}
