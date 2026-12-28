namespace Arkki.Pdf.Invoicing;

/// <summary>
/// The rules of EN 16931 that the model does not keep by itself, each under its name in the standard, and after them the rules of
/// the format. The tolerances are those of the published checks: where there is a rate, the tax and its base may differ from the
/// calculated ones by less than one unit of the currency.
/// </summary>
internal sealed partial class InvoiceRules
{
    private readonly Invoice _v;
    private readonly InvoiceFormat _format;
    private readonly List<InvoiceIssue> _issues = [];

    private InvoiceRules(Invoice invoice, InvoiceFormat format) => (_v, _format) = (invoice, format);

    public static List<InvoiceIssue> Check(Invoice invoice, InvoiceFormat format)
    {
        var rules = new InvoiceRules(invoice, format);
        rules.Header();
        rules.Parties();
        for (int i = 0; i < invoice.Lines.Count; i++) rules.Line(invoice.Lines[i], $"line {invoice.Lines[i].Id ?? Index(i + 1)}", $"Lines[{Index(i)}]");
        for (int i = 0; i < invoice.Allowances.Count; i++) rules.Allowance(invoice.Allowances[i], "the invoice", $"Allowances[{Index(i)}]", onLine: false);
        rules.Categories();
        rules.Sums();
        rules.Payment();
        if (format == InvoiceFormat.PeppolBis) rules.Peppol();
        if (format is InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii) rules.XRechnung();
        return rules._issues;
    }

