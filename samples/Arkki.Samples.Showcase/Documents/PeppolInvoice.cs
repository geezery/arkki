using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An invoice as Peppol BIS Billing 3.0 (UBL 2.1), the message that Sweden, Norway (as EHF), Denmark and Estonia send where
/// Finland sends Finvoice. It covers what the sample invoices have: one rate of VAT, lines, and each country's way to pay.
/// </summary>
internal static class PeppolInvoice
{
    public const string FileName = "peppol-invoice.xml";

    private static readonly XNamespace Ubl = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    /// <summary>A company: <paramref name="Scheme"/> is the code list the number is from (0007 Swedish, 0192 Norwegian, 0184 Danish, 0191 Estonian).</summary>
    public sealed record Company(string Name, string Street, string PostCode, string Town, string Country, string Scheme, string Number, string? Vat, string? TaxNote = null);

    /// <summary>How it is paid: a code of UN/CEFACT 4461 (30 credit transfer, 58 SEPA, 93 Danish payment slip), what it is paid with, and the account.</summary>
    public sealed record Payment(string Code, string Reference, string Account, string? Branch = null);

    public sealed record Line(string Name, string Note, decimal Quantity, string Unit, decimal Price, decimal Net);

    public static byte[] Write(string number, DateOnly issued, DateOnly due, string currency, string buyerReference, string terms, Company seller, Company buyer, Payment payment,
        IReadOnlyList<Line> lines, decimal vatRate, decimal net, decimal vat, decimal rounding)
    {
        XElement Money(XNamespace ns, string name, decimal value) => new(ns + name, new XAttribute("currencyID", currency), value.ToString("0.00", CultureInfo.InvariantCulture));
        XElement Tax(string name) => new(Cac + name, new XElement(Cbc + "ID", "S"), new XElement(Cbc + "Percent", vatRate.ToString("0.##", CultureInfo.InvariantCulture)), Scheme("VAT"));

        var root = new XElement(Ubl + "Invoice", new XAttribute(XNamespace.Xmlns + "cac", Cac), new XAttribute(XNamespace.Xmlns + "cbc", Cbc),
            new XElement(Cbc + "CustomizationID", "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0"),
            new XElement(Cbc + "ProfileID", "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0"),
            new XElement(Cbc + "ID", number), new XElement(Cbc + "IssueDate", Date(issued)), new XElement(Cbc + "DueDate", Date(due)),
            new XElement(Cbc + "InvoiceTypeCode", "380"), new XElement(Cbc + "DocumentCurrencyCode", currency), new XElement(Cbc + "BuyerReference", buyerReference),
            Party("AccountingSupplierParty", seller), Party("AccountingCustomerParty", buyer),
            new XElement(Cac + "PaymentMeans", new XElement(Cbc + "PaymentMeansCode", payment.Code), new XElement(Cbc + "PaymentID", payment.Reference),
                new XElement(Cac + "PayeeFinancialAccount", new XElement(Cbc + "ID", payment.Account), new XElement(Cbc + "Name", seller.Name),
                    payment.Branch is null ? null : new XElement(Cac + "FinancialInstitutionBranch", new XElement(Cbc + "ID", payment.Branch)))),
            new XElement(Cac + "PaymentTerms", new XElement(Cbc + "Note", terms)),
            new XElement(Cac + "TaxTotal", Money(Cbc, "TaxAmount", vat), new XElement(Cac + "TaxSubtotal", Money(Cbc, "TaxableAmount", net), Money(Cbc, "TaxAmount", vat), Tax("TaxCategory"))),
            new XElement(Cac + "LegalMonetaryTotal", Money(Cbc, "LineExtensionAmount", net), Money(Cbc, "TaxExclusiveAmount", net), Money(Cbc, "TaxInclusiveAmount", net + vat),
                rounding == 0 ? null : Money(Cbc, "PayableRoundingAmount", rounding), Money(Cbc, "PayableAmount", net + vat + rounding)),
            lines.Select((l, i) => new XElement(Cac + "InvoiceLine", new XElement(Cbc + "ID", i + 1),
                new XElement(Cbc + "InvoicedQuantity", new XAttribute("unitCode", l.Unit), l.Quantity.ToString("0.####", CultureInfo.InvariantCulture)), Money(Cbc, "LineExtensionAmount", l.Net),
                new XElement(Cac + "Item", l.Note.Length == 0 ? null : new XElement(Cbc + "Description", l.Note), new XElement(Cbc + "Name", l.Name), Tax("ClassifiedTaxCategory")),
                new XElement(Cac + "Price", Money(Cbc, "PriceAmount", l.Price)))));

        // The same bytes on every platform: UTF-8 without a byte order mark, and line feeds alone.
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineChars = "\n" })) new XDocument(root).Save(writer);
        return buffer.ToArray();
    }

    private static XElement Party(string role, Company c) => new(Cac + role, new XElement(Cac + "Party",
        new XElement(Cbc + "EndpointID", new XAttribute("schemeID", c.Scheme), c.Number),
        new XElement(Cac + "PostalAddress", new XElement(Cbc + "StreetName", c.Street), new XElement(Cbc + "CityName", c.Town), new XElement(Cbc + "PostalZone", c.PostCode), new XElement(Cac + "Country", new XElement(Cbc + "IdentificationCode", c.Country))),
        c.Vat is null ? null : new XElement(Cac + "PartyTaxScheme", new XElement(Cbc + "CompanyID", c.Vat), Scheme("VAT")),
        c.TaxNote is null ? null : new XElement(Cac + "PartyTaxScheme", new XElement(Cbc + "CompanyID", c.TaxNote), Scheme("TAX")),
        new XElement(Cac + "PartyLegalEntity", new XElement(Cbc + "RegistrationName", c.Name), new XElement(Cbc + "CompanyID", new XAttribute("schemeID", c.Scheme), c.Number))));

    private static XElement Scheme(string id) => new(Cac + "TaxScheme", new XElement(Cbc + "ID", id));

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
