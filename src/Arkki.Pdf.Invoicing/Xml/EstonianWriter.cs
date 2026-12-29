using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using static Arkki.Pdf.Invoicing.XmlOut;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Writes an invoice as the Estonian e-invoice (e-arve, EVS 923) of version 1.2 with the extensions of EN 16931, which the schema
/// calls 1.2.EN: the Estonian elements as Estonian programs write them, and inside the extensions what EN 16931 has and they have
/// not. A reader that knows only the Estonian elements passes the extensions by. The schema limits the length of every text, and a
/// text that does not fit is told as an issue rather than cut. A credit invoice is negative here, as Estonian programs make it,
/// and positive in the model, so every amount goes through <see cref="_sign"/>.
/// </summary>
internal sealed class EstonianWriter
{
    private readonly Invoice _invoice;
    private readonly List<InvoiceIssue> _issues;
    private readonly int _sign;
    private readonly bool _credit;

    private EstonianWriter(Invoice invoice, List<InvoiceIssue> issues) =>
        (_invoice, _issues, _credit, _sign) = (invoice, issues, invoice.Type == InvoiceType.CreditNote, invoice.Type == InvoiceType.CreditNote ? -1 : 1);

    public static XElement Write(Invoice invoice, List<InvoiceIssue> issues) => new EstonianWriter(invoice, issues).Root();

    /// <summary>A reference number as Estonian banks read it: digits only, twenty at the most.</summary>
    public static string? Digits(string? reference) => reference is not null && Iban.Compact(reference) is { Length: > 0 and <= 20 } digits && digits.All(char.IsAsciiDigit) ? digits : null;

    private XElement Root()
    {
        Invoice v = _invoice;
        if (string.IsNullOrWhiteSpace(v.Seller.CompanyId?.Value)) Issue("ARKKI-ESTONIAN-SELLER", "The Estonian e-invoice needs the registry code of the seller, as its company number.");
        if (v.Accounts.Count == 0) Issue("ARKKI-ESTONIAN-ACCOUNT", "The Estonian e-invoice needs an account to pay to, also in a credit invoice.");
        if (Pays && v.DueDate is null) Issue("ARKKI-ESTONIAN-DUE", "The Estonian e-invoice needs the due date of an invoice that is to be paid.");
        // Operators find the receiver by this code, and some refuse an invoice that has none.
        if (string.IsNullOrWhiteSpace(v.Buyer.CompanyId?.Value)) Issue("ARKKI-ESTONIAN-BUYER", "The Estonian e-invoice is carried to the buyer by its registry code, or a person's personal code, as its company number. Without it an operator may refuse the invoice.", false);
        return Node("E_Invoice",
            // The date of the file is the date of the invoice, not the clock: the same invoice is the same bytes every time.
            // The version is 1.2 also with the extensions: that is what the standard's own examples say, and what operators expect.
            Node("Header", Date("Date", v.IssueDate), Node("FileId", FileId(v.Number.Trim())), Node("Version", "1.2")),
            Node("Invoice", Attribute("invoiceId", v.Number, 100), Attribute("regNumber", v.Buyer.CompanyId?.Value, 15), Attribute("sellerRegnumber", v.Seller.CompanyId?.Value, 15),
                Node("InvoiceParties", Party("SellerParty", v.Seller, seller: true), Party("BuyerParty", v.Buyer, seller: false), Delivery()),
                Information(), SumGroup(), Node("InvoiceItem", Node("InvoiceItemGroup", v.Lines.Select(Line))),
                v.MeansCode is null ? null : Extension("AdditionalInformation", "PaymentInfoEN", "Payment",
                    Node("PaymentInfoEN", Node("PaymentMethodCode", v.MeansCode), T("PaymentAccountName", v.Accounts.FirstOrDefault()?.Name, 500))),
                Payment()),
            Node("Footer", Node("TotalNumberInvoices", "1"), Node("TotalAmount", Amount(Pays ? v.Sums.Payable : 0))))!;
    }

