using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Invoicing;

/// <summary>What the codes for payment hold.</summary>
internal static class PaymentCodes
{
    /// <summary>The European QR code for a SEPA credit transfer (EPC069-12), or null when the invoice cannot be paid with one.</summary>
    public static string? Qr(Invoice invoice)
    {
        decimal amount = invoice.Sums.Payable;
        if (invoice.Currency != "EUR" || amount is < 0.01m or > 999_999_999.99m || invoice.Accounts.Find(a => Iban.IsValid(a.Number)) is not { } account) return null;
        string name = Clean(account.Name ?? invoice.Seller.Name, 70), bank = Iban.Compact(account.Bic ?? "");
        if (name.Length == 0) return null;
        if (bank.Length is not (8 or 11) || !bank.All(char.IsAsciiLetterOrDigit)) bank = "";
        string reference = Iban.Compact(invoice.PaymentReference ?? "");
        bool finnish = Iban.IsFinnishReference(reference), structured = finnish || Iban.IsRf(reference);
        // A payment carries a reference or a message, never both; and the version without a BIC is the second one.
        string text = string.Join('\n', "BCD", bank.Length > 0 ? "001" : "002", "1", "SCT", bank, name, Iban.Compact(account.Number), "EUR" + XmlOut.Amount(amount), "",
            structured ? finnish ? reference.TrimStart('0') : reference : "", structured ? "" : Clean(invoice.PaymentReference ?? invoice.Number, 140)).TrimEnd('\n');
        return Encoding.UTF8.GetByteCount(text) <= 331 ? text : null;
    }

    /// <summary>The 54 digits of the Finnish bank barcode, version 4 for a national reference and 5 for an RF one, or null when the account or the reference is not Finnish.</summary>
    public static string? BankBarcode(Invoice invoice)
    {
        string account = Iban.Compact(invoice.Accounts.FirstOrDefault()?.Number ?? ""), reference = Iban.Compact(invoice.PaymentReference ?? "");
        decimal amount = invoice.Sums.Payable;
        if (invoice.Currency != "EUR" || amount <= 0 || !account.StartsWith("FI", StringComparison.Ordinal) || !Iban.IsValid(account)) return null;
        string body;
        if (Iban.IsFinnishReference(reference)) body = "4{0}{1}000" + reference.TrimStart('0').PadLeft(20, '0');
        else if (Iban.IsRf(reference) && reference[2..].All(char.IsAsciiDigit)) body = "5{0}{1}" + reference[2..4] + reference[4..].PadLeft(21, '0');
        else return null;
        // An amount that does not fit is zeros, and the payer types it.
        string cents = amount <= 999_999.99m ? ((long)(Invoice.Round(amount) * 100)).ToString("00000000", CultureInfo.InvariantCulture) : "00000000";
        return string.Format(CultureInfo.InvariantCulture, body, account[2..], cents) + (invoice.DueDate?.ToString("yyMMdd", CultureInfo.InvariantCulture) ?? "000000");
    }

    private static string Clean(string text, int max)
    {
        string clean = string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c)).Trim();
        return clean.Length <= max ? clean : clean[..max].TrimEnd();
    }
}
