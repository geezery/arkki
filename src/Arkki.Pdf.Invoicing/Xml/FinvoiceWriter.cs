using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Writes an invoice as Finvoice 3.0. The schema limits the length of every text, and a text that does not fit is told as an issue
/// rather than cut. A credit note is negative in Finvoice and positive in the model, so every amount goes through <see cref="_sign"/>.
/// </summary>
internal sealed class FinvoiceWriter
{
    /// <summary>The version of Finvoice that is written, as the message says it.</summary>
    public const string Version = "3.0";
    private readonly Invoice _invoice;
    private readonly List<InvoiceIssue> _issues;
    private readonly int _sign;

    private FinvoiceWriter(Invoice invoice, List<InvoiceIssue> issues) => (_invoice, _issues, _sign) = (invoice, issues, invoice.Type == InvoiceType.CreditNote ? -1 : 1);

    public static XElement Write(Invoice invoice, List<InvoiceIssue> issues) => new FinvoiceWriter(invoice, issues).Root();

    private XElement Root()
    {
        Invoice v = _invoice;
        if (v.Accounts.Count == 0) Issue("ARKKI-FINVOICE-ACCOUNT", "Accounts", "Finvoice needs an account to pay to, also in a credit note.");
        if (v.Attachments.FindIndex(a => a.Content is not null || a.Link is null) is >= 0 and int attached)
            Issue("ARKKI-FINVOICE-ATTACHMENT", $"Attachments[{Number(attached)}]", "Finvoice has its attachments in a message of their own, so those without a link are left out of this one.", false);
        if (v.Attachments.FindIndex(a => a.Link is not null && a.Description is not null && a.Description != a.Id) is >= 0 and int named)
            Issue("ARKKI-FINVOICE-ATTACHMENT", $"Attachments[{Number(named)}].Id", $"Finvoice names a link with one text, so the description of the attachment '{v.Attachments[named].Id}' is written and its identifier is not.", false);
        if (v.Accounts.Count > 1 && v.Accounts.FindIndex(1, a => a.Bic is null) is >= 0 and int bare)
            Issue("ARKKI-FINVOICE-ACCOUNT-BIC", $"Accounts[{Number(bare)}].Bic", "Finvoice lists the seller's accounts with their BIC, so an account after the first that has none is left out.", false);
        var issued = v.IssueDate ?? default;
        return Node("Finvoice", new XAttribute("Version", Version),
            Transmission(issued),
            Node("SellerPartyDetails", Party(v.Seller, "Seller")), Contact(v.Seller, "Seller"),
            Node("SellerInformationDetails", T("SellerTaxRegistrationText", v.Seller.TaxRegistration, 35, "Seller.TaxRegistration"), T("SellerAdditionalLegalInfo", v.Seller.LegalInformation, 512, "Seller.LegalInformation"), v.Accounts.Select(Account)),
            Node("BuyerPartyDetails", Party(v.Buyer, "Buyer")), Contact(v.Buyer, "Buyer"),
            Delivery(), Node("DeliveryDetails", Date("DeliveryDate", v.DeliveryDate)),
            Details(), v.Lines.Select(Line), Epi(issued),
            // All the names come before all the addresses, so both are written for each link to keep them in pairs.
            v.Attachments.Select((a, i) => a.Link is null ? null : T("InvoiceUrlNameText", a.Description ?? a.Id, 512, $"Attachments[{Number(i)}].{(a.Description is null ? "Id" : "Description")}")),
            v.Attachments.Select((a, i) => T("InvoiceUrlText", a.Link, 512, $"Attachments[{Number(i)}].Link")))!;
    }

    /// <summary>Notes a finding with the member of the invoice it is about, or null for the invoice as a whole.</summary>
    private void Issue(string rule, string? path, string message, bool error = true) => _issues.Add(new(rule, message, error) { Path = path });

