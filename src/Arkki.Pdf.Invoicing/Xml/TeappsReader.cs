using System.Globalization;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Reads TEAPPSXML, version 3.0 and the versions 2 before it, which have the same elements for what an invoice is made of. A
/// message may hold many invoices: the first is read, and the others are told among what was not read. An amount has its sign in
/// an attribute, and a credit note is minus in most files and plus in some, so the total decides which way a file is.
/// </summary>
internal sealed class TeappsReader
{
    private const string Excluded = "EXCLUDED", Included = "INCLUDED";
    private readonly XmlIn _in;
    private readonly Invoice _invoice = new() { Currency = "" };
    private readonly int _sign = 1;

    private TeappsReader(XmlIn root)
    {
        XmlIn frame = root["CONTENT_FRAME"] ?? throw new InvalidDataException("The TEAPPSXML message has no CONTENT_FRAME, where its invoices are.");
        _in = frame["INVOICES/INVOICE"] ?? throw new InvalidDataException("The TEAPPSXML message has no invoice in it.");
        XmlIn header = _in["HEADER"] ?? throw new InvalidDataException("The invoice in the TEAPPSXML message has no HEADER.");
        // The frames say who sent the message to whom and when, which the parties of the invoice say too.
        root.Skip("TRANSPORT_FRAME");
        frame.Skip("CF_CODE", "NET_SERVICE_ID", "INTERMEDIATOR", "SENDER_DOMAIN", "BLOCK_ID", "TIMESTAMP", "BLOCK_RULES", "BLOCK_SUMMARY");
        _invoice.Type = Type(header["INVOICE_TYPE"]);
        if (_invoice.Type == InvoiceType.CreditNote && Raw(_in["SUMMARY/INVOICE_TOTAL"]?.All("AMOUNT").FirstOrDefault()) < 0) _sign = -1;
        Header(header);
        Parties();
        Rows();
        Summary();
        Attachments(header);
    }

    public static (Invoice Invoice, string? Specification) Read(XmlIn root) =>
        (new TeappsReader(root)._invoice, root.Text("CONTENT_FRAME/BLOCK_RULES/FORMAT_VERSION"));

    /// <summary>The kind by the code of EN 16931 when the message has it, and otherwise by TEAPPSXML's own, of which only the invoice and the credit note are read.</summary>
    private static InvoiceType Type(XmlIn? type)
    {
        string? own = type?.Value;
        if (type?.Attribute("UNTDID_CODE") is { } code) return Reading.Type(code);
        return own switch
        {
            null or "00" => InvoiceType.Invoice,
            "01" => InvoiceType.CreditNote,
            _ => throw new NotSupportedException($"The TEAPPSXML message is of the type {own}, such as a reminder or an interest invoice, and Arkki reads the invoice (00) and the credit note (01)."),
        };
    }

    /// <summary>An amount as the file has it: the number, made negative by the attribute for its sign.</summary>
    private static decimal? Raw(XmlIn? amount) => amount?.Decimal is { } value ? amount.Attribute("SIGN") == "-" ? -Math.Abs(value) : value : null;

    /// <summary>
    /// The amount of a sum with the given word on tax, positive for a credit note as the model has it. A sum is often told both
    /// without tax and with it; the one that was not asked for says the same again.
    /// </summary>
    private decimal? Money(XmlIn? sum, string? vat = Excluded)
    {
        List<XmlIn> amounts = [.. sum?.All("AMOUNT") ?? []];
        // An amount that does not say which it is, is the one asked for when it is alone.
        XmlIn? found = amounts.Find(a => a.Attribute("VAT") == vat) ?? (vat is null || amounts.Count == 1 && amounts[0].Attribute("VAT") is null ? amounts.FirstOrDefault() : null);
        if (Raw(found) is not { } amount) return null;
        sum!.SkipAll("AMOUNT");
        return amount * _sign;
    }

