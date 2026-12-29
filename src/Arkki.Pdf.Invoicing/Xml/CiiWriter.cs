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
    private readonly Invoice _invoice;

    private CiiWriter(Invoice invoice) => _invoice = invoice;

    public static XElement Write(Invoice invoice, InvoiceFormat format) => new CiiWriter(invoice).Root(format);

    private XElement Root(InvoiceFormat format)
    {
        Invoice v = _invoice;
        return Node(Rsm + "CrossIndustryInvoice",
            new XAttribute(XNamespace.Xmlns + "rsm", Rsm.NamespaceName), new XAttribute(XNamespace.Xmlns + "ram", Ram.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "udt", Udt.NamespaceName), new XAttribute(XNamespace.Xmlns + "qdt", Qdt.NamespaceName),
            Node(Rsm + "ExchangedDocumentContext",
                format == InvoiceFormat.XRechnungCii ? N("BusinessProcessSpecifiedDocumentContextParameter", T("ID", Specifications.PeppolProcess)) : null,
                N("GuidelineSpecifiedDocumentContextParameter", T("ID", Specifications.Of(format)))),
            Node(Rsm + "ExchangedDocument", T("ID", v.Number), T("TypeCode", Number((int)v.Type)), Date("IssueDateTime", v.IssueDate), v.Notes.Select(n => N("IncludedNote", T("Content", n)))),
            Node(Rsm + "SupplyChainTradeTransaction",
                v.Lines.Select(Line),
                N("ApplicableHeaderTradeAgreement", T("BuyerReference", v.BuyerReference), Party("SellerTradeParty", v.Seller, true), Party("BuyerTradeParty", v.Buyer, false),
                    N("SellerOrderReferencedDocument", T("IssuerAssignedID", v.SalesOrderReference)), N("BuyerOrderReferencedDocument", T("IssuerAssignedID", v.OrderReference)),
                    N("ContractReferencedDocument", T("IssuerAssignedID", v.ContractReference)), v.Attachments.Select(Attachment),
                    // The project must have a name too, and "Project reference" is what the standard's users put there.
                    v.ProjectReference is null ? null : N("SpecifiedProcuringProject", T("ID", v.ProjectReference), T("Name", "Project reference"))),
                N("ApplicableHeaderTradeDelivery",
                    N("ShipToTradeParty", T("Name", v.DeliveryName), Address(v.DeliveryAddress)), N("ActualDeliverySupplyChainEvent", Date("OccurrenceDateTime", v.DeliveryDate))) ?? new XElement(Ram + "ApplicableHeaderTradeDelivery"),
                Settlement()))!;
    }

    private static XElement? N(string name, params ReadOnlySpan<object?> content) => Node(Ram + name, content);
    private static XElement? T(string name, string? text, XAttribute? first = null, XAttribute? second = null) => Node(Ram + name, first, second, text);
    private static XElement? Date(string name, DateOnly? date) => date is { } day ? N(name, Node(Udt + "DateTimeString", new XAttribute("format", "102"), Compact(day))) : null;
    private static XElement? Period(InvoicePeriod? period) => N("BillingSpecifiedPeriod", Date("StartDateTime", period?.Start), Date("EndDateTime", period?.End));

    private static XElement? Attachment(InvoiceAttachment a) => N("AdditionalReferencedDocument", T("IssuerAssignedID", a.Id), T("URIID", a.Link), T("TypeCode", "916"), T("Name", a.Description),
        a.Content is null ? null : T("AttachmentBinaryObject", Convert.ToBase64String(a.Content), Attribute("mimeCode", a.MediaType), Attribute("filename", a.FileName)));

    private static XElement? Party(string name, InvoiceParty p, bool seller) => N(name,
        T("Name", p.Name), seller ? T("Description", p.LegalInformation) : null,
        N("SpecifiedLegalOrganization", T("ID", p.CompanyId?.Value, Attribute("schemeID", p.CompanyId?.Scheme)), T("TradingBusinessName", p.TradingName)),
        N("DefinedTradeContact", T("PersonName", p.Contact.Name), N("TelephoneUniversalCommunication", T("CompleteNumber", p.Contact.Phone)), N("EmailURIUniversalCommunication", T("URIID", p.Contact.Email))),
        Address(p.Address),
        N("URIUniversalCommunication", T("URIID", p.ElectronicAddress?.Value, Attribute("schemeID", p.ElectronicAddress?.Scheme))),
        N("SpecifiedTaxRegistration", T("ID", p.VatNumber, new XAttribute("schemeID", "VA"))),
        seller ? N("SpecifiedTaxRegistration", T("ID", p.TaxRegistration, new XAttribute("schemeID", "FC"))) : null);

    private static XElement? Address(InvoiceAddress? a) => a is null ? null : N("PostalTradeAddress",
        T("PostcodeCode", a.PostCode), T("LineOne", a.Street), T("LineTwo", a.Street2), T("LineThree", a.Street3), T("CityName", a.Town), T("CountryID", a.Country), T("CountrySubDivisionName", a.Region));

    private XElement? Settlement()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        return N("ApplicableHeaderTradeSettlement", T("PaymentReference", Reading.Reference(v.PaymentReference)), T("InvoiceCurrencyCode", v.Currency),
            v.MeansCode is not { } means ? null : v.Accounts.DefaultIfEmpty<InvoiceAccount?>(null).Select(a => N("SpecifiedTradeSettlementPaymentMeans", T("TypeCode", means), Account(a), N("PayeeSpecifiedCreditorFinancialInstitution", T("BICID", a?.Bic)))),
            sums.VatBreakdown.Select((t, i) => Tax(t, first: i == 0)), Period(v.Period), v.Allowances.Select(a => Allowance(a, withTax: true)),
            N("SpecifiedTradePaymentTerms", Node(Ram + "Description", Terms(v.PaymentTerms)), Date("DueDateDateTime", v.DueDate)),
            N("SpecifiedTradeSettlementHeaderMonetarySummation", Money("LineTotalAmount", sums.Lines), Unless(sums.Charges, "ChargeTotalAmount"), Unless(sums.Allowances, "AllowanceTotalAmount"),
                Money("TaxBasisTotalAmount", sums.Net), T("TaxTotalAmount", Amount(sums.Vat), Attribute("currencyID", v.Currency)), Unless(v.Rounding, "RoundingAmount"),
                Money("GrandTotalAmount", sums.Gross), Unless(v.Prepaid, "TotalPrepaidAmount"), Money("DuePayableAmount", sums.Payable)),
            v.PrecedingInvoices.Select(p => N("InvoiceReferencedDocument", T("IssuerAssignedID", p.Number),
                p.IssueDate is { } day ? N("FormattedIssueDateTime", Node(Qdt + "DateTimeString", new XAttribute("format", "102"), Compact(day))) : null)),
            N("ReceivableSpecifiedTradeAccountingAccount", T("ID", v.AccountingReference)));
    }

    private static XElement? Account(InvoiceAccount? account) => account is null ? null : N("PayeePartyCreditorFinancialAccount",
        Iban.IsValid(account.Number) ? T("IBANID", Iban.Compact(account.Number)) : null, T("AccountName", account.Name), Iban.IsValid(account.Number) ? null : T("ProprietaryID", Iban.Compact(account.Number)));

    private static XElement? Money(string name, decimal amount) => T(name, Amount(amount));
    private static XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);

    /// <summary>The tax of one rate. The date the tax falls due is one for the whole invoice, and only the first tells it.</summary>
    private XElement? Tax(VatSubtotal vat, bool first)
    {
        VatExemption? exemption = Codes.Exemption(_invoice, vat.Category);
        return N("ApplicableTradeTax", Money("CalculatedAmount", vat.Tax), T("TypeCode", "VAT"), T("ExemptionReason", exemption?.Reason), Money("BasisAmount", vat.Base), T("CategoryCode", Codes.Of(vat.Category)),
            T("ExemptionReasonCode", exemption?.Code), first && _invoice.TaxPointDate is { } day ? N("TaxPointDate", Node(Udt + "DateString", new XAttribute("format", "102"), Compact(day))) : null, Rate(vat.Category, vat.Rate));
    }

    private static XElement? Rate(VatCategory category, decimal rate) => category == VatCategory.OutsideScope ? null : T("RateApplicablePercent", Number(rate));

    private static XElement? Allowance(InvoiceAllowance a, bool withTax) => N("SpecifiedTradeAllowanceCharge",
        N("ChargeIndicator", Node(Udt + "Indicator", a.IsCharge ? "true" : "false")), a.Percent is { } percent ? T("CalculationPercent", Number(percent)) : null, a.BaseAmount is { } of ? Money("BasisAmount", of) : null,
        Money("ActualAmount", a.Amount), T("ReasonCode", a.ReasonCode), T("Reason", a.Reason),
        withTax ? N("CategoryTradeTax", T("TypeCode", "VAT"), T("CategoryCode", Codes.Of(a.VatCategory)), Rate(a.VatCategory, a.VatRate)) : null);

    private XElement? Line(InvoiceLine l, int index) => N("IncludedSupplyChainTradeLineItem",
        N("AssociatedDocumentLineDocument", T("LineID", l.Id ?? Number(index + 1)), N("IncludedNote", T("Content", l.Note))),
        N("SpecifiedTradeProduct", T("GlobalID", l.StandardItemId?.Value, Attribute("schemeID", l.StandardItemId?.Scheme)), T("SellerAssignedID", l.SellerItemId), T("BuyerAssignedID", l.BuyerItemId), T("Name", l.Name), T("Description", l.Description)),
        N("SpecifiedLineTradeAgreement", N("BuyerOrderReferencedDocument", T("LineID", l.OrderLine)),
            N("NetPriceProductTradePrice", T("ChargeAmount", Number(l.UnitPrice)), l.PriceQuantity == 1 ? null : T("BasisQuantity", Number(l.PriceQuantity), Attribute("unitCode", l.Unit)))),
        N("SpecifiedLineTradeDelivery", T("BilledQuantity", Number(l.Quantity), Attribute("unitCode", l.Unit))),
        N("SpecifiedLineTradeSettlement", N("ApplicableTradeTax", T("TypeCode", "VAT"), T("CategoryCode", Codes.Of(l.VatCategory)), Rate(l.VatCategory, l.VatRate)), Period(l.Period),
            l.Allowances.Select(a => Allowance(a, withTax: false)), N("SpecifiedTradeSettlementLineMonetarySummation", Money("LineTotalAmount", l.Net))));
}
