using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>Writes an invoice as a Cross Industry Invoice of UN/CEFACT, as Factur-X, ZUGFeRD and XRechnung use it.</summary>
internal sealed class CiiWriter
{
    public const string RootNamespace = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Rsm = RootNamespace;
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";
    private static readonly XNamespace Qdt = "urn:un:unece:uncefact:data:standard:QualifiedDataType:100";
    private const string Items = "the item numbers and descriptions of the lines";
    private readonly Invoice _invoice;
    private readonly CiiProfile _profile;
    /// <summary>What the invoice has and the profile has no place for, in the order it was met.</summary>
    private readonly List<string> _left = [];

    private CiiWriter(Invoice invoice, CiiProfile profile) => (_invoice, _profile) = (invoice, profile);

    public static XElement Write(Invoice invoice, InvoiceFormat format, List<InvoiceIssue> issues)
    {
        var writer = new CiiWriter(invoice, Specifications.Profile(format));
        XElement root = writer.Root(format);
        if (writer._left.Count > 0)
            issues.Add(new("ARKKI-PROFILE", $"The profile {Specifications.ProfileName(format)} of Factur-X has no place for {string.Join(", ", writer._left)}, so the message is without {(writer._left.Count == 1 ? "it" : "them")}.", false));
        return root;
    }

    /// <summary>Content that only the profiles from <paramref name="least"/> up have. In a smaller one it is left out, and remembered.</summary>
    private T? From<T>(CiiProfile least, string what, T? content) where T : class
    {
        if (_profile >= least || content is null) return content;
        if (!_left.Contains(what)) _left.Add(what);
        return null;
    }

    private List<XElement>? From(CiiProfile least, string what, IEnumerable<XElement?> content) => From(least, what, content.OfType<XElement>().ToList() is { Count: > 0 } some ? some : null);

    private XElement Root(InvoiceFormat format)
    {
        Invoice v = _invoice;
        return Node(Rsm + "CrossIndustryInvoice",
            new XAttribute(XNamespace.Xmlns + "rsm", Rsm.NamespaceName), new XAttribute(XNamespace.Xmlns + "ram", Ram.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "udt", Udt.NamespaceName), new XAttribute(XNamespace.Xmlns + "qdt", Qdt.NamespaceName),
            Node(Rsm + "ExchangedDocumentContext",
                format == InvoiceFormat.XRechnungCii ? N("BusinessProcessSpecifiedDocumentContextParameter", T("ID", Specifications.PeppolProcess)) : null,
                N("GuidelineSpecifiedDocumentContextParameter", T("ID", Specifications.Of(format)))),
            Node(Rsm + "ExchangedDocument", T("ID", v.Number), T("TypeCode", Number((int)v.Type)), Date("IssueDateTime", v.IssueDate),
                From(CiiProfile.BasicWl, "the notes", v.Notes.Select(n => N("IncludedNote", T("Content", n))))),
            Node(Rsm + "SupplyChainTradeTransaction",
                From(CiiProfile.Basic, "the lines", v.Lines.Select(Line)),
                N("ApplicableHeaderTradeAgreement", T("BuyerReference", v.BuyerReference), Party("SellerTradeParty", v.Seller, true), Party("BuyerTradeParty", v.Buyer, false),
                    From(CiiProfile.En16931, "the number of the seller's order", N("SellerOrderReferencedDocument", T("IssuerAssignedID", v.SalesOrderReference))),
                    N("BuyerOrderReferencedDocument", T("IssuerAssignedID", v.OrderReference)),
                    From(CiiProfile.BasicWl, "the contract", N("ContractReferencedDocument", T("IssuerAssignedID", v.ContractReference))),
                    From(CiiProfile.En16931, "the attachments", v.Attachments.Select(Attachment)),
                    // The project must have a name too, and "Project reference" is what the standard's users put there.
                    From(CiiProfile.En16931, "the project", v.ProjectReference is null ? null : N("SpecifiedProcuringProject", T("ID", v.ProjectReference), T("Name", "Project reference")))),
                N("ApplicableHeaderTradeDelivery",
                    From(CiiProfile.BasicWl, "the delivery", N("ShipToTradeParty", T("Name", v.DeliveryName), Address(v.DeliveryAddress))),
                    From(CiiProfile.BasicWl, "the delivery", N("ActualDeliverySupplyChainEvent", Date("OccurrenceDateTime", v.DeliveryDate)))) ?? new XElement(Ram + "ApplicableHeaderTradeDelivery"),
                Settlement()))!;
    }

    private static XElement? N(string name, params ReadOnlySpan<object?> content) => Node(Ram + name, content);
    private static XElement? T(string name, string? text, XAttribute? first = null, XAttribute? second = null) => Node(Ram + name, first, second, text);
    private static XElement? Date(string name, DateOnly? date) => date is { } day ? N(name, Node(Udt + "DateTimeString", new XAttribute("format", "102"), Compact(day))) : null;
    private static XElement? Period(InvoicePeriod? period) => N("BillingSpecifiedPeriod", Date("StartDateTime", period?.Start), Date("EndDateTime", period?.End));

