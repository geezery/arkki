using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>Writes an invoice in UBL 2.1, as Peppol BIS Billing and XRechnung use it. The order of the elements is the schema's.</summary>
internal sealed class UblWriter
{
    public const string InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2", CreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    /// <summary>The type code of an attachment that is really the number of the project: a credit note has no element for that.</summary>
    public const string ProjectCode = "50";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private readonly Invoice _invoice;
    private readonly bool _credit;

    private UblWriter(Invoice invoice) => (_invoice, _credit) = (invoice, invoice.Type == InvoiceType.CreditNote);

    public static XElement Write(Invoice invoice, InvoiceFormat format) => new UblWriter(invoice).Root(Specifications.Of(format));

    private XElement Root(string specification)
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        XNamespace root = _credit ? CreditNoteNamespace : InvoiceNamespace;
        string typeCode = ((int)v.Type).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Node(root + (_credit ? "CreditNote" : "Invoice"),
            new XAttribute(XNamespace.Xmlns + "cac", Cac.NamespaceName), new XAttribute(XNamespace.Xmlns + "cbc", Cbc.NamespaceName),
            B("CustomizationID", specification), B("ProfileID", Specifications.PeppolProcess), B("ID", v.Number), Date("IssueDate", v.IssueDate),
            _credit ? null : Date("DueDate", v.DueDate),
            _credit ? Date("TaxPointDate", v.TaxPointDate) : B("InvoiceTypeCode", typeCode),
            _credit ? B("CreditNoteTypeCode", typeCode) : null,
            v.Notes.Select(n => B("Note", n)),
            _credit ? null : Date("TaxPointDate", v.TaxPointDate),
            B("DocumentCurrencyCode", v.Currency), B("AccountingCost", v.AccountingReference), B("BuyerReference", v.BuyerReference), Period(v.Period),
            // The schema wants the buyer's number whenever the seller's is there; Peppol's word for a missing one is NA.
            A("OrderReference", B("ID", v.OrderReference ?? (v.SalesOrderReference is null ? null : "NA")), B("SalesOrderID", v.SalesOrderReference)),
            v.PrecedingInvoices.Select(p => A("BillingReference", A("InvoiceDocumentReference", B("ID", p.Number), Date("IssueDate", p.IssueDate)))),
            A("ContractDocumentReference", B("ID", v.ContractReference)),
            v.Attachments.Select(Attachment),
            _credit ? v.ProjectReference is null ? null : A("AdditionalDocumentReference", B("ID", v.ProjectReference), B("DocumentTypeCode", ProjectCode)) : A("ProjectReference", B("ID", v.ProjectReference)),
            A("AccountingSupplierParty", Party(v.Seller, seller: true)), A("AccountingCustomerParty", Party(v.Buyer, seller: false)),
            A("Delivery", Date("ActualDeliveryDate", v.DeliveryDate), A("DeliveryLocation", Address("Address", v.DeliveryAddress)), A("DeliveryParty", A("PartyName", B("Name", v.DeliveryName)))),
            Payment(), A("PaymentTerms", Node(Cbc + "Note", Terms(v.PaymentTerms))),
            v.Allowances.Select(a => Allowance(a, withTax: true)),
            A("TaxTotal", Money("TaxAmount", sums.Vat), sums.VatBreakdown.Select(Subtotal)),
            A("LegalMonetaryTotal", Money("LineExtensionAmount", sums.Lines), Money("TaxExclusiveAmount", sums.Net), Money("TaxInclusiveAmount", sums.Gross),
                Unless(sums.Allowances, "AllowanceTotalAmount"), Unless(sums.Charges, "ChargeTotalAmount"), Unless(v.Prepaid, "PrepaidAmount"), Unless(v.Rounding, "PayableRoundingAmount"), Money("PayableAmount", sums.Payable)),
            v.Lines.Select(Line))!;
    }

    /// <summary>
    /// The code of the way to pay as the message has it, or null when it says nothing of payment. The due date of a credit note and
    /// the reference are inside the element, which cannot be without a code: 1 says that the way to pay is not told.
    /// </summary>
    public static string? Means(Invoice v) =>
        v.MeansCode ?? (v.Type == InvoiceType.CreditNote && v.DueDate is not null || !string.IsNullOrWhiteSpace(v.PaymentReference) ? "1" : null);

    private static XElement? A(string name, params ReadOnlySpan<object?> content) => Node(Cac + name, content);
    private static XElement? B(string name, string? text, XAttribute? first = null, XAttribute? second = null) => Node(Cbc + name, first, second, text);
    private static XElement? Date(string name, DateOnly? date) => date is { } day ? B(name, Iso(day)) : null;
    private XElement? Money(string name, decimal amount) => B(name, Amount(amount), Attribute("currencyID", _invoice.Currency));
    private XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);
    private static XElement? Period(InvoicePeriod? period) => A("InvoicePeriod", Date("StartDate", period?.Start), Date("EndDate", period?.End));

    private static XElement? Attachment(InvoiceAttachment a) => A("AdditionalDocumentReference", B("ID", a.Id), B("DocumentDescription", a.Description),
        A("Attachment",
            a.Content is null ? null : B("EmbeddedDocumentBinaryObject", Convert.ToBase64String(a.Content), Attribute("mimeCode", a.MediaType), Attribute("filename", a.FileName)),
            A("ExternalReference", B("URI", a.Link))));

    private static XElement? Party(InvoiceParty p, bool seller) => A("Party",
        B("EndpointID", p.ElectronicAddress?.Value, Attribute("schemeID", p.ElectronicAddress?.Scheme)),
        A("PartyName", B("Name", p.TradingName)),
        Address("PostalAddress", p.Address),
        A("PartyTaxScheme", TaxScheme(p.VatNumber, "VAT")),
        seller ? A("PartyTaxScheme", TaxScheme(p.TaxRegistration, "TAX")) : null,
        A("PartyLegalEntity", B("RegistrationName", p.Name), B("CompanyID", p.CompanyId?.Value, Attribute("schemeID", p.CompanyId?.Scheme)), seller ? B("CompanyLegalForm", p.LegalInformation) : null),
        A("Contact", B("Name", p.Contact.Name), B("Telephone", p.Contact.Phone), B("ElectronicMail", p.Contact.Email)));

    private static IEnumerable<XElement?> TaxScheme(string? number, string scheme) =>
        string.IsNullOrWhiteSpace(number) ? [] : [B("CompanyID", number), A("TaxScheme", B("ID", scheme))];

    private static XElement? Address(string name, InvoiceAddress? a) => a is null ? null : A(name,
        B("StreetName", a.Street), B("AdditionalStreetName", a.Street2), B("CityName", a.Town), B("PostalZone", a.PostCode), B("CountrySubentity", a.Region),
        A("AddressLine", B("Line", a.Street3)), A("Country", B("IdentificationCode", a.Country)));

    private IEnumerable<XElement?> Payment()
    {
        // A credit note has its due date here, and the element cannot be without a code: 1 says that the way to pay is not told.
        XElement? due = _credit ? Date("PaymentDueDate", _invoice.DueDate) : null;
        string? code = Means(_invoice);
        if (code is null) yield break;
        foreach (InvoiceAccount? account in _invoice.Accounts.DefaultIfEmpty<InvoiceAccount?>(null))
        {
            yield return A("PaymentMeans", B("PaymentMeansCode", code), due, B("PaymentID", Reading.Reference(_invoice.PaymentReference)),
                account is null ? null : A("PayeeFinancialAccount", B("ID", Iban.Compact(account.Number)), B("Name", account.Name), A("FinancialInstitutionBranch", B("ID", account.Bic))));
            due = null; // told once, however many accounts there are
        }
    }

    private XElement? Allowance(InvoiceAllowance a, bool withTax) => A("AllowanceCharge",
        B("ChargeIndicator", a.IsCharge ? "true" : "false"), B("AllowanceChargeReasonCode", a.ReasonCode), B("AllowanceChargeReason", a.Reason),
        a.Percent is { } percent ? B("MultiplierFactorNumeric", Number(percent)) : null, Money("Amount", a.Amount), a.BaseAmount is { } of ? Money("BaseAmount", of) : null,
        withTax ? Category("TaxCategory", a.VatCategory, a.VatRate) : null);

    private XElement? Subtotal(VatSubtotal vat) => A("TaxSubtotal", Money("TaxableAmount", vat.Base), Money("TaxAmount", vat.Tax),
        Category("TaxCategory", vat.Category, vat.Rate, Codes.Exemption(_invoice, vat.Category)));

    private static XElement? Category(string name, VatCategory category, decimal rate, VatExemption? exemption = null) => A(name,
        B("ID", Codes.Of(category)), category == VatCategory.OutsideScope ? null : B("Percent", Number(rate)),
        B("TaxExemptionReasonCode", exemption?.Code), B("TaxExemptionReason", exemption?.Reason), A("TaxScheme", B("ID", "VAT")));

    private XElement? Line(InvoiceLine l, int index) => A(_credit ? "CreditNoteLine" : "InvoiceLine",
        B("ID", l.Id ?? Number(index + 1)), B("Note", l.Note), B(_credit ? "CreditedQuantity" : "InvoicedQuantity", Number(l.Quantity), Attribute("unitCode", l.Unit)),
        Money("LineExtensionAmount", l.Net), Period(l.Period), A("OrderLineReference", B("LineID", l.OrderLine)),
        l.Allowances.Select(a => Allowance(a, withTax: false)),
        A("Item", B("Description", l.Description), B("Name", l.Name),
            A("BuyersItemIdentification", B("ID", l.BuyerItemId)), A("SellersItemIdentification", B("ID", l.SellerItemId)),
            A("StandardItemIdentification", B("ID", l.StandardItemId?.Value, Attribute("schemeID", l.StandardItemId?.Scheme))),
            Category("ClassifiedTaxCategory", l.VatCategory, l.VatRate)),
        A("Price", B("PriceAmount", Number(l.UnitPrice), Attribute("currencyID", _invoice.Currency)),
            l.PriceQuantity == 1 ? null : B("BaseQuantity", Number(l.PriceQuantity), Attribute("unitCode", l.Unit))));
}
