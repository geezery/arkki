using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Arkki.Samples.Finvoice;

namespace Arkki.Samples.FacturX;

/// <summary>
/// Writes an invoice as UN/CEFACT Cross Industry Invoice XML in the EN 16931 profile, the XML a Factur-X file
/// carries. It takes the sample's Finvoice model, so the same invoice can be printed, sent as Finvoice and embedded
/// as Factur-X. It covers what the sample invoice has: one seller and buyer, lines with standard-rated VAT, payment
/// by credit transfer. A real system would get this XML from its e-invoicing component and should validate it
/// against the Factur-X schema; this writer is here to show the PDF side.
/// </summary>
public static class CrossIndustryInvoiceWriter
{
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    /// <summary>The profile the XML is written to.</summary>
    public const FacturXProfile Profile = FacturXProfile.En16931;

    public static byte[] Write(FinvoiceInvoice inv)
    {
        ArgumentNullException.ThrowIfNull(inv);
        var rows = inv.Rows.Where(r => LineNet(r) is not null).ToList();

        var transaction = new XElement(Rsm + "SupplyChainTradeTransaction");
        for (int i = 0; i < rows.Count; i++) transaction.Add(Line(rows[i], i + 1, inv));

        transaction.Add(new XElement(Ram + "ApplicableHeaderTradeAgreement",
            Optional("BuyerReference", inv.BuyerReference),
            Party("SellerTradeParty", inv.Seller),
            Party("BuyerTradeParty", inv.Buyer),
            Reference("BuyerOrderReferencedDocument", inv.OrderIdentifier),
            Reference("ContractReferencedDocument", inv.AgreementIdentifier)));
        transaction.Add(new XElement(Ram + "ApplicableHeaderTradeDelivery"));

        var settlement = new XElement(Ram + "ApplicableHeaderTradeSettlement",
            Optional("PaymentReference", inv.EpiReference),
            new XElement(Ram + "InvoiceCurrencyCode", inv.Currency));
        if (inv.PaymentIban is { } iban)
        {
            // 58 is a SEPA credit transfer.
            settlement.Add(new XElement(Ram + "SpecifiedTradeSettlementPaymentMeans",
                new XElement(Ram + "TypeCode", "58"),
                new XElement(Ram + "PayeePartyCreditorFinancialAccount", new XElement(Ram + "IBANID", iban)),
                (inv.EpiBic ?? inv.SellerAccounts.FirstOrDefault()?.Bic) is { } bic
                    ? new XElement(Ram + "PayeeSpecifiedCreditorFinancialInstitution", new XElement(Ram + "BICID", bic)) : null));
        }
        foreach (FinvoiceVatSpecification vat in inv.VatSpecifications)
        {
            settlement.Add(new XElement(Ram + "ApplicableTradeTax",
                new XElement(Ram + "CalculatedAmount", Amount(vat.VatAmount)),
                new XElement(Ram + "TypeCode", "VAT"),
                new XElement(Ram + "BasisAmount", Amount(vat.BaseAmount)),
                new XElement(Ram + "CategoryCode", Category(vat.RatePercent)),
                new XElement(Ram + "RateApplicablePercent", Number(vat.RatePercent))));
        }
        settlement.Add(new XElement(Ram + "SpecifiedTradePaymentTerms",
            Optional("Description", inv.PaymentTermsText),
            inv.PaymentDueDate is { } due ? new XElement(Ram + "DueDateDateTime", Date(due)) : null));
        decimal net = inv.TotalVatExcluded ?? rows.Sum(r => LineNet(r) ?? 0);
        decimal tax = inv.TotalVat ?? inv.VatSpecifications.Sum(v => v.VatAmount);
        decimal total = inv.TotalVatIncluded ?? net + tax;
        settlement.Add(new XElement(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation",
            new XElement(Ram + "LineTotalAmount", Amount(net)),
            new XElement(Ram + "TaxBasisTotalAmount", Amount(net)),
            new XElement(Ram + "TaxTotalAmount", new XAttribute("currencyID", inv.Currency), Amount(tax)),
            new XElement(Ram + "GrandTotalAmount", Amount(total)),
            new XElement(Ram + "DuePayableAmount", Amount(inv.PaymentAmount ?? total))));
        transaction.Add(settlement);

        var root = new XElement(Rsm + "CrossIndustryInvoice",
            new XAttribute(XNamespace.Xmlns + "rsm", Rsm), new XAttribute(XNamespace.Xmlns + "ram", Ram), new XAttribute(XNamespace.Xmlns + "udt", Udt),
            new XElement(Rsm + "ExchangedDocumentContext",
                new XElement(Ram + "GuidelineSpecifiedDocumentContextParameter", new XElement(Ram + "ID", HybridInvoice.GuidelineId(Profile)))),
            new XElement(Rsm + "ExchangedDocument",
                new XElement(Ram + "ID", inv.InvoiceNumber),
                // 380 is a commercial invoice, 381 a credit note (Finvoice INV02).
                new XElement(Ram + "TypeCode", inv.InvoiceTypeCode == "INV02" ? "381" : "380"),
                new XElement(Ram + "IssueDateTime", Date(inv.InvoiceDate ?? throw new InvalidDataException("The invoice has no date."))),
                inv.FreeTexts.Select(t => new XElement(Ram + "IncludedNote", new XElement(Ram + "Content", t)))),
            transaction);

        // The same bytes on every platform: UTF-8 without a byte order mark, and line feeds alone.
        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineChars = "\n" };
        using (var writer = XmlWriter.Create(buffer, settings)) new XDocument(root).Save(writer);
        return buffer.ToArray();
    }

    private static XElement Line(FinvoiceRow row, int number, FinvoiceInvoice inv)
    {
        decimal rate = row.VatRatePercent ?? inv.VatSpecifications.FirstOrDefault()?.RatePercent ?? 0;
        return new XElement(Ram + "IncludedSupplyChainTradeLineItem",
            new XElement(Ram + "AssociatedDocumentLineDocument",
                new XElement(Ram + "LineID", number.ToString(CultureInfo.InvariantCulture)),
                row.FreeTexts.Count > 0 ? new XElement(Ram + "IncludedNote", new XElement(Ram + "Content", string.Join(" ", row.FreeTexts))) : null),
            new XElement(Ram + "SpecifiedTradeProduct",
                Optional("SellerAssignedID", row.ArticleIdentifier),
                new XElement(Ram + "Name", row.ArticleName ?? row.ArticleIdentifier ?? "-")),
            new XElement(Ram + "SpecifiedLineTradeAgreement",
                new XElement(Ram + "NetPriceProductTradePrice", new XElement(Ram + "ChargeAmount", Number(row.UnitPrice ?? LineNet(row) ?? 0)))),
            new XElement(Ram + "SpecifiedLineTradeDelivery",
                new XElement(Ram + "BilledQuantity", new XAttribute("unitCode", UnitCode(row.Unit)), Number(row.Quantity ?? 1))),
            new XElement(Ram + "SpecifiedLineTradeSettlement",
                new XElement(Ram + "ApplicableTradeTax",
                    new XElement(Ram + "TypeCode", "VAT"),
                    new XElement(Ram + "CategoryCode", Category(rate)),
                    new XElement(Ram + "RateApplicablePercent", Number(rate))),
                new XElement(Ram + "SpecifiedTradeSettlementLineMonetarySummation", new XElement(Ram + "LineTotalAmount", Amount(LineNet(row) ?? 0)))));
    }

    /// <summary>A line's amount without VAT; null for a row that is only text.</summary>
    private static decimal? LineNet(FinvoiceRow row) => row.VatExcludedAmount ?? row.Quantity * row.UnitPrice;

    private static XElement Party(string element, FinvoiceParty party) => new(Ram + element,
        new XElement(Ram + "Name", party.Name),
        party.BusinessId is { } id ? new XElement(Ram + "SpecifiedLegalOrganization", new XElement(Ram + "ID", id)) : null,
        new XElement(Ram + "PostalTradeAddress",
            Optional("PostcodeCode", party.PostCode), Optional("LineOne", party.Street), Optional("CityName", party.Town),
            new XElement(Ram + "CountryID", party.CountryCode ?? "FI")),
        party.VatNumber is { } vat ? new XElement(Ram + "SpecifiedTaxRegistration", new XElement(Ram + "ID", new XAttribute("schemeID", "VA"), vat)) : null);

    private static XElement? Optional(string element, string? value) => string.IsNullOrWhiteSpace(value) ? null : new XElement(Ram + element, value);

    private static XElement? Reference(string element, string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : new XElement(Ram + element, new XElement(Ram + "IssuerAssignedID", id));

    /// <summary>A date in format 102: CCYYMMDD.</summary>
    private static XElement Date(DateOnly date) =>
        new(Udt + "DateTimeString", new XAttribute("format", "102"), date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Number(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>The VAT category: S is the standard rate, Z a zero rate.</summary>
    private static string Category(decimal rate) => rate == 0 ? "Z" : "S";

    /// <summary>Finvoice units are free text; the XML wants the codes of UN/ECE Recommendation 20. C62 is "one".</summary>
    private static string UnitCode(string? unit) => unit?.Trim().ToLowerInvariant() switch
    {
        "h" or "t" => "HUR",
        "kg" => "KGM",
        "m" => "MTR",
        "m2" => "MTK",
        "l" => "LTR",
        "pv" or "d" => "DAY",
        _ => "C62",
    };
}