    /// <summary>An element with a text of a length the schema allows; <paramref name="path"/> is the member of the invoice the text comes from.</summary>
    private XElement? T(string name, string? text, int max, string? path, int min = 0, XAttribute? first = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        if (text.Length > max || text.Length < min)
            Issue("ARKKI-FINVOICE-LENGTH", path, $"{name} of Finvoice has {(min > 0 ? $"{min} to" : "at most")} {max} characters, and '{(text.Length > 40 ? text[..40] + "…" : text)}' has {text.Length}.");
        return Node(name, first, text);
    }

    /// <summary>A text over several elements, broken between words.</summary>
    private IEnumerable<XElement?> Wrapped(string name, string? text, int max, int elements, string? path)
    {
        text = text?.Trim() ?? "";
        List<string> parts = [];
        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            if (parts.Count > 0 && parts[^1].Length + 1 + word.Length <= max) parts[^1] += " " + word;
            else parts.Add(word);
        if (parts.Count > elements) Issue("ARKKI-FINVOICE-LENGTH", path, $"{name} of Finvoice has at most {elements} times {max} characters, and '{text[..Math.Min(text.Length, 40)]}…' needs more.");
        // A text that fits is left as it was, with its line breaks.
        return text.Length <= max ? [T(name, text, max, path)] : parts.Select(p => T(name, p, max, path));
    }