    /// <summary>A date from its four parts. A year without its century is of this one.</summary>
    private static DateOnly? Date(XmlIn? parent)
    {
        if (parent?["DATE"] is not { } date) return null;
        string?[] parts = [date.Text("DAY"), date.Text("MONTH"), date.Text("CENTURY"), date.Text("DECADE_AND_YEAR")];
        if (parts.All(p => p is null)) return null;
        if (int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int day) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int month)
            && int.TryParse(parts[2] ?? "20", NumberStyles.None, CultureInfo.InvariantCulture, out int century) && int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out int year)
            && century is >= 1 and <= 99 && year is >= 0 and <= 99 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(century * 100 + year, month))
            return new DateOnly(century * 100 + year, month, day);
        throw new InvalidDataException($"{parent.Name} of the invoice is '{string.Join('.', parts)}', which is not a date.");
    }

    private void Header(XmlIn h)
    {
        Invoice v = _invoice;
        (v.Number, v.IssueDate, v.DueDate, v.TaxPointDate, v.DeliveryDate) = (h.Text("INVOICE_ID") ?? "", Date(h["INVOICE_DATE"]), Date(h["DUE_DATE"]), Date(h["TAX_POINT_DATE"]), Date(h["DELIVERY_DATE"]));
        if ((Date(h["START_PERIOD"]), Date(h["END_PERIOD"])) is var (start, end) && (start ?? end) is not null) v.Period = new(start, end);
        (v.PaymentTerms, v.LateInterestPercent, v.Currency) = (h.Text("TERMS_OF_PAYMENT"), h.Number("PAYMENT_OVERDUE_FINE/INTEREST_RATE"), h.Text("CURRENCY/CODE") ?? "");
        foreach (XmlIn order in h.All("ORDER_INFORMATION"))
            // What the vendor numbered is the seller's order; anything else is the buyer's.
            if (order.Attribute("ORDER_TYPE") == "VN") v.SalesOrderReference ??= order.Text("ORDER_NUMBER");
            else (v.OrderReference, v.BuyerReference) = (v.OrderReference ?? order.Text("ORDER_NUMBER"), v.BuyerReference ?? order.Text("ORDER_REFERENCE"));
        // The places these had before ORDER_INFORMATION, which older senders still use.
        (v.BuyerReference, v.OrderReference) = (v.BuyerReference ?? h.Text("BUYER_REFERENCE") ?? h.Text("ORDER_REFERENCE"), v.OrderReference ?? h.Text("INVOICE_ORDER_NUMBER"));
        (v.ContractReference, v.ProjectReference, v.AccountingReference) = (h.Text("CONTRACT_INFORMATION/CONTRACT_NUMBER"), h.Text("PROJECT_INFORMATION/PROJECT_NUMBER"), h.Text("PAYER_POSTING_GROUP_DEFAULTS/POSTING_DEFAULT/ACCOUNT_REFERENCE"));
        v.Notes.AddRange(h.All("FREE_TEXT").Select(t => t.Value).OfType<string>());
        if (h.Text("CREDIT_INVOICE_NUMBER") is { } credited) v.PrecedingInvoices.Add(new(credited, Date(h["CREDIT_INVOICE_DATE"])));
        h.Skip("PROCESS_CODE", "SPECIFICATION_ID");
    }

    private void Parties()
    {
        Invoice v = _invoice;
        if (_in["PAYEE"] is { } payee)
        {
            Party(v.Seller, payee);
            foreach (XmlIn bank in payee.All("BANKS"))
            {
                if ((bank.Text("IBAN_ACCOUNT_NUMBER") ?? bank.Text("BANK_ACCOUNT_NUMBER")) is { } number) Reading.Account(v, new(Iban.Compact(number), bank.Text("SWIFT_CODE"), bank.Text("IN_FAVOR")));
                // The name of the bank is told by its BIC, and an account with an IBAN has its national number in it.
                bank.Skip("BANK_NAME", "BANK_ACCOUNT_NUMBER");
            }
            (v.Seller.TaxRegistration, v.Seller.LegalInformation) = (payee.Text("PRELIMINARY_TAX_REGISTERED"), payee.Text("ADDITIONAL_LEGAL_INFO"));
            v.PaymentReference = payee.Text("DETAILS_OF_PAYMENT/IPI_REFERENCE") ?? payee.Text("DETAILS_OF_PAYMENT/FI_PAYMENT_REFERENCE");
            Reading.Means(v, payee["PAYMENT_MEANS"]?.Attribute("PAYMENT_MEANS_CODE"));
            // The way to pay in words beside its code.
            payee.Skip("PAYMENT_MEANS");
        }
        if (_in["RECEIVER"] is { } receiver) Party(v.Buyer, receiver);
        if (_in["DELIVERY_PARTY/CUSTOMER_INFORMATION"] is not { } delivery) return;
        v.DeliveryName = Name(delivery);
        if (delivery["ADDRESS"] is { } address) Address(v.DeliveryAddress = new(), address);
        // A sender that has only the address writes the buyer's name over it; what is the buyer's was not said of the delivery.
        if (v.DeliveryName == v.Buyer.Name) v.DeliveryName = null;
    }

    /// <summary>A long name goes on in a second element.</summary>
    private static string? Name(XmlIn customer) => string.Join(' ', customer.All("CUSTOMER_NAME").Select(n => n.Value).OfType<string>()) is { Length: > 0 } name ? name : null;

    private static void Party(InvoiceParty p, XmlIn party)
    {
        p.ElectronicAddress = party.Text("NET_SERVICE_ID") is { } address ? new(address, party.Text("EADDRESS_SCHEME_ID_CODE")) : null;
        p.Operator = party.Text("INTERMEDIATOR");
        // The name of the list of the codes, which is EAS when the code is one of EN 16931.
        party.Skip("EADDRESS_SCHEME_ID");
        if (party["CUSTOMER_INFORMATION"] is not { } c) return;
        (p.Name, p.TradingName, p.VatNumber, p.CompanyId) = (Name(c) ?? "", c.Text("TRADING_NAME"), c.Text("VAT_NUMBER"), Reading.Identifier(c["ORGANIZATION_NUMBER"], "SCHEME_ID"));
        if (c["ADDRESS"] is { } postal) Address(p.Address, postal);
        XmlIn? contact = c["CONTACT_INFORMATION"];
        (p.Contact.Name, p.Contact.Phone, p.Contact.Email) = (contact?.Text("CONTACT_PERSON"), contact?.Text("TELEPHONE_NUMBER"), contact?.Text("E-MAIL_ADDRESS") ?? c.Text("E-MAIL_ADDRESS"));
    }

    private static void Address(InvoiceAddress a, XmlIn from)
    {
        (a.Street, a.Street2, a.Street3, a.Region, a.PostCode, a.Town) = (from.Text("STREET_ADDRESS1"), from.Text("STREET_ADDRESS2"), from.Text("STREET_ADDRESS3"), from.Text("SUBDIVISION"), from.Text("POSTAL_CODE"), from.Text("POST_OFFICE"));
        // The country in words beside its code says the same; without the code, two capital letters there are the code.
        a.Country = from.Text("COUNTRY_CODE") ?? (from.Peek("COUNTRY") is { Length: 2 } code && Codes.IsCountry(code) ? code : null);
        if (a.Country is not null) from.Skip("COUNTRY");
    }

    private static (VatCategory, decimal) Tax(XmlIn? vat, decimal? rate = null)
    {
        rate ??= vat?.Number("RATE") ?? 0;
        // A file of the versions before 3.0 has no kind of tax, only its rate.
        return (vat?.Attribute("VAT_TYPE") is { } type ? Codes.Category(type) : rate > 0 ? VatCategory.Standard : VatCategory.ZeroRated, rate.Value);
    }

    private void Rows()
    {
        foreach (XmlIn r in _in["ROWS"]?.All("ROW") ?? [])
        {
            // A row of sub-totals says again what its rows said. A heading or a row of information is no line of the invoice, and stays unread.
            if (r.Attribute("ROW_TYPE") == "SUBTOTAL") { r.SkipSelf(); continue; }
            if (r.Attribute("ROW_TYPE") is "MAIN" or "INFO") continue;
            XmlIn? article = r["ARTICLE"], charged = r["QUANTITY/CHARGED"], price = r["PRICE_PER_UNIT"], vat = r["VAT"];
            (VatCategory category, decimal rate) = Tax(vat);
            string? words = charged?.Attribute("Q_UNIT") ?? r.Text("UNIT"), unit = charged?.Attribute("Q_UNIT_UNECE_CODE") ?? price?.Attribute("PR_UNIT_UNECE_CODE");
            var line = new InvoiceLine
            {
                Id = r.Text("ROW_NUMBER"), SellerItemId = article?.Text("ARTICLE_ID"), Name = article?.Text("ARTICLE_NAME") ?? "", StandardItemId = Reading.Identifier(article?["EAN_CODE"], "SCHEME_ID"), Description = article?.Text("FREE_TEXT"),
                BuyerItemId = r.Text("RECEIVER_PRODUCT_CODE"), Note = r.Text("FREE_TEXT"), OrderLine = r.All("ORDER_INFORMATION").Select(o => o.Text("ORDER_POSITION")).FirstOrDefault(p => p is not null),
                Quantity = (Raw(charged) ?? _sign) * _sign, Unit = unit ?? (words is null ? "C62" : Codes.Unit(words)), UnitText = words, VatCategory = category, VatRate = rate,
                // The price after its discounts is the one EN 16931 has; an older file has only the price, and some have it only with tax.
                UnitPrice = Math.Abs(Raw(Amount(r["PRICE_PER_UNIT_NET"])) ?? Raw(Amount(price)) ?? WithoutTax(Raw(price?.All("AMOUNT").FirstOrDefault(a => a.Attribute("VAT") == Included)), rate) ?? 0), PriceQuantity = decimal.TryParse(price?.Attribute("PR_QTY"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal each) && each > 0 ? each : 1,
            };
            if ((Date(r["START_PERIOD"]), Date(r["END_PERIOD"])) is var (start, end) && (start ?? end) is not null) line.Period = new(start, end);
            line.Allowances.AddRange(r.All("DISCOUNT").Select(d => Allowance(d, charge: false, withTax: false)).Concat(r.All("ROW_CHARGE").Select(c => Allowance(c, charge: true, withTax: false))));
            // The sum of the row without tax; of a row that has it only with tax, the tax is taken off.
            line.NetAmount = Money(r["ROW_TOTAL"]) ?? (Money(r["ROW_TOTAL"], Included) is { } gross ? Invoice.Round(gross * 100 / (100 + rate)) : null);
            // The prices again with tax, and the tax of the row, which the sums of the invoice count.
            foreach (string again in (string[])["PRICE_PER_UNIT", "PRICE_PER_UNIT_NET"]) r[again]?.SkipAll("AMOUNT");
            r.Skip("VAT/VAT_AMOUNT");
            _invoice.Lines.Add(line);
        }
    }

    /// <summary>A price that is told with its tax, without it, to the six decimals a price has here.</summary>
    private static decimal? WithoutTax(decimal? price, decimal rate) => price is { } with ? decimal.Round(with * 100 / (100 + rate), 6, MidpointRounding.AwayFromZero) : null;

    /// <summary>The amount without tax when there is one, and one that does not say which it is otherwise.</summary>
    private static XmlIn? Amount(XmlIn? sum) => sum?.All("AMOUNT").FirstOrDefault(a => a.Attribute("VAT") == Excluded) ?? sum?.All("AMOUNT").FirstOrDefault(a => a.Attribute("VAT") is null);

    private InvoiceAllowance Allowance(XmlIn a, bool charge, bool withTax)
    {
        string word = charge ? "CHARGE" : "DISCOUNT";
        var result = new InvoiceAllowance
        {
            // A discount is a discount whichever sign its amount was given.
            IsCharge = charge, Amount = Math.Abs(Money(a[word + "_AMOUNT"]) ?? 0), BaseAmount = Money(a[word + "_FROM_AMOUNT"]) is { } of ? Math.Abs(of) : null, Percent = a.Number("PER_CENT"),
            Reason = a.Text(word + "_NAME"), ReasonCode = a.Attribute("TYPE"),
        };
        if (withTax && a["VAT"] is { } vat) (result.VatCategory, result.VatRate) = Tax(vat);
        return result;
    }

    private void Summary()
    {
        Invoice v = _invoice;
        XmlIn? s = _in["SUMMARY"];
        var vat = new List<VatSubtotal>();
        foreach (XmlIn t in s?.All("VAT_SUMMARY") ?? [])
        {
            (VatCategory category, decimal rate) = Tax(t, t.Number("RATE") ?? 0);
            vat.Add(new(category, rate, Money(t["ACCORDING"]) ?? 0, Money(t["VAT_RATE_TOTAL"], null) ?? 0));
            Reading.Exemption(v, category, t.Text("VAT_DESCRIPTION"), t.Text("EXEMPTION_REASON_CODE"));
            // The currency of the tax, told when it is the invoice's own too.
            if (t.Peek("CURRENCY_CODE") == v.Currency) t.Skip("CURRENCY_CODE");
        }
        List<InvoiceAllowance> additions = [.. (s?.All("DISCOUNT") ?? []).Select(d => Allowance(d, charge: false, withTax: true)), .. (s?.All("CHARGES") ?? []).Select(c => Allowance(c, charge: true, withTax: true))];
        // A discount that does not say how it is taxed is taxed as the invoice is, when the invoice has one rate.
        if (vat.Count == 1)
            foreach ((InvoiceAllowance addition, XmlIn from) in additions.Zip((s?.All("DISCOUNT") ?? []).Concat(s?.All("CHARGES") ?? [])))
                if (from["VAT"] is null) (addition.VatCategory, addition.VatRate) = (vat[0].Category, vat[0].Rate);
        v.Allowances.AddRange(additions);
        foreach (XmlIn p in s?.All("PRECEDING_INVOICE_INFORMATION") ?? [])
            if (p.Text("PRECEDING_INVOICE_ID") is { } number)
            {
                // The invoice a credit note is for is told in the header too, and is one invoice.
                var earlier = new InvoiceReference(number, Date(p["PRECEDING_INVOICE_DATE"]));
                if (v.PrecedingInvoices.FindIndex(x => x.Number == number) is >= 0 and var at) v.PrecedingInvoices[at] = v.PrecedingInvoices[at] with { IssueDate = v.PrecedingInvoices[at].IssueDate ?? earlier.IssueDate };
                else v.PrecedingInvoices.Add(earlier);
            }
        (v.Prepaid, v.Rounding) = (Money(s?["ADVANCE_PAYMENT"], Included) ?? Money(s?["ADVANCE_PAYMENT"]) ?? 0, (s?.Number("ROUNDINGS") ?? 0) * _sign);
        XmlIn? total = s?["INVOICE_TOTAL"], before = s?["INVOICE_TOTAL_WITHOUT_ADVANCE_PAYMENT"];
        decimal tax = Money(s?["VAT_TOTAL"], null) ?? vat.Sum(t => t.Tax), payable = Money(total, Included) ?? 0;
        // The totals before what was paid and the rounding, and in a file without them the total of the invoice is both.
        decimal gross = Money(before, Included) ?? payable + v.Prepaid - v.Rounding, net = Money(before) ?? Money(total) ?? gross - tax;
        total?.SkipAll("AMOUNT");
        decimal discounts = Money(s?["DISCOUNTS_TOTAL"]) ?? additions.Where(a => !a.IsCharge).Sum(a => a.Amount), charges = Money(s?["CHARGES_TOTAL"]) ?? additions.Where(a => a.IsCharge).Sum(a => a.Amount);
        v.Totals = new() { Lines = Money(s?["ROWS_TOTAL"]) ?? net + discounts - charges, Allowances = discounts, Charges = charges, Net = net, Vat = tax, Gross = gross, Payable = payable, VatBreakdown = vat };
        s?["ROWS_TOTAL"]?.SkipAll("AMOUNT");
    }

    /// <summary>The links of the header, and the files that are named in the message and travel beside it.</summary>
    private void Attachments(XmlIn header)
    {
        foreach (XmlIn link in header["LINKS"]?.All("LINK") ?? [])
            if (link.Value is { } address) _invoice.Attachments.Add(new(address) { Link = address });
        foreach (XmlIn file in _in["CONTROL"]?.All("IMAGE_CONTROL") ?? [])
            if (file.Text("IMAGE_FILE") is { } name) _invoice.Attachments.Add(new(name, file.Text("IMAGE_DESCRIPTION")) { FileName = name });
    }
}