    private static XElement? Attachment(InvoiceAttachment a) => N("AdditionalReferencedDocument", T("IssuerAssignedID", a.Id), T("URIID", a.Link), T("TypeCode", "916"), T("Name", a.Description),
        a.Content is null ? null : T("AttachmentBinaryObject", Convert.ToBase64String(a.Content), Attribute("mimeCode", a.MediaType), Attribute("filename", a.FileName)));

    private XElement? Party(string name, InvoiceParty p, bool seller) => N(name,
        T("Name", p.Name), seller ? From(CiiProfile.En16931, "the seller's legal information", T("Description", p.LegalInformation)) : null,
        N("SpecifiedLegalOrganization", T("ID", p.CompanyId?.Value, Attribute("schemeID", p.CompanyId?.Scheme)), From(CiiProfile.BasicWl, "the trading names", T("TradingBusinessName", p.TradingName))),
        From(CiiProfile.En16931, "the contacts", N("DefinedTradeContact", T("PersonName", p.Contact.Name), N("TelephoneUniversalCommunication", T("CompleteNumber", p.Contact.Phone)), N("EmailURIUniversalCommunication", T("URIID", p.Contact.Email)))),
        Address(p.Address),
        From(CiiProfile.BasicWl, "the electronic addresses", N("URIUniversalCommunication", T("URIID", p.ElectronicAddress?.Value, Attribute("schemeID", p.ElectronicAddress?.Scheme)))),
        N("SpecifiedTaxRegistration", T("ID", p.VatNumber, new XAttribute("schemeID", "VA"))),
        seller ? N("SpecifiedTaxRegistration", T("ID", p.TaxRegistration, new XAttribute("schemeID", "FC"))) : null);

    /// <summary>An address. The smallest profile has the country of it and nothing else.</summary>
    private XElement? Address(InvoiceAddress? a) => a is null ? null : N("PostalTradeAddress",
        From(CiiProfile.BasicWl, "the addresses", (IEnumerable<XElement?>)[T("PostcodeCode", a.PostCode), T("LineOne", a.Street), T("LineTwo", a.Street2), T("LineThree", a.Street3), T("CityName", a.Town)]),
        T("CountryID", a.Country), From(CiiProfile.BasicWl, "the addresses", T("CountrySubDivisionName", a.Region)));

