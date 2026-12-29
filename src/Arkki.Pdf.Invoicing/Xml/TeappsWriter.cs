using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Writes an invoice as TEAPPSXML 3.0, the message of Tietoevry's invoice centre: a frame that says who sends what to whom, and in
/// it the invoice, with the terms of EN 16931 where the implementation guide puts them. An amount is written without its sign,
/// which an attribute carries, and a credit note has that sign as minus, so every amount goes through <see cref="Money"/>.
/// The lengths and the forms of numbers that the schema sets are told as issues, never cut to fit.
/// </summary>
internal sealed class TeappsWriter
{
    private const string Excluded = "EXCLUDED", Included = "INCLUDED";
    private readonly Invoice _invoice;
    private readonly List<InvoiceIssue> _issues;
    private readonly int _sign;

    private TeappsWriter(Invoice invoice, List<InvoiceIssue> issues) => (_invoice, _issues, _sign) = (invoice, issues, invoice.Type == InvoiceType.CreditNote ? -1 : 1);

    public static XElement Write(Invoice invoice, List<InvoiceIssue> issues)
    {
        var writer = new TeappsWriter(invoice, issues);
        XElement root = writer.Root();
        // The message is in ISO-8859-1, as the guide wants. What that has no letter for is written as a character reference, which is right XML and which not every program shows.
        foreach (XElement element in root.DescendantsAndSelf())
            if (string.Concat(element.Attributes().Select(a => a.Value).Concat(element.Nodes().OfType<XText>().Select(t => t.Value))).FirstOrDefault(c => c > '\u00FF') is var beyond and not '\0')
            {
                writer.Issue("ARKKI-TEAPPS-CHARACTERS", $"TEAPPSXML is written in ISO-8859-1, which has no '{beyond}' ({element.Name.LocalName}). Such characters are written as character references, which a receiver may not show.", false);
                break;
            }
        return root;
    }

    /// <summary>True for a name of a file as TEAPPSXML takes it: letters without accents, digits, the full stop, the hyphen and the low line.</summary>
    public static bool IsFileName(string name) => name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

    private void Issue(string rule, string message, bool error = true)
    {
        if (!_issues.Exists(i => i.Rule == rule && i.Message == message)) _issues.Add(new(rule, message, error));
    }

    private XElement Root()
    {
        Invoice v = _invoice;
        InvoiceParty seller = v.Seller, buyer = v.Buyer;
        if (string.IsNullOrWhiteSpace(seller.ElectronicAddress?.Value)) Issue("ARKKI-TEAPPS-SENDER", "TEAPPSXML needs the electronic address of the seller: the invoice centre knows the sender by it.");
        // The time of the message is the day of the invoice, not the clock: the same invoice is the same bytes every time.
        string? time = v.IssueDate is { } day ? Compact(day) + "000000" : null;
        string? domain = seller.Name.Trim() is { Length: > 0 and <= 50 } name ? name : null;
        return Node("INVOICE_CENTER",
            // The frame for the way there is for an invoice that goes on as a message; without the buyer's address the invoice centre prints the invoice and posts it.
            buyer.ElectronicAddress?.Value is null ? null : Node("TRANSPORT_FRAME", Node("TF_CODE", "TF01"), Node("TIMESTAMP", time), T("BATCH_ID", v.Number, 35),
                Node("CONTENT_RECEIVER", T("RECEIVER_REF", buyer.ElectronicAddress.Value, 35), Node("INTERMEDIATOR", buyer.Operator), T("CONTENT_REF", v.Number, 35)),
                T("SENDER", seller.ElectronicAddress?.Value, 35), Node("INTERMEDIATOR", seller.Operator), Node("SENDER_DOMAIN", domain),
                // No receipt is asked for: whether the sender wants one is between it and its operator.
                Node("FB_REQUEST", "0")),
            Node("CONTENT_FRAME", Node("CF_CODE", "CF01"), T("NET_SERVICE_ID", seller.ElectronicAddress?.Value, 35), Node("INTERMEDIATOR", seller.Operator), Node("SENDER_DOMAIN", domain), T("BLOCK_ID", v.Number, 35), Node("TIMESTAMP", time),
                Node("BLOCK_RULES", Node("TRANSACTION_TYPE", "00"), Node("BLOCK_ACTION", "00"), Node("BLOCK_FORMAT", "TEAPPSXML"), Node("FORMAT_VERSION", "3.0"), Node("CHARACTER_SET", "ISO-8859-1")),
                Node("INVOICES", Node("INVOICE", Control(), Header(), Payee(), Receiver(), Delivery(), Node("ROWS", v.Lines.Select(Row)), Summary()))))!;
    }

