using System.Globalization;
using System.Text.RegularExpressions;

namespace Arkki.Pdf.Invoicing;

/// <content>
/// The rules Peppol BIS Billing has for the sellers of one country: Norway, Denmark, Italy, Sweden, Greece, Iceland, the
/// Netherlands and Slovakia (Germany's are with XRechnung, which shares them). Each rule looks at the message as Arkki writes it,
/// so a rule on something the model has no place for, such as a tax representative, has nothing to find and is not here.
/// </content>
internal sealed partial class InvoiceRules
{
    [GeneratedRegex(@"^[0-9]{9}MVA$")]
    private static partial Regex NorwegianVat();

    [GeneratedRegex(@"^[A-Z0-9]{11,16}$")]
    private static partial Regex ItalianRegistration();

    private bool Credit => _v.Type == InvoiceType.CreditNote;

    /// <summary>The reference of the payment as the message carries it.</summary>
    private string PaymentId => Reading.Reference(_v.PaymentReference)?.Trim() ?? "";

    private void National(string from, string to)
    {
        string seller = _v.Seller.Address.Country ?? "", buyer = _v.Buyer.Address.Country ?? "";
        if (from == "NO") Norway();
        if (seller == "DK") Denmark(domestic: buyer == "DK");
        if (from == "IT") Italy();
        if (seller == "SE") Sweden(domestic: buyer == "SE");
        if (from is "GR" or "EL") Greece(toGreece: to is "GR" or "EL");
        if (seller == "IS") Iceland(domestic: buyer == "IS");
        if (seller == "NL") Netherlands(domestic: buyer == "NL");
        if (seller == "SK" && buyer == "SK") Slovakia();
        if (from == "SK" && to == "SK") Must(_v.Type != InvoiceType.Corrected || _v.PrecedingInvoices.Count > 0, "SK-R-001", "A corrected invoice within Slovakia should name the one it corrects.", false);
    }

    /// <summary>The street, the town and the postal code, where a country asks for all three.</summary>
    private static bool Whole(InvoiceAddress a) => !No(a.Street) && !No(a.Town) && !No(a.PostCode);

    private void Norway()
    {
        InvoiceParty s = _v.Seller;
        Must(s.TaxRegistration?.Trim() == "Foretaksregisteret", "NO-R-002", "Most Norwegian sellers must say Foretaksregisteret on an invoice: give it as the seller's TaxRegistration.", false);
        if (s.VatNumber?.Trim() is { } vat && vat.StartsWith("NO", StringComparison.Ordinal))
            Must(NorwegianVat().IsMatch(vat[2..]) && CheckDigits.Norwegian(vat[2..11]), "NO-R-001", $"The VAT number of the seller, '{vat}', is not NO, a Norwegian organisation number of nine digits and MVA.");
    }

    private void Denmark(bool domestic)
    {
        InvoiceParty s = _v.Seller;
        Must(!No(s.CompanyId?.Value), "DK-R-002", "A Danish seller gives its CVR number as its company number.");
        Must(s.CompanyId is null || No(s.CompanyId.Value) || s.CompanyId.Scheme == "0184", "DK-R-014", "The company number of a Danish seller is a CVR number, of the list 0184.");
        Must(!Credit || !domestic || _v.Sums.Payable >= 0, "DK-R-016", "A Danish credit note cannot have a negative amount to pay.");
        if (!domestic) return;
        Must(_v.Buyer.CompanyId is null || No(_v.Buyer.CompanyId.Value) || _v.Buyer.CompanyId.Scheme == "0184", "DK-R-017", "The company number of a Danish buyer is a CVR number, of the list 0184.");
        foreach (InvoiceAllowance a in _v.Allowances.Concat(_v.Lines.SelectMany(l => l.Allowances)).Where(a => a.ReasonCode?.Trim() == "ZZZ"))
            Must(a.Reason?.Trim() is { } reason && (reason.Length == 4 && CheckDigits.IsNumber(reason) && !reason.StartsWith('-') || reason.Contains('#') && !reason.StartsWith('#') && !reason.EndsWith('#')), "DK-R-004",
                $"A Danish tax that is not VAT has the code ZZZ, and its reason is the four digits of the tax or has a # inside it; '{a.Reason}' is neither.");
        // The rules on the way to pay are for invoices; a credit note is not paid by its receiver.
        if (Credit || UblWriter.Means(_v) is not { } means) return;
        string id = PaymentId;
        Must(means is "1" or "10" or "31" or "42" or "48" or "49" or "50" or "58" or "59" or "93" or "97", "DK-R-005", $"Within Denmark the way to pay is one of 1, 10, 31, 42, 48, 49, 50, 58, 59, 93 and 97, not {means}.");
        Must(means != "49", "DK-R-007", "Danish direct debit (49) needs a mandate and the account that is debited. An invoice of Arkki has no place for them.");
        foreach (InvoiceAccount? account in _v.Accounts.DefaultIfEmpty<InvoiceAccount?>(null))
        {
            string number = Iban.Compact(account?.Number ?? "");
            if (means is "31" or "42") Must(number.Length > 0 && !No(account?.Bic), "DK-R-006", "A Danish bank transfer (31 or 42) needs the account number and the registration number of the bank; give the registration number as the account's Bic.");
            if (means == "50")
            {
                Must(id.Length >= 3 && id[..3] is "01#" or "04#" or "15#" && number.Length is 7 or 8 && number.All(char.IsAsciiDigit), "DK-R-008", "A Danish giro payment (50) needs a reference that begins with 01#, 04# or 15# and a giro account of 7 or 8 digits.");
                Must(id.Length < 3 || id[..3] is not ("04#" or "15#") || id.Length == 19, "DK-R-009", $"A giro reference that begins with 04# or 15# has 16 digits after it, and '{id}' has not.");
            }
            if (means == "93")
            {
                Must(id.Length >= 3 && id[..3] is "71#" or "73#" or "75#" && number.Length == 8, "DK-R-010", "A Danish FIK payment (93) needs a reference that begins with 71#, 73# or 75# and a creditor number of 8 digits as its account.");
                Must(id.Length < 3 || id[..3] is not ("71#" or "75#") || id.Length is 18 or 19, "DK-R-011", $"A FIK reference that begins with 71# or 75# has 15 or 16 digits after it, and '{id}' has not.");
            }
        }
    }