    private XElement? Settlement()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        bool whole = _profile >= CiiProfile.BasicWl;
        return N("ApplicableHeaderTradeSettlement", From(CiiProfile.BasicWl, "the payment reference", T("PaymentReference", Reading.Reference(v.PaymentReference))), T("InvoiceCurrencyCode", v.Currency),
            v.MeansCode is not { } means ? null : From(CiiProfile.BasicWl, "the way to pay", v.Accounts.DefaultIfEmpty<InvoiceAccount?>(null).Select(a => N("SpecifiedTradeSettlementPaymentMeans", T("TypeCode", means), Account(a),
                From(CiiProfile.En16931, "the BIC of the bank", N("PayeeSpecifiedCreditorFinancialInstitution", T("BICID", a?.Bic)))))),
            From(CiiProfile.BasicWl, "the breakdown of the tax", sums.VatBreakdown.Select((t, i) => Tax(t, first: i == 0))), From(CiiProfile.BasicWl, "the period", Period(v.Period)),
            From(CiiProfile.BasicWl, "the discounts and charges", v.Allowances.Select(a => Allowance(a, withTax: true))),
            From(CiiProfile.BasicWl, "the terms of payment and the due date", N("SpecifiedTradePaymentTerms", Node(Ram + "Description", Terms(v.PaymentTerms)), Date("DueDateDateTime", v.DueDate),
                // Only the largest profile has the interest on late payment as a number; in the others it is in the words of the terms.
                _profile == CiiProfile.Extended && v.LateInterestPercent is { } interest ? N("ApplicableTradePaymentPenaltyTerms", T("CalculationPercent", Number(interest))) : null)),
            N("SpecifiedTradeSettlementHeaderMonetarySummation", whole ? Money("LineTotalAmount", sums.Lines) : null, whole ? Unless(sums.Charges, "ChargeTotalAmount") : null, whole ? Unless(sums.Allowances, "AllowanceTotalAmount") : null,
                Money("TaxBasisTotalAmount", sums.Net), T("TaxTotalAmount", Amount(sums.Vat), Attribute("currencyID", v.Currency)), _profile >= CiiProfile.En16931 ? Unless(v.Rounding, "RoundingAmount") : null,
                Money("GrandTotalAmount", sums.Gross), From(CiiProfile.BasicWl, "what is paid already", Unless(v.Prepaid, "TotalPrepaidAmount")), Money("DuePayableAmount", sums.Payable)),
            From(CiiProfile.BasicWl, "the earlier invoices", v.PrecedingInvoices.Select(p => N("InvoiceReferencedDocument", T("IssuerAssignedID", p.Number),
                p.IssueDate is { } day ? N("FormattedIssueDateTime", Node(Qdt + "DateTimeString", new XAttribute("format", "102"), Compact(day))) : null))),
            From(CiiProfile.BasicWl, "the accounting reference", N("ReceivableSpecifiedTradeAccountingAccount", T("ID", v.AccountingReference))));
    }

    private XElement? Account(InvoiceAccount? account) => account is null ? null : N("PayeePartyCreditorFinancialAccount",
        Iban.IsValid(account.Number) ? T("IBANID", Iban.Compact(account.Number)) : null, From(CiiProfile.En16931, "the holder of the account", T("AccountName", account.Name)),
        Iban.IsValid(account.Number) ? null : T("ProprietaryID", Iban.Compact(account.Number)));

    private static XElement? Money(string name, decimal amount) => T(name, Amount(amount));
    private static XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);

    /// <summary>The tax of one rate. The date the tax falls due is one for the whole invoice, and only the first tells it.</summary>
    private XElement? Tax(VatSubtotal vat, bool first)
    {
        VatExemption? exemption = Codes.Exemption(_invoice, vat.Category);
        return N("ApplicableTradeTax", Money("CalculatedAmount", vat.Tax), T("TypeCode", "VAT"), T("ExemptionReason", exemption?.Reason), Money("BasisAmount", vat.Base), T("CategoryCode", Codes.Of(vat.Category)),
            T("ExemptionReasonCode", exemption?.Code),
            first && _invoice.TaxPointDate is { } day ? From(CiiProfile.En16931, "the date the tax falls due", N("TaxPointDate", Node(Udt + "DateString", new XAttribute("format", "102"), Compact(day)))) : null, Rate(vat.Category, vat.Rate));
    }

    private static XElement? Rate(VatCategory category, decimal rate) => category == VatCategory.OutsideScope ? null : T("RateApplicablePercent", Number(rate));

    private XElement? Allowance(InvoiceAllowance a, bool withTax) => N("SpecifiedTradeAllowanceCharge",
        N("ChargeIndicator", Node(Udt + "Indicator", a.IsCharge ? "true" : "false")), a.Percent is { } percent ? T("CalculationPercent", Number(percent)) : null, a.BaseAmount is { } of ? Money("BasisAmount", of) : null,
        Money("ActualAmount", a.Amount), T("ReasonCode", a.ReasonCode), T("Reason", a.Reason),
        withTax ? N("CategoryTradeTax", Kind(a.VatCategory, a.VatRate)) : null);

    /// <summary>
    /// The kind of tax of a line or of a discount. The largest profile adds up the breakdown of the tax by the reason for an
    /// exemption too, so there each line says the reason that its row of the breakdown says.
    /// </summary>
    private IEnumerable<XElement?> Kind(VatCategory category, decimal rate)
    {
        VatExemption? exemption = _profile == CiiProfile.Extended ? Codes.Exemption(_invoice, category) : null;
        return [T("TypeCode", "VAT"), T("ExemptionReason", exemption?.Reason), T("CategoryCode", Codes.Of(category)), T("ExemptionReasonCode", exemption?.Code), Rate(category, rate)];
    }

    private XElement? Line(InvoiceLine l, int index) => N("IncludedSupplyChainTradeLineItem",
        N("AssociatedDocumentLineDocument", T("LineID", l.Id ?? Number(index + 1)), N("IncludedNote", T("Content", l.Note))),
        N("SpecifiedTradeProduct", T("GlobalID", l.StandardItemId?.Value, Attribute("schemeID", l.StandardItemId?.Scheme)), From(CiiProfile.En16931, Items, T("SellerAssignedID", l.SellerItemId)),
            From(CiiProfile.En16931, Items, T("BuyerAssignedID", l.BuyerItemId)), T("Name", l.Name), From(CiiProfile.En16931, Items, T("Description", l.Description))),
        N("SpecifiedLineTradeAgreement", From(CiiProfile.En16931, "the lines of the order", N("BuyerOrderReferencedDocument", T("LineID", l.OrderLine))),
            N("NetPriceProductTradePrice", T("ChargeAmount", Number(l.UnitPrice)), l.PriceQuantity == 1 ? null : T("BasisQuantity", Number(l.PriceQuantity), Attribute("unitCode", l.Unit)))),
        N("SpecifiedLineTradeDelivery", T("BilledQuantity", Number(l.Quantity), Attribute("unitCode", l.Unit))),
        N("SpecifiedLineTradeSettlement", N("ApplicableTradeTax", Kind(l.VatCategory, l.VatRate)), Period(l.Period),
            l.Allowances.Select(a => Allowance(a, withTax: false)), N("SpecifiedTradeSettlementLineMonetarySummation", Money("LineTotalAmount", l.Net))));
}