    private XElement? T(string name, string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        if (text.Length > max) Issue("ARKKI-TEAPPS-LENGTH", $"{name} of TEAPPSXML has at most {max} characters, and '{(text.Length > 40 ? text[..40] + "…" : text)}' has {text.Length}.");
        return Node(name, text);
    }

    /// <summary>A date in the four parts TEAPPSXML has for it: the day, the month, the century and the year in it.</summary>
    private static XElement? Date(string name, DateOnly? date) => date is not { } day ? null
        : Node(name, Node("DATE", Node("DAY", day.Day.ToString("00")), Node("MONTH", day.Month.ToString("00")), Node("CENTURY", (day.Year / 100).ToString("00")), Node("DECADE_AND_YEAR", (day.Year % 100).ToString("00"))));

    /// <summary>An amount without its sign, which the attribute has, and with the word on whether tax is in it. A credit note is minus.</summary>
    private XElement Money(decimal amount, string? vat = Excluded)
    {
        amount *= _sign;
        if (Math.Abs(amount) >= 1_000_000_000_000_000m) Issue("ARKKI-TEAPPS-NUMBER", $"An amount of TEAPPSXML has at most 15 digits before its decimals, and {Number(amount)} has more.");
        return new XElement("AMOUNT", new XAttribute("SIGN", amount < 0 ? "-" : "+"), vat is null ? null : new XAttribute("VAT", vat), Amount(Math.Abs(amount)));
    }

    private XElement? Sum(string name, decimal amount, string? vat = Excluded) => new(name, Money(amount, vat));

    /// <summary>A number in the form the schema gives it: so many digits before the point and so many after, and no sign.</summary>
    private string? Figure(decimal? value, int digits, int decimals, string what)
    {
        if (value is not { } number) return null;
        if (number < 0 || decimal.Round(number, decimals) != number || decimal.Truncate(number) >= (decimal)Math.Pow(10, digits))
            Issue("ARKKI-TEAPPS-NUMBER", $"{what} of TEAPPSXML has at most {digits} digits and {decimals} decimals and no sign, and {Number(number)} is not so.");
        return Number(number);
    }

    /// <summary>An attachment that is a link and no file; a file is named in the message whether its content is at hand or not.</summary>
    private static bool IsLink(InvoiceAttachment a) => a.Link is not null && string.IsNullOrWhiteSpace(a.FileName);

    /// <summary>The files that go with the invoice are named here and travel beside the message, in the same package.</summary>
    private XElement? Control()
    {
        var files = new List<XElement>();
        var beside = new List<string>();
        foreach (InvoiceAttachment a in _invoice.Attachments.Where(a => !IsLink(a)))
        {
            if (string.IsNullOrWhiteSpace(a.FileName))
            {
                Issue("ARKKI-TEAPPS-ATTACHMENT", $"TEAPPSXML names an attachment by its file or its link, and the attachment {a.Id} has neither, so it is left out.", false);
                continue;
            }
            string name = a.FileName.Trim();
            if (!IsFileName(name)) Issue("ARKKI-TEAPPS-FILE-NAME", $"The name of an attachment in TEAPPSXML has letters without accents, digits, the full stop, the hyphen and the low line, and '{name}' has something else.");
            beside.Add(name);
            files.Add(new XElement("IMAGE_CONTROL", new XAttribute("TYPE", "VOUCHER_MEMO"), new XAttribute("SOURCE", "ORIGINAL"),
                new XElement("IMAGE_FILE", Attribute("IMAGE_TYPE", Path.GetExtension(name).TrimStart('.')), name), T("IMAGE_DESCRIPTION", a.Description ?? a.Id, 1024)));
        }
        if (beside.Count > 0) Issue("ARKKI-TEAPPS-ATTACHMENT", $"TEAPPSXML carries its attachments as files beside the message, in the same package. Send with it: {string.Join(", ", beside)}.", false);
        return Node("CONTROL", files);
    }