    private void Italy()
    {
        InvoiceParty s = _v.Seller;
        Must(No(s.TaxRegistration) || ItalianRegistration().IsMatch(s.TaxRegistration!.Trim()), "IT-R-001", $"The tax registration of an Italian seller has 11 to 16 capital letters and digits, and '{s.TaxRegistration}' has not.");
        Must(!No(s.Address.Street), "IT-R-002", "The address of an Italian seller has a street.");
        Must(!No(s.Address.Town), "IT-R-003", "The address of an Italian seller has a town.");
        Must(!No(s.Address.PostCode), "IT-R-004", "The address of an Italian seller has a postal code.");
    }

    private void Sweden(bool domestic)
    {
        InvoiceParty s = _v.Seller;
        string vat = s.VatNumber?.Trim() ?? "";
        bool swedishVat = vat.StartsWith("SE", StringComparison.Ordinal);
        if (swedishVat)
        {
            Must(vat.Length == 14, "SE-R-001", $"A Swedish VAT number has 14 characters, and '{vat}' has {vat.Length}.");
            Must(vat.Length > 2 && CheckDigits.IsNumber(vat[2..Math.Min(vat.Length, 14)]), "SE-R-002", $"A Swedish VAT number is SE and twelve digits, and '{vat}' is not.");
        }
        if (s.CompanyId?.Value.Trim() is { Length: > 0 } number)
        {
            Must(CheckDigits.IsNumber(number), "SE-R-003", $"A Swedish organisation number is digits only, and '{number}' is not.");
            Must(number.Length == 10, "SE-R-004", $"A Swedish organisation number has 10 digits, and '{number}' has {number.Length}.");
            Must(CheckDigits.Swedish(number), "SE-R-013", $"The last digit of the Swedish organisation number '{number}' does not check the others.");
            Must(No(s.TaxRegistration) || s.TaxRegistration!.Trim().ToUpperInvariant() == "GODKÄND FÖR F-SKATT", "SE-R-005", "The tax registration of a Swedish seller is the words Godkänd för F-skatt.");
        }
        if (swedishVat && domestic)
            foreach (decimal rate in _v.Lines.Where(l => l.VatCategory == VatCategory.Standard).Select(l => l.VatRate).Concat(_v.Allowances.Where(a => a.VatCategory == VatCategory.Standard).Select(a => a.VatRate))
                .Concat((_v.Totals?.VatBreakdown ?? []).Where(t => t.Category == VatCategory.Standard).Select(t => t.Rate)).Distinct())
                Must(rate is 25 or 12 or 6, "SE-R-006", $"Within Sweden the rates of VAT are 25, 12 and 6 %, not {N(rate)} %.");
        string? means = UblWriter.Means(_v);
        if (means == "30")
            foreach (InvoiceAccount account in _v.Accounts)
            {
                string id = Iban.Compact(account.Number);
                if (account.Bic?.Trim() == "SE:PLUSGIRO")
                {
                    Must(CheckDigits.IsNumber(id), "SE-R-007", $"A plusgiro number is digits only, and '{account.Number}' is not.", false);
                    Must(id.Length is >= 2 and <= 8, "SE-R-010", $"A plusgiro number has 2 to 8 digits, and '{account.Number}' has not.", false);
                }
                if (account.Bic?.Trim() == "SE:BANKGIRO")
                {
                    Must(CheckDigits.IsNumber(id), "SE-R-008", $"A bankgiro number is digits only, and '{account.Number}' is not.", false);
                    Must(id.Length is 7 or 8, "SE-R-009", $"A bankgiro number has 7 or 8 digits, and '{account.Number}' has not.", false);
                }
            }
        Must(means is not ("50" or "56"), "SE-R-011", "A Swedish bankgiro or plusgiro is told with the way to pay 30 and SE:BANKGIRO or SE:PLUSGIRO as the account's Bic.", false);
        Must(!domestic || means != "31", "SE-R-012", "Within Sweden a credit transfer should have the code 30.", false);
    }

