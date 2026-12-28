using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Writes an invoice as Finvoice 3.0. The schema limits the length of every text, and a text that does not fit is told as an issue
/// rather than cut. A credit note is negative in Finvoice and positive in the model, so every amount goes through <see cref="_sign"/>.
/// </summary>
internal sealed class FinvoiceWriter
{
    private readonly Invoice _invoice;
    private readonly List<InvoiceIssue> _issues;
    private readonly int _sign;

    private FinvoiceWriter(Invoice invoice, List<InvoiceIssue> issues) => (_invoice, _issues, _sign) = (invoice, issues, invoice.Type == InvoiceType.CreditNote ? -1 : 1);

    public static XElement Write(Invoice invoice, List<InvoiceIssue> issues) => new FinvoiceWriter(invoice, issues).Root();

    private XElement Root()
    {
        Invoice v = _invoice;
        if (v.Accounts.Count == 0) Issue("ARKKI-FINVOICE-ACCOUNT", "Finvoice needs an account to pay to, also in a credit note.");
        if (v.Attachments.Any(a => a.Content is not null || a.Link is null)) Issue("ARKKI-FINVOICE-ATTACHMENT", "Finvoice has its attachments in a message of their own, so those without a link are left out of this one.", false);
        if (v.Accounts.Skip(1).Any(a => a.Bic is null)) Issue("ARKKI-FINVOICE-ACCOUNT-BIC", "Finvoice lists the seller's accounts with their BIC, so an account after the first that has none is left out.", false);
        var issued = v.IssueDate ?? default;
        return Node("Finvoice", new XAttribute("Version", "3.0"),
            Transmission(issued),
            Node("SellerPartyDetails", Party(v.Seller, "Seller")), Contact(v.Seller, "Seller"),
            Node("SellerInformationDetails", T("SellerTaxRegistrationText", v.Seller.TaxRegistration, 35), T("SellerAdditionalLegalInfo", v.Seller.LegalInformation, 512), v.Accounts.Select(Account)),
            Node("BuyerPartyDetails", Party(v.Buyer, "Buyer")), Contact(v.Buyer, "Buyer"),
            Delivery(), Node("DeliveryDetails", Date("DeliveryDate", v.DeliveryDate)),
            Details(), v.Lines.Select(Line), Epi(issued),
            // All the names come before all the addresses, so both are written for each link to keep them in pairs.
            v.Attachments.Where(a => a.Link is not null).Select(a => T("InvoiceUrlNameText", a.Description ?? a.Id, 512)), v.Attachments.Select(a => T("InvoiceUrlText", a.Link, 512)))!;
    }

    private void Issue(string rule, string message, bool error = true) => _issues.Add(new(rule, message, error));

    private XElement? T(string name, string? text, int max, int min = 0, XAttribute? first = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        if (text.Length > max || text.Length < min)
            Issue("ARKKI-FINVOICE-LENGTH", $"{name} of Finvoice has {(min > 0 ? $"{min} to" : "at most")} {max} characters, and '{(text.Length > 40 ? text[..40] + "…" : text)}' has {text.Length}.");
        return Node(name, first, text);
    }

    /// <summary>A text over several elements, broken between words.</summary>
    private IEnumerable<XElement?> Wrapped(string name, string? text, int max, int elements)
    {
        text = text?.Trim() ?? "";
        List<string> parts = [];
        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            if (parts.Count > 0 && parts[^1].Length + 1 + word.Length <= max) parts[^1] += " " + word;
            else parts.Add(word);
        if (parts.Count > elements) Issue("ARKKI-FINVOICE-LENGTH", $"{name} of Finvoice has at most {elements} times {max} characters, and '{text[..Math.Min(text.Length, 40)]}…' needs more.");
        // A text that fits is left as it was, with its line breaks.
        return text.Length <= max ? [T(name, text, max)] : parts.Select(p => T(name, p, max));
    }