    private XElement Header()
    {
        Invoice v = _invoice;
        InvoiceReference? credited = v.Type == InvoiceType.CreditNote ? v.PrecedingInvoices.FirstOrDefault() : null;
        return new XElement("HEADER", T("INVOICE_ID", v.Number, 35), Node("PROCESS_CODE", "00"),
            // The kind in TEAPPSXML's own code, of which a credit note is 01, and beside it the code of EN 16931, which says more.
            new XElement("INVOICE_TYPE", new XAttribute("UNTDID_CODE", Number((int)v.Type)), v.Type == InvoiceType.CreditNote ? "01" : "00"), Node("SPECIFICATION_ID", Specifications.En16931),
            Node("CREDIT_INVOICE_NUMBER", credited?.Number), Date("CREDIT_INVOICE_DATE", credited?.IssueDate), Date("INVOICE_DATE", v.IssueDate), Date("DUE_DATE", v.DueDate), Date("TAX_POINT_DATE", v.TaxPointDate),
            Date("START_PERIOD", v.Period?.Start), Date("DELIVERY_DATE", v.DeliveryDate), Date("END_PERIOD", v.Period?.End), Node("TERMS_OF_PAYMENT", Terms(v.PaymentTerms)),
            Node("PAYMENT_OVERDUE_FINE", Node("INTEREST_RATE", Figure(v.LateInterestPercent, 4, 6, "The interest on late payment"))), Node("CURRENCY", T("CODE", v.Currency, 3)),
            // What the buyer ordered and its reference, and under the vendor's own heading the number of the seller's order.
            Node("ORDER_INFORMATION", new XAttribute("ORDER_TYPE", "CO"), Node("ORDER_NUMBER", v.OrderReference), Node("ORDER_REFERENCE", v.BuyerReference)),
            Node("ORDER_INFORMATION", new XAttribute("ORDER_TYPE", "VN"), Node("ORDER_NUMBER", v.SalesOrderReference)),
            Node("CONTRACT_INFORMATION", Node("CONTRACT_NUMBER", v.ContractReference)), Node("PROJECT_INFORMATION", Node("PROJECT_NUMBER", v.ProjectReference)),
            Node("PAYER_POSTING_GROUP_DEFAULTS", Node("POSTING_DEFAULT", Node("ACCOUNT_REFERENCE", v.AccountingReference))),
            Node("LINKS", v.Attachments.Where(IsLink).Select(a => Node("LINK", a.Link))), v.Notes.Select(n => T("FREE_TEXT", n, 1024)));
    }

    /// <summary>A party as TEAPPSXML has every one of them: the name, the address, the numbers it is known by and the person to ask.</summary>
    private XElement Customer(string? name, InvoiceAddress? address, InvoiceParty? p) => new("CUSTOMER_INFORMATION", T("CUSTOMER_NAME", name, 1024) ?? new XElement("CUSTOMER_NAME"),
        address is not { } a ? null : Node("ADDRESS", Node("STREET_ADDRESS1", a.Street), Node("STREET_ADDRESS2", a.Street2), Node("STREET_ADDRESS3", a.Street3), Node("SUBDIVISION", a.Region), Node("POSTAL_CODE", a.PostCode),
            Node("POST_OFFICE", a.Town), T("COUNTRY_CODE", a.Country, 2)),
        Node("TRADING_NAME", p?.TradingName), Node("VAT_NUMBER", p?.VatNumber), Node("ORGANIZATION_NUMBER", Attribute("SCHEME_ID", p?.CompanyId?.Scheme), p?.CompanyId?.Value),
        p is null ? null : Node("CONTACT_INFORMATION", Node("CONTACT_PERSON", p.Contact.Name), Node("TELEPHONE_NUMBER", p.Contact.Phone), Node("E-MAIL_ADDRESS", p.Contact.Email)));

