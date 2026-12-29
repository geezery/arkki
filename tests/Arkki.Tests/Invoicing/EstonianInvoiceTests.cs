using System.Text;
using System.Xml.Linq;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The Estonian e-invoice (e-arve): the Estonian elements as Estonian programs write them, the extensions of EN 16931 beside them,
/// the limits the schema sets, and files of other senders that have no extensions at all. That every written file follows the
/// schema is asked of xmllint where the schemas are at hand (<see cref="Schemas"/>).
/// </summary>
internal static class EstonianInvoiceTests
{
    private const InvoiceFormat Ee = InvoiceFormat.EstonianEInvoice;

    /// <summary>An invoice as an Estonian accounting program sends it, without any extension. Every company and number is made up.</summary>
    private const string Plain = """
        <?xml version="1.0" encoding="UTF-8"?>
        <E_Invoice>
          <Header><Date>2026-11-24</Date><FileId>F-77</FileId><AppId>Raamat</AppId><Version>1.2</Version></Header>
          <Invoice invoiceId="A-77" regNumber="87654321" sellerRegnumber="12345678" channelId="HABAEE2X" channelAddress="EE382200221020145685">
            <InvoiceParties>
              <SellerParty><Name>Näidis OÜ</Name><RegNumber>12345678</RegNumber><VATRegNumber>EE123456789</VATRegNumber>
                <ContactData><PhoneNumber>+372 5555 1234</PhoneNumber><E-mailAddress>arved@naidis.example</E-mailAddress>
                  <LegalAddress><PostalAddress1>Pikk 1</PostalAddress1><City>Tallinn</City><PostalCode>10123</PostalCode><Country>EE</Country></LegalAddress></ContactData>
                <AccountInfo><AccountNumber>EE382200221020145685</AccountNumber><IBAN>EE382200221020145685</IBAN><BIC>HABAEE2X</BIC><BankName>Swedbank</BankName></AccountInfo>
              </SellerParty>
              <BuyerParty><Name>Ostja AS</Name><RegNumber>87654321</RegNumber>
                <ContactData><LegalAddress><PostalAddress1>Lai 2</PostalAddress1><City>Tartu</City><PostalCode>51005</PostalCode><Country>EE</Country></LegalAddress></ContactData></BuyerParty>
            </InvoiceParties>
            <InvoiceInformation><Type type="DEB"/><DocumentName>Arve</DocumentName><InvoiceNumber>A-77</InvoiceNumber><PaymentReferenceNumber>1234561</PaymentReferenceNumber>
              <InvoiceDate>2026-11-24</InvoiceDate><DueDate>2026-12-08</DueDate><FineRatePerDay>0.05</FineRatePerDay></InvoiceInformation>
            <InvoiceSumGroup><InvoiceSum>110.00</InvoiceSum><Addition addCode="DSC"><AddContent>Püsikliendi soodustus</AddContent><AddRate>-10</AddRate><AddSum>-10.00</AddSum></Addition>
              <VAT vatId="TAX"><SumBeforeVAT>100.00</SumBeforeVAT><VATRate>24</VATRate><VATSum>24.00</VATSum><Currency>EUR</Currency></VAT>
              <TotalVATSum>24.00</TotalVATSum><TotalSum>124.00</TotalSum><TotalToPay>124.00</TotalToPay><Currency>EUR</Currency></InvoiceSumGroup>
            <InvoiceItem><InvoiceItemGroup>
              <ItemEntry><Description>Hooldus</Description><ItemDetailInfo><ItemUnit>tk</ItemUnit><ItemAmount>2</ItemAmount><ItemPrice>55.00</ItemPrice></ItemDetailInfo><ItemSum>110.00</ItemSum>
                <VAT vatId="TAX"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>24</VATRate><VATSum>26.40</VATSum></VAT><ItemTotal>136.40</ItemTotal></ItemEntry>
            </InvoiceItemGroup></InvoiceItem>
            <PaymentInfo><Currency>EUR</Currency><PaymentRefId>1234561</PaymentRefId><PaymentDescription>Arve A-77</PaymentDescription><Payable>YES</Payable><PayDueDate>2026-12-08</PayDueDate>
              <PaymentTotalSum>124.00</PaymentTotalSum><PayerName>Ostja AS</PayerName><PaymentId>A-77</PaymentId><PayToAccount>EE382200221020145685</PayToAccount><PayToName>Näidis OÜ</PayToName><PayToBIC>HABAEE2X</PayToBIC></PaymentInfo>
          </Invoice>
          <Footer><TotalNumberInvoices>1</TotalNumberInvoices><TotalAmount>124.00</TotalAmount></Footer>
        </E_Invoice>
        """;

