using System.Text.RegularExpressions;

namespace Arkki.Pdf.Invoicing;

/// <content>What XRechnung asks on top of the standard, and the German rules it shares with Peppol.</content>
internal sealed partial class InvoiceRules
{
    [GeneratedRegex(@"^#SKONTO#TAGE=\d+#PROZENT=\d+\.\d{2}(#BASISBETRAG=-?\d+\.\d{2})?#$")]
    private static partial Regex Skonto();

    [GeneratedRegex(@"^[^@\s]+@([^@.\s]+\.)+[^@.\s]+$")]
    private static partial Regex Email();

    [GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9+.\-]+:")]
    private static partial Regex AbsoluteUrl();

    private void Addresses()
    {
        Must(!No(_v.Buyer.ElectronicAddress?.Value), "PEPPOL-EN16931-R010", "The buyer has no electronic address.");
        Must(!No(_v.Seller.ElectronicAddress?.Value), "PEPPOL-EN16931-R020", "The seller has no electronic address.");
    }

    /// <summary>Direct debit needs the reference of its mandate, which the model has no place for: such an invoice would be refused, so it is told here.</summary>
    private void Mandate() => Must(_v.MeansCode is not ("49" or "59"), "PEPPOL-EN16931-R061",
        $"The way to pay is {_v.MeansCode}, direct debit, which needs the reference of a mandate. An invoice of Arkki has no place for one; use a credit transfer (30 or 58).");

    private void XRechnung()
    {
        Addresses();
        Mandate();
        German("BR-DE-", "0", (number, part) => $"BR-DE-{number}-{(char)('a' + part - 1)}");
        Links("BR-TMP-2");
        Must(_v.DeliveryDate is not null || _v.Period is not null || _v.Lines.Count > 0 && _v.Lines.All(l => l.Period is not null), "BR-DE-TMP-32",
            "The invoice should say when it was delivered: the day of delivery, the period of the invoice, or a period on every line.", false);
    }

    /// <summary>The German checks want the address of a linked attachment whole, with its scheme.</summary>
    private void Links(string rule)
    {
        foreach (InvoiceAttachment a in _v.Attachments.Where(a => !No(a.Link)))
            Must(AbsoluteUrl().IsMatch(a.Link!.Trim()), rule, $"The link of the attachment '{a.Id}' is not a whole address, such as one that begins with https:.");
    }

    /// <summary>The German rules, which XRechnung and Peppol number alike. Those in two parts are named differently: BR-DE-24-a and DE-R-024-1.</summary>
    private void German(string prefix, string digits, Func<int, int, string> parted)
    {
        string Rule(int number) => prefix + number.ToString(digits, System.Globalization.CultureInfo.InvariantCulture);
        InvoiceContact contact = _v.Seller.Contact;
        Must(_v.MeansCode is not null, Rule(1), "The invoice does not say how to pay it.");
        Must(!No(_v.Seller.Address.Town), Rule(3), "The seller's address has no town.");
        Must(!No(_v.Seller.Address.PostCode), Rule(4), "The seller's address has no postal code.");
        if (No(contact.Name) && No(contact.Phone) && No(contact.Email)) Must(false, Rule(2), "The seller has no contact: a person or an office, a telephone number and an email address.");
        else
        {
            Must(!No(contact.Name), Rule(5), "The seller has no contact person or office.");
            Must(!No(contact.Phone), Rule(6), "The seller's contact has no telephone number.");
            Must(!No(contact.Email), Rule(7), "The seller's contact has no email address.");
        }
        Must(!No(_v.Buyer.Address.Town), Rule(8), "The buyer's address has no town.");
        Must(!No(_v.Buyer.Address.PostCode), Rule(9), "The buyer's address has no postal code.");
        Must(_v.DeliveryAddress is null || !No(_v.DeliveryAddress.Town), Rule(10), "The address of delivery has no town.");
        Must(_v.DeliveryAddress is null || !No(_v.DeliveryAddress.PostCode), Rule(11), "The address of delivery has no postal code.");
        // The breakdown of the tax needs a rate on every row, and tax outside the scope has none.
        Must(_v.Lines.All(l => l.VatCategory != VatCategory.OutsideScope) && _v.Allowances.All(a => a.VatCategory != VatCategory.OutsideScope), Rule(14),
            "The VAT category O, outside the scope of tax, has no rate, and a German invoice needs one for every category.");
        Must(!No(_v.BuyerReference), Rule(15), "The invoice has no buyer reference; for a public buyer it is the Leitweg-ID.");
        Must(!No(_v.Seller.VatNumber) || !No(_v.Seller.TaxRegistration) || _v.Lines.All(l => l.VatCategory == VatCategory.OutsideScope) && _v.Allowances.All(a => a.VatCategory == VatCategory.OutsideScope), Rule(16),
            "The seller has neither a VAT number nor another number of its tax registration.");
        Must(_v.Type != InvoiceType.Prepayment, Rule(17), "An invoice of the type 386 is not among those used in Germany.", false);
        foreach (string row in (_v.PaymentTerms ?? "").Split('\n').Select(r => r.Trim()).Where(r => r.StartsWith('#')))
            Must(Skonto().IsMatch(row), Rule(18), $"The cash discount '{row}' is not in the form #SKONTO#TAGE=14#PROZENT=2.00#.");
        Must(_v.MeansCode != "58" || _v.Accounts.All(a => Iban.IsValid(a.Number)), Rule(19), "A SEPA credit transfer needs an IBAN.", false);
        Must(_v.MeansCode != "59", Rule(20), "A SEPA direct debit (59) should name the IBAN that is debited, which an invoice of Arkki has no place for.", false);
        List<string> files = [.. _v.Attachments.Select(a => a.FileName).OfType<string>()];
        Must(files.Distinct(StringComparer.OrdinalIgnoreCase).Count() == files.Count, Rule(22), "Two attachments have the same file name.");
        Must(_v.MeansCode is not ("30" or "58") || _v.Accounts.Count > 0, parted(23, 1), "A credit transfer needs an account to pay to.");
        Must(_v.MeansCode is not ("48" or "54" or "55"), parted(24, 1), $"The way to pay is {_v.MeansCode}, a payment card, which needs the number of the card. An invoice of Arkki has no place for one.");
        Must(_v.MeansCode is not ("48" or "54" or "55") || _v.Accounts.Count == 0, parted(24, 2), "An invoice paid by card names no account to pay to.");
        Must(_v.MeansCode != "59", parted(25, 1), "The way to pay is 59, SEPA direct debit, which needs the mandate and the account that is debited. An invoice of Arkki has no place for them.");
        Must(_v.MeansCode != "59" || _v.Accounts.Count == 0, parted(25, 2), "An invoice paid by direct debit names no account to pay to.");
        Must(_v.Type != InvoiceType.Corrected || _v.PrecedingInvoices.Count > 0, Rule(26), "A corrected invoice should name the one it corrects.", false);
        // These two look at the contact when there is one, so a number or an address that is missing is not a right one either.
        bool none = No(contact.Name) && No(contact.Phone) && No(contact.Email);
        Must(none || (contact.Phone ?? "").Count(char.IsAsciiDigit) >= 3, Rule(27), $"'{contact.Phone}' is not a telephone number.", false);
        Must(none || Email().IsMatch((contact.Email ?? "").Trim()), Rule(28), $"'{contact.Email}' is not an email address.", false);
    }
}
