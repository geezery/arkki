using System.Text.RegularExpressions;

namespace Arkki.Pdf.Invoicing;

/// <content>What Peppol and XRechnung ask on top of the standard.</content>
internal sealed partial class InvoiceRules
{
    [GeneratedRegex(@"^#SKONTO#TAGE=\d+#PROZENT=\d+\.\d{2}(#BASISBETRAG=-?\d+\.\d{2})?#$")]
    private static partial Regex Skonto();

    [GeneratedRegex(@"^[^@\s.][^@\s]*[^@\s.]?@[^@\s.][^@\s]*[^@\s.]$")]
    private static partial Regex Email();

    private void Addresses()
    {
        Must(!No(_v.Buyer.ElectronicAddress?.Value), "PEPPOL-EN16931-R010", "BT-49", "Buyer.ElectronicAddress", "The buyer has no electronic address.");
        Must(!No(_v.Seller.ElectronicAddress?.Value), "PEPPOL-EN16931-R020", "BT-34", "Seller.ElectronicAddress", "The seller has no electronic address.");
    }

    private void Peppol()
    {
        bool german = _v.Seller.Address.Country == "DE" && _v.Buyer.Address.Country == "DE";
        Addresses();
        Must(_v.Notes.Count(n => !No(n)) <= 1 || german, "PEPPOL-EN16931-R002", "BT-22", "Notes", "Peppol takes one note on an invoice. Put them together.");
        Must(!No(_v.BuyerReference) || !No(_v.OrderReference), "PEPPOL-EN16931-R003", "BT-10", "BuyerReference", "The invoice has neither the buyer's reference nor the number of the order.");
        Must(german || _v.Type is not (InvoiceType.Partial or InvoiceType.Corrected or InvoiceType.SelfBilled) || _v.Type == InvoiceType.Corrected && _v.Seller.Address.Country == "SK" && _v.Buyer.Address.Country == "SK",
            "PEPPOL-EN16931-P0112", "BT-3", "Type", $"Peppol takes an invoice of the type {(int)_v.Type} only within Germany{(_v.Type == InvoiceType.Corrected ? " or Slovakia" : "")}.");
        for (int i = 0; i < _v.Lines.Count; i++)
        {
            InvoiceLine l = _v.Lines[i];
            string path = $"Lines[{Index(i)}].Period";
            Must(l.Period?.Start is not { } start || (_v.Period?.Start is not { } from || start >= from) && (_v.Period?.End is not { } to || start <= to), "PEPPOL-EN16931-R110", "BT-134", path, $"The period of '{l.Name}' starts outside that of the invoice.");
            Must(l.Period?.End is not { } end || (_v.Period?.End is not { } last || end <= last) && (_v.Period?.Start is not { } first || end >= first), "PEPPOL-EN16931-R111", "BT-135", path, $"The period of '{l.Name}' ends outside that of the invoice.");
        }
        // The model has no place for the mandate that a direct debit is collected by.
        Must(_v.MeansCode is not ("49" or "59"), "PEPPOL-EN16931-R061", "BT-89", "PaymentMeans", "Peppol wants the mandate of a direct debit, which Arkki cannot write.");
        if (german) German("DE-R-", "000");
        else Must(_v.Seller.Address.Country is not ("DK" or "GR" or "IS" or "IT" or "NL" or "NO" or "SE"), "ARKKI-NATIONAL", null, "Seller.Address.Country", $"Peppol has rules of its own for sellers in {_v.Seller.Address.Country}, which Arkki does not check.", false);
    }

    private void XRechnung()
    {
        Addresses();
        German("BR-DE-", "0");
    }

    /// <summary>The German rules, which XRechnung and Peppol number alike.</summary>
    private void German(string prefix, string digits)
    {
        string Rule(int number) => prefix + number.ToString(digits, System.Globalization.CultureInfo.InvariantCulture);
        InvoiceContact contact = _v.Seller.Contact;
        Must(_v.MeansCode is not null, Rule(1), "BG-16", "PaymentMeans", "The invoice does not say how to pay it.");
        Must(!No(_v.Seller.Address.Town), Rule(3), "BT-37", "Seller.Address.Town", "The seller's address has no town.");
        Must(!No(_v.Seller.Address.PostCode), Rule(4), "BT-38", "Seller.Address.PostCode", "The seller's address has no postal code.");
        Must(!No(contact.Name), Rule(5), "BT-41", "Seller.Contact.Name", "The seller has no contact person or office.");
        Must(!No(contact.Phone), Rule(6), "BT-42", "Seller.Contact.Phone", "The seller's contact has no telephone number.");
        Must(!No(contact.Email), Rule(7), "BT-43", "Seller.Contact.Email", "The seller's contact has no email address.");
        Must(!No(_v.Buyer.Address.Town), Rule(8), "BT-52", "Buyer.Address.Town", "The buyer's address has no town.");
        Must(!No(_v.Buyer.Address.PostCode), Rule(9), "BT-53", "Buyer.Address.PostCode", "The buyer's address has no postal code.");
        Must(_v.DeliveryAddress is null || !No(_v.DeliveryAddress.Town), Rule(10), "BT-77", "DeliveryAddress.Town", "The address of delivery has no town.");
        Must(_v.DeliveryAddress is null || !No(_v.DeliveryAddress.PostCode), Rule(11), "BT-78", "DeliveryAddress.PostCode", "The address of delivery has no postal code.");
        Must(!No(_v.BuyerReference), Rule(15), "BT-10", "BuyerReference", "The invoice has no buyer reference; for a public buyer it is the Leitweg-ID.");
        Must(_v.Type != InvoiceType.Prepayment, Rule(17), "BT-3", "Type", "An invoice of the type 386 is not among those used in Germany.", false);
        foreach (string row in (_v.PaymentTerms ?? "").Split('\n').Select(r => r.Trim()).Where(r => r.StartsWith('#')))
            Must(Skonto().IsMatch(row), Rule(18), "BT-20", "PaymentTerms", $"The cash discount '{row}' is not in the form #SKONTO#TAGE=14#PROZENT=2.00#.");
        Must(_v.MeansCode != "58" || _v.Accounts.All(a => Iban.IsValid(a.Number)), Rule(19), "BT-84", "Accounts", "A SEPA credit transfer needs an IBAN.", false);
        List<string> files = [.. _v.Attachments.Select(a => a.FileName).OfType<string>()];
        Must(files.Distinct(StringComparer.OrdinalIgnoreCase).Count() == files.Count, Rule(22), "BT-125", "Attachments", "Two attachments have the same file name.");
        Must(_v.Type != InvoiceType.Corrected || _v.PrecedingInvoices.Count > 0, Rule(26), "BG-3", "PrecedingInvoices", "A corrected invoice should name the one it corrects.", false);
        Must(No(contact.Phone) || contact.Phone!.Count(char.IsAsciiDigit) >= 3, Rule(27), "BT-42", "Seller.Contact.Phone", $"'{contact.Phone}' is not a telephone number.", false);
        Must(No(contact.Email) || Email().IsMatch(contact.Email!.Trim()), Rule(28), "BT-43", "Seller.Contact.Email", $"'{contact.Email}' is not an email address.", false);
    }
}