    /// <summary>Where a party takes its invoices: the address, the operator that carries them there, and the list the address is from.</summary>
    private IEnumerable<XElement?> Address(InvoiceParty p) =>
    [
        T("NET_SERVICE_ID", p.ElectronicAddress?.Value, 35), Node("INTERMEDIATOR", p.Operator),
        p.ElectronicAddress?.Scheme is null ? null : Node("EADDRESS_SCHEME_ID", "EAS"), Node("EADDRESS_SCHEME_ID_CODE", p.ElectronicAddress?.Scheme),
    ];

    private XElement Payee()
    {
        Invoice v = _invoice;
        string? reference = Reading.Reference(v.PaymentReference);
        IEnumerable<XElement> banks = v.Accounts.Select(a => new XElement("BANKS",
            // An IBAN has an element of its own, and another account number must not be put there.
            Iban.IsValid(a.Number) ? null : Node("BANK_ACCOUNT_NUMBER", Iban.Compact(a.Number)), Node("SWIFT_CODE", a.Bic), Node("IN_FAVOR", a.Name), Iban.IsValid(a.Number) ? Node("IBAN_ACCOUNT_NUMBER", Iban.Compact(a.Number)) : null));
        return new XElement("PAYEE", Customer(v.Seller.Name, v.Seller.Address, v.Seller),
            // The schema wants the place of an account there also when the invoice names none.
            v.Accounts.Count == 0 ? new XElement("BANKS") : banks, Address(v.Seller), Node("PRELIMINARY_TAX_REGISTERED", v.Seller.TaxRegistration), Node("ADDITIONAL_LEGAL_INFO", v.Seller.LegalInformation),
            v.MeansCode is null ? null : new XElement("PAYMENT_MEANS", new XAttribute("PAYMENT_MEANS_CODE", v.MeansCode)),
            // A reference a bank reads from RF onwards has its own element; any other reference, the Finnish one first, has the other.
            reference is null ? null : Node("DETAILS_OF_PAYMENT", Iban.IsRf(reference) ? Node("IPI_REFERENCE", reference) : Node("FI_PAYMENT_REFERENCE", reference)));
    }

    private XElement Receiver() => new("RECEIVER", Customer(_invoice.Buyer.Name, _invoice.Buyer.Address, _invoice.Buyer), Address(_invoice.Buyer));

    // A delivery has a name in TEAPPSXML; one told by its address alone is the buyer's.
    private XElement? Delivery() => _invoice.DeliveryAddress is null && _invoice.DeliveryName is null ? null
        : new XElement("DELIVERY_PARTY", Customer(_invoice.DeliveryName ?? _invoice.Buyer.Name, _invoice.DeliveryAddress, null));

    /// <summary>The kind of tax and its rate. What is outside the scope of tax has no rate at all.</summary>
    private XElement Tax(VatCategory category, decimal rate) =>
        new("VAT", new XAttribute("VAT_TYPE", Codes.Of(category)), category == VatCategory.OutsideScope ? null : Node("RATE", Figure(rate, 4, 6, "The rate of the tax")));

    private XElement? Row(InvoiceLine l, int index)
    {
        decimal quantity = l.Quantity * _sign;
        string where = $"line {l.Id ?? Number(index + 1)}";
        string price = Figure(l.UnitPrice, 15, 6, $"The price of {where}") ?? "0";
        XElement Price(string name) => new(name, name == "PRICE_PER_UNIT" && l.PriceQuantity != 1 ? new XAttribute("PR_QTY", Number(l.PriceQuantity)) : null,
            name == "PRICE_PER_UNIT" ? Attribute("PR_UNIT_UNECE_CODE", l.Unit) : null, new XElement("AMOUNT", new XAttribute("SIGN", "+"), new XAttribute("VAT", Excluded), price));
        return Node("ROW", T("ROW_NUMBER", l.Id ?? Number(index + 1), 1024),
            Node("ARTICLE", Node("ARTICLE_ID", l.SellerItemId), T("ARTICLE_NAME", l.Name, 1024), Node("EAN_CODE", Attribute("SCHEME_ID", l.StandardItemId?.Scheme), l.StandardItemId?.Value), T("FREE_TEXT", l.Description, 1024)),
            Date("START_PERIOD", l.Period?.Start), Date("END_PERIOD", l.Period?.End),
            // The unit as people write it, and beside it the code of EN 16931. The sign is the attribute's, so the quantity itself has none.
            new XElement("QUANTITY", new XElement("CHARGED", Attribute("Q_UNIT", Codes.UnitText(l)), Attribute("Q_UNIT_UNECE_CODE", l.Unit), new XAttribute("SIGN", quantity < 0 ? "-" : "+"),
                Figure(Math.Abs(quantity), 12, 5, $"The quantity of {where}"))),
            Node("ORDER_INFORMATION", new XAttribute("ORDER_TYPE", "CO"), Node("ORDER_POSITION", l.OrderLine)),
            // The model has the price after its discounts, which is the net price here; the price before them is the same.
            Price("PRICE_PER_UNIT"), Price("PRICE_PER_UNIT_NET"), l.Allowances.Where(a => !a.IsCharge).Select(a => Allowance(a, withTax: false)), l.Allowances.Where(a => a.IsCharge).Select(a => Allowance(a, withTax: false, row: true)),
            Sum("ROW_TOTAL", l.Net), Tax(l.VatCategory, l.VatRate), Node("RECEIVER_PRODUCT_CODE", l.BuyerItemId), T("FREE_TEXT", l.Note, 1024));
    }

