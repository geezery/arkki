using System.Text;
using System.Xml.Linq;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// TEAPPSXML 3.0: the frames around the invoice, where the terms of EN 16931 go by the implementation guide, the signs of a
/// credit note, ISO-8859-1, the limits of the schema, and files of other senders. That every written file follows the schema is
/// asked of xmllint where the schemas are at hand (<see cref="Schemas"/>).
/// </summary>
internal static class TeappsInvoiceTests
{
    private const InvoiceFormat Tx = InvoiceFormat.TeappsXml;

    /// <summary>
    /// An invoice as an older invoicing program sends it: no codes of EN 16931, sums with tax beside those without, the country
    /// in words, and rows under a heading with a sub-total. Every company and number is made up.
    /// </summary>
    private const string Plain = """
        <?xml version="1.0" encoding="ISO-8859-1"?>
        <INVOICE_CENTER>
          <CONTENT_FRAME>
            <CF_CODE>CF01</CF_CODE><NET_SERVICE_ID>TE003712345671</NET_SERVICE_ID><BLOCK_ID>77</BLOCK_ID><TIMESTAMP>20261124101500</TIMESTAMP>
            <BLOCK_RULES><TRANSACTION_TYPE>00</TRANSACTION_TYPE><BLOCK_ACTION>00</BLOCK_ACTION><BLOCK_FORMAT>TEAPPSXML</BLOCK_FORMAT><FORMAT_VERSION>2.7.2</FORMAT_VERSION><CHARACTER_SET>ISO-8859-1</CHARACTER_SET></BLOCK_RULES>
            <INVOICES><INVOICE>
              <HEADER><INVOICE_ID>77</INVOICE_ID><PROCESS_CODE>00</PROCESS_CODE><INVOICE_TYPE>00</INVOICE_TYPE><SUBJECT>LASKU</SUBJECT>
                <INVOICE_DATE><DATE><DAY>24</DAY><MONTH>11</MONTH><CENTURY>20</CENTURY><DECADE_AND_YEAR>26</DECADE_AND_YEAR></DATE></INVOICE_DATE>
                <DUE_DATE><DATE><DAY>8</DAY><MONTH>12</MONTH><CENTURY>20</CENTURY><DECADE_AND_YEAR>26</DECADE_AND_YEAR></DATE></DUE_DATE>
                <TERMS_OF_PAYMENT>14 päivää netto</TERMS_OF_PAYMENT><PAYMENT_OVERDUE_FINE><INTEREST_RATE>10.50</INTEREST_RATE></PAYMENT_OVERDUE_FINE>
                <CURRENCY><CODE>EUR</CODE></CURRENCY><ORDER_REFERENCE>Työmaa 12</ORDER_REFERENCE><FREE_TEXT>Kiitos tilauksesta.</FREE_TEXT></HEADER>
              <PAYEE><CUSTOMER_INFORMATION><CUSTOMER_NAME>Esimerkki Konepaja Oy</CUSTOMER_NAME>
                  <ADDRESS><STREET_ADDRESS1>Teollisuuskatu 12</STREET_ADDRESS1><POSTAL_CODE>33100</POSTAL_CODE><POST_OFFICE>Tampere</POST_OFFICE><COUNTRY>Suomi</COUNTRY><COUNTRY_CODE>FI</COUNTRY_CODE></ADDRESS>
                  <VAT_NUMBER>FI12345671</VAT_NUMBER><ORGANIZATION_NUMBER>1234567-1</ORGANIZATION_NUMBER></CUSTOMER_INFORMATION>
                <BANKS><BANK_NAME>Nordea</BANK_NAME><SWIFT_CODE>NDEAFIHH</SWIFT_CODE><IBAN_ACCOUNT_NUMBER>FI2112345600000785</IBAN_ACCOUNT_NUMBER></BANKS>
                <NET_SERVICE_ID>TE003712345671</NET_SERVICE_ID><INTERMEDIATOR>003701011385</INTERMEDIATOR>
                <DETAILS_OF_PAYMENT><FI_PAYMENT_REFERENCE>13</FI_PAYMENT_REFERENCE></DETAILS_OF_PAYMENT></PAYEE>
              <RECEIVER><CUSTOMER_INFORMATION><CUSTOMER_NAME>Mallitilaaja Oy Ab</CUSTOMER_NAME><CUSTOMER_NAME>Ostolaskut</CUSTOMER_NAME>
                  <ADDRESS><STREET_ADDRESS1>Satamakatu 4</STREET_ADDRESS1><POSTAL_CODE>40100</POSTAL_CODE><POST_OFFICE>Jyväskylä</POST_OFFICE><COUNTRY>Suomi</COUNTRY></ADDRESS></CUSTOMER_INFORMATION>
                <NET_SERVICE_ID>003776543213</NET_SERVICE_ID><INTERMEDIATOR>OKOYFIHH</INTERMEDIATOR></RECEIVER>
              <ROWS>
                <ROW ROW_TYPE="MAIN" ROW_ID="1"><ARTICLE><ARTICLE_NAME>Toimitus 123</ARTICLE_NAME></ARTICLE></ROW>
                <ROW ROW_TYPE="SPECIFICATION" ROW_ID="1"><ROW_NUMBER>1</ROW_NUMBER><ARTICLE><ARTICLE_ID>KP-1</ARTICLE_ID><ARTICLE_NAME>Koneistus</ARTICLE_NAME></ARTICLE>
                  <QUANTITY><CHARGED Q_UNIT="h">2</CHARGED></QUANTITY>
                  <PRICE_PER_UNIT><AMOUNT SIGN="+" VAT="EXCLUDED">50.00</AMOUNT><AMOUNT SIGN="+" VAT="INCLUDED">62.75</AMOUNT></PRICE_PER_UNIT>
                  <ROW_TOTAL><AMOUNT SIGN="+" VAT="EXCLUDED">100.00</AMOUNT><AMOUNT SIGN="+" VAT="INCLUDED">125.50</AMOUNT></ROW_TOTAL>
                  <VAT><RATE>25.5</RATE><VAT_AMOUNT><AMOUNT SIGN="+">25.50</AMOUNT></VAT_AMOUNT></VAT></ROW>
                <ROW ROW_TYPE="SPECIFICATION" ROW_ID="1"><ROW_NUMBER>2</ROW_NUMBER><ARTICLE><ARTICLE_NAME>Käsikirja</ARTICLE_NAME></ARTICLE>
                  <QUANTITY><CHARGED Q_UNIT="kpl">1</CHARGED></QUANTITY>
                  <PRICE_PER_UNIT><AMOUNT SIGN="+" VAT="INCLUDED">22.70</AMOUNT></PRICE_PER_UNIT>
                  <ROW_TOTAL><AMOUNT SIGN="+" VAT="INCLUDED">22.70</AMOUNT></ROW_TOTAL>
                  <VAT><RATE>13.5</RATE></VAT></ROW>
                <ROW ROW_TYPE="SUBTOTAL" ROW_ID="1"><ARTICLE><ARTICLE_NAME>Yhteensä</ARTICLE_NAME></ARTICLE><ROW_TOTAL><AMOUNT SIGN="+" VAT="EXCLUDED">120.00</AMOUNT></ROW_TOTAL></ROW>
              </ROWS>
              <SUMMARY>
                <ROWS_TOTAL><AMOUNT SIGN="+" VAT="EXCLUDED">120.00</AMOUNT><AMOUNT SIGN="+" VAT="INCLUDED">148.20</AMOUNT></ROWS_TOTAL>
                <INVOICE_TOTAL><AMOUNT SIGN="+" VAT="INCLUDED">148.20</AMOUNT><AMOUNT SIGN="+" VAT="EXCLUDED">120.00</AMOUNT></INVOICE_TOTAL>
                <VAT_SUMMARY><RATE>25.5</RATE><ACCORDING><AMOUNT SIGN="+" VAT="EXCLUDED">100.00</AMOUNT></ACCORDING><VAT_RATE_TOTAL><AMOUNT SIGN="+" VAT="EXCLUDED">25.50</AMOUNT></VAT_RATE_TOTAL></VAT_SUMMARY>
                <VAT_SUMMARY><RATE>13.5</RATE><ACCORDING><AMOUNT SIGN="+" VAT="EXCLUDED">20.00</AMOUNT></ACCORDING><VAT_RATE_TOTAL><AMOUNT SIGN="+" VAT="EXCLUDED">2.70</AMOUNT></VAT_RATE_TOTAL></VAT_SUMMARY>
                <VAT_TOTAL><AMOUNT SIGN="+">28.20</AMOUNT></VAT_TOTAL>
              </SUMMARY>
            </INVOICE></INVOICES>
          </CONTENT_FRAME>
        </INVOICE_CENTER>
        """;