    private static XElement? Date(string name, DateOnly? date) => date is { } day ? Node(name, new XAttribute("Format", "CCYYMMDD"), Compact(day)) : null;
    private static string Comma(string number) => number.Replace('.', ',');
    private XElement? Money(string name, decimal amount) => Node(name, Attribute("AmountCurrencyIdentifier", _invoice.Currency), Comma(Amount(amount * _sign)));
    private XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);

    private XElement? Percent(string name, decimal? percent, string? path)
    {
        if (percent is not { } value) return null;
        if (value is < 0 or >= 1000 || decimal.Round(value, 3) != value) Issue("ARKKI-FINVOICE-PERCENT", path, $"{name} of Finvoice is from 0 to 999 with at most three decimals, and it is {Number(value)}.");
        return Node(name, Comma(Number(value)));
    }

    private XElement? Transmission(DateOnly issued)
    {
        InvoiceParty from = _invoice.Seller, to = _invoice.Buyer;
        if (from is not { ElectronicAddress: { } sender, Operator: { } carrier } || to is not { ElectronicAddress: { } receiver, Operator: { } deliverer })
        {
            if ((from.ElectronicAddress ?? to.ElectronicAddress) is not null || (from.Operator ?? to.Operator) is not null)
                Issue("ARKKI-FINVOICE-ADDRESS", from.ElectronicAddress is null ? "Seller.ElectronicAddress" : from.Operator is null ? "Seller.Operator" : to.ElectronicAddress is null ? "Buyer.ElectronicAddress" : "Buyer.Operator", "Finvoice has the electronic addresses only when both the seller and the buyer have an address and an operator, so they are left out.", false);
            return null;
        }
        XElement? Address(string name, InvoiceIdentifier id, string who) => T(name, id.Value, 35, who + ".ElectronicAddress.Value", 2, Attribute("SchemeID", id.Scheme));
        return Node("MessageTransmissionDetails",
            Node("MessageSenderDetails", Address("FromIdentifier", sender, "Seller"), T("FromIntermediator", carrier, 35, "Seller.Operator", 2)),
            Node("MessageReceiverDetails", Address("ToIdentifier", receiver, "Buyer"), T("ToIntermediator", deliverer, 35, "Buyer.Operator", 2)),
            // The time is the date of the invoice, not the clock: the same invoice is the same bytes every time.
            Node("MessageDetails", T("MessageIdentifier", _invoice.Number.PadLeft(2, '0'), 48, "Number", 2), Node("MessageTimeStamp", Iso(issued) + "T00:00:00Z"), Node("SpecificationIdentifier", "EN16931")));
    }

    private List<XElement?> Party(InvoiceParty p, string who) =>
    [
        T(who + "PartyIdentifier", p.CompanyId?.Value, 35, who + ".CompanyId.Value", 0, Attribute("SchemeID", p.CompanyId?.Scheme)), T(who + "OrganisationName", p.Name, 70, who + ".Name", 2),
        T(who + "OrganisationTradingName", p.TradingName, 70, who + ".TradingName", 2), T(who + "OrganisationTaxCode", p.VatNumber, 35, who + ".VatNumber"), Address(p.Address, who, who + ".Address"),
    ];

    /// <summary>An address; <paramref name="path"/> is where the invoice has it, which for a delivery without one is the buyer's.</summary>
    private XElement? Address(InvoiceAddress a, string who, string path)
    {
        if (string.IsNullOrWhiteSpace(a.Street) || string.IsNullOrWhiteSpace(a.Town) || string.IsNullOrWhiteSpace(a.PostCode))
        {
            Issue("ARKKI-FINVOICE-ADDRESS", path + (string.IsNullOrWhiteSpace(a.Street) ? ".Street" : string.IsNullOrWhiteSpace(a.PostCode) ? ".PostCode" : ".Town"), $"Finvoice needs the street, the postal code and the town of an address ({who.ToLowerInvariant()}).");
            return null;
        }
        return Node(who + "PostalAddressDetails", new[] { a.Street, a.Street2, a.Street3 }.Select((s, i) => T(who + "StreetName", s, 35, path + ".Street" + (i == 0 ? "" : Number(i + 1)), 2)), T(who + "TownName", a.Town, 35, path + ".Town", 2),
            T(who + "PostCodeIdentifier", a.PostCode, 35, path + ".PostCode", 2), T(who + "CountrySubdivision", a.Region, 35, path + ".Region", 2), Node("CountryCode", a.Country));
    }

    private IEnumerable<XElement?> Contact(InvoiceParty p, string who) =>
        [T(who + "ContactPersonName", p.Contact.Name, 70, who + ".Contact.Name"), Node(who + "CommunicationDetails", T(who + "PhoneNumberIdentifier", p.Contact.Phone, 35, who + ".Contact.Phone"), T(who + "EmailaddressIdentifier", p.Contact.Email, 70, who + ".Contact.Email"))];

    private XElement? Account(InvoiceAccount a, int index) => a.Bic is null ? null
        : Node("SellerAccountDetails", AccountId("SellerAccountID", a), Bic("SellerBic", a.Bic, index), T("SellerAccountName", a.Name, 70, $"Accounts[{Number(index)}].Name"));

    private XElement? Bic(string name, string? bic, int index)
    {
        if (bic is { Length: < 8 or > 11 }) Issue("ARKKI-FINVOICE-BIC", $"Accounts[{Number(index)}].Bic", $"A BIC has 8 or 11 characters, and '{bic}' has {bic.Length}.");
        return Node(name, new XAttribute("IdentificationSchemeName", "BIC"), bic);
    }

    private static XElement? AccountId(string name, InvoiceAccount a) => Node(name, new XAttribute("IdentificationSchemeName", Iban.IsValid(a.Number) ? "IBAN" : "BBAN"), Iban.Compact(a.Number));

    private XElement? Delivery() => _invoice.DeliveryAddress is not { } address && _invoice.DeliveryName is null ? null
        // The schema wants both, so the buyer's stands for the one that is not given; the name may go over two elements,
        // which is what a buyer's name of 70 characters needs.
        : Node("DeliveryPartyDetails", Wrapped("DeliveryOrganisationName", _invoice.DeliveryName ?? _invoice.Buyer.Name, 35, 2, _invoice.DeliveryName is null ? "Buyer.Name" : "DeliveryName"),
            Address(_invoice.DeliveryAddress ?? _invoice.Buyer.Address, "Delivery", _invoice.DeliveryAddress is null ? "Buyer.Address" : "DeliveryAddress"));

    private XElement? Details()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        (string code, string text) = v.Type switch { InvoiceType.CreditNote => ("INV02", "CREDIT NOTE"), InvoiceType.SelfBilled => ("INV07", "SELFBILLING"), _ => ("INV01", "INVOICE") };
        InvoiceReference? preceding = v.PrecedingInvoices.FirstOrDefault();
        return Node("InvoiceDetails",
            Node("InvoiceTypeCode", new XAttribute("CodeListAgencyIdentifier", "SPY"), code), Node("InvoiceTypeCodeUN", Number((int)v.Type)), Node("InvoiceTypeText", text), Node("OriginCode", "Original"),
            T("InvoiceNumber", v.Number, 20, "Number", 1), Date("InvoiceDate", v.IssueDate), T("OriginalInvoiceNumber", preceding?.Number, 20, "PrecedingInvoices[0].Number", 1), Date("OriginalInvoiceDate", preceding?.IssueDate),
            v.PrecedingInvoices.Skip(1).Select((p, i) => Node("OriginalInvoiceReference", T("InvoiceNumber", p.Number, 20, $"PrecedingInvoices[{Number(i + 1)}].Number", 1), Date("InvoiceDate", p.IssueDate))),
            Date("InvoicingPeriodStartDate", v.Period?.Start), Date("InvoicingPeriodEndDate", v.Period?.End),
            T("OrderIdentifier", v.OrderReference, 70, "OrderReference"), T("OrderConfirmationIdentifier", v.SalesOrderReference, 70, "SalesOrderReference"), T("AgreementIdentifier", v.ContractReference, 70, "ContractReference"),
            T("BuyerReferenceIdentifier", v.BuyerReference, 70, "BuyerReference"), T("ProjectReferenceIdentifier", v.ProjectReference, 70, "ProjectReference"),
            Money("RowsTotalVatExcludedAmount", sums.Lines), Unless(sums.Allowances, "DiscountsTotalVatExcludedAmount"), Unless(sums.Charges, "ChargesTotalVatExcludedAmount"), Money("InvoiceTotalVatExcludedAmount", sums.Net),
            Money("InvoiceTotalVatAmount", sums.Vat), Money("InvoiceTotalVatIncludedAmount", sums.Gross), Unless(v.Rounding, "InvoiceTotalRoundoffAmount"), Unless(v.Prepaid, "InvoicePaidAmount"),
            T("AccountDimensionText", v.AccountingReference, 35, "AccountingReference"), Node("VatPoint", Date("VatPointDate", v.TaxPointDate)),
            sums.VatBreakdown.Select(Vat), v.Notes.SelectMany((n, i) => Wrapped("InvoiceFreeText", n, 512, int.MaxValue, $"Notes[{Number(i)}]")),
            Node("PaymentTermsDetails", Wrapped("PaymentTermsFreeText", v.PaymentTerms, 70, 2, "PaymentTerms"), Date("InvoiceDueDate", v.DueDate),
                Node("PaymentOverDueFineDetails", Percent("PaymentOverDueFinePercent", v.LateInterestPercent, "LateInterestPercent"))),
            // The discounts come before the charges, each with the place it has among them all in the invoice.
            v.Allowances.Select((a, i) => a.IsCharge ? null : Node("DiscountDetails", T("FreeText", a.Reason, 70, $"Allowances[{Number(i)}].Reason"), Allowance(a, $"Allowances[{Number(i)}]"), Tax(a, $"Allowances[{Number(i)}]"))),
            v.Allowances.Select((a, i) => a.IsCharge ? Node("ChargeDetails", T("ReasonText", a.Reason, 70, $"Allowances[{Number(i)}].Reason"), Allowance(a, $"Allowances[{Number(i)}]"), Tax(a, $"Allowances[{Number(i)}]")) : null));
    }

    private IEnumerable<XElement?> Allowance(InvoiceAllowance a, string path) =>
        [Node("ReasonCode", a.ReasonCode), Percent("Percent", a.Percent, path + ".Percent"), Money("Amount", a.Amount), a.BaseAmount is { } of ? Money("BaseAmount", of) : null];

    private IEnumerable<XElement?> Tax(InvoiceAllowance a, string path) =>
        [Node("VatCategoryCode", Codes.Of(a.VatCategory)), a.VatCategory == VatCategory.OutsideScope ? null : Percent("VatRatePercent", a.VatRate, path + ".VatRate")];

    private XElement? Vat(VatSubtotal vat)
    {
        VatExemption? exemption = Codes.Exemption(_invoice, vat.Category);
        // A reason that Arkki writes by itself is in no member of the invoice, and fits.
        string? given = exemption is not null && _invoice.VatExemptions.IndexOf(exemption) is >= 0 and int at ? $"VatExemptions[{Number(at)}]" : null;
        return Node("VatSpecificationDetails", Money("VatBaseAmount", vat.Base), vat.Category == VatCategory.OutsideScope ? null : Percent("VatRatePercent", vat.Rate, null), Node("VatCode", Codes.Of(vat.Category)),
            Money("VatRateAmount", vat.Tax), Wrapped("VatFreeText", exemption?.Reason, 70, 3, given is null ? null : given + ".Reason"), T("VatExemptionReasonCode", exemption?.Code, 20, given is null ? null : given + ".Code"));
    }

    private XElement? Quantity(string name, decimal quantity, InvoiceLine l, string path)
    {
        string number = Comma(Number(quantity));
        if (number.Length > 14) Issue("ARKKI-FINVOICE-LENGTH", path, $"{name} of Finvoice has at most 14 characters, and '{number}' has {number.Length}.");
        string unit = Codes.UnitText(l);
        if (unit.Length > 14) Issue("ARKKI-FINVOICE-LENGTH", path[..(path.LastIndexOf('.') + 1)] + "UnitText", $"The unit of a quantity in Finvoice has at most 14 characters, and '{unit}' has {unit.Length}.");
        return Node(name, Attribute("QuantityUnitCode", unit), Attribute("QuantityUnitCodeUN", l.Unit), number);
    }

    private XElement? Line(InvoiceLine l, int index)
    {
        string path = $"Lines[{Number(index)}]";
        if (decimal.Round(l.UnitPrice, 5) != l.UnitPrice) Issue("ARKKI-FINVOICE-PRICE", path + ".UnitPrice", $"A price in Finvoice has at most five decimals, and that of '{l.Name}' is {Number(l.UnitPrice)}. Give it for more units, with PriceQuantity.");
        decimal net = l.Net, tax = Invoice.Round(net * l.VatRate / 100);
        // The first discount is written into the row itself and the later ones after it, each with the place it has among the row's discounts and charges.
        List<(InvoiceAllowance Discount, string Path)> discounts = [.. l.Allowances.Select((a, i) => (a, $"{path}.Allowances[{Number(i)}]")).Where(d => !d.a.IsCharge)];
        return Node("InvoiceRow",
            T("ArticleIdentifier", l.SellerItemId, 70, path + ".SellerItemId"), T("ArticleName", l.Name, 100, path + ".Name"), T("ArticleDescription", l.Description, 512, path + ".Description"), T("BuyerArticleIdentifier", l.BuyerItemId, 70, path + ".BuyerItemId"),
            T("EanCode", l.StandardItemId?.Value, 35, path + ".StandardItemId.Value", 0, Attribute("SchemeID", l.StandardItemId?.Scheme)), Quantity("InvoicedQuantity", l.Quantity * _sign, l, path + ".Quantity"), Date("StartDate", l.Period?.Start), Date("EndDate", l.Period?.End),
            Node("UnitPriceAmount", Attribute("AmountCurrencyIdentifier", _invoice.Currency), Attribute("UnitPriceUnitCode", Codes.UnitText(l)), Attribute("QuantityUnitCodeUN", l.Unit), Comma(l.UnitPrice.ToString("0.00###", System.Globalization.CultureInfo.InvariantCulture))),
            l.PriceQuantity == 1 ? null : Quantity("UnitPriceBaseQuantity", l.PriceQuantity, l, path + ".PriceQuantity"),
            T("RowOrderPositionIdentifier", l.OrderLine, 35, path + ".OrderLine"), T("RowPositionIdentifier", l.Id ?? Number(index + 1), 35, path + ".Id"), Wrapped("RowFreeText", l.Note, 512, int.MaxValue, path + ".Note"),
            discounts.Take(1).SelectMany(d => RowDiscount(d.Discount, d.Path)), discounts.Skip(1).Select(d => Node("RowProgressiveDiscountDetails", RowDiscount(d.Discount, d.Path))),
            l.Allowances.Select((a, i) => a.IsCharge ? Node("RowChargeDetails", T("ReasonText", a.Reason, 70, $"{path}.Allowances[{Number(i)}].Reason"), Allowance(a, $"{path}.Allowances[{Number(i)}]")) : null),
            l.VatCategory == VatCategory.OutsideScope ? null : Percent("RowVatRatePercent", l.VatRate, path + ".VatRate"), Node("RowVatCode", Codes.Of(l.VatCategory)),
            Money("RowVatAmount", tax), Money("RowVatExcludedAmount", net), Money("RowAmount", net + tax));
    }

    private IEnumerable<XElement?> RowDiscount(InvoiceAllowance d, string path) =>
        [Percent("RowDiscountPercent", d.Percent, path + ".Percent"), Money("RowDiscountAmount", d.Amount), d.BaseAmount is { } of ? Money("RowDiscountBaseAmount", of) : null, Node("RowDiscountTypeCode", d.ReasonCode), T("RowDiscountTypeText", d.Reason, 35, path + ".Reason")];

    private XElement? Epi(DateOnly issued)
    {
        InvoiceAccount? account = _invoice.Accounts.FirstOrDefault();
        string name = (account?.Name ?? _invoice.Seller.Name).Trim();
        return Node("EpiDetails",
            Node("EpiIdentificationDetails", Date("EpiDate", issued), new XElement("EpiReference")),
            Node("EpiPartyDetails", Node("EpiBfiPartyDetails", Bic("EpiBfiIdentifier", account?.Bic, 0)) ?? new XElement("EpiBfiPartyDetails"),
                // The whole name is with the seller; here the payment message has room for 35 characters of it.
                Node("EpiBeneficiaryPartyDetails", Node("EpiNameAddressDetails", name.Length > 35 ? name[..35] : name), account is null ? null : AccountId("EpiAccountID", account))),
            Node("EpiPaymentInstructionDetails", Reference(), Money("EpiInstructedAmount", _invoice.Sums.Payable), Node("EpiCharge", new XAttribute("ChargeOption", "SHA"), "SHA"),
                Date("EpiDateOptionDate", _invoice.DueDate ?? issued), Node("EpiPaymentMeansCode", _invoice.MeansCode)));
    }

    private XElement? Reference()
    {
        if (string.IsNullOrWhiteSpace(_invoice.PaymentReference)) return null;
        string reference = Iban.Compact(_invoice.PaymentReference);
        bool rf = Iban.IsRf(reference);
        if (rf || Iban.IsFinnishReference(reference)) return Node("EpiRemittanceInfoIdentifier", new XAttribute("IdentificationSchemeName", rf ? "ISO" : "SPY"), reference);
        Issue("ARKKI-FINVOICE-REFERENCE", "PaymentReference", $"Finvoice takes a Finnish reference number or an RF reference with the right check digits, and '{_invoice.PaymentReference}' is neither.");
        return null;
    }
}