    public static void Run(bool validate = false)
    {
        if (validate)
        {
            foreach ((string name, Invoice invoice) in Written()) Schemas.Validate($"Estonian e-invoice, {name}", InvoiceXml.Write(invoice, Ee), Schemas.Estonian);
            Schemas.Validate("Estonian e-invoice of another sender", Encoding.UTF8.GetBytes(Plain), Schemas.Estonian);
            return;
        }
        Structure();
        CreditNotes();
        Payment();
        Limits();
        OtherSenders();
    }

    /// <summary>An invoice between two Estonian companies, with the tax of Estonia.</summary>
    internal static Invoice Estonian(VatCategory category = VatCategory.Standard, decimal rate = 24)
    {
        var v = new Invoice
        {
            Number = "A-78", IssueDate = new(2026, 11, 24), DueDate = new(2026, 12, 8), PaymentReference = "1234561",
            Seller = { Name = "Näidis OÜ", CompanyId = new("12345678", "0191"), VatNumber = "EE123456789", Address = { Street = "Pikk 1", PostCode = "10123", Town = "Tallinn", Country = "EE" } },
            Buyer = { Name = "Ostja AS", CompanyId = new("87654321", "0191"), VatNumber = "EE987654321", Address = { Street = "Lai 2", PostCode = "51005", Town = "Tartu", Country = "EE" } },
        };
        v.Accounts.Add(new("EE38 2200 2210 2014 5685", "HABAEE2X"));
        v.Lines.Add(new() { Name = "Hooldus", Quantity = 2, UnitPrice = 55, VatCategory = category, VatRate = rate });
        return v;
    }

    /// <summary>The same invoice with another kind of tax, and with what the rules of that kind ask for.</summary>
    private static Invoice OfKind(VatCategory category)
    {
        Invoice v = Estonian(category, category switch { VatCategory.Standard => 24, VatCategory.CanaryIslands => 7, VatCategory.CeutaMelilla => 4, _ => 0 });
        if (category == VatCategory.Exempt) v.VatExemptions.Add(new(category, "Maksuvaba käive", "VATEX-EU-132"));
        if (category == VatCategory.IntraCommunity) (v.Buyer.VatNumber, v.DeliveryDate, v.DeliveryAddress) = ("FI76543213", new(2026, 11, 20), new() { Country = "FI" });
        if (category == VatCategory.OutsideScope) (v.Seller.VatNumber, v.Buyer.VatNumber) = (null, null);
        return v;
    }

    /// <summary>What the schema is asked about: every kind of invoice and of tax, and what an invoice may have or be without.</summary>
    private static IEnumerable<(string Name, Invoice Invoice)> Written()
    {
        foreach (InvoiceType type in Enum.GetValues<InvoiceType>()) yield return ($"the full invoice of the kind {type}", Invoices.Full(type));
        foreach (VatCategory category in Enum.GetValues<VatCategory>()) yield return ($"an invoice with the tax {category}", OfKind(category));
        Invoice files = Invoices.Full();
        files.Attachments.Add(new("Tunnid", "Tunnileht") { FileName = "tunnid.csv", MediaType = "text/csv", Content = "a;b\n1;2\n"u8.ToArray() });
        yield return ("an invoice with a file inside", files);
        Invoice bare = Estonian();
        (bare.PaymentReference, bare.Buyer.CompanyId, bare.Number) = (null, null, "A very long number of an invoice, longer than a file id is");
        yield return ("an invoice without a reference and a buyer's code, and with a long number", bare);
        Invoice paid = Estonian();
        paid.Prepaid = 136.40m;
        yield return ("an invoice that is paid already", paid);
    }