    /// <summary>A discount or a charge: its kind as a code, its name, and what percentage of which amount it is.</summary>
    private XElement Allowance(InvoiceAllowance a, bool withTax, bool row = false)
    {
        string word = a.IsCharge ? "CHARGE" : "DISCOUNT";
        return new XElement(a.IsCharge ? row ? "ROW_CHARGE" : "CHARGES" : "DISCOUNT", Attribute("TYPE", a.ReasonCode), Node(word + "_NAME", a.Reason), Node("PER_CENT", Figure(a.Percent, 3, 6, "The percentage of a discount or a charge")),
            a.BaseAmount is { } of ? Sum(word + "_FROM_AMOUNT", of) : null, Sum(word + "_AMOUNT", a.Amount), withTax ? Tax(a.VatCategory, a.VatRate) : null);
    }

    private XElement Summary()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        // The rounding is a number with its sign and a point, as the pattern of the schema has it.
        string? rounding = v.Rounding == 0 ? null : Amount(v.Rounding * _sign);
        return new XElement("SUMMARY", Sum("ROWS_TOTAL", sums.Lines),
            // The total of the invoice is what is to pay; the totals before what was paid and the rounding are further down.
            new XElement("INVOICE_TOTAL", Money(sums.Payable, Included), Money(sums.Net)),
            sums.VatBreakdown.Select(t => new XElement("VAT_SUMMARY", new XAttribute("VAT_TYPE", Codes.Of(t.Category)), t.Category == VatCategory.OutsideScope ? null : Node("RATE", Figure(t.Rate, 4, 6, "The rate of the tax")),
                Sum("ACCORDING", t.Base), Sum("VAT_RATE_TOTAL", t.Tax, null), T("VAT_DESCRIPTION", Codes.Exemption(v, t.Category)?.Reason, 1024), Node("EXEMPTION_REASON_CODE", Codes.Exemption(v, t.Category)?.Code))),
            Sum("VAT_TOTAL", sums.Vat, null), Node("ROUNDINGS", rounding),
            v.Allowances.Where(a => !a.IsCharge).Select(a => Allowance(a, withTax: true)), sums.Allowances == 0 ? null : Sum("DISCOUNTS_TOTAL", sums.Allowances),
            v.Allowances.Where(a => a.IsCharge).Select(a => Allowance(a, withTax: true)), sums.Charges == 0 ? null : Sum("CHARGES_TOTAL", sums.Charges),
            v.PrecedingInvoices.Select(p => Node("PRECEDING_INVOICE_INFORMATION", Node("PRECEDING_INVOICE_ID", p.Number), Date("PRECEDING_INVOICE_DATE", p.IssueDate))),
            new XElement("INVOICE_TOTAL_WITHOUT_ADVANCE_PAYMENT", Money(sums.Net), Money(sums.Gross, Included)), v.Prepaid == 0 ? null : Sum("ADVANCE_PAYMENT", v.Prepaid, Included));
    }
}