    private void Greece(bool toGreece)
    {
        InvoiceParty s = _v.Seller, b = _v.Buyer;
        string vat = s.VatNumber?.Trim() ?? "";
        string[] parts = _v.Number.Trim().Split('|');
        string Part(int index) => index < parts.Length ? parts[index] : "";
        Must(parts.Length == 6, "GR-R-001-1", "The number of a Greek invoice has six parts with | between them: the tax number, the date, the branch, the type, the series and the number.");
        Must(Part(0).Trim().Length == 9 && CheckDigits.Greek(Part(0)) && vat.Length >= 11 && Part(0) == vat[2..11], "GR-R-001-2", "The first part of the number of a Greek invoice is the tax number of the seller.");
        Must(_v.IssueDate is { } day && Part(1) == day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), "GR-R-001-3", "The second part of the number of a Greek invoice is its date, as 27/12/2026.");
        Must(Part(2).Length > 0 && Part(2).All(char.IsAsciiDigit), "GR-R-001-4", "The third part of the number of a Greek invoice, the branch, is a whole number from zero up.");
        Must(Part(4).Length > 0, "GR-R-001-6", "The fifth part of the number of a Greek invoice, the series, is empty.");
        Must(Part(5).Length > 0, "GR-R-001-7", "The sixth part of the number of a Greek invoice, the number in the series, is empty.");
        Must(!No(s.TradingName), "GR-R-002", "A Greek seller gives its full registered name as its TradingName too, for that is where the Greek rules look.");
        bool greekVat = vat.StartsWith("EL", StringComparison.Ordinal) && CheckDigits.Greek(vat[2..]);
        Must(greekVat || vat.Length == 0, "GR-R-003", $"The VAT number of a Greek seller is EL and its tax number of nine digits, and '{vat}' is not.");
        Must(greekVat, "GR-S-011", "A Greek seller should give its VAT number: EL and its tax number of nine digits.", false);
        Must(!No(b.TradingName), "GR-R-005", "A Greek seller gives the full name of the buyer as the buyer's TradingName too.");
        if (s.ElectronicAddress is { } address && !No(address.Value))
            Must(address.Scheme == "9933" && CheckDigits.Greek(address.Value.Trim()), "GR-R-009", "The electronic address of a Greek seller is its tax number, of the list 9933.");
        List<InvoiceAttachment> links = [.. _v.Attachments.Where(a => a.Description?.Trim() == "##INVOICE|URL##")];
        foreach (InvoiceAttachment link in links) Must(!No(link.Link), "GR-R-008-3", "The attachment ##INVOICE|URL## of a Greek invoice needs its Link.");
        if (s.Address.Country == "GR")
        {
            List<InvoiceAttachment> marks = [.. _v.Attachments.Where(a => a.Description?.Trim() == "##M.AR.K##")];
            Must(marks.Count == 1, "GR-R-004-1", "A Greek invoice has its M.AR.K number once, as an attachment whose Description is ##M.AR.K## and whose Id is the number.");
            foreach (InvoiceAttachment mark in marks) Must(mark.Id.Trim() is { Length: > 0 } id && id[0] is >= '1' and <= '9', "GR-R-004-2", $"The M.AR.K number of a Greek invoice is a whole number above zero, and '{mark.Id}' is not.");
            Must(links.Count <= 1, "GR-R-008-2", "A Greek invoice has at most one attachment ##INVOICE|URL##.");
            Must(links.Count == 1, "GR-S-008-1", "A Greek invoice should have the address where it can be seen, as an attachment whose Description is ##INVOICE|URL##.", false);
        }
        if (!toGreece) return;
        string buyerVat = b.VatNumber?.Trim() ?? "";
        Must(buyerVat.StartsWith("EL", StringComparison.Ordinal) && CheckDigits.Greek(buyerVat[2..]), "GR-R-006", "Within Greece the VAT number of the buyer is given: EL and its tax number of nine digits.");
        if (b.ElectronicAddress is { } to && !No(to.Value))
            Must(to.Scheme == "9933" && CheckDigits.Greek(to.Value.Trim()), "GR-R-010", "The electronic address of a Greek buyer is its tax number, of the list 9933.");
    }

    private void Iceland(bool domestic)
    {
        InvoiceParty s = _v.Seller, b = _v.Buyer;
        Must(_v.Type is InvoiceType.Invoice or InvoiceType.CreditNote, "IS-R-001", $"An Icelandic invoice should be of the type 380 or 381, not {(int)_v.Type}.", false);
        Must(!No(s.CompanyId?.Value) && s.CompanyId!.Scheme == "0196", "IS-R-002", "An Icelandic seller gives its kennitala as its company number, of the list 0196.");
        Must(!No(s.Address.Street) && !No(s.Address.PostCode), "IS-R-003", "The address of an Icelandic seller has a street and a postal code.");
        string? means = UblWriter.Means(_v);
        foreach ((string code, string rule) in new[] { ("9", "IS-R-006"), ("42", "IS-R-007") })
            Must(means != code || _v.Accounts.Count > 0 && _v.Accounts.All(a => Iban.Compact(a.Number).Length == 12), rule, $"An Icelandic invoice paid with the code {code} needs an account number of 12 digits.");
        foreach (InvoiceAttachment a in _v.Attachments.Where(a => a.Description?.Trim() == "EINDAGI"))
        {
            Must(DateOnly.TryParseExact(a.Id.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _), "IS-R-008", $"The last day to pay (EINDAGI) of an Icelandic invoice is a date as 2026-12-27, and '{a.Id}' is not.");
            // A credit note has its due date with the payment, where the rule does not look.
            Must(_v.DueDate is not null && !Credit, "IS-R-009", "An Icelandic invoice with a last day to pay (EINDAGI) has a due date too.");
            // The published check compares the two as they are written, so one that is not a date is compared as text.
            Must(_v.DueDate is { } due && !Credit && string.CompareOrdinal(XmlOut.Iso(due), a.Id.Trim()) <= 0, "IS-R-010", "The last day to pay (EINDAGI) of an Icelandic invoice is on or after its due date.");
        }
        if (!domestic) return;
        Must(!No(b.CompanyId?.Value) && b.CompanyId!.Scheme == "0196", "IS-R-004", "Within Iceland the buyer's kennitala is given as its company number, of the list 0196.");
        Must(!No(b.Address.Street) && !No(b.Address.PostCode), "IS-R-005", "Within Iceland the address of the buyer has a street and a postal code.");
    }

    private void Netherlands(bool domestic)
    {
        InvoiceParty s = _v.Seller, b = _v.Buyer;
        string? means = UblWriter.Means(_v);
        Must(!Credit || _v.PrecedingInvoices.Any(p => !No(p.Number)), "NL-R-001", "A Dutch credit note names the invoice it credits.");
        Must(Whole(s.Address), "NL-R-002", "The address of a Dutch seller has a street, a town and a postal code.");
        Must(s.CompanyId is null || No(s.CompanyId.Value) || s.CompanyId.Scheme is "0106" or "0190", "NL-R-003", "The company number of a Dutch seller is a KVK number (0106) or an OIN (0190).");
        Must(means is not null || (Credit ? _v.Sums.Payable >= 0 : _v.Sums.Payable <= 0), "NL-R-007", "A Dutch invoice with something to pay says how to pay it.");
        Must(_v.Lines.All(l => No(l.OrderLine)) || !No(_v.OrderReference) || !No(_v.SalesOrderReference), "NL-R-009", "A Dutch invoice that names the line of an order names the order too.");
        if (!domestic) return;
        Must(Whole(b.Address), "NL-R-004", "Within the Netherlands the address of the buyer has a street, a town and a postal code.");
        Must(b.CompanyId is null || No(b.CompanyId.Value) || b.CompanyId.Scheme is "0106" or "0190", "NL-R-005", "Within the Netherlands the company number of the buyer is a KVK number (0106) or an OIN (0190).");
        Must(means is null or "30" or "48" or "49" or "57" or "58" or "59", "NL-R-008", $"Within the Netherlands the way to pay is one of 30, 48, 49, 57, 58 and 59, not {means}.");
    }

    private void Slovakia()
    {
        foreach ((InvoiceAddress a, string who, int first) in new[] { (_v.Seller.Address, "seller", 2), (_v.Buyer.Address, "buyer", 5) })
        {
            Must(!No(a.Street), $"SK-R-00{first}", $"Within Slovakia the address of the {who} should have a street.", false);
            Must(!No(a.Town), $"SK-R-00{first + 1}", $"Within Slovakia the address of the {who} should have a town.", false);
            Must(!No(a.PostCode), $"SK-R-00{first + 2}", $"Within Slovakia the address of the {who} should have a postal code.", false);
        }
    }
}