    private static XElement Xml(Invoice invoice) => XElement.Parse(Encoding.UTF8.GetString(InvoiceXml.Write(invoice, Ee)));
    private static string One(XElement root, string path) => path.Split('/').Aggregate((XElement?)root, (at, name) => at?.Element(name))?.Value ?? "-";
    private static string Children(XElement? parent) => string.Join(' ', parent!.Elements().Select(e => e.Name.LocalName + (e.Attribute("extensionId") is { } id ? $"[{id.Value}]" : "")));
    private static string Found(Invoice invoice) => string.Join(' ', InvoiceXml.Check(invoice, Ee).Select(i => (i.IsError ? "" : "w:") + i.Rule).Distinct());
    private static Invoice With(Action<Invoice> change, Invoice? of = null) { Invoice v = of ?? Estonian(); change(v); return v; }
    private static InvoiceMessage Read(string xml) => InvoiceXml.Read(Encoding.UTF8.GetBytes(xml));

    private static void Structure()
    {
        XElement root = Xml(Invoices.Full()), invoice = root.Element("Invoice")!;
        Equal("the parts of a file", ("Header Invoice Footer", "Date FileId Version", "2026-11-23|2026-1042|1.2"), (Children(root), Children(root.Element("Header")), string.Join('|', root.Element("Header")!.Elements().Select(e => e.Value))));
        Equal("the invoice is found by its number and the codes of its parties", "invoiceId=2026-1042 regNumber=7654321-3 sellerRegnumber=1234567-1", string.Join(' ', invoice.Attributes().Select(a => $"{a.Name}={a.Value}")));
        Equal("the parts of an invoice, in the order of the schema", "InvoiceParties InvoiceInformation InvoiceSumGroup InvoiceItem AdditionalInformation[PaymentInfoEN] PaymentInfo", Children(invoice));
        Equal("the information", "Type ContractNumber DocumentName InvoiceNumber InvoiceContentCode InvoiceDate DueDate PaymentTerm Period Extension[InvoiceInformationEN]", Children(invoice.Element("InvoiceInformation")));
        XElement sums = invoice.Element("InvoiceSumGroup")!;
        Equal("the sums", "InvoiceSum Addition Addition Rounding VAT VAT TotalVATSum TotalSum TotalToPay Currency Accounting Extension[AdditionEN] Extension[AdditionEN] Extension[InvoiceSumGroupEN]", Children(sums));
        Equal("and their amounts", "327.43|0.02|82.50|415.43|315.45|EUR|4000", string.Join('|', new[] { "InvoiceSum", "Rounding", "TotalVATSum", "TotalSum", "TotalToPay", "Currency", "Accounting/JournalEntry/GeneralLedger" }.Select(p => One(sums, p))));
        // An Estonian program adds the discounts and charges to the sum of the rows, so a discount is below zero; EN 16931 names it a discount and writes it above.
        Equal("a discount as Estonian programs write it", "DSC Kausialennus -5 -10.00|CHR Rahti - 15.50",
            string.Join('|', sums.Elements("Addition").Select(a => $"{a.Attribute("addCode")!.Value} {One(a, "AddContent")} {One(a, "AddRate")} {One(a, "AddSum")}")));
        Equal("and as EN 16931 has it, with its code, its base and its tax", "DSC Kausialennus 95 200.00 5 10.00 TAX 25.5 2.55 S|CHR Rahti FC - - 15.50 TAX 25.5 3.95 S", string.Join('|', sums.Descendants("AdditionEN").Select(a =>
            $"{a.Attribute("addCode")!.Value} {One(a, "AddContent")} {One(a, "AddContentCode")} {One(a, "AddBaseSum")} {One(a, "AddRate")} {One(a, "AddSum")} {a.Element("VAT")!.Attribute("vatId")!.Value} {One(a, "VAT/VATRate")} {One(a, "VAT/VATSum")} {a.Descendants("CategoryCode").Single().Value}")));
        Equal("what EN 16931 adds to the sums", "PrepaidAmount=100.00 AllowanceSum=10.00 ChargeSum=15.50 InvoiceTotalSumWithoutVAT=332.93", string.Join(' ', sums.Descendants("InvoiceSumGroupEN").Single().Elements().Select(e => $"{e.Name}={e.Value}")));
        XElement row = invoice.Descendants("ItemEntry").First();
        Equal("a row", "RowNo SellerProductId BuyerProductId Description EAN ItemReserve[ItemEntryEN] ItemReserve[AdditionEN] ItemReserve[AdditionEN] ItemDetailInfo ItemSum Addition Addition VAT ItemTotal", Children(row));
        // The sum of a row is before its discounts, as the Estonian description says; the amount the tax is counted on is after them, which is the net amount of EN 16931.
        Equal("its amounts", "HUR|3.5|86.1234|301.43|-30.00|5.00|276.43|25.5|70.49|346.92", string.Join('|', new[] { "ItemDetailInfo/ItemUnit", "ItemDetailInfo/ItemAmount", "ItemDetailInfo/ItemPrice", "ItemSum" }.Select(p => One(row, p))
            .Concat(row.Elements("Addition").Select(a => One(a, "AddSum"))).Concat(new[] { "VAT/SumBeforeVAT", "VAT/VATRate", "VAT/VATSum", "ItemTotal" }.Select(p => One(row, p)))));
        Check("every extension says what it is, as the schema wants", root.Descendants().Where(e => e.Attribute("extensionId") is not null).All(e => e.Element("InformationContent")?.Value.EndsWith(" of EN 16931", StringComparison.Ordinal) == true));
        Equal("no element is empty", "", string.Join(' ', root.Descendants().Where(e => !e.HasElements && !e.HasAttributes && e.Value.Length == 0).Select(e => e.Name.LocalName)));
        Equal("the kinds of tax", "TAX S|TAX Z|TAXEX E|TAXEX AE|TAXEX K|TAXEX G|NOTTAX O|TAX L|TAX M", string.Join('|', Enum.GetValues<VatCategory>().Select(c => Xml(OfKind(c)).Descendants("ItemEntry").Single().Element("VAT")!)
            .Select(t => $"{t.Attribute("vatId")!.Value} {t.Descendants("CategoryCode").Single().Value}")));
        XElement exempt = Xml(OfKind(VatCategory.Exempt)).Descendants("InvoiceSumGroup").Single().Element("VAT")!;
        Equal("why no tax is charged", ("0", "0.00", "VATEX-EU-132", "Maksuvaba käive"), (One(exempt, "VATRate"), One(exempt, "VATSum"), exempt.Descendants("ExemptionReasonCode").Single().Value, exempt.Descendants("ExemptionReasonText").Single().Value));
        foreach (VatCategory category in Enum.GetValues<VatCategory>())
        {
            InvoiceMessage back = InvoiceXml.Read(InvoiceXml.Write(OfKind(category), Ee));
            Equal($"the tax {category} comes back", (category, "", ""), (back.Invoice.Lines[0].VatCategory, string.Join(", ", back.NotRead), Found(back.Invoice)));
        }

        // A program that knows only the Estonian elements passes the extensions by, and still has the invoice and its sums.
        XElement plain = Xml(Invoices.Full());
        plain.Descendants().Where(e => e.Attribute("extensionId") is not null).ToList().ForEach(e => e.Remove());
        InvoiceMessage without = Read(plain.ToString());
        Equal("without its extensions the file has the same sums", ("", 327.43m, 332.93m, 82.50m, 415.43m, 315.45m, 3), (string.Join(", ", without.NotRead), without.Invoice.Totals!.Lines, without.Invoice.Totals.Net, without.Invoice.Totals.Vat,
            without.Invoice.Totals.Gross, without.Invoice.Totals.Payable, without.Invoice.Lines.Count));
        Equal("and the discounts, which are then taxed as the invoice is when it has one rate", ("False 10 5 Kausialennus|True 15.5  Rahti", "False 30 10 Alennus|True 5  Pientarvikkeet"),
            (string.Join('|', without.Invoice.Allowances.Select(a => $"{a.IsCharge} {InvoiceXmlTests.Dump(a.Amount)} {InvoiceXmlTests.Dump(a.Percent)} {a.Reason}")).Replace(" - ", "  "),
             string.Join('|', without.Invoice.Lines[0].Allowances.Select(a => $"{a.IsCharge} {InvoiceXmlTests.Dump(a.Amount)} {InvoiceXmlTests.Dump(a.Percent)} {a.Reason}")).Replace(" - ", "  ")));
    }

