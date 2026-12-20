using System.Globalization;
using System.Text;

namespace Arkki.Samples.Finvoice;

/// <summary>
/// The contents of the payment QR code on a credit transfer form: the European Payments Council's
/// "Quick Response Code" for a SEPA credit transfer (EPC069-12), as Finance Finland's
/// "Guidelines for the QR code in the Credit Transfer Forms" (July 2015) applies it. A mobile bank
/// reads it into a payment the payer only has to accept.
/// </summary>
public static class PaymentQr
{
    /// <summary>The most the code may hold, in UTF-8 bytes: a version 13 QR code at error correction level M.</summary>
    public const int MaxBytes = 331;
    public const decimal MaxAmount = 999_999_999.99m;

    /// <summary>
    /// Builds the text of the code: twelve lines separated by line feeds, with the empty ones at the
    /// end left out. Returns null when there is nothing to pay to (no beneficiary name or no valid
    /// IBAN) or the text would not fit.
    /// </summary>
    /// <param name="bic">The beneficiary bank's BIC. Version 001 of the code needs it; without one the code is version 002, where it is optional.</param>
    /// <param name="amount">Left out of the code unless it is between 0.01 and <see cref="MaxAmount"/>; the payer then enters it.</param>
    /// <param name="reference">A national or RF reference. An invalid one is left out, and the message is used in its place.</param>
    /// <param name="message">A free message of up to 140 characters, used only when there is no reference: a payment carries one or the other.</param>
    /// <param name="dueDate">Given to the payer's bank as the requested execution date.</param>
    public static string? TryBuild(string iban, string? bic, string name, decimal? amount, string? reference, string? message, DateOnly? dueDate)
    {
        string account = Iban.Normalize(iban);
        name = Clean(name, 70);
        if (!Iban.IsValid(account) || name.Length == 0) return null;

        string bank = bic is null ? "" : Iban.Normalize(bic);
        if (bank.Length is not (8 or 11) || !bank.All(char.IsAsciiLetterOrDigit)) bank = "";

        string structured = reference is not null && PaymentReference.IsValid(reference) ? PaymentReference.Normalize(reference) : "";
        // A national reference is printed without its leading zeros and paid the same way.
        if (structured.Length > 0 && !PaymentReference.IsRf(structured)) structured = structured.TrimStart('0');

        string[] lines =
        [
            "BCD",
            bank.Length > 0 ? "001" : "002",
            "1", // the character set: UTF-8
            "SCT",
            bank,
            name,
            account,
            amount is { } a && decimal.Round(a, 2, MidpointRounding.AwayFromZero) is >= 0.01m and <= MaxAmount and var rounded
                ? "EUR" + rounded.ToString("0.00", CultureInfo.InvariantCulture)
                : "",
            "", // the purpose code, which an invoice does not have
            structured,
            structured.Length == 0 && message is not null ? Clean(message, 140) : "",
            dueDate is { } due ? "ReqdExctnDt/" + due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "",
        ];
        string text = string.Join('\n', lines).TrimEnd('\n');
        return Encoding.UTF8.GetByteCount(text) <= MaxBytes ? text : null;
    }

    /// <summary>One line of the code: no line breaks or other control characters, and no more than <paramref name="max"/> characters.</summary>
    private static string Clean(string text, int max)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text) sb.Append(char.IsControl(c) ? ' ' : c);
        string cleaned = sb.ToString().Trim();
        return cleaned.Length <= max ? cleaned : cleaned[..max].TrimEnd();
    }
}