    private static bool No(string? text) => string.IsNullOrWhiteSpace(text);
    private static bool Decimals(decimal value) => decimal.Round(value, 2) == value;
    private static string N(decimal value) => XmlOut.Number(value);
    private static string Index(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Notes a finding unless the rule holds. The term is the one the rule itself names in the standard, and the path the member of
    /// the invoice that shows it; either is null where there is no single one.
    /// </summary>
    private void Must(bool holds, string rule, string? term, string? path, string message, bool error = true)
    {
        if (!holds) _issues.Add(new(rule, message, error) { Term = term, Path = path });
    }

    private void Header()
    {
        Must(!No(_v.Number), "BR-02", "BT-1", "Number", "The invoice has no number.");
        Must(_v.IssueDate is not null, "BR-03", "BT-2", "IssueDate", "The invoice has no date.");
        Must(Enum.IsDefined(_v.Type), "BR-CL-01", "BT-3", "Type", $"{(int)_v.Type} is not a type of invoice.");
        Must(_v.Currency is { Length: 3 } c && c.All(char.IsAsciiLetterUpper), "BR-CL-04", "BT-5", "Currency", $"The currency is '{_v.Currency}', not three letters such as EUR.");
        Must(_v.Lines.Count > 0, "BR-16", "BG-25", "Lines", "The invoice has no lines.");
        Period(_v.Period, "BR-CO-19", "BR-29", "BG-14", "Period", "the invoice");
        for (int i = 0; i < _v.PrecedingInvoices.Count; i++)
            Must(!No(_v.PrecedingInvoices[i].Number), "BR-55", "BT-25", $"PrecedingInvoices[{Index(i)}].Number", "An earlier invoice is named without its number.");
        for (int i = 0; i < _v.Attachments.Count; i++)
        {
            InvoiceAttachment a = _v.Attachments[i];
            string path = $"Attachments[{Index(i)}]";
            Must(!No(a.Id), "BR-52", "BT-122", path + ".Id", "An attachment has no identifier.");
            if (a.Content is null) continue;
            Must(!No(a.FileName) && !No(a.MediaType), "ARKKI-ATTACHMENT", "BT-125", path, $"The attachment '{a.Id}' needs a file name and a media type.");
            Must(No(a.MediaType) || a.MediaType is "application/pdf" or "image/png" or "image/jpeg" or "text/csv" or "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" or "application/vnd.oasis.opendocument.spreadsheet"
                || (a.MediaType is "application/xml" or "text/xml" && _format is InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii or InvoiceFormat.FacturX),
                "BR-CL-24", "BT-125", path + ".MediaType", $"The attachment '{a.Id}' is of the kind {a.MediaType}, which an invoice may not carry.");
        }
        // The terms say it when the number is in them, with either mark for the decimals.
        Must(_format == InvoiceFormat.Finvoice || _v.LateInterestPercent is not { } interest || _v.PaymentTerms is { } terms && (terms.Contains(N(interest), StringComparison.Ordinal) || terms.Contains(N(interest).Replace('.', ','), StringComparison.Ordinal)), "ARKKI-LATE-INTEREST", null, "LateInterestPercent", "Only Finvoice has a place for the interest on late payment. Say it in the payment terms too.", false);
    }

    private void Period(InvoicePeriod? period, string needed, string order, string term, string path, string where)
    {
        Must(period is null || (period.Start ?? period.End) is not null, needed, term, path, $"The period of {where} has neither a start nor an end.");
        Must(period is not { Start: { } start, End: { } end } || start <= end, order, term, path, $"The period of {where} ends before it starts.");
    }

    private void Parties()
    {
        Party(_v.Seller, "seller", "Seller", ["BR-06", "BR-09", "BR-62"], ["BT-27", "BT-40", "BT-34", "BT-30", "BT-31"]);
        Party(_v.Buyer, "buyer", "Buyer", ["BR-07", "BR-11", "BR-63"], ["BT-44", "BT-55", "BT-49", "BT-47", "BT-48"]);
        Must(!No(_v.Seller.CompanyId?.Value) || !No(_v.Seller.VatNumber), "BR-CO-26", "BG-4", "Seller", "The seller has neither a company number nor a VAT number.");
        if (_v.DeliveryAddress is { } delivery) Country(delivery.Country, "BR-57", "BT-80", "DeliveryAddress.Country", "address of delivery");
    }

    /// <summary>The rules and the terms come in the order name, country, electronic address, and then the terms of the company number and the VAT number.</summary>
    private void Party(InvoiceParty p, string who, string path, ReadOnlySpan<string> rules, ReadOnlySpan<string> terms)
    {
        Must(!No(p.Name), rules[0], terms[0], path + ".Name", $"The {who} has no name.");
        Country(p.Address.Country, rules[1], terms[1], path + ".Address.Country", "address of the " + who);
        if (p.ElectronicAddress is { } address)
            if (No(address.Scheme)) Must(false, rules[2], terms[2], path + ".ElectronicAddress.Scheme", $"The electronic address of the {who} does not say which list it is from, such as 0216.");
            else Must(address.Scheme is "EM" or "AN" or "AQ" or "AS" or "AU" || address.Scheme is { Length: 4 } s && s.All(char.IsAsciiDigit), "BR-CL-25", terms[2], path + ".ElectronicAddress.Scheme", $"'{address.Scheme}' is not a list of electronic addresses.");
        Must(No(p.CompanyId?.Scheme) || p.CompanyId!.Scheme is { Length: 4 } id && id.All(char.IsAsciiDigit), "BR-CL-11", terms[3], path + ".CompanyId.Scheme", $"'{p.CompanyId?.Scheme}' is not a list of company numbers; they have four digits, such as 0212.");
        Must(No(p.VatNumber) || p.VatNumber!.Length > 2 && (Codes.IsCountry(p.VatNumber[..2]) || p.VatNumber.StartsWith("EL", StringComparison.Ordinal)), "BR-CO-09", terms[4], path + ".VatNumber", $"The VAT number of the {who}, '{p.VatNumber}', does not begin with a country such as FI.");
    }

    private void Country(string? code, string missing, string term, string path, string where)
    {
        if (No(code)) Must(false, missing, term, path, $"The {where} has no country.");
        else Must(Codes.IsCountry(code!), "BR-CL-14", term, path, $"The country of the {where} is '{code}', not two letters such as FI.");
    }

    private void Line(InvoiceLine l, string where, string path)
    {
        Must(!No(l.Name), "BR-25", "BT-153", path + ".Name", $"The item of {where} has no name.");
        Must(l.UnitPrice >= 0, "BR-27", "BT-146", path + ".UnitPrice", $"The price of {where} is negative. Make the quantity negative instead.");
        Must(l.PriceQuantity > 0, "PEPPOL-EN16931-R121", "BT-149", path + ".PriceQuantity", $"The price of {where} is for {N(l.PriceQuantity)} units.");
        if (No(l.Unit)) Must(false, "BR-23", "BT-130", path + ".Unit", $"The quantity of {where} has no unit{(No(l.UnitText) ? "" : $", for '{l.UnitText}' is not a unit Arkki knows the code of")}.");
        else Must(l.Unit is { Length: 2 or 3 } unit && unit.All(ch => char.IsAsciiLetterUpper(ch) || char.IsAsciiDigit(ch)), "BR-CL-23", "BT-130", path + ".Unit", $"The unit of {where} is '{l.Unit}', not a code of UN/ECE such as C62 or HUR.");
        Must(l.StandardItemId is null || !No(l.StandardItemId.Scheme), "BR-64", "BT-157", path + ".StandardItemId.Scheme", $"The standard item number of {where} does not say which list it is from, such as 0160 for a GTIN.");
        Period(l.Period, "BR-CO-20", "BR-30", "BG-26", path + ".Period", where);
        for (int i = 0; i < l.Allowances.Count; i++) Allowance(l.Allowances[i], where, $"{path}.Allowances[{Index(i)}]", onLine: true);
        Must(l.NetAmount is not { } net || Decimals(net), "BR-DEC-23", "BT-131", path + ".NetAmount", $"The amount of {where} has more than two decimals.");
        if (l.NetAmount is { } stated && l.PriceQuantity > 0)
        {
            // The published check allows two cents from what the quantity and the price make before any rounding, and not from the cent nearest to it.
            decimal made = l.Quantity * l.UnitPrice / l.PriceQuantity + l.Allowances.Sum(a => a.Signed);
            Must(Math.Abs(stated - made) <= 0.02m, Strict ? "PEPPOL-EN16931-R120" : "ARKKI-LINE-NET", "BT-131", path + ".NetAmount", $"The amount of {where} is {N(stated)}, and the quantity and the price make {N(Invoice.Round(made))}.", Strict);
        }
    }

    /// <summary>The formats that take the rules of Peppol on top of those of the standard.</summary>
    private bool Strict => _format is InvoiceFormat.PeppolBis or InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii;

    /// <summary>
    /// The standard has a discount and a charge, on the invoice and on a line, as four groups with terms and rules of their own.
    /// Each row is one of them: the rule that wants a reason, those of the decimals of the amount and of its base, and the terms of
    /// the amount, the base, the percentage and the reason.
    /// </summary>
    private static readonly string[][] AllowanceTerms =
    [
        ["BR-33", "BR-DEC-01", "BR-DEC-02", "BT-92", "BT-93", "BT-94", "BT-97"], ["BR-38", "BR-DEC-05", "BR-DEC-06", "BT-99", "BT-100", "BT-101", "BT-104"],
        ["BR-42", "BR-DEC-24", "BR-DEC-25", "BT-136", "BT-137", "BT-138", "BT-139"], ["BR-44", "BR-DEC-27", "BR-DEC-28", "BT-141", "BT-142", "BT-143", "BT-144"],
    ];

    private void Allowance(InvoiceAllowance a, string where, string path, bool onLine)
    {
        string what = a.IsCharge ? "charge" : "discount";
        string[] t = AllowanceTerms[(onLine ? 2 : 0) + (a.IsCharge ? 1 : 0)];
        Must(!No(a.Reason) || !No(a.ReasonCode), t[0], t[6], path + ".Reason", $"A {what} on {where} has neither a reason nor a code for it.");
        Must(Decimals(a.Amount), t[1], t[3], path + ".Amount", $"A {what} on {where} has more than two decimals.");
        Must(Decimals(a.BaseAmount ?? 0), t[2], t[4], path + ".BaseAmount", $"The amount that a {what} on {where} is taken of has more than two decimals.");
        if (Strict)
        {
            Must(a.Percent is null || a.BaseAmount is not null, "PEPPOL-EN16931-R041", t[4], path + ".BaseAmount", $"A {what} on {where} has a percentage but not the amount it is of.");
            Must(a.BaseAmount is null || a.Percent is not null, "PEPPOL-EN16931-R042", t[5], path + ".Percent", $"A {what} on {where} has the amount it is of but not the percentage.");
        }
        if (a is { Percent: { } percent, BaseAmount: { } of })
            Must(Math.Abs(a.Amount - of * percent / 100) <= 0.02m, Strict ? "PEPPOL-EN16931-R040" : "ARKKI-ALLOWANCE", t[3], path + ".Amount", $"A {what} on {where} is {N(a.Amount)}, and {N(percent)} % of {N(of)} is {N(Invoice.Round(of * percent / 100))}.", Strict);
    }

    private void Payment()
    {
        string? means = _v.MeansCode;
        Must(means is null || means == "ZZZ" || means.Length is 1 or 2 && means.All(char.IsAsciiDigit), "BR-CL-16", "BT-81", "PaymentMeans", $"'{means}' is not a way to pay; the codes are such as 58 and 30.");
        Must(means is not ("30" or "58") || _v.Accounts.Count > 0, "BR-61", "BT-84", "Accounts", "A credit transfer needs an account to pay to.");
        for (int i = 0; i < _v.Accounts.Count; i++)
        {
            InvoiceAccount account = _v.Accounts[i];
            string number = Iban.Compact(account.Number), path = $"Accounts[{Index(i)}].Number";
            Must(number.Length > 0, "BR-50", "BT-84", path, "An account has no number.");
            // Two letters and two digits begin an IBAN and hardly anything else, and a wrong one sends the money nowhere.
            Must(number.Length < 15 || !char.IsAsciiLetter(number[0]) || !char.IsAsciiLetter(number[1]) || !char.IsAsciiDigit(number[2]) || !char.IsAsciiDigit(number[3]) || Iban.IsValid(number), "ARKKI-IBAN", "BT-84", path, $"The check digits of the account {account.Number} are wrong.");
        }
        if (!No(_v.PaymentReference) && _format != InvoiceFormat.Finvoice)
        {
            string reference = Iban.Compact(_v.PaymentReference!);
            bool rf = reference.StartsWith("RF", StringComparison.Ordinal) && reference.Length > 4 && char.IsAsciiDigit(reference[2]) && char.IsAsciiDigit(reference[3]);
            bool finnish = _v.Seller.Address.Country == "FI" && reference.All(char.IsAsciiDigit);
            Must(!rf || Iban.IsRf(reference), "ARKKI-REFERENCE", "BT-83", "PaymentReference", $"The check digits of the reference {_v.PaymentReference} are wrong.", false);
            Must(!finnish || Iban.IsFinnishReference(reference), "ARKKI-REFERENCE", "BT-83", "PaymentReference", $"The check digit of the reference number {_v.PaymentReference} is wrong.", false);
        }
        // The standard has this rule, but its published checks no longer do, so no receiver refuses the invoice for it.
        Must(_v.Type == InvoiceType.CreditNote || _v.Sums.Payable <= 0 || _v.DueDate is not null || !No(_v.PaymentTerms), "BR-CO-25", "BT-9", "DueDate", "There is something to pay, and neither a due date nor payment terms.", false);
        Must(_v.Type != InvoiceType.CreditNote || _v.Sums.Gross >= 0, "ARKKI-CREDIT-SIGN", null, null, "The credit note is negative, which would make it a claim. Its amounts are positive in every format; Finvoice's signs are turned by Arkki.", false);
    }
}