    private static XElement? Date(string name, DateOnly? date) => date is { } day ? Node(name, new XAttribute("Format", "CCYYMMDD"), Compact(day)) : null;
    private static string Comma(string number) => number.Replace('.', ',');
    private XElement? Money(string name, decimal amount) => Node(name, Attribute("AmountCurrencyIdentifier", _invoice.Currency), Comma(Amount(amount * _sign)));
    private XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);

    private XElement? Percent(string name, decimal? percent)
    {
        if (percent is not { } value) return null;
        if (value is < 0 or >= 1000 || decimal.Round(value, 3) != value) Issue("ARKKI-FINVOICE-PERCENT", $"{name} of Finvoice is from 0 to 999 with at most three decimals, and it is {Number(value)}.");
        return Node(name, Comma(Number(value)));
    }

    private XElement? Transmission(DateOnly issued)
    {
        InvoiceParty from = _invoice.Seller, to = _invoice.Buyer;
        if (from is not { ElectronicAddress: { } sender, Operator: { } carrier } || to is not { ElectronicAddress: { } receiver, Operator: { } deliverer })
        {
            if ((from.ElectronicAddress ?? to.ElectronicAddress) is not null || (from.Operator ?? to.Operator) is not null)
                Issue("ARKKI-FINVOICE-ADDRESS", "Finvoice has the electronic addresses only when both the seller and the buyer have an address and an operator, so they are left out.", false);
            return null;
        }
        XElement? Address(string name, InvoiceIdentifier id) => T(name, id.Value, 35, 2, Attribute("SchemeID", id.Scheme));
        return Node("MessageTransmissionDetails",
            Node("MessageSenderDetails", Address("FromIdentifier", sender), T("FromIntermediator", carrier, 35, 2)),
            Node("MessageReceiverDetails", Address("ToIdentifier", receiver), T("ToIntermediator", deliverer, 35, 2)),
            // The time is the date of the invoice, not the clock: the same invoice is the same bytes every time.
            Node("MessageDetails", T("MessageIdentifier", _invoice.Number.PadLeft(2, '0'), 48, 2), Node("MessageTimeStamp", Iso(issued) + "T00:00:00Z"), Node("SpecificationIdentifier", "EN16931")));
    }

    private List<XElement?> Party(InvoiceParty p, string who) =>
    [
        T(who + "PartyIdentifier", p.CompanyId?.Value, 35, 0, Attribute("SchemeID", p.CompanyId?.Scheme)), T(who + "OrganisationName", p.Name, 70, 2), T(who + "OrganisationTradingName", p.TradingName, 70, 2),
        T(who + "OrganisationTaxCode", p.VatNumber, 35), Address(p.Address, who),
    ];

    private XElement? Address(InvoiceAddress a, string who)
    {
        if (string.IsNullOrWhiteSpace(a.Street) || string.IsNullOrWhiteSpace(a.Town) || string.IsNullOrWhiteSpace(a.PostCode))
        {
            Issue("ARKKI-FINVOICE-ADDRESS", $"Finvoice needs the street, the postal code and the town of an address ({who.ToLowerInvariant()}).");
            return null;
        }
        return Node(who + "PostalAddressDetails", new[] { a.Street, a.Street2, a.Street3 }.Select(s => T(who + "StreetName", s, 35, 2)), T(who + "TownName", a.Town, 35, 2),
            T(who + "PostCodeIdentifier", a.PostCode, 35, 2), T(who + "CountrySubdivision", a.Region, 35, 2), Node("CountryCode", a.Country));
    }

    private IEnumerable<XElement?> Contact(InvoiceParty p, string who) =>
        [T(who + "ContactPersonName", p.Contact.Name, 70), Node(who + "CommunicationDetails", T(who + "PhoneNumberIdentifier", p.Contact.Phone, 35), T(who + "EmailaddressIdentifier", p.Contact.Email, 70))];

    private XElement? Account(InvoiceAccount a) => a.Bic is null ? null : Node("SellerAccountDetails", AccountId("SellerAccountID", a), Bic("SellerBic", a.Bic), T("SellerAccountName", a.Name, 70));

    private XElement? Bic(string name, string? bic)
    {
        if (bic is { Length: < 8 or > 11 }) Issue("ARKKI-FINVOICE-BIC", $"A BIC has 8 or 11 characters, and '{bic}' has {bic.Length}.");
        return Node(name, new XAttribute("IdentificationSchemeName", "BIC"), bic);
    }

    private static XElement? AccountId(string name, InvoiceAccount a) => Node(name, new XAttribute("IdentificationSchemeName", Iban.IsValid(a.Number) ? "IBAN" : "BBAN"), Iban.Compact(a.Number));

    private XElement? Delivery() => _invoice.DeliveryAddress is not { } address && _invoice.DeliveryName is null ? null
        // The schema wants both, so the buyer's stands for the one that is not given; the name may go over two elements,
        // which is what a buyer's name of 70 characters needs.
        : Node("DeliveryPartyDetails", Wrapped("DeliveryOrganisationName", _invoice.DeliveryName ?? _invoice.Buyer.Name, 35, 2), Address(_invoice.DeliveryAddress ?? _invoice.Buyer.Address, "Delivery"));

    private XElement? Details()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        (string code, string text) = v.Type switch { InvoiceType.CreditNote => ("INV02", "CREDIT NOTE"), InvoiceType.SelfBilled => ("INV07", "SELFBILLING"), _ => ("INV01", "INVOICE") };
        InvoiceReference? preceding = v.PrecedingInvoices.FirstOrDefault();
        return Node("InvoiceDetails",
            Node("InvoiceTypeCode", new XAttribute("CodeListAgencyIdentifier", "SPY"), code), Node("InvoiceTypeCodeUN", Number((int)v.Type)), Node("InvoiceTypeText", text), Node("OriginCode", "Original"),
            T("InvoiceNumber", v.Number, 20, 1), Date("InvoiceDate", v.IssueDate), T("OriginalInvoiceNumber", preceding?.Number, 20, 1), Date("OriginalInvoiceDate", preceding?.IssueDate),
            v.PrecedingInvoices.Skip(1).Select(p => Node("OriginalInvoiceReference", T("InvoiceNumber", p.Number, 20, 1), Date("InvoiceDate", p.IssueDate))),
            Date("InvoicingPeriodStartDate", v.Period?.Start), Date("InvoicingPeriodEndDate", v.Period?.End),
            T("OrderIdentifier", v.OrderReference, 70), T("OrderConfirmationIdentifier", v.SalesOrderReference, 70), T("AgreementIdentifier", v.ContractReference, 70),
            T("BuyerReferenceIdentifier", v.BuyerReference, 70), T("ProjectReferenceIdentifier", v.ProjectReference, 70),
            Money("RowsTotalVatExcludedAmount", sums.Lines), Unless(sums.Allowances, "DiscountsTotalVatExcludedAmount"), Unless(sums.Charges, "ChargesTotalVatExcludedAmount"), Money("InvoiceTotalVatExcludedAmount", sums.Net),
            Money("InvoiceTotalVatAmount", sums.Vat), Money("InvoiceTotalVatIncludedAmount", sums.Gross), Unless(v.Rounding, "InvoiceTotalRoundoffAmount"), Unless(v.Prepaid, "InvoicePaidAmount"),
            T("AccountDimensionText", v.AccountingReference, 35), Node("VatPoint", Date("VatPointDate", v.TaxPointDate)),
            sums.VatBreakdown.Select(Vat), v.Notes.SelectMany(n => Wrapped("InvoiceFreeText", n, 512, int.MaxValue)),
            Node("PaymentTermsDetails", Wrapped("PaymentTermsFreeText", v.PaymentTerms, 70, 2), Date("InvoiceDueDate", v.DueDate), Node("PaymentOverDueFineDetails", Percent("PaymentOverDueFinePercent", v.LateInterestPercent))),
            v.Allowances.Where(a => !a.IsCharge).Select(a => Node("DiscountDetails", T("FreeText", a.Reason, 70), Allowance(a), Tax(a))),
            v.Allowances.Where(a => a.IsCharge).Select(a => Node("ChargeDetails", T("ReasonText", a.Reason, 70), Allowance(a), Tax(a))));
    }

    private IEnumerable<XElement?> Allowance(InvoiceAllowance a) =>
        [Node("ReasonCode", a.ReasonCode), Percent("Percent", a.Percent), Money("Amount", a.Amount), a.BaseAmount is { } of ? Money("BaseAmount", of) : null];

    private IEnumerable<XElement?> Tax(InvoiceAllowance a) => [Node("VatCategoryCode", Codes.Of(a.VatCategory)), a.VatCategory == VatCategory.OutsideScope ? null : Percent("VatRatePercent", a.VatRate)];

    private XElement? Vat(VatSubtotal vat)
    {
        VatExemption? exemption = Codes.Exemption(_invoice, vat.Category);
        return Node("VatSpecificationDetails", Money("VatBaseAmount", vat.Base), vat.Category == VatCategory.OutsideScope ? null : Percent("VatRatePercent", vat.Rate), Node("VatCode", Codes.Of(vat.Category)),
            Money("VatRateAmount", vat.Tax), Wrapped("VatFreeText", exemption?.Reason, 70, 3), T("VatExemptionReasonCode", exemption?.Code, 20));
    }

    private XElement? Quantity(string name, decimal quantity, InvoiceLine l)
    {
        string number = Comma(Number(quantity));
        if (number.Length > 14) Issue("ARKKI-FINVOICE-LENGTH", $"{name} of Finvoice has at most 14 characters, and '{number}' has {number.Length}.");
        string unit = Codes.UnitText(l);
        if (unit.Length > 14) Issue("ARKKI-FINVOICE-LENGTH", $"The unit of a quantity in Finvoice has at most 14 characters, and '{unit}' has {unit.Length}.");
        return Node(name, Attribute("QuantityUnitCode", unit), Attribute("QuantityUnitCodeUN", l.Unit), number);
    }

    private XElement? Line(InvoiceLine l, int index)
    {
        if (decimal.Round(l.UnitPrice, 5) != l.UnitPrice) Issue("ARKKI-FINVOICE-PRICE", $"A price in Finvoice has at most five decimals, and that of '{l.Name}' is {Number(l.UnitPrice)}. Give it for more units, with PriceQuantity.");
        decimal net = l.Net, tax = Invoice.Round(net * l.VatRate / 100);
        List<InvoiceAllowance> discounts = [.. l.Allowances.Where(a => !a.IsCharge)];
        return Node("InvoiceRow",
            T("ArticleIdentifier", l.SellerItemId, 70), T("ArticleName", l.Name, 100), T("ArticleDescription", l.Description, 512), T("BuyerArticleIdentifier", l.BuyerItemId, 70),
            T("EanCode", l.StandardItemId?.Value, 35, 0, Attribute("SchemeID", l.StandardItemId?.Scheme)), Quantity("InvoicedQuantity", l.Quantity * _sign, l), Date("StartDate", l.Period?.Start), Date("EndDate", l.Period?.End),
            Node("UnitPriceAmount", Attribute("AmountCurrencyIdentifier", _invoice.Currency), Attribute("UnitPriceUnitCode", Codes.UnitText(l)), Attribute("QuantityUnitCodeUN", l.Unit), Comma(l.UnitPrice.ToString("0.00###", System.Globalization.CultureInfo.InvariantCulture))),
            l.PriceQuantity == 1 ? null : Quantity("UnitPriceBaseQuantity", l.PriceQuantity, l),
            T("RowOrderPositionIdentifier", l.OrderLine, 35), T("RowPositionIdentifier", l.Id ?? Number(index + 1), 35), Wrapped("RowFreeText", l.Note, 512, int.MaxValue),
            discounts.Take(1).SelectMany(RowDiscount), discounts.Skip(1).Select(d => Node("RowProgressiveDiscountDetails", RowDiscount(d))),
            l.Allowances.Where(a => a.IsCharge).Select(a => Node("RowChargeDetails", T("ReasonText", a.Reason, 70), Allowance(a))),
            l.VatCategory == VatCategory.OutsideScope ? null : Percent("RowVatRatePercent", l.VatRate), Node("RowVatCode", Codes.Of(l.VatCategory)),
            Money("RowVatAmount", tax), Money("RowVatExcludedAmount", net), Money("RowAmount", net + tax));
    }

    private IEnumerable<XElement?> RowDiscount(InvoiceAllowance d) =>
        [Percent("RowDiscountPercent", d.Percent), Money("RowDiscountAmount", d.Amount), d.BaseAmount is { } of ? Money("RowDiscountBaseAmount", of) : null, Node("RowDiscountTypeCode", d.ReasonCode), T("RowDiscountTypeText", d.Reason, 35)];

    private XElement? Epi(DateOnly issued)
    {
        InvoiceAccount? account = _invoice.Accounts.FirstOrDefault();
        string name = (account?.Name ?? _invoice.Seller.Name).Trim();
        return Node("EpiDetails",
            Node("EpiIdentificationDetails", Date("EpiDate", issued), new XElement("EpiReference")),
            Node("EpiPartyDetails", Node("EpiBfiPartyDetails", Bic("EpiBfiIdentifier", account?.Bic)) ?? new XElement("EpiBfiPartyDetails"),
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
        Issue("ARKKI-FINVOICE-REFERENCE", $"Finvoice takes a Finnish reference number or an RF reference with the right check digits, and '{_invoice.PaymentReference}' is neither.");
        return null;
    }
}