    public static void Run(bool validate = false)
    {
        if (validate)
        {
            foreach ((string name, Invoice invoice) in Written()) Schemas.Validate($"TEAPPSXML, {name}", InvoiceXml.Write(invoice, Tx), Schemas.Teapps);
            Schemas.Validate("TEAPPSXML of another sender", Encoding.Latin1.GetBytes(Plain), Schemas.Teapps);
            return;
        }
        Frames();
        Structure();
        CreditNotes();
        Characters();
        Limits();
        OtherSenders();
    }

    /// <summary>What the schema is asked about: every kind of invoice and of tax, and what an invoice may have or be without.</summary>
    private static IEnumerable<(string Name, Invoice Invoice)> Written()
    {
        foreach (InvoiceType type in Enum.GetValues<InvoiceType>()) yield return ($"the full invoice of the kind {type}", Invoices.Full(type));
        foreach (VatCategory category in Enum.GetValues<VatCategory>().Except([VatCategory.CanaryIslands, VatCategory.CeutaMelilla]))
            yield return ($"an invoice with the tax {category}", With(v => v.Seller.ElectronicAddress = new("DE123456789", "9930"), InvoicePdfTests.OfKind(category)));
        yield return ("an invoice with a file beside it and the interest on late payment", With(v =>
        {
            v.Attachments.Add(new("Tunnit", "Tuntilista") { FileName = "tunnit.csv", MediaType = "text/csv", Content = "a;b\n1;2\n"u8.ToArray() });
            v.LateInterestPercent = 10.5m;
        }));
        yield return ("an invoice without accounts, a reference and the buyer's address", With(v => { v.Accounts.Clear(); (v.PaymentReference, v.Buyer.ElectronicAddress, v.DeliveryName) = (null, null, null); }));
        yield return ("an invoice with a national account and a Finnish reference", With(v => { v.Accounts[0] = new("123456-785"); v.PaymentReference = "13"; }));
        yield return ("an invoice with a town that ISO-8859-1 cannot spell", With(v => v.Buyer.Address.Town = "Košice"));
    }

    private static Invoice With(Action<Invoice> change, Invoice? of = null) { Invoice v = of ?? Invoices.Full(); change(v); return v; }
    private static XElement Xml(Invoice invoice) => XElement.Parse(Encoding.Latin1.GetString(InvoiceXml.Write(invoice, Tx))[44..]);
    private static XElement Invoice(XElement root) => root.Element("CONTENT_FRAME")!.Element("INVOICES")!.Element("INVOICE")!;
    private static string One(XElement root, string path) => path.Split('/').Aggregate((XElement?)root, (at, name) => at?.Element(name))?.Value ?? "-";
    private static string Children(XElement? parent) => string.Join(' ', parent!.Elements().Select(e => e.Name.LocalName));
    private static string Found(Invoice invoice) => string.Join(' ', InvoiceXml.Check(invoice, Tx).Select(i => (i.IsError ? "" : "w:") + i.Rule).Distinct());
    private static InvoiceMessage Read(string xml) => InvoiceXml.Read(Encoding.Latin1.GetBytes(xml));