    /// <summary>True when the receiver is to pay something. A credit invoice is never paid by the one who gets it.</summary>
    private bool Pays => !_credit && _invoice.Sums.Payable > 0;

    /// <summary>Tells a thing once, though the account that is paid to is written in two places.</summary>
    private void Issue(string rule, string message, bool error = true)
    {
        if (!_issues.Exists(i => i.Rule == rule && i.Message == message)) _issues.Add(new(rule, message, error));
    }

    /// <summary>
    /// What tells one file of a sender from another, in twenty characters: the number of the invoice, and of a longer number a
    /// digest, which is the same every time and as much its own as the number is.
    /// </summary>
    private static string FileId(string number) => number.Length <= 20 ? number : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(number)), 0, 10);

    /// <summary>An attribute the schema wants there also when it is empty, checked for its length as the texts are.</summary>
    private XAttribute Attribute(string name, string? text, int max)
    {
        text = text?.Trim() ?? "";
        if (text.Length > max) Issue("ARKKI-ESTONIAN-LENGTH", $"{name} of the Estonian e-invoice has at most {max} characters, and '{(text.Length > 40 ? text[..40] + "…" : text)}' has {text.Length}.");
        return new XAttribute(name, text);
    }

    private XElement? T(string name, string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        if (text.Length > max) Issue("ARKKI-ESTONIAN-LENGTH", $"{name} of the Estonian e-invoice has at most {max} characters, and '{(text.Length > 40 ? text[..40] + "…" : text)}' has {text.Length}.");
        return Node(name, text);
    }

    private static XElement? Date(string name, DateOnly? date) => date is { } day ? Node(name, Iso(day)) : null;
    private XElement? Money(string name, decimal amount) => Node(name, Amount(amount * _sign));
    private XElement? Unless(decimal amount, string name) => amount == 0 ? null : Money(name, amount);

    /// <summary>A number the schema gives a fixed count of decimals: two for a rate, four for a quantity or a price.</summary>
    private XElement? Figure(string name, decimal? value, int decimals, string of)
    {
        if (value is not { } number) return null;
        if (decimal.Round(number, decimals) != number) Issue("ARKKI-ESTONIAN-DECIMALS", $"{name} of the Estonian e-invoice has at most {decimals} decimals, and that of {of} is {Number(number)}.");
        return Node(name, Number(number));
    }

    /// <summary>What EN 16931 has and the Estonian e-invoice has not, in the place the format keeps for additions: a block with its name and a word on what it is.</summary>
    private static XElement? Extension(string element, string id, string what, XElement? content) => content is null ? null
        : new XElement(element, new XAttribute("extensionId", id), new XElement("InformationContent", what + " of EN 16931"), new XElement("CustomContent", content));

    private XElement? Party(string name, InvoiceParty p, bool seller) => Node(name,
        T("Name", p.Name, 100), T("RegNumber", p.CompanyId?.Value, 15), T("VATRegNumber", p.VatNumber, 15),
        Node("ContactData", T("ContactName", p.Contact.Name, 100), T("PhoneNumber", p.Contact.Phone, 100), Email(p.Contact.Email), Address(p.Address, seller ? "seller" : "buyer")),
        seller ? _invoice.Accounts.Select(Account) : null,
        Extension("Extension", "PartyEN", "Party", Node("PartyEN", T("TradingName", p.TradingName, 500), seller ? T("AdditionalLegalInfo", p.LegalInformation, 500) : null,
            // The registry code again with the list it is from, which the element above has no place for.
            p.CompanyId is { Scheme: { } list, Value: var number } ? Node("PartyId", new XAttribute("schemeId", list), number) : null,
            Node("PartyElectronicAddress", XmlOut.Attribute("schemeId", p.ElectronicAddress?.Scheme), p.ElectronicAddress?.Value), seller ? Node("TaxRegId", p.TaxRegistration) : null)));

    private XElement? Email(string? address)
    {
        if (address?.Trim() is { Length: > 0 } text && (text.IndexOf('@') is <= 0 || text.EndsWith('@')))
            Issue("ARKKI-ESTONIAN-EMAIL", $"An email address of the Estonian e-invoice has an @ with something on both sides, and '{text}' has not.");
        return Node("E-mailAddress", address);
    }

    private XElement? Address(InvoiceAddress a, string who, bool whole = true)
    {
        if (whole && (string.IsNullOrWhiteSpace(a.Street) || string.IsNullOrWhiteSpace(a.Town)))
        {
            Issue("ARKKI-ESTONIAN-ADDRESS", $"The Estonian e-invoice needs the street and the town of an address ({who}).");
            return null;
        }
        // The schema wants the street and the town there; of a delivery only the country may be known, and then they are empty.
        return new XElement("MailAddress", T("PostalAddress1", a.Street, 100) ?? new XElement("PostalAddress1"), T("PostalAddress2", a.Street2, 100), T("City", a.Town, 100) ?? new XElement("City"), T("PostalCode", a.PostCode, 10),
            Extension("Extension", "MailAddressEN", "Address", Node("MailAddressEN", T("PostalAddress3", a.Street3, 500), T("CountrySubDivision", a.Region, 500), Node("CountryCode", a.Country))));
    }

    private XElement? Account(InvoiceAccount a) => Node("AccountInfo", Node("AccountNumber", AccountNumber(a)), Iban.IsValid(a.Number) ? Node("IBAN", Iban.Compact(a.Number)) : null, T("BIC", a.Bic, 11));

    private string AccountNumber(InvoiceAccount a)
    {
        string number = Iban.Compact(a.Number);
        if (number.Length > 35 || !number.All(c => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c)))
            Issue("ARKKI-ESTONIAN-ACCOUNT-NUMBER", $"An account of the Estonian e-invoice has at most 35 letters and digits, and '{a.Number}' is not so.");
        return number;
    }

    private XElement? Delivery() => _invoice.DeliveryAddress is null && _invoice.DeliveryName is null ? null
        : Node("DeliveryParty", T("Name", _invoice.DeliveryName ?? _invoice.Buyer.Name, 100), _invoice.DeliveryAddress is { } to ? new XElement("ContactData", Address(to, "delivery", whole: false)) : null);

    private XElement Information()
    {
        Invoice v = _invoice;
        string? source = _credit && v.PrecedingInvoices.FirstOrDefault()?.Number.Trim() is { Length: > 0 and <= 20 } number ? number : null;
        return new XElement("InvoiceInformation", new XElement("Type", new XAttribute("type", _credit ? "CRE" : "DEB"), Node("SourceInvoice", source)),
            T("ContractNumber", v.ContractReference, 100), new XElement("DocumentName", _credit ? "Kreeditarve" : "Arve"), T("InvoiceNumber", v.Number, 100), T("InvoiceContentCode", v.BuyerReference, 20),
            Node("PaymentReferenceNumber", Digits(v.PaymentReference)), Date("InvoiceDate", v.IssueDate), Date("DueDate", v.DueDate), T("PaymentTerm", v.PaymentTerms, 100),
            Node("Period", Date("StartDate", v.Period?.Start), Date("EndDate", v.Period?.End)),
            Extension("Extension", "InvoiceInformationEN", "Invoice", Node("InvoiceInformationEN", Node("InvoiceTypeCode", Number((int)v.Type)), Node("VATPointDate", Date("VATPointDate", v.TaxPointDate)),
                Node("ProjectRef", v.ProjectReference), Node("PurchaseOrderRef", v.OrderReference), Node("SalesOrderRef", v.SalesOrderReference), Date("ActualDeliveryDate", v.DeliveryDate),
                v.PrecedingInvoices.Select(p => Node("PrecedingInvoice", Node("Number", p.Number), Date("Date", p.IssueDate))),
                v.Attachments.Select(a => Node("AdditionalDocument", Node("Number", a.Id), T("Name", a.Description, 100), Node("URL", a.Link),
                    a.Content is null ? null : Node("File", T("Filename", a.FileName, 100), T("FileMimeCode", a.MediaType, 100), Node("BinaryObject", Convert.ToBase64String(a.Content))))),
                Node("ProcessControl", Node("SpecificationId", Specifications.En16931)),
                v.Notes.Select(n => Node("InvoiceNote", T("Note", n, 500))))));
    }

    private XElement? SumGroup()
    {
        Invoice v = _invoice;
        InvoiceTotals sums = v.Sums;
        return Node("InvoiceSumGroup", Money("InvoiceSum", sums.Lines), v.Allowances.Select(Addition), Unless(v.Rounding, "Rounding"),
            sums.VatBreakdown.Select(t => Vat(t.Category, t.Rate, t.Base, t.Tax, Codes.Exemption(v, t.Category))), Money("TotalVATSum", sums.Vat), Money("TotalSum", sums.Gross),
            // A credit invoice has nothing to pay; the law of Estonia does not know an amount to pay below zero.
            Node("TotalToPay", Amount(_credit ? 0 : sums.Payable)), Node("Currency", v.Currency),
            Node("Accounting", Node("JournalEntry", T("GeneralLedger", v.AccountingReference, 20))),
            v.Allowances.Select(a => Extension("Extension", "AdditionEN", "Discount or charge", AdditionEn(a, withTax: true))),
            Extension("Extension", "InvoiceSumGroupEN", "Sums", Node("InvoiceSumGroupEN", Unless(v.Prepaid, "PrepaidAmount"), Unless(sums.Allowances, "AllowanceSum"), Unless(sums.Charges, "ChargeSum"),
                Money("InvoiceTotalSumWithoutVAT", sums.Net))));
    }

    /// <summary>
    /// A discount or a charge as Estonian programs write it: what it is for, and what it does to the sum, so that a discount is
    /// below zero. The extension beside it has the same as EN 16931 says it, where the code tells a discount from a charge.
    /// </summary>
    private XElement? Addition(InvoiceAllowance a) => Node("Addition", new XAttribute("addCode", a.IsCharge ? "CHR" : "DSC"),
        T("AddContent", string.IsNullOrWhiteSpace(a.Reason) ? a.ReasonCode ?? (a.IsCharge ? "Lisatasu" : "Allahindlus") : a.Reason, 100),
        Figure("AddRate", a.IsCharge ? a.Percent : -a.Percent, 2, "a discount or charge"), Money("AddSum", a.Signed));

    /// <summary>The same with what EN 16931 adds: the code of the reason, what the percentage is of, and the tax.</summary>
    private XElement? AdditionEn(InvoiceAllowance a, bool withTax) => Node("AdditionEN", new XAttribute("addCode", a.IsCharge ? "CHR" : "DSC"),
        T("AddContent", a.Reason, 500), Node("AddContentCode", a.ReasonCode), a.BaseAmount is { } of ? Money("AddBaseSum", of) : null, Figure("AddRate", a.Percent, 2, "a discount or charge"), Money("AddSum", a.Amount),
        withTax ? Vat(a.VatCategory, a.VatRate, null, Invoice.Round(a.Amount * a.VatRate / 100), null) : null);

    private XElement? Vat(VatCategory category, decimal rate, decimal? before, decimal tax, VatExemption? exemption) => Node("VAT",
        new XAttribute("vatId", category switch { VatCategory.OutsideScope => "NOTTAX", VatCategory.Standard or VatCategory.ZeroRated or VatCategory.CanaryIslands or VatCategory.CeutaMelilla => "TAX", _ => "TAXEX" }),
        before is { } amount ? Money("SumBeforeVAT", amount) : null, Figure("VATRate", rate, 2, "the tax"), Money("VATSum", tax),
        Extension("Reference", "VATEN", "Tax", Node("VATEN", Node("CategoryCode", Codes.Of(category)), Node("ExemptionReasonCode", exemption?.Code), T("ExemptionReasonText", exemption?.Reason, 500))));

    private XElement? Line(InvoiceLine l, int index)
    {
        decimal net = l.Net, tax = Invoice.Round(net * l.VatRate / 100);
        string where = $"'{l.Name}'";
        return Node("ItemEntry", T("RowNo", l.Id ?? Number(index + 1), 100), T("SellerProductId", l.SellerItemId, 20), T("BuyerProductId", l.BuyerItemId, 20), T("Description", l.Name, 500),
            l.StandardItemId is { Scheme: "0160" } gtin ? T("EAN", gtin.Value, 100) : null,
            Extension("ItemReserve", "ItemEntryEN", "Line", Node("ItemEntryEN", T("InfoText", l.Note, 500), T("ItemDetailedDescription", l.Description, 500),
                l.StandardItemId is { } item ? Node("ItemAdditionalId", XmlOut.Attribute("schemeId", item.Scheme), item.Value) : null,
                Node("Period", Date("StartDate", l.Period?.Start), Date("EndDate", l.Period?.End)),
                l.PriceQuantity == 1 ? null : Node("ItemPriceInfo", Node("ItemPriceBaseQuantity", Number(l.PriceQuantity)), Node("ItemPriceBaseQuantityUnit", l.Unit)),
                T("PurchaseOrderLineRef", l.OrderLine, 500))),
            l.Allowances.Select(a => Extension("ItemReserve", "AdditionEN", "Discount or charge", AdditionEn(a, withTax: false))),
            Node("ItemDetailInfo", T("ItemUnit", l.Unit, 20), Figure("ItemAmount", l.Quantity * _sign, 4, where), Figure("ItemPrice", l.UnitPrice, 4, where)),
            // The row before its discounts and charges, which follow it; the amount after them is the one the tax is counted on.
            Money("ItemSum", net - l.Allowances.Sum(a => a.Signed)), l.Allowances.Select(Addition), Vat(l.VatCategory, l.VatRate, net, tax, null), Money("ItemTotal", net + tax));
    }

    private XElement Payment()
    {
        Invoice v = _invoice;
        InvoiceAccount? account = v.Accounts.FirstOrDefault();
        string? reference = Digits(v.PaymentReference);
        // A reference that is not of digits, such as an RF one, goes as the message of the payment; without any, the message says which invoice is paid.
        string message = reference is null && !string.IsNullOrWhiteSpace(v.PaymentReference) ? Iban.IsRf(v.PaymentReference) ? Iban.Compact(v.PaymentReference) : v.PaymentReference.Trim() : $"{(_credit ? "Kreeditarve" : "Arve")} {v.Number.Trim()}";
        // The schema takes Latin letters here and no others, for the message goes on to the bank.
        message = string.Concat(message.Select(c => c is >= ' ' and <= '\u00FF' or 'Š' or 'š' or 'Ž' or 'ž' ? c : ' '));
        return new XElement("PaymentInfo", Node("Currency", v.Currency), Node("PaymentRefId", reference), T("PaymentDescription", message, 210) ?? new XElement("PaymentDescription"),
            new XElement("Payable", Pays ? "YES" : "NO"), Pays ? Date("PayDueDate", v.DueDate) : null, Node("PaymentTotalSum", Amount(Pays ? v.Sums.Payable : 0)),
            T("PayerName", v.Buyer.Name, 100) ?? new XElement("PayerName"), T("PaymentId", v.Number, 100) ?? new XElement("PaymentId"),
            new XElement("PayToAccount", account is null ? "" : AccountNumber(account)), T("PayToName", account?.Name ?? v.Seller.Name, 100) ?? new XElement("PayToName"), T("PayToBIC", account?.Bic, 11));
    }
}