    private static void CreditNotes()
    {
        XElement credit = Xml(Invoices.Full(InvoiceType.CreditNote)).Element("Invoice")!;
        // A credit invoice is below zero in Estonia, but asks for nothing to be paid: an amount to pay below zero is against the law there.
        Equal("a credit invoice", ("CRE", "2026-1001", "Kreeditarve", "381"), (credit.Descendants("Type").First().Attribute("type")!.Value, One(credit, "InvoiceInformation/Type/SourceInvoice"), One(credit, "InvoiceInformation/DocumentName"),
            credit.Descendants("InvoiceTypeCode").Single().Value));
        Equal("is negative, and nothing is to pay", "-327.43|-0.02|-82.50|-415.43|0.00", string.Join('|', new[] { "InvoiceSum", "Rounding", "TotalVATSum", "TotalSum", "TotalToPay" }.Select(p => One(credit.Element("InvoiceSumGroup")!, p))));
        Equal("its rows have negative quantities and positive prices", "-3.5 86.1234 -301.43 30.00 -276.43|-2500 12.4 -31.00 - -31.00|-1 20 -20.00 - -20.00", string.Join('|', credit.Descendants("ItemEntry").Select(r =>
            $"{One(r, "ItemDetailInfo/ItemAmount")} {One(r, "ItemDetailInfo/ItemPrice")} {One(r, "ItemSum")} {One(r, "Addition/AddSum")} {One(r, "VAT/SumBeforeVAT")}")));
        Equal("and no payment is ordered", ("NO", "-", "0.00", "0.00"), (One(credit, "PaymentInfo/Payable"), One(credit, "PaymentInfo/PayDueDate"), One(credit, "PaymentInfo/PaymentTotalSum"), One(credit.Parent!, "Footer/TotalAmount")));
        Invoice back = InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(InvoiceType.CreditNote), Ee)).Invoice;
        Equal("it is read positive, as the model has it", (InvoiceType.CreditNote, 3.5m, 327.43m, 415.43m, 315.45m, 100m, 10m), (back.Type, back.Lines[0].Quantity, back.Totals!.Lines, back.Totals.Gross, back.Totals.Payable, back.Prepaid, back.Allowances[0].Amount));
        // Some programs send a credit invoice with positive amounts; the total says which way a file is.
        string positive = Plain.Replace("<Type type=\"DEB\"/>", "<Type type=\"CRE\"><SourceInvoice>A-70</SourceInvoice></Type>").Replace("<TotalToPay>124.00</TotalToPay>", "<TotalToPay>0.00</TotalToPay>");
        string negative = positive.Replace("<ItemAmount>2<", "<ItemAmount>-2<").Replace("<AddSum>-10.00<", "<AddSum>10.00<");
        foreach (string amount in new[] { "110.00", "100.00", "24.00", "124.00", "26.40", "136.40" }) negative = negative.Replace($">{amount}</", $">-{amount}</").Replace("<TotalToPay>-", "<TotalToPay>");
        foreach ((string name, string xml) in new[] { ("negative", negative), ("positive", positive) })
        {
            Invoice read = Read(xml).Invoice;
            Equal($"a credit invoice of another sender, {name}", (InvoiceType.CreditNote, "A-70", 2m, 110m, 10m, 100m, 124m, 124m, ""), (read.Type, read.PrecedingInvoices.Single().Number, read.Lines[0].Quantity, read.Lines[0].NetAmount!.Value, read.Allowances[0].Amount,
                read.Totals!.Net, read.Totals.Gross, read.Totals.Payable, Found(read).Replace("w:ARKKI-LATE-INTEREST", "")));
        }
    }

    private static void Payment()
    {
        // A reference number of digits is the reference of the payment order; another reference is its message, and without any the message names the invoice.
        XElement digits = Xml(Estonian()), rf = Xml(With(v => v.PaymentReference = "RF18 5390 0754 7034")), none = Xml(With(v => v.PaymentReference = null));
        string Order(XElement x) => string.Join('|', new[] { "InvoiceInformation/PaymentReferenceNumber", "PaymentInfo/PaymentRefId", "PaymentInfo/PaymentDescription" }.Select(p => One(x.Element("Invoice")!, p)));
        Equal("the reference of a payment", ("1234561|1234561|Arve A-78", "-|-|RF18539007547034", "-|-|Arve A-78"), (Order(digits), Order(rf), Order(none)));
        Equal("the payment order", "EUR|YES|2026-12-08|136.40|Ostja AS|A-78|EE382200221020145685|Näidis OÜ|HABAEE2X", string.Join('|', new[] { "Currency", "Payable", "PayDueDate", "PaymentTotalSum", "PayerName", "PaymentId", "PayToAccount", "PayToName", "PayToBIC" }
            .Select(p => One(digits, "Invoice/PaymentInfo/" + p))));
        Equal("the footer is the sum of the payments", ("1", "136.40"), (One(digits, "Footer/TotalNumberInvoices"), One(digits, "Footer/TotalAmount")));
        foreach ((string name, Invoice invoice, string reference) in new[] { ("of digits", Estonian(), "1234561"), ("RF", With(v => v.PaymentReference = "RF18 5390 0754 7034"), "RF18539007547034") })
            Equal($"a reference {name} comes back", reference, InvoiceXml.Read(InvoiceXml.Write(invoice, Ee)).Invoice.PaymentReference);
        Equal("an invoice that is paid already orders no payment", ("NO", "0.00", "0.00"), (One(Xml(With(v => v.Prepaid = 136.40m)), "Invoice/PaymentInfo/Payable"), One(Xml(With(v => v.Prepaid = 136.40m)), "Invoice/PaymentInfo/PaymentTotalSum"),
            One(Xml(With(v => v.Prepaid = 136.40m)), "Invoice/InvoiceSumGroup/TotalToPay")));
        // Estonian reference numbers have the check digit of the Finnish ones.
        Equal("the check digit of an Estonian reference number", ("", "w:ARKKI-REFERENCE"), (Found(Estonian()), Found(With(v => v.PaymentReference = "1234567"))));
        Equal("who is paid, when it is not the seller", "Faktooring AS", InvoiceXml.Read(InvoiceXml.Write(With(v => v.Accounts[0] = v.Accounts[0] with { Name = "Faktooring AS" }), Ee)).Invoice.Accounts[0].Name);
        Equal("the account to pay to is the first of the seller's", ("EE382200221020145685", 2), (One(Xml(With(v => v.Accounts.Add(new("FI21 1234 5600 0007 85", "NDEAFIHH")))), "Invoice/PaymentInfo/PayToAccount"),
            InvoiceXml.Read(InvoiceXml.Write(With(v => v.Accounts.Add(new("FI21 1234 5600 0007 85", "NDEAFIHH"))), Ee)).Invoice.Accounts.Count));
    }

    private static void Limits()
    {
        Equal("a right Estonian invoice has no issues", "", string.Join("; ", InvoiceXml.Check(Estonian(), Ee)));
        foreach ((string rules, string what, Action<Invoice> change) in new (string, string, Action<Invoice>)[]
        {
            ("ARKKI-ESTONIAN-SELLER", "no registry code of the seller", v => v.Seller.CompanyId = null),
            ("w:ARKKI-ESTONIAN-BUYER", "no code of the buyer", v => v.Buyer.CompanyId = null),
            ("ARKKI-ESTONIAN-ACCOUNT", "no account", v => v.Accounts.Clear()),
            ("ARKKI-ESTONIAN-DUE", "something to pay and no due date", v => (v.DueDate, v.PaymentTerms) = (null, "14 päeva")),
            ("ARKKI-ESTONIAN-LENGTH", "a buyer's reference of 21 characters", v => v.BuyerReference = new string('7', 21)),
            ("", "one of 20", v => v.BuyerReference = new string('7', 20)),
            ("ARKKI-ESTONIAN-LENGTH", "a registry code of 16 characters", v => v.Seller.CompanyId = new(new string('1', 16))),
            ("ARKKI-ESTONIAN-LENGTH", "a name of 101 characters", v => v.Buyer.Name = new string('a', 101)),
            ("ARKKI-ESTONIAN-LENGTH", "a postal code of 11 characters", v => v.Buyer.Address.PostCode = new string('1', 11)),
            ("ARKKI-ESTONIAN-LENGTH", "an item of 501 characters", v => v.Lines[0].Name = new string('a', 501)),
            ("ARKKI-ESTONIAN-DECIMALS", "a quantity of five decimals", v => (v.Lines[0].Quantity, v.Lines[0].NetAmount) = (2.00001m, 110)),
            ("ARKKI-ESTONIAN-DECIMALS", "a price of five decimals", v => (v.Lines[0].UnitPrice, v.Lines[0].NetAmount) = (55.00001m, 110)),
            ("ARKKI-ESTONIAN-DECIMALS", "a rate of three decimals", v => v.Lines[0].VatRate = 24.125m),
            ("ARKKI-ESTONIAN-EMAIL", "an email address without its @", v => v.Seller.Contact.Email = "arved.naidis.example"),
            ("ARKKI-ESTONIAN-ADDRESS", "an address without its town", v => v.Buyer.Address.Town = null),
            ("ARKKI-ESTONIAN-ACCOUNT-NUMBER", "an account that is not of letters and digits", v => v.Accounts[0] = new("12-345/678")),
            ("", "a delivery of which only the country is known", v => v.DeliveryAddress = new() { Country = "EE" }),
        })
            Equal($"{what}: {(rules.Length == 0 ? "fits" : rules)}", rules, string.Join(' ', Found(With(change)).Split(' ').Where(r => r.Contains("ESTONIAN") || r.Length == 0)));
        Throws<InvalidOperationException>("an invoice that does not fit is not written", () => InvoiceXml.Write(With(v => v.BuyerReference = new string('7', 21)), Ee));
        Equal("a text that does not fit is named with its limit", "ARKKI-ESTONIAN-LENGTH: InvoiceContentCode of the Estonian e-invoice has at most 20 characters, and '777777777777777777777' has 21.",
            InvoiceXml.Check(With(v => v.BuyerReference = new string('7', 21)), Ee).Single().ToString());
        // The id of a file has twenty characters and an invoice number a hundred: a long number is told there by its digest.
        string id = One(Xml(With(v => v.Number = "A very long number of an invoice, longer than a file id is")), "Header/FileId");
        Equal("the file id of a long number", (20, true, true), (id.Length, id.All(char.IsAsciiHexDigit), id == One(Xml(With(v => v.Number = "A very long number of an invoice, longer than a file id is")), "Header/FileId")));
        Equal("the interest on late payment has no place, and that is told", "w:ARKKI-LATE-INTEREST", Found(With(v => v.LateInterestPercent = 8)));
        Throws<ArgumentOutOfRangeException>("the Estonian e-invoice does not go inside a PDF", () => InvoicePdf.Embed(new Arkki.Pdf.PdfDocument(), Estonian(), Ee));
    }

    private static void OtherSenders()
    {
        InvoiceMessage read = Read(Plain);
        Invoice v = read.Invoice;
        Equal("a file without extensions: what it is", (Ee, "1.2", InvoiceType.Invoice, "A-77", new DateOnly(2026, 11, 24), new DateOnly(2026, 12, 8), "EUR", "1234561"),
            (read.Format!.Value, read.Specification, v.Type, v.Number, v.IssueDate, v.DueDate!.Value, v.Currency, v.PaymentReference));
        // The interest by the day has no place in the model, which has it by the year, so it is told as not read.
        Equal("what was not read", "E_Invoice/Invoice/InvoiceInformation/FineRatePerDay", string.Join(", ", read.NotRead));
        Equal("the parties", ("Näidis OÜ", "12345678", "EE123456789", "Pikk 1", "Tallinn", "EE", "arved@naidis.example", "Ostja AS", "87654321", "Tartu"),
            (v.Seller.Name, v.Seller.CompanyId!.Value, v.Seller.VatNumber, v.Seller.Address.Street, v.Seller.Address.Town, v.Seller.Address.Country, v.Seller.Contact.Email, v.Buyer.Name, v.Buyer.CompanyId!.Value, v.Buyer.Address.Town));
        // A country in words is no code: it is told as not read, and the rules then miss the country of the address.
        InvoiceMessage words = Read(Plain.Replace("<Country>EE</Country></LegalAddress></ContactData></BuyerParty>", "<Country>Eesti</Country></LegalAddress></ContactData></BuyerParty>"));
        Equal("a country in words", (null, true, "BR-11"), (words.Invoice.Buyer.Address.Country, words.NotRead.Contains("E_Invoice/Invoice/InvoiceParties/BuyerParty/ContactData/LegalAddress/Country"), Found(words.Invoice)));
        Equal("the account", ("EE382200221020145685", "HABAEE2X", 1), (v.Accounts[0].Number, v.Accounts[0].Bic, v.Accounts.Count));
        Equal("the row, whose unit is in words", ("Hooldus", 2m, 55m, 110m, "tk", VatCategory.Standard, 24m), (v.Lines[0].Name, v.Lines[0].Quantity, v.Lines[0].UnitPrice, v.Lines[0].NetAmount!.Value, v.Lines[0].UnitText, v.Lines[0].VatCategory, v.Lines[0].VatRate));
        Equal("the discount, below zero in the file", (false, 10m, 10m, "Püsikliendi soodustus", VatCategory.Standard, 24m), (v.Allowances[0].IsCharge, v.Allowances[0].Amount, v.Allowances[0].Percent!.Value, v.Allowances[0].Reason, v.Allowances[0].VatCategory, v.Allowances[0].VatRate));
        Equal("the sums", (110m, 10m, 100m, 24m, 124m, 124m), (v.Totals!.Lines, v.Totals.Allowances, v.Totals.Net, v.Totals.Vat, v.Totals.Gross, v.Totals.Payable));
        Equal("and nothing is wrong with them", "", Found(v));
        // Peppol asks for more than an Estonian file has: where to send it, a reference of the buyer, and what a percentage is of.
        Equal("what Peppol misses in it", "PEPPOL-EN16931-R041 PEPPOL-EN16931-R010 PEPPOL-EN16931-R020 PEPPOL-EN16931-R003", string.Join(' ', InvoiceXml.Check(v, InvoiceFormat.PeppolBis).Where(i => i.IsError).Select(i => i.Rule)));
        (v.Seller.ElectronicAddress, v.Buyer.ElectronicAddress, v.BuyerReference, v.Allowances[0].BaseAmount) = (new("12345678", "0191"), new("87654321", "0191"), "A-77", 100);
        Invoice peppol = InvoiceXml.Read(InvoiceXml.Write(v, InvoiceFormat.PeppolBis)).Invoice;
        Equal("with those it goes on as a Peppol invoice", (124m, "1234561", "Hooldus"), (peppol.Totals!.Payable, peppol.PaymentReference, peppol.Lines[0].Name));

        Equal("the kinds of tax of a file without extensions", "Standard 24|ZeroRated 0|Exempt 0|OutsideScope 0|Standard 24", string.Join('|', new[] { "vatId=\"TAX\"", "vatId=\"TAX\"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>0", "vatId=\"TAXEX\"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>0",
            "vatId=\"NOTTAX\"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>0", "" }.Select(tax => Read(Plain.Replace("<VAT vatId=\"TAX\"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>24", tax.Contains('>') ? "<VAT " + tax : tax.Length == 0 ? "<VAT><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>24"
                : "<VAT vatId=\"TAX\"><SumBeforeVAT>110.00</SumBeforeVAT><VATRate>24")).Invoice.Lines[0]).Select(l => $"{l.VatCategory} {InvoiceXmlTests.Dump(l.VatRate)}")));
        // A file may hold many invoices: the first is read, and the others are told.
        string two = Plain.Replace("</Invoice>", "</Invoice>" + Plain[Plain.IndexOf("<Invoice ", StringComparison.Ordinal)..(Plain.IndexOf("</Invoice>", StringComparison.Ordinal) + 10)].Replace("A-77", "A-79"));
        InvoiceMessage first = Read(two);
        Check("of two invoices in a file the first is read and the other is told as not read", first.Invoice.Number == "A-77" && first.NotRead.Contains("E_Invoice/Invoice/InvoiceInformation/InvoiceNumber"), string.Join(", ", first.NotRead));
        Throws<InvalidDataException>("a file without an invoice", () => Read("<E_Invoice><Header><Date>2026-11-24</Date></Header></E_Invoice>"));
        Throws<InvalidDataException>("an amount that is no number", () => Read(Plain.Replace("<TotalSum>124.00<", "<TotalSum>palju<")));
    }
}