    /// <summary>The amounts of a sum as text: the sign, whether tax is in it, and the number.</summary>
    private static string Amounts(XElement parent, string path) => string.Join(' ', path.Split('/').Aggregate((XElement?)parent, (at, name) => at?.Element(name))?.Elements("AMOUNT")
        .Select(a => $"{a.Attribute("SIGN")?.Value}{a.Value}{(a.Attribute("VAT")?.Value is { } vat ? vat[..2].ToLowerInvariant() : "")}") ?? ["-"]);

    private static void Frames()
    {
        XElement root = Xml(Invoices.Full());
        Equal("the message", "TRANSPORT_FRAME CONTENT_FRAME", Children(root));
        // Who sends what to whom: the addresses and operators of the two parties, and the number of the invoice as the name of the batch.
        Equal("the frame for the way there", "TF01|20261123000000|2026-1042|003776543213|OKOYFIHH|2026-1042|003712345671|NDEAFIHH|Esimerkki Konepaja Oy|0", string.Join('|', new[] { "TF_CODE", "TIMESTAMP", "BATCH_ID", "CONTENT_RECEIVER/RECEIVER_REF",
            "CONTENT_RECEIVER/INTERMEDIATOR", "CONTENT_RECEIVER/CONTENT_REF", "SENDER", "INTERMEDIATOR", "SENDER_DOMAIN", "FB_REQUEST" }.Select(p => One(root.Element("TRANSPORT_FRAME")!, p))));
        XElement content = root.Element("CONTENT_FRAME")!;
        Equal("the frame of the content", ("CF_CODE NET_SERVICE_ID INTERMEDIATOR SENDER_DOMAIN BLOCK_ID TIMESTAMP BLOCK_RULES INVOICES", "CF01|003712345671|2026-1042|20261123000000", "00|00|TEAPPSXML|3.0|ISO-8859-1"),
            (Children(content), string.Join('|', new[] { "CF_CODE", "NET_SERVICE_ID", "BLOCK_ID", "TIMESTAMP" }.Select(p => One(content, p))), string.Join('|', content.Element("BLOCK_RULES")!.Elements().Select(e => e.Value))));
        // Without the buyer's address there is nowhere to send the message on, and the invoice centre prints the invoice.
        Equal("an invoice to a buyer without an electronic address has no frame for the way", "CONTENT_FRAME", Children(Xml(With(v => v.Buyer.ElectronicAddress = null))));
        Check("the same invoice is the same bytes", InvoiceXml.Write(Invoices.Full(), Tx).AsSpan().SequenceEqual(InvoiceXml.Write(Invoices.Full(), Tx)));
        InvoiceMessage read = InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(), Tx));
        Equal("what was written is read as TEAPPSXML 3.0, whole", (Tx, "3.0", ""), (read.Format!.Value, read.Specification, string.Join(", ", read.NotRead)));
    }

    private static void Structure()
    {
        XElement invoice = Invoice(Xml(With(v => v.LateInterestPercent = 10.5m)));
        Equal("the parts of an invoice, in the order of the schema", "HEADER PAYEE RECEIVER DELIVERY_PARTY ROWS SUMMARY", Children(invoice));
        XElement header = invoice.Element("HEADER")!;
        Equal("the header", "INVOICE_ID PROCESS_CODE INVOICE_TYPE SPECIFICATION_ID INVOICE_DATE DUE_DATE TAX_POINT_DATE START_PERIOD DELIVERY_DATE END_PERIOD TERMS_OF_PAYMENT PAYMENT_OVERDUE_FINE CURRENCY ORDER_INFORMATION ORDER_INFORMATION "
            + "CONTRACT_INFORMATION PROJECT_INFORMATION PAYER_POSTING_GROUP_DEFAULTS LINKS FREE_TEXT", Children(header));
        Equal("the kind, in TEAPPSXML's code and in that of EN 16931", ("00", "380", "urn:cen.eu:en16931:2017"), (One(header, "INVOICE_TYPE"), header.Element("INVOICE_TYPE")!.Attribute("UNTDID_CODE")!.Value, One(header, "SPECIFICATION_ID")));
        Equal("a date in its four parts", "23|11|20|26", string.Join('|', header.Element("INVOICE_DATE")!.Element("DATE")!.Elements().Select(e => e.Value)));
        Equal("the interest on late payment, the terms and the currency", ("10.5", "30 päivää netto", "EUR"), (One(header, "PAYMENT_OVERDUE_FINE/INTEREST_RATE"), One(header, "TERMS_OF_PAYMENT"), One(header, "CURRENCY/CODE")));
        // The buyer's order and reference are under the customer's heading, and the seller's own order number under the vendor's.
        Equal("the orders", "CO PO-88 Kust. 4711|VN SO-12 -", string.Join('|', header.Elements("ORDER_INFORMATION").Select(o => $"{o.Attribute("ORDER_TYPE")!.Value} {One(o, "ORDER_NUMBER")} {One(o, "ORDER_REFERENCE")}")));
        Equal("the contract, the project, the account and the link", ("SOP-7", "P-300", "4000", "https://konepaja.example/ohjeet"), (One(header, "CONTRACT_INFORMATION/CONTRACT_NUMBER"), One(header, "PROJECT_INFORMATION/PROJECT_NUMBER"),
            One(header, "PAYER_POSTING_GROUP_DEFAULTS/POSTING_DEFAULT/ACCOUNT_REFERENCE"), One(header, "LINKS/LINK")));

        XElement payee = invoice.Element("PAYEE")!;
        Equal("who is paid", "CUSTOMER_INFORMATION BANKS BANKS NET_SERVICE_ID INTERMEDIATOR EADDRESS_SCHEME_ID EADDRESS_SCHEME_ID_CODE PRELIMINARY_TAX_REGISTERED ADDITIONAL_LEGAL_INFO PAYMENT_MEANS DETAILS_OF_PAYMENT", Children(payee));
        Equal("a party", ("CUSTOMER_NAME ADDRESS TRADING_NAME VAT_NUMBER ORGANIZATION_NUMBER CONTACT_INFORMATION", "STREET_ADDRESS1 STREET_ADDRESS2 STREET_ADDRESS3 SUBDIVISION POSTAL_CODE POST_OFFICE COUNTRY_CODE", "0212"),
            (Children(payee.Element("CUSTOMER_INFORMATION")), Children(payee.Element("CUSTOMER_INFORMATION")!.Element("ADDRESS")), payee.Descendants("ORGANIZATION_NUMBER").Single().Attribute("SCHEME_ID")!.Value));
        Equal("an account, with its holder", "NDEAFIHH|Esimerkki Konepaja Oy|FI2112345600000785", string.Join('|', payee.Element("BANKS")!.Elements().Select(e => e.Value)));
        Equal("where the seller takes its invoices, the way to pay and the reference", ("003712345671|NDEAFIHH|EAS|0216", "58", "RF18539007547034"), (string.Join('|', new[] { "NET_SERVICE_ID", "INTERMEDIATOR", "EADDRESS_SCHEME_ID", "EADDRESS_SCHEME_ID_CODE" }
            .Select(p => One(payee, p))), payee.Element("PAYMENT_MEANS")!.Attribute("PAYMENT_MEANS_CODE")!.Value, One(payee, "DETAILS_OF_PAYMENT/IPI_REFERENCE")));
        // An IBAN and a reference from RF onwards have elements of their own; a national account and a Finnish reference have the others.
        XElement national = Invoice(Xml(With(v => { v.Accounts[0] = new("123456-785"); v.PaymentReference = "13"; }))).Element("PAYEE")!;
        Equal("a national account and a Finnish reference", ("123456-785", "-", "13", "30"), (One(national, "BANKS/BANK_ACCOUNT_NUMBER"), One(national, "BANKS/IBAN_ACCOUNT_NUMBER"), One(national, "DETAILS_OF_PAYMENT/FI_PAYMENT_REFERENCE"),
            national.Element("PAYMENT_MEANS")!.Attribute("PAYMENT_MEANS_CODE")!.Value));
        Equal("the schema wants the place of an account also when there is none", "", One(Invoice(Xml(With(v => v.Accounts.Clear()))), "PAYEE/BANKS"));
        Equal("the buyer and the delivery", ("CUSTOMER_INFORMATION NET_SERVICE_ID INTERMEDIATOR EADDRESS_SCHEME_ID EADDRESS_SCHEME_ID_CODE", "Mallitilaaja Oy, varasto", "Varastotie 1"),
            (Children(invoice.Element("RECEIVER")), One(invoice, "DELIVERY_PARTY/CUSTOMER_INFORMATION/CUSTOMER_NAME"), One(invoice, "DELIVERY_PARTY/CUSTOMER_INFORMATION/ADDRESS/STREET_ADDRESS1")));
        Equal("a delivery told by its address alone has the buyer's name, and comes back without one", ("Mallitilaaja Oy Ab", null), (One(Invoice(Xml(With(v => v.DeliveryName = null))), "DELIVERY_PARTY/CUSTOMER_INFORMATION/CUSTOMER_NAME"),
            InvoiceXml.Read(InvoiceXml.Write(With(v => v.DeliveryName = null), Tx)).Invoice.DeliveryName));

        XElement row = invoice.Element("ROWS")!.Element("ROW")!, second = invoice.Element("ROWS")!.Elements("ROW").ElementAt(1);
        Equal("a row", "ROW_NUMBER ARTICLE START_PERIOD END_PERIOD QUANTITY ORDER_INFORMATION PRICE_PER_UNIT PRICE_PER_UNIT_NET DISCOUNT ROW_CHARGE ROW_TOTAL VAT RECEIVER_PRODUCT_CODE FREE_TEXT", Children(row));
        Equal("its item", "ARTICLE_ID=KP-1 ARTICLE_NAME=Koneistus EAN_CODE=6430001234569 FREE_TEXT=CNC-sorvaus", string.Join(' ', row.Element("ARTICLE")!.Elements().Select(e => $"{e.Name}={e.Value}")));
        // The unit is told both as people write it and as the code of EN 16931, and the sign of a quantity is the attribute's.
        Equal("its quantity", "Q_UNIT=h Q_UNIT_UNECE_CODE=HUR SIGN=+ 3.5", string.Join(' ', row.Descendants("CHARGED").Single().Attributes().Select(a => $"{a.Name}={a.Value}")) + " " + row.Descendants("CHARGED").Single().Value);
        Equal("its price, its discount and charge, its sum and its tax", ("+86.1234ex", "+86.1234ex", "95 Alennus 10 +300.00ex +30.00ex", "ABL Pientarvikkeet +5.00ex", "+276.43ex", "S 25.5"), (Amounts(row, "PRICE_PER_UNIT"), Amounts(row, "PRICE_PER_UNIT_NET"),
            $"{row.Element("DISCOUNT")!.Attribute("TYPE")!.Value} {One(row, "DISCOUNT/DISCOUNT_NAME")} {One(row, "DISCOUNT/PER_CENT")} {Amounts(row, "DISCOUNT/DISCOUNT_FROM_AMOUNT")} {Amounts(row, "DISCOUNT/DISCOUNT_AMOUNT")}",
            $"{row.Element("ROW_CHARGE")!.Attribute("TYPE")!.Value} {One(row, "ROW_CHARGE/CHARGE_NAME")} {Amounts(row, "ROW_CHARGE/CHARGE_AMOUNT")}", Amounts(row, "ROW_TOTAL"), $"{row.Element("VAT")!.Attribute("VAT_TYPE")!.Value} {One(row, "VAT/RATE")}"));
        Equal("a price for a thousand", ("1000", "C62", "kpl"), (second.Element("PRICE_PER_UNIT")!.Attribute("PR_QTY")!.Value, second.Element("PRICE_PER_UNIT")!.Attribute("PR_UNIT_UNECE_CODE")!.Value, second.Descendants("CHARGED").Single().Attribute("Q_UNIT")!.Value));

        XElement sums = invoice.Element("SUMMARY")!;
        Equal("the sums", "ROWS_TOTAL INVOICE_TOTAL VAT_SUMMARY VAT_SUMMARY VAT_TOTAL ROUNDINGS DISCOUNT DISCOUNTS_TOTAL CHARGES CHARGES_TOTAL PRECEDING_INVOICE_INFORMATION PRECEDING_INVOICE_INFORMATION INVOICE_TOTAL_WITHOUT_ADVANCE_PAYMENT ADVANCE_PAYMENT", Children(sums));
        // The total of the invoice is what is to pay; the totals before what was paid already and the rounding have a place of their own.
        Equal("and their amounts", ("+327.43ex", "+315.45in +332.93ex", "+82.50", "0.02", "+10.00ex", "+15.50ex", "+332.93ex +415.43in", "+100.00in"), (Amounts(sums, "ROWS_TOTAL"), Amounts(sums, "INVOICE_TOTAL"), Amounts(sums, "VAT_TOTAL"), One(sums, "ROUNDINGS"),
            Amounts(sums, "DISCOUNTS_TOTAL"), Amounts(sums, "CHARGES_TOTAL"), Amounts(sums, "INVOICE_TOTAL_WITHOUT_ADVANCE_PAYMENT"), Amounts(sums, "ADVANCE_PAYMENT")));
        Equal("the tax by its kinds and rates", "S 25.5 +312.93ex +79.80|S 13.5 +20.00ex +2.70", string.Join('|', sums.Elements("VAT_SUMMARY").Select(t => $"{t.Attribute("VAT_TYPE")!.Value} {One(t, "RATE")} {Amounts(t, "ACCORDING")} {Amounts(t, "VAT_RATE_TOTAL")}")));
        Equal("a discount of the invoice, with how it is taxed", "95 Kausialennus 5 +200.00ex +10.00ex S 25.5", $"{sums.Element("DISCOUNT")!.Attribute("TYPE")!.Value} {One(sums, "DISCOUNT/DISCOUNT_NAME")} {One(sums, "DISCOUNT/PER_CENT")} "
            + $"{Amounts(sums, "DISCOUNT/DISCOUNT_FROM_AMOUNT")} {Amounts(sums, "DISCOUNT/DISCOUNT_AMOUNT")} {sums.Element("DISCOUNT")!.Element("VAT")!.Attribute("VAT_TYPE")!.Value} {One(sums, "DISCOUNT/VAT/RATE")}");
        Equal("the earlier invoices", "2026-1001 1|2026-1002 -", string.Join('|', sums.Elements("PRECEDING_INVOICE_INFORMATION").Select(p => $"{One(p, "PRECEDING_INVOICE_ID")} {One(p, "PRECEDING_INVOICE_DATE/DATE/DAY").TrimStart('0')}")));
        foreach (VatCategory category in Enum.GetValues<VatCategory>().Except([VatCategory.CanaryIslands, VatCategory.CeutaMelilla]))
        {
            Invoice sent = With(v => v.Seller.ElectronicAddress = new("DE123456789", "9930"), InvoicePdfTests.OfKind(category));
            XElement tax = Invoice(Xml(sent)).Element("SUMMARY")!.Element("VAT_SUMMARY")!;
            InvoiceMessage back = InvoiceXml.Read(InvoiceXml.Write(sent, Tx));
            // What is outside the scope of tax has no rate, and what is free of tax says why.
            Equal($"the tax {category}", (Codes(category), category == VatCategory.OutsideScope ? "-" : category == VatCategory.Standard ? "19" : "0", category, "", ""),
                (tax.Attribute("VAT_TYPE")!.Value, One(tax, "RATE"), back.Invoice.Lines[0].VatCategory, string.Join(", ", back.NotRead), Found(back.Invoice)));
        }
        XElement exempt = Invoice(Xml(With(v => v.Seller.ElectronicAddress = new("DE123456789", "9930"), InvoicePdfTests.OfKind(VatCategory.Exempt)))).Element("SUMMARY")!.Element("VAT_SUMMARY")!;
        Equal("why no tax is charged", ("Steuerfrei nach § 4 UStG", "VATEX-EU-132"), (One(exempt, "VAT_DESCRIPTION"), One(exempt, "EXEMPTION_REASON_CODE")));

        static string Codes(VatCategory category) => category switch
        {
            VatCategory.Standard => "S", VatCategory.ZeroRated => "Z", VatCategory.Exempt => "E", VatCategory.ReverseCharge => "AE", VatCategory.IntraCommunity => "K", VatCategory.Export => "G", _ => "O",
        };
    }

    private static void CreditNotes()
    {
        XElement credit = Invoice(Xml(Invoices.Full(InvoiceType.CreditNote)));
        Equal("a credit note", ("01", "381", "2026-1001", "1"), (One(credit, "HEADER/INVOICE_TYPE"), credit.Descendants("INVOICE_TYPE").Single().Attribute("UNTDID_CODE")!.Value, One(credit, "HEADER/CREDIT_INVOICE_NUMBER"),
            One(credit, "HEADER/CREDIT_INVOICE_DATE/DATE/DAY").TrimStart('0')));
        // The guide wants the sign of a credit note as minus in its sums; a price stays as it is.
        XElement row = credit.Element("ROWS")!.Element("ROW")!, sums = credit.Element("SUMMARY")!;
        Equal("is minus in its sums and quantities, and plus in its prices", ("-", "+86.1234ex", "-276.43ex", "-30.00ex", "-327.43ex", "-315.45in -332.93ex", "-82.50", "-0.02", "-100.00in"), (row.Descendants("CHARGED").Single().Attribute("SIGN")!.Value,
            Amounts(row, "PRICE_PER_UNIT"), Amounts(row, "ROW_TOTAL"), Amounts(row, "DISCOUNT/DISCOUNT_AMOUNT"), Amounts(sums, "ROWS_TOTAL"), Amounts(sums, "INVOICE_TOTAL"), Amounts(sums, "VAT_TOTAL"), One(sums, "ROUNDINGS"), Amounts(sums, "ADVANCE_PAYMENT")));
        InvoiceMessage back = InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(InvoiceType.CreditNote), Tx));
        Equal("it is read positive, as the model has it", (InvoiceType.CreditNote, 3.5m, 276.43m, 30m, 327.43m, 415.43m, 315.45m, 100m, 0.02m, 2, "", ""), (back.Invoice.Type, back.Invoice.Lines[0].Quantity, back.Invoice.Lines[0].NetAmount!.Value,
            back.Invoice.Lines[0].Allowances[0].Amount, back.Invoice.Totals!.Lines, back.Invoice.Totals.Gross, back.Invoice.Totals.Payable, back.Invoice.Prepaid, back.Invoice.Rounding, back.Invoice.PrecedingInvoices.Count, string.Join(", ", back.NotRead), Found(back.Invoice)));
        // A sender that marks the kind and leaves the signs as plus is read the same; the total says which way a file is.
        string minus = Plain.Replace("<INVOICE_TYPE>00<", "<INVOICE_TYPE>01<").Replace("<SUBJECT>LASKU<", "<CREDIT_INVOICE_NUMBER>70</CREDIT_INVOICE_NUMBER><SUBJECT>HYVITYSLASKU<").Replace("SIGN=\"+\"", "SIGN=\"-\"")
            .Replace("<CHARGED Q_UNIT", "<CHARGED SIGN=\"-\" Q_UNIT").Replace("<PRICE_PER_UNIT><AMOUNT SIGN=\"-\"", "<PRICE_PER_UNIT><AMOUNT SIGN=\"+\"");
        string plus = Plain.Replace("<INVOICE_TYPE>00<", "<INVOICE_TYPE>01<").Replace("<SUBJECT>LASKU<", "<CREDIT_INVOICE_NUMBER>70</CREDIT_INVOICE_NUMBER><SUBJECT>HYVITYSLASKU<");
        foreach ((string name, string xml) in new[] { ("minus", minus), ("plus", plus) })
        {
            Invoice read = Read(xml).Invoice;
            Equal($"a credit note of another sender, {name}", (InvoiceType.CreditNote, "70", 2m, 50m, 100m, 20m, 120m, 28.20m, 148.20m, ""), (read.Type, read.PrecedingInvoices.Single().Number, read.Lines[0].Quantity, read.Lines[0].UnitPrice, read.Lines[0].NetAmount!.Value,
                read.Lines[1].NetAmount!.Value, read.Totals!.Net, read.Totals.Vat, read.Totals.Payable, string.Join(' ', InvoiceXml.Check(read, Tx).Where(i => i.IsError && i.Rule.StartsWith("BR-CO", StringComparison.Ordinal)).Select(i => i.Rule))));
        }
    }

    private static void Characters()
    {
        // The guide wants the message in ISO-8859-1. What that has no byte for is a character reference, which is right XML and comes back as it was.
        byte[] bytes = InvoiceXml.Write(With(v => (v.Buyer.Address.Town, v.Notes[0]) = ("Košice", "Hinta 5 € / kpl, Åke & Öhman")), Tx);
        string text = Encoding.Latin1.GetString(bytes);
        Check("the message says it is in ISO-8859-1, and is", text.StartsWith("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?>\n<INVOICE_CENTER>", StringComparison.Ordinal) && bytes.AsSpan().IndexOf("Jyv\u00E4skyl\u00E4"u8.ToArray().AsSpan()) < 0
            && text.Contains("<POST_OFFICE>Jyväskylä</POST_OFFICE>", StringComparison.Ordinal) && !bytes.Contains((byte)'\r'), text[..80]);
        Check("a character beyond it is a reference", text.Contains("<POST_OFFICE>Ko&#x161;ice</POST_OFFICE>", StringComparison.Ordinal) && text.Contains("Hinta 5 &#x20AC; / kpl, Åke &amp; Öhman", StringComparison.Ordinal), text);
        Invoice back = InvoiceXml.Read(bytes).Invoice;
        Equal("and is read as the character", ("Košice", "Hinta 5 € / kpl, Åke & Öhman", "Jyväskylä"), (back.Buyer.Address.Town, back.Notes[0], back.DeliveryAddress!.Town));
        Equal("the sender is told, for not every receiver shows a reference", "warning ARKKI-TEAPPS-CHARACTERS: TEAPPSXML is written in ISO-8859-1, which has no '€' (FREE_TEXT). Such characters are written as character references, which a receiver may not show.",
            string.Join("; ", InvoiceXml.Check(With(v => v.Notes[0] = "Hinta 5 €"), Tx)));
        Equal("a text of ISO-8859-1 alone is not warned about", "", Found(With(v => v.Notes[0] = "Åke Öhman, Æble & Straße, 5 £ ½ §")));
    }

    private static void Limits()
    {
        Equal("a right invoice has no issues", "", string.Join("; ", InvoiceXml.Check(Invoices.Full(), Tx)));
        foreach ((string rules, string what, Action<Invoice> change) in new (string, string, Action<Invoice>)[]
        {
            ("ARKKI-TEAPPS-SENDER", "no electronic address of the seller", v => v.Seller.ElectronicAddress = null),
            ("", "no electronic address of the buyer", v => v.Buyer.ElectronicAddress = null),
            ("ARKKI-TEAPPS-LENGTH", "an invoice number of 36 characters", v => v.Number = new string('7', 36)),
            ("", "one of 35", v => v.Number = new string('7', 35)),
            ("ARKKI-TEAPPS-LENGTH", "an electronic address of 36 characters", v => v.Buyer.ElectronicAddress = new(new string('7', 36), "0216")),
            ("ARKKI-TEAPPS-LENGTH", "a note of 1025 characters", v => v.Notes[0] = new string('a', 1025)),
            ("ARKKI-TEAPPS-NUMBER", "a quantity of six decimals", v => (v.Lines[2].Quantity, v.Lines[2].NetAmount) = (1.000001m, 20)),
            ("ARKKI-TEAPPS-NUMBER", "a price of seven decimals", v => (v.Lines[2].UnitPrice, v.Lines[2].NetAmount) = (20.0000001m, 20)),
            ("ARKKI-TEAPPS-NUMBER", "an interest of five digits", v => v.LateInterestPercent = 10000),
            ("w:ARKKI-TEAPPS-ATTACHMENT", "a file, which travels beside the message", v => v.Attachments.Add(new("Tunnit", "Tuntilista") { FileName = "tunnit.csv", MediaType = "text/csv", Content = "a\n"u8.ToArray() })),
            ("ARKKI-TEAPPS-FILE-NAME w:ARKKI-TEAPPS-ATTACHMENT", "a file with a space in its name", v => v.Attachments.Add(new("Tunnit") { FileName = "tunnit 11.csv", MediaType = "text/csv", Content = "a\n"u8.ToArray() })),
            ("w:ARKKI-TEAPPS-ATTACHMENT", "an attachment that is neither a file nor a link", v => v.Attachments.Add(new("Liite 7", "Sopimus"))),
        })
            Equal($"{what}: {(rules.Length == 0 ? "fits" : rules)}", rules, string.Join(' ', Found(With(change)).Split(' ').Where(r => r.Contains("TEAPPS") || r.Length == 0)));
        Throws<InvalidOperationException>("an invoice that does not fit is not written", () => InvoiceXml.Write(With(v => v.Number = new string('7', 36)), Tx));
        Invoice files = With(v => v.Attachments.Add(new("Tunnit", "Tuntilista") { FileName = "tunnit.csv", MediaType = "text/csv", Content = "a;b\n1;2\n"u8.ToArray() }));
        XElement control = Invoice(Xml(files)).Element("CONTROL")!.Element("IMAGE_CONTROL")!;
        Equal("a file is named with its kind and what it is", ("VOUCHER_MEMO", "ORIGINAL", "tunnit.csv", "csv", "Tuntilista"), (control.Attribute("TYPE")!.Value, control.Attribute("SOURCE")!.Value, One(control, "IMAGE_FILE"),
            control.Element("IMAGE_FILE")!.Attribute("IMAGE_TYPE")!.Value, One(control, "IMAGE_DESCRIPTION")));
        Equal("and the sender is told to send it along", "warning ARKKI-TEAPPS-ATTACHMENT: TEAPPSXML carries its attachments as files beside the message, in the same package. Send with it: tunnit.csv.", string.Join("; ", InvoiceXml.Check(files, Tx)));
        Invoice back = InvoiceXml.Read(InvoiceXml.Write(files, Tx)).Invoice;
        Equal("it comes back as a name, for the file itself is elsewhere", ("https://konepaja.example/ohjeet", "tunnit.csv", "Tuntilista", "tunnit.csv", true), (back.Attachments[0].Link, back.Attachments[1].Id, back.Attachments[1].Description, back.Attachments[1].FileName,
            back.Attachments[1].Content is null));
        Equal("the interest on late payment has its place", "", Found(With(v => (v.LateInterestPercent, v.PaymentTerms) = (8, null))));
        Throws<ArgumentOutOfRangeException>("TEAPPSXML does not go inside a PDF", () => InvoicePdf.Embed(new Arkki.Pdf.PdfDocument(), Invoices.Full(), Tx));
    }

    private static void OtherSenders()
    {
        InvoiceMessage read = Read(Plain);
        Invoice v = read.Invoice;
        Equal("an older file: what it is", (Tx, "2.7.2", InvoiceType.Invoice, "77", new DateOnly(2026, 11, 24), new DateOnly(2026, 12, 8), "EUR", "13", "14 päivää netto", 10.5m, "Työmaa 12", "Kiitos tilauksesta."),
            (read.Format!.Value, read.Specification, v.Type, v.Number, v.IssueDate, v.DueDate!.Value, v.Currency, v.PaymentReference, v.PaymentTerms, v.LateInterestPercent!.Value, v.BuyerReference, v.Notes.Single()));
        // The heading the sender printed over the invoice, the heading of a group of rows and a country in words have no place in the model.
        Equal("what was not read", "HEADER/SUBJECT, RECEIVER/CUSTOMER_INFORMATION/ADDRESS/COUNTRY, ROWS/ROW/ARTICLE/ARTICLE_NAME", string.Join(", ", read.NotRead.Select(p => p.Replace("INVOICE_CENTER/CONTENT_FRAME/INVOICES/INVOICE/", ""))));
        Equal("the parties", ("Esimerkki Konepaja Oy", "1234567-1", "FI12345671", "Tampere", "FI", "TE003712345671", "003701011385", "Mallitilaaja Oy Ab Ostolaskut", "Jyväskylä", null, "003776543213", "OKOYFIHH"), (v.Seller.Name, v.Seller.CompanyId!.Value,
            v.Seller.VatNumber, v.Seller.Address.Town, v.Seller.Address.Country, v.Seller.ElectronicAddress!.Value, v.Seller.Operator, v.Buyer.Name, v.Buyer.Address.Town, v.Buyer.Address.Country, v.Buyer.ElectronicAddress!.Value, v.Buyer.Operator));
        Equal("the account", ("FI2112345600000785", "NDEAFIHH", 1), (v.Accounts[0].Number, v.Accounts[0].Bic, v.Accounts.Count));
        // A heading and a sub-total are no lines; a row that has its sum only with tax has the tax taken off.
        Equal("the rows", "1 KP-1 Koneistus 2 h HUR 50 100 Standard 25.5|2  Käsikirja 1 kpl C62 20 20 Standard 13.5",
            string.Join('|', v.Lines.Select(l => $"{l.Id} {l.SellerItemId} {l.Name} {InvoiceXmlTests.Dump(l.Quantity)} {l.UnitText} {l.Unit} {InvoiceXmlTests.Dump(l.UnitPrice)} {InvoiceXmlTests.Dump(l.NetAmount)} {l.VatCategory} {InvoiceXmlTests.Dump(l.VatRate)}")));
        Equal("the sums", (120m, 120m, 28.20m, 148.20m, 148.20m, "Standard 25.5 100 25.5|Standard 13.5 20 2.7"), (v.Totals!.Lines, v.Totals.Net, v.Totals.Vat, v.Totals.Gross, v.Totals.Payable,
            string.Join('|', v.Totals.VatBreakdown.Select(t => $"{t.Category} {InvoiceXmlTests.Dump(t.Rate)} {InvoiceXmlTests.Dump(t.Base)} {InvoiceXmlTests.Dump(t.Tax)}"))));
        // An older file does not say which list its electronic addresses are from, nor the country of the buyer as a code; its sums hold.
        Equal("what EN 16931 misses in it", "BR-62 BR-11 BR-63", string.Join(' ', InvoiceXml.Check(v, Tx).Where(i => i.IsError).Select(i => i.Rule).Distinct()));

        foreach ((string code, string what) in new[] { ("06", "an interest invoice"), ("09", "a reminder"), ("50", "an order") })
            Throws<NotSupportedException>($"{what} is named and not read", () => Read(Plain.Replace("<INVOICE_TYPE>00<", $"<INVOICE_TYPE>{code}<")));
        Equal("the code of EN 16931 says more than TEAPPSXML's own", InvoiceType.Prepayment, Read(Plain.Replace("<INVOICE_TYPE>00<", "<INVOICE_TYPE UNTDID_CODE=\"386\">00<")).Invoice.Type);
        Equal("an order told under its headings goes before the older places", ("PO-1", "Viite 9", "SO-2"), Read(Plain.Replace("<ORDER_REFERENCE>Työmaa 12</ORDER_REFERENCE>", "<ORDER_REFERENCE>Työmaa 12</ORDER_REFERENCE><ORDER_INFORMATION ORDER_TYPE=\"CO\">"
            + "<ORDER_NUMBER>PO-1</ORDER_NUMBER><ORDER_REFERENCE>Viite 9</ORDER_REFERENCE></ORDER_INFORMATION><ORDER_INFORMATION ORDER_TYPE=\"VN\"><ORDER_NUMBER>SO-2</ORDER_NUMBER></ORDER_INFORMATION>")).Invoice is var o
                ? (o.OrderReference, o.BuyerReference, o.SalesOrderReference) : default);
        // A message may hold many invoices: the first is read, and the others are told.
        string one = Plain[Plain.IndexOf("<INVOICE>", StringComparison.Ordinal)..(Plain.IndexOf("</INVOICE>", StringComparison.Ordinal) + 10)];
        InvoiceMessage first = Read(Plain.Replace("</INVOICE>", "</INVOICE>" + one.Replace("<INVOICE_ID>77<", "<INVOICE_ID>78<")));
        Check("of two invoices in a message the first is read and the other is told as not read", first.Invoice.Number == "77" && first.NotRead.Contains("INVOICE_CENTER/CONTENT_FRAME/INVOICES/INVOICE/HEADER/INVOICE_ID"), string.Join(", ", first.NotRead));
        Throws<InvalidDataException>("a message without an invoice", () => Read("<INVOICE_CENTER><CONTENT_FRAME><CF_CODE>CF01</CF_CODE></CONTENT_FRAME></INVOICE_CENTER>"));
        Throws<InvalidDataException>("a date that is none", () => Read(Plain.Replace("<DAY>24</DAY><MONTH>11</MONTH>", "<DAY>31</DAY><MONTH>11</MONTH>")));
        Throws<InvalidDataException>("an amount that is no number", () => Read(Plain.Replace(">148.20</AMOUNT><AMOUNT SIGN=\"+\" VAT=\"EXCLUDED\">120.00</AMOUNT></INVOICE_TOTAL>", ">paljon</AMOUNT></INVOICE_TOTAL>")));
    }
}
