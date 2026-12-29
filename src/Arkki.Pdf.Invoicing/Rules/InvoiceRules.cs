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
        for (int i = 0; i < invoice.Lines.Count; i++) rules.Line(invoice.Lines[i], $"line {invoice.Lines[i].Id ?? (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        foreach (InvoiceAllowance allowance in invoice.Allowances) rules.Allowance(allowance, "the invoice", onLine: false);
        rules.Categories();
        rules.Sums();
        rules.Payment();
        if (format == InvoiceFormat.PeppolBis) rules.Peppol();
        if (format is InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii) rules.XRechnung();
        // Factur-X has room for the description of one attachment and for one file inside the message, by its published checks.
        if (format is InvoiceFormat.FacturX or InvoiceFormat.FacturXExtended)
        {
            rules.Must(invoice.Attachments.Count(a => !No(a.Description)) <= 1, "CII-SR-475", "Factur-X should describe only one of its attachments.", false);
            rules.Must(invoice.Attachments.Count(a => a.Content is not null) <= 1, "CII-SR-476", "Factur-X should carry only one attachment inside the message.", false);
        }
        // Basic and Basic WL check that the amount to pay is the total less what is paid, and have no place for a rounding between them.
        rules.Must(format is not (InvoiceFormat.FacturXBasic or InvoiceFormat.FacturXBasicWl) || invoice.Rounding == 0, "ARKKI-PROFILE",
            $"The profile {Specifications.ProfileName(format)} of Factur-X has no place for the rounding of the amount to pay, and without it the sums of the message do not add up. Use the profile EN 16931.");
        return rules._issues;
    }

    /// <summary>The two smallest profiles of Factur-X carry no lines, so an invoice read from one has none, and its sums stand by themselves.</summary>
    private bool Lineless => _format is InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl;

    private static bool No(string? text) => string.IsNullOrWhiteSpace(text);
    private static bool Decimals(decimal value) => decimal.Round(value, 2) == value;
    private static string N(decimal value) => XmlOut.Number(value);

    private void Must(bool holds, string rule, string message, bool error = true)
    {
        if (!holds) _issues.Add(new(rule, message, error));
    }

    private void Header()
    {
        Must(!No(_v.Number), "BR-02", "The invoice has no number.");
        Must(_v.IssueDate is not null, "BR-03", "The invoice has no date.");
        Must(Enum.IsDefined(_v.Type), "BR-CL-01", $"{(int)_v.Type} is not a type of invoice.");
        Must(CodeLists.Currencies.Contains(_v.Currency), "BR-CL-04", $"The currency is '{_v.Currency}', not a code of ISO 4217 such as EUR.");
        Must(_v.Lines.Count > 0 || Lineless, "BR-16", "The invoice has no lines.");
        Period(_v.Period, "BR-CO-19", "BR-29", "the invoice");
        foreach (InvoiceReference preceding in _v.PrecedingInvoices) Must(!No(preceding.Number), "BR-55", "An earlier invoice is named without its number.");
        foreach (InvoiceAttachment a in _v.Attachments)
        {
            Must(!No(a.Id), "BR-52", "An attachment has no identifier.");
            if (a.Content is null) continue;
            Must(!No(a.FileName) && !No(a.MediaType), "ARKKI-ATTACHMENT", $"The attachment '{a.Id}' needs a file name and a media type.");
            Must(No(a.MediaType) || a.MediaType is "application/pdf" or "image/png" or "image/jpeg" or "text/csv" or "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" or "application/vnd.oasis.opendocument.spreadsheet"
                || (a.MediaType is "application/xml" or "text/xml" && _format is InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii or InvoiceFormat.FacturX),
                "BR-CL-24", $"The attachment '{a.Id}' is of the kind {a.MediaType}, which an invoice may not carry.");
        }
        Must(_format is InvoiceFormat.Finvoice or InvoiceFormat.FacturXExtended or InvoiceFormat.TeappsXml || _v.LateInterestPercent is null || !No(_v.PaymentTerms), "ARKKI-LATE-INTEREST",
            "Only Finvoice, TEAPPSXML and the profile Extended of Factur-X have a place for the interest on late payment. Say it in the payment terms too.", false);
    }

    private void Period(InvoicePeriod? period, string needed, string order, string where)
    {
        Must(period is null || (period.Start ?? period.End) is not null, needed, $"The period of {where} has neither a start nor an end.");
        Must(period is not { Start: { } start, End: { } end } || start <= end, order, $"The period of {where} ends before it starts.");
    }

    private void Parties()
    {
        Party(_v.Seller, "seller", "BR-06", "BR-09", "BR-62");
        Party(_v.Buyer, "buyer", "BR-07", "BR-11", "BR-63");
        Must(!No(_v.Seller.CompanyId?.Value) || !No(_v.Seller.VatNumber), "BR-CO-26", "The seller has neither a company number nor a VAT number.");
        if (_v.DeliveryAddress is { } delivery) Country(delivery.Country, "BR-57", "address of delivery");
    }

    private void Party(InvoiceParty p, string who, string name, string country, string scheme)
    {
        Must(!No(p.Name), name, $"The {who} has no name.");
        Country(p.Address.Country, country, "address of the " + who);
        if (p.ElectronicAddress is { } address)
            if (No(address.Scheme)) Must(false, scheme, $"The electronic address of the {who} does not say which list it is from, such as 0216.");
            else Must(CodeLists.ElectronicAddresses.Contains(address.Scheme!), "BR-CL-25", $"'{address.Scheme}' is not a list of electronic addresses, such as 0216 or EM.");
        Must(No(p.CompanyId?.Scheme) || CodeLists.Identifiers.Contains(p.CompanyId!.Scheme!), "BR-CL-11", $"'{p.CompanyId?.Scheme}' is not a list of company numbers of ISO 6523, such as 0212.");
        Must(No(p.VatNumber) || p.VatNumber!.Length > 2 && (Codes.IsCountry(p.VatNumber[..2]) || p.VatNumber.StartsWith("EL", StringComparison.Ordinal)), "BR-CO-09", $"The VAT number of the {who}, '{p.VatNumber}', does not begin with a country such as FI.");
    }

    private void Country(string? code, string missing, string where)
    {
        if (No(code)) Must(false, missing, $"The {where} has no country.");
        else Must(Codes.IsCountry(code!), "BR-CL-14", $"The country of the {where} is '{code}', not two letters such as FI.");
    }

    private void Line(InvoiceLine l, string where)
    {
        Must(!No(l.Name), "BR-25", $"The item of {where} has no name.");
        Must(l.UnitPrice >= 0, "BR-27", $"The price of {where} is negative. Make the quantity negative instead.");
        Must(l.PriceQuantity > 0, "PEPPOL-EN16931-R121", $"The price of {where} is for {N(l.PriceQuantity)} units.");
        if (No(l.Unit)) Must(false, "BR-23", $"The quantity of {where} has no unit{(No(l.UnitText) ? "" : $", for '{l.UnitText}' is not a unit Arkki knows the code of")}.");
        else Must(CodeLists.Units.Contains(l.Unit!), "BR-CL-23", $"The unit of {where} is '{l.Unit}', not a code of UN/ECE such as C62 or HUR.");
        if (l.StandardItemId is { } item)
            if (No(item.Scheme)) Must(false, "BR-64", $"The standard item number of {where} does not say which list it is from, such as 0160 for a GTIN.");
            else Must(CodeLists.Identifiers.Contains(item.Scheme!), "BR-CL-21", $"'{item.Scheme}', the list of the standard item number of {where}, is not one of ISO 6523, such as 0160 for a GTIN.");
        Period(l.Period, "BR-CO-20", "BR-30", where);
        foreach (InvoiceAllowance allowance in l.Allowances) Allowance(allowance, where, onLine: true);
        Must(l.NetAmount is not { } net || Decimals(net), "BR-DEC-23", $"The amount of {where} has more than two decimals.");
        if (l.NetAmount is { } stated && l.PriceQuantity > 0)
            Must(Math.Abs(stated - l.CalculateNet()) <= 0.02m, Strict ? "PEPPOL-EN16931-R120" : "ARKKI-LINE-NET", $"The amount of {where} is {N(stated)}, and the quantity and the price make {N(l.CalculateNet())}.", Strict);
    }

    /// <summary>The formats that take the rules of Peppol on top of those of the standard.</summary>
    private bool Strict => _format is InvoiceFormat.PeppolBis or InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii;

    private void Allowance(InvoiceAllowance a, string where, bool onLine)
    {
        string what = a.IsCharge ? "charge" : "discount";
        Must(!No(a.Reason) || !No(a.ReasonCode), (onLine, a.IsCharge) switch { (false, false) => "BR-33", (false, true) => "BR-38", (true, false) => "BR-42", _ => "BR-44" }, $"A {what} on {where} has neither a reason nor a code for it.");
        Must(Decimals(a.Amount) && Decimals(a.BaseAmount ?? 0), "BR-DEC-01", $"A {what} on {where} has more than two decimals.");
        if (!No(a.ReasonCode))
            if (a.IsCharge) Must(CodeLists.ChargeReasons.Contains(a.ReasonCode!.Trim()), "BR-CL-20", $"'{a.ReasonCode}' on {where} is not a reason for a charge in UNTDID 7161, such as FC for freight.");
            else Must(CodeLists.AllowanceReasons.Contains(a.ReasonCode!.Trim()), "BR-CL-19", $"'{a.ReasonCode}' on {where} is not a reason for a discount in UNTDID 5189, such as 95.");
        if (Strict)
        {
            Must(a.Percent is null || a.BaseAmount is not null, "PEPPOL-EN16931-R041", $"A {what} on {where} has a percentage but not the amount it is of.");
            Must(a.BaseAmount is null || a.Percent is not null, "PEPPOL-EN16931-R042", $"A {what} on {where} has the amount it is of but not the percentage.");
        }
        if (a is { Percent: { } percent, BaseAmount: { } of })
            Must(Math.Abs(a.Amount - of * percent / 100) <= 0.02m, Strict ? "PEPPOL-EN16931-R040" : "ARKKI-ALLOWANCE", $"A {what} on {where} is {N(a.Amount)}, and {N(percent)} % of {N(of)} is {N(Invoice.Round(of * percent / 100))}.", Strict);
    }

    private void Payment()
    {
        string? means = _v.MeansCode;
        Must(means is null || CodeLists.PaymentMeans.Contains(means), "BR-CL-16", $"'{means}' is not a way to pay in UNTDID 4461; the codes are such as 58 and 30.");
        Must(means is not ("30" or "58") || _v.Accounts.Count > 0, "BR-61", "A credit transfer needs an account to pay to.");
        foreach (InvoiceAccount account in _v.Accounts)
        {
            string number = Iban.Compact(account.Number);
            Must(number.Length > 0, "BR-50", "An account has no number.");
            // Two letters and two digits begin an IBAN and hardly anything else, and a wrong one sends the money nowhere.
            Must(number.Length < 15 || !char.IsAsciiLetter(number[0]) || !char.IsAsciiLetter(number[1]) || !char.IsAsciiDigit(number[2]) || !char.IsAsciiDigit(number[3]) || Iban.IsValid(number), "ARKKI-IBAN", $"The check digits of the account {account.Number} are wrong.");
        }
        if (!No(_v.PaymentReference) && _format != InvoiceFormat.Finvoice)
        {
            string reference = Iban.Compact(_v.PaymentReference!);
            bool rf = reference.StartsWith("RF", StringComparison.Ordinal) && reference.Length > 4 && char.IsAsciiDigit(reference[2]) && char.IsAsciiDigit(reference[3]);
            // Estonian reference numbers are checked as Finnish ones are, with the weights 7, 3 and 1.
            bool finnish = _v.Seller.Address.Country is "FI" or "EE" && reference.All(char.IsAsciiDigit);
            Must(!rf || Iban.IsRf(reference), "ARKKI-REFERENCE", $"The check digits of the reference {_v.PaymentReference} are wrong.", false);
            Must(!finnish || Iban.IsFinnishReference(reference), "ARKKI-REFERENCE", $"The check digit of the reference number {_v.PaymentReference} is wrong.", false);
        }
        // The standard has this rule, but its published checks no longer do, so no receiver refuses the invoice for it.
        Must(_format == InvoiceFormat.FacturXMinimum || _v.Type == InvoiceType.CreditNote || _v.Sums.Payable <= 0 || _v.DueDate is not null || !No(_v.PaymentTerms), "BR-CO-25", "There is something to pay, and neither a due date nor payment terms.", false);
        Must(_v.Type != InvoiceType.CreditNote || _v.Sums.Gross >= 0, "ARKKI-CREDIT-SIGN", "The credit note is negative, which would make it a claim. Its amounts are positive in every format; Finvoice's signs are turned by Arkki.", false);
    }
}
