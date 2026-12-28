using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Writing and reading e-invoices: what goes out comes back in, in every format, and a hostile message ends in an exception.</summary>
internal static class InvoiceXmlTests
{
    private static readonly InvoiceFormat[] Formats = Enum.GetValues<InvoiceFormat>();

    public static void Run()
    {
        RoundTrips();
        CreditNotes();
        Structure();
        Finvoice();
        OtherSenders();
        NotRead();
        Encodings();
        Hostile();
    }

    /// <summary>Every property of an object in one text, so that two invoices are compared without naming each.</summary>
    internal static string Dump(object? value, params string[] without) => value switch
    {
        null => "-",
        string s => s,
        decimal d => d.ToString("0.############", CultureInfo.InvariantCulture),
        byte[] b => Convert.ToHexString(b),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable list => "[" + string.Join(",", list.Cast<object?>().Select(i => Dump(i, without))) + "]",
        _ => "{" + string.Join("; ", value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => !without.Contains(p.Name)).Select(p => p.Name + "=" + Dump(p.GetValue(value), without))) + "}",
    };

    private static void Same(string name, Invoice expected, Invoice actual, params string[] without)
    {
        string a = Dump(expected, without), b = Dump(actual, without);
        int at = a.Zip(b).TakeWhile(p => p.First == p.Second).Count();
        Check(name, a == b, $"expected …{a[Math.Max(0, at - 60)..Math.Min(a.Length, at + 80)]}… got …{b[Math.Max(0, at - 60)..Math.Min(b.Length, at + 80)]}…");
    }

    private static void RoundTrips()
    {
        foreach (InvoiceFormat format in Formats)
        {
            Invoice sent = Invoices.Full();
            if (format != InvoiceFormat.Finvoice) sent.Attachments.Add(new("Tunnit", "Tuntilista") { FileName = "tunnit.csv", MediaType = "text/csv", Content = "a;b\n1;2\n"u8.ToArray() });
            else sent.LateInterestPercent = 10.5m;
            byte[] xml = InvoiceXml.Write(sent, format);
            InvoiceMessage read = InvoiceXml.Read(xml);
            Equal($"{format}: the format is known again", format, read.Format);
            Equal($"{format}: nothing is left unread", "", string.Join(", ", read.NotRead));
            // What was calculated for the message is what the reader finds in it.
            foreach (InvoiceLine line in sent.Lines) line.NetAmount = line.CalculateNet();
            sent.Totals = sent.CalculateTotals();
            foreach (InvoiceAccount account in sent.Accounts.ToArray()) sent.Accounts[sent.Accounts.IndexOf(account)] = account with { Number = account.Number.Replace(" ", "") };
            // A reference for the bank is written without the spaces it has on paper.
            sent.PaymentReference = sent.PaymentReference!.Replace(" ", "");
            foreach (InvoiceLine line in sent.Lines) if (format == InvoiceFormat.Finvoice) line.UnitText ??= "kpl"; else line.UnitText = null;
            // Finvoice has one name for a link, and the other formats have no operators.
            if (format == InvoiceFormat.Finvoice) sent.Attachments[0] = new("Käyttöohjeet") { Link = sent.Attachments[0].Link };
            string[] without = format == InvoiceFormat.Finvoice ? [] : ["Operator"];
            Same($"{format}: the invoice comes back whole", sent, read.Invoice, without);
            Equal($"{format}: the read invoice has nothing wrong", "", string.Join("; ", InvoiceXml.Check(read.Invoice, format)));
            Check($"{format}: the same bytes when written again", InvoiceXml.Write(read.Invoice, format).AsSpan().SequenceEqual(xml));
            Check($"{format}: UTF-8 with LF and no mark", xml[0] == (byte)'<' && !xml.Contains((byte)'\r'));
        }
        // From one format to another through the model.
        Invoice finvoice = InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(), InvoiceFormat.Finvoice)).Invoice;
        Invoice peppol = InvoiceXml.Read(InvoiceXml.Write(finvoice, InvoiceFormat.PeppolBis)).Invoice;
        Equal("Finvoice to Peppol: the sums", Dump(finvoice.Totals), Dump(peppol.Totals));
        Equal("Finvoice to Peppol: the units are codes", "HUR,C62,C62", string.Join(',', peppol.Lines.Select(l => l.Unit)));
    }

    private static void CreditNotes()
    {
        foreach (InvoiceFormat format in Formats)
        {
            Invoice sent = Invoices.Full(InvoiceType.CreditNote);
            byte[] xml = InvoiceXml.Write(sent, format);
            Invoice read = InvoiceXml.Read(xml).Invoice;
            Equal($"{format}: a credit note keeps its type", InvoiceType.CreditNote, read.Type);
            Equal($"{format}: and its sums, positive", Dump(sent.CalculateTotals()), Dump(read.Totals));
            Equal($"{format}: and its due date and project", (sent.DueDate, sent.ProjectReference), (read.DueDate, read.ProjectReference));
            Equal($"{format}: and its quantities and discounts", "3.5,2500,1|30|10", string.Join(',', read.Lines.Select(l => Dump(l.Quantity))) + "|" + Dump(read.Lines[0].Allowances[0].Amount) + "|" + Dump(read.Allowances[0].Amount));
        }
        XElement ubl = Xml(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.PeppolBis);
        Equal("a credit note is a document of its own in UBL", ("CreditNote", "381", 3), (ubl.Name.LocalName, One(ubl, "CreditNoteTypeCode"), ubl.Elements().Count(e => e.Name.LocalName == "CreditNoteLine")));
        XElement fin = Xml(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.Finvoice);
        Equal("and negative in Finvoice", ("INV02", "-3,5", "-315,45", "86,1234"), (One(fin, "InvoiceTypeCode"), One(fin, "InvoicedQuantity"), One(fin, "EpiInstructedAmount"), One(fin, "UnitPriceAmount")));
        // Some banks and programs make a credit note with a negative price, and some with positive sums.
        string negativePrice = Encoding.UTF8.GetString(InvoiceXml.Write(Simple(InvoiceType.CreditNote), InvoiceFormat.Finvoice)).Replace(">-1</InvoicedQuantity>", ">1</InvoicedQuantity>").Replace(">100,00</UnitPriceAmount>", ">-100,00</UnitPriceAmount>");
        Invoice price = InvoiceXml.Read(Encoding.UTF8.GetBytes(negativePrice)).Invoice;
        Equal("a credit told in the price", (1m, 100m, 100m), (price.Lines[0].Quantity, price.Lines[0].UnitPrice, price.Lines[0].NetAmount));
        Invoice positive = InvoiceXml.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(InvoiceXml.Write(Simple(InvoiceType.Invoice), InvoiceFormat.Finvoice)).Replace("INV01", "INV02").Replace(">380<", ">381<"))).Invoice;
        Equal("a credit note with positive sums", (InvoiceType.CreditNote, 1m, 125.5m), (positive.Type, positive.Lines[0].Quantity, positive.Totals!.Payable));
    }

    private static Invoice Simple(InvoiceType type)
    {
        Invoice full = Invoices.Full(type);
        full.Lines.Clear(); full.Allowances.Clear(); full.Prepaid = full.Rounding = 0;
        full.Lines.Add(new() { Name = "Työ", UnitPrice = 100, VatRate = 25.5m });
        return full;
    }

    private static XElement Xml(Invoice invoice, InvoiceFormat format) => XElement.Parse(Encoding.UTF8.GetString(InvoiceXml.Write(invoice, format)));
    private static string One(XElement root, string name) => root.Descendants().First(e => e.Name.LocalName == name).Value;

    private static void Structure()
    {
        XElement ubl = Xml(Invoices.Full(), InvoiceFormat.PeppolBis);
        Equal("Peppol: what it follows", "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0|urn:fdc:peppol.eu:2017:poacc:billing:01:1.0", One(ubl, "CustomizationID") + "|" + One(ubl, "ProfileID"));
        Equal("XRechnung: what it follows", "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", One(Xml(Invoices.Full(), InvoiceFormat.XRechnungUbl), "CustomizationID"));
        Equal("UBL: the order the schema wants", "CustomizationID ProfileID ID IssueDate DueDate InvoiceTypeCode Note TaxPointDate DocumentCurrencyCode AccountingCost BuyerReference InvoicePeriod OrderReference BillingReference BillingReference ContractDocumentReference "
            + "AdditionalDocumentReference ProjectReference AccountingSupplierParty AccountingCustomerParty Delivery PaymentMeans PaymentMeans PaymentTerms AllowanceCharge AllowanceCharge TaxTotal LegalMonetaryTotal InvoiceLine InvoiceLine InvoiceLine",
            string.Join(' ', ubl.Elements().Select(e => e.Name.LocalName)));
        XElement sums = ubl.Elements().Single(e => e.Name.LocalName == "LegalMonetaryTotal");
        Equal("UBL: the sums", "LineExtensionAmount=327.43 TaxExclusiveAmount=332.93 TaxInclusiveAmount=415.43 AllowanceTotalAmount=10.00 ChargeTotalAmount=15.50 PrepaidAmount=100.00 PayableRoundingAmount=0.02 PayableAmount=315.45",
            string.Join(' ', sums.Elements().Select(e => e.Name.LocalName + "=" + e.Value)));
        int Times(XElement xml, string name) => xml.Descendants().Count(e => e.Name.LocalName == name);
        Equal("the date tax falls due and a credit note's due date are told once, with two rates and two accounts", (1, 1, 1),
            (Times(Xml(Invoices.Full(), InvoiceFormat.FacturX), "TaxPointDate"), Times(Xml(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.XRechnungCii), "TaxPointDate"),
             Times(Xml(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.PeppolBis), "PaymentDueDate")));
        Check("UBL: no element is empty", ubl.Descendants().All(e => e.HasElements || e.Value.Length > 0));
        XElement cii = Xml(Invoices.Full(), InvoiceFormat.FacturX);
        Equal("CII: the specification", "urn:cen.eu:en16931:2017", cii.Descendants().Single(e => e.Name.LocalName == "GuidelineSpecifiedDocumentContextParameter").Value);
        // Outside the scope of tax there is no rate at all, not a rate of zero.
        Invoice outside = Invoices.German(VatCategory.OutsideScope, 0);
        (outside.Seller.VatNumber, outside.Buyer.VatNumber, outside.Seller.CompanyId) = (null, null, new("HRB 1", null));
        Check("no rate outside the scope of tax", new[] { InvoiceFormat.XRechnungUbl, InvoiceFormat.FacturX }.All(f => !Xml(outside, f).Descendants().Any(e => e.Name.LocalName is "Percent" or "RateApplicablePercent")));
        Equal("a known reason is written by itself", ("VATEX-EU-AE", "Reverse charge"), (One(Xml(Invoices.German(VatCategory.ReverseCharge, 0), InvoiceFormat.XRechnungUbl), "TaxExemptionReasonCode"), One(Xml(Invoices.German(VatCategory.ReverseCharge, 0), InvoiceFormat.XRechnungUbl), "TaxExemptionReason")));
    }

    private static void Finvoice()
    {
        InvoiceMessage sample = InvoiceXml.Read(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "data", "finvoice-sample.xml")));
        Invoice v = sample.Invoice;
        Equal("a Finvoice of another sender: the invoice", ("20261187", new DateOnly(2026, 12, 7), "EUR", "1004202611878", "14 päivää netto", 10.0m), (v.Number, v.DueDate, v.Currency, v.PaymentReference, v.PaymentTerms, v.LateInterestPercent));
        Equal("the parties", ("Esimerkki Konepaja Oy", "1234567-1", "003712345671", "NDEAFIHH", "Mallitilaaja Oy Ab", "OKOYFIHH", "+358 40 123 4567"), (v.Seller.Name, v.Seller.CompanyId?.Value, v.Seller.ElectronicAddress?.Value, v.Seller.Operator, v.Buyer.Name, v.Buyer.Operator, v.Seller.Contact.Phone));
        Equal("the sums", (100884.58m, 25715.49m, 126600.07m, 126600.07m, 2), (v.Totals!.Net, v.Totals.Vat, v.Totals.Gross, v.Totals.Payable, v.Totals.VatBreakdown.Count));
        Equal("the first row, whose quantity is what was delivered", ("Koneistus, CNC-sorvaus", 3m, "HUR", "h", 86m, 258m), (v.Lines[0].Name, v.Lines[0].Quantity, v.Lines[0].Unit, v.Lines[0].UnitText, v.Lines[0].UnitPrice, v.Lines[0].NetAmount));
        Equal("the account to pay to", new InvoiceAccount("FI2112345600000785", "NDEAFIHH"), v.Accounts.Single());
        Equal("the version", ("3.0", InvoiceFormat.Finvoice), (sample.Specification, sample.Format));
        Check("what has no place in the model is told", sample.NotRead.Contains("Finvoice/SellerInformationDetails/SellerWebaddressIdentifier"), string.Join(", ", sample.NotRead));

        // The schema has a limit for every text, and what does not fit is said and not cut.
        Invoice longs = Invoices.Full();
        longs.Number = new string('9', 21); longs.Lines[0].Name = new string('x', 101); longs.Lines[1].UnitPrice = 0.123456m; longs.Accounts.Clear(); longs.PaymentReference = "Lasku 5"; longs.Buyer.Address.PostCode = null;
        string[] rules = [.. InvoiceXml.Check(longs, InvoiceFormat.Finvoice).Where(i => i.IsError).Select(i => i.Rule).Distinct().Order(StringComparer.Ordinal)];
        Equal("Finvoice: what does not fit", "ARKKI-FINVOICE-ACCOUNT ARKKI-FINVOICE-ADDRESS ARKKI-FINVOICE-LENGTH ARKKI-FINVOICE-PRICE ARKKI-FINVOICE-REFERENCE", string.Join(' ', rules));
        Invoice terms = Invoices.Full();
        terms.PaymentTerms = "Maksu kolmenkymmenen päivän kuluessa laskun päiväyksestä, ja sen jälkeen viivästyskorko korkolain mukaan.";
        Equal("Finvoice: long terms go on two rows and come back as one", terms.PaymentTerms, InvoiceXml.Read(InvoiceXml.Write(terms, InvoiceFormat.Finvoice)).Invoice.PaymentTerms);
        Invoice alone = Invoices.Full();
        alone.Buyer.Operator = null;
        Check("Finvoice: addresses only as a pair", InvoiceXml.Check(alone, InvoiceFormat.Finvoice).Any(i => i is { Rule: "ARKKI-FINVOICE-ADDRESS", IsError: false }) && !Encoding.UTF8.GetString(InvoiceXml.Write(alone, InvoiceFormat.Finvoice)).Contains("MessageTransmissionDetails"));

        // Rows of text, and older messages without codes for the tax.
        string old = Encoding.UTF8.GetString(InvoiceXml.Write(Simple(InvoiceType.Invoice), InvoiceFormat.Finvoice)).Replace("<RowVatCode>S</RowVatCode>", "").Replace("<InvoiceTypeCodeUN>380</InvoiceTypeCodeUN>", "")
            .Replace("</InvoiceRow>", "</InvoiceRow><InvoiceRow><RowFreeText>Toimitettu varastolle</RowFreeText></InvoiceRow>");
        Invoice older = InvoiceXml.Read(Encoding.UTF8.GetBytes(old)).Invoice;
        Equal("Finvoice: a row of text belongs to the one before", (1, "Toimitettu varastolle", VatCategory.Standard), (older.Lines.Count, older.Lines[0].Note, older.Lines[0].VatCategory));
        Throws<NotSupportedException>("Finvoice: a reminder is not an invoice", () => InvoiceXml.Read(Encoding.UTF8.GetBytes(old.Replace("INV01", "INV08"))));
        Throws<NotSupportedException>("Finvoice: a cancellation is not one either", () => InvoiceXml.Read(Encoding.UTF8.GetBytes(old.Replace(">Original<", ">Cancel<"))));
    }

    /// <summary>Messages as other senders write them: amounts with tax only, discounts as percentages or in the price, a payee that is not the seller.</summary>
    private static void OtherSenders()
    {
        static Invoice Changed(Invoice invoice, InvoiceFormat format, Action<XElement> change)
        {
            XElement root = Xml(invoice, format);
            change(root);
            return InvoiceXml.Read(Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting))).Invoice;
        }
        static XElement In(XElement root, string name) => root.Descendants().First(e => e.Name.LocalName == name);

        Invoice gross = Changed(Simple(InvoiceType.Invoice), InvoiceFormat.Finvoice, r => { In(r, "RowVatExcludedAmount").Remove(); In(r, "RowVatAmount").Remove(); });
        Equal("Finvoice: a row that tells only its amount with tax has the tax taken off", 100.00m, gross.Lines[0].NetAmount);

        Invoice percent = Changed(Simple(InvoiceType.Invoice), InvoiceFormat.Finvoice, r =>
        {
            XElement row = In(r, "InvoiceRow");
            (In(row, "InvoicedQuantity").Value, In(row, "UnitPriceAmount").Value, In(row, "RowVatExcludedAmount").Value) = ("10", "20,00", "180,00");
            row.Add(new XElement("RowDiscountPercent", "10"));
        });
        Equal("Finvoice: a discount told only as a percentage is an allowance", (20m, 10m, 20m, 200m), (percent.Lines[0].UnitPrice, percent.Lines[0].Allowances.Single().Percent, percent.Lines[0].Allowances[0].Amount, percent.Lines[0].Allowances[0].BaseAmount));
        Invoice inPrice = Changed(Simple(InvoiceType.Invoice), InvoiceFormat.Finvoice, r => In(r, "UnitPriceAmount").AddAfterSelf(new XElement("UnitPriceDiscountAmount", "10,00"), new XElement("UnitPriceNetAmount", "90,00")));
        Equal("Finvoice: the price after a discount in the price is the price", 90m, inPrice.Lines[0].UnitPrice);

        Invoice factored = Simple(InvoiceType.Invoice);
        factored.Accounts[0] = new(factored.Accounts[0].Number, null, "Rahoitus Oy");
        Equal("Finvoice: who is paid, when it is not the seller, comes back", "Rahoitus Oy", InvoiceXml.Read(InvoiceXml.Write(factored, InvoiceFormat.Finvoice)).Invoice.Accounts[0].Name);
        factored.Accounts[0] = new(factored.Accounts[0].Number, "NDEAFIHH");
        Equal("Finvoice: the seller is no payee of its own", null, InvoiceXml.Read(InvoiceXml.Write(factored, InvoiceFormat.Finvoice)).Invoice.Accounts[0].Name);

        Invoice credit = Simple(InvoiceType.CreditNote);
        credit.Allowances.Add(new() { Amount = 100, Reason = "Hyvitys", VatRate = 25.5m });
        Invoice back = InvoiceXml.Read(InvoiceXml.Write(credit, InvoiceFormat.Finvoice)).Invoice;
        Equal("Finvoice: a credit note of nothing to pay keeps its signs", (1m, 100m, 100m), (back.Lines[0].Quantity, back.Lines[0].NetAmount, back.Allowances.Single().Amount));

        InvoiceMessage meter = InvoiceXml.Read(Encoding.UTF8.GetBytes(Xml(Simple(InvoiceType.Invoice), InvoiceFormat.PeppolBis).ToString(SaveOptions.DisableFormatting)
            .Replace("<cac:AccountingSupplierParty>", "<cac:AdditionalDocumentReference><cbc:ID schemeID=\"AUN\">METER-77</cbc:ID><cbc:DocumentTypeCode>130</cbc:DocumentTypeCode></cac:AdditionalDocumentReference><cac:AccountingSupplierParty>")));
        Check("UBL: the object that was invoiced is no attachment, and is told as not read", !meter.Invoice.Attachments.Any(a => a.Id == "METER-77") && meter.NotRead.Contains("Invoice/AdditionalDocumentReference/ID"), string.Join(", ", meter.NotRead));

        string ubl = Encoding.UTF8.GetString(InvoiceXml.Write(Simple(InvoiceType.Invoice), InvoiceFormat.PeppolBis));
        Check("UBL: the amount to pay is there to be changed", ubl.Contains(">125.50</cbc:PayableAmount>", StringComparison.Ordinal));
        Throws<InvalidDataException>("UBL: a comma is no part of a number", () => InvoiceXml.Read(Encoding.UTF8.GetBytes(ubl.Replace(">125.50</cbc:PayableAmount>", ">125,50</cbc:PayableAmount>"))));
        Equal("UBL: the scheme of the tax in small letters is the same scheme", Simple(InvoiceType.Invoice).Seller.VatNumber, InvoiceXml.Read(Encoding.UTF8.GetBytes(ubl.Replace("<cbc:ID>VAT</cbc:ID>", "<cbc:ID>vat</cbc:ID>"))).Invoice.Seller.VatNumber);

        Invoice spaced = Simple(InvoiceType.Invoice);
        spaced.PaymentReference = "RF18 5390 0754 7034";
        Equal("a reference for the bank goes without its spaces", ("RF18539007547034", "RF18539007547034"), (One(Xml(spaced, InvoiceFormat.PeppolBis), "PaymentID"), One(Xml(spaced, InvoiceFormat.FacturX), "PaymentReference")));

        Invoice left = Simple(InvoiceType.Invoice);
        left.Accounts.Add(new("FI2112345600000785"));
        left.Attachments.Add(new("Toimituslista 55", "Lähetyslista"));
        string[] told = [.. InvoiceXml.Check(left, InvoiceFormat.Finvoice).Where(i => !i.IsError).Select(i => i.Rule)];
        Check("Finvoice: what is left out is told", told.Contains("ARKKI-FINVOICE-ACCOUNT-BIC") && told.Contains("ARKKI-FINVOICE-ATTACHMENT"), string.Join(' ', told));

        // The schema wants a name and an address of where the goods go. One given without the other is written with the
        // buyer's, and what is the buyer's does not come back as something that was said of the delivery.
        Invoice named = Simple(InvoiceType.Invoice), placed = Simple(InvoiceType.Invoice);
        (named.DeliveryName, named.DeliveryAddress, placed.DeliveryName) = ("Varasto 2", null, null);
        placed.DeliveryAddress = new() { Street = "Varastotie 1", PostCode = "40320", Town = "Jyväskylä", Country = "FI" };
        Invoice nameBack = InvoiceXml.Read(InvoiceXml.Write(named, InvoiceFormat.Finvoice)).Invoice, placeBack = InvoiceXml.Read(InvoiceXml.Write(placed, InvoiceFormat.Finvoice)).Invoice;
        Equal("Finvoice: a delivery with a name only comes back as it was", ("Varasto 2", null), (nameBack.DeliveryName, nameBack.DeliveryAddress?.Street));
        Equal("Finvoice: a delivery with an address only comes back as it was", (null, "Varastotie 1"), (placeBack.DeliveryName, placeBack.DeliveryAddress?.Street));

        // The name of an account has up to 70 characters, and a unit in words up to 14.
        Invoice account = Simple(InvoiceType.Invoice);
        account.Accounts[0] = account.Accounts[0] with { Name = "Esimerkki Konepaja Oy, asiakasvarojen tili 2" };
        Equal("Finvoice: an account's name of 44 characters fits", "", string.Join(' ', InvoiceXml.Check(account, InvoiceFormat.Finvoice).Where(i => i.IsError).Select(i => i.Rule)));
        Invoice unit = Simple(InvoiceType.Invoice);
        unit.Lines[0].UnitText = "kuormalavallinen";
        Equal("Finvoice: a unit of 16 characters does not", "ARKKI-FINVOICE-LENGTH", string.Join(' ', InvoiceXml.Check(unit, InvoiceFormat.Finvoice).Where(i => i.IsError).Select(i => i.Rule)));

        // "t" is an hour to some and a tonne to others, so it is not taken for either; a tonne that is written comes back a tonne.
        Invoice tonnes = Simple(InvoiceType.Invoice);
        tonnes.Lines[0].Unit = "TNE";
        string heavy = Encoding.UTF8.GetString(InvoiceXml.Write(tonnes, InvoiceFormat.Finvoice));
        Equal("Finvoice: tonnes without their code are not hours", null, InvoiceXml.Read(Encoding.UTF8.GetBytes(heavy.Replace(" QuantityUnitCodeUN=\"TNE\"", ""))).Invoice.Lines[0].Unit);
        Check("the test took the code away", heavy.Contains(" QuantityUnitCodeUN=\"TNE\""));
    }

    private static void NotRead()
    {
        string xml = Encoding.UTF8.GetString(InvoiceXml.Write(Invoices.Full(), InvoiceFormat.PeppolBis));
        string more = xml.Replace("<cac:ContractDocumentReference>", "<cac:OriginatorDocumentReference><cbc:ID>T-1</cbc:ID></cac:OriginatorDocumentReference><cac:ContractDocumentReference>");
        Equal("an element without a place in the model is told", "Invoice/OriginatorDocumentReference/ID", string.Join(", ", InvoiceXml.Read(Encoding.UTF8.GetBytes(more)).NotRead));
        InvoiceMessage plain = InvoiceXml.Read(Encoding.UTF8.GetBytes(xml.Replace("#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0", "")));
        Equal("UBL of another specification has no format of its own", ((InvoiceFormat?)null, "urn:cen.eu:en16931:2017"), (plain.Format, plain.Specification));
        Check("the XML that was read is kept", InvoiceXml.Read(Encoding.UTF8.GetBytes(xml)).Xml.Span.SequenceEqual(Encoding.UTF8.GetBytes(xml)));

        // What a message follows is what Arkki writes for its format, unless the message is of another release.
        foreach (InvoiceFormat format in Formats)
            Equal($"{format}: a message says what Arkki writes for the format", InvoiceXml.SpecificationOf(format), InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(), format)).Specification);
        Equal("the identifiers", "3.0|urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0|urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0|urn:cen.eu:en16931:2017",
            string.Join('|', new[] { InvoiceFormat.Finvoice, InvoiceFormat.PeppolBis, InvoiceFormat.XRechnungCii, InvoiceFormat.FacturX }.Select(InvoiceXml.SpecificationOf)));
        InvoiceMessage older = InvoiceXml.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(InvoiceXml.Write(Invoices.German(), InvoiceFormat.XRechnungUbl)).Replace("xrechnung_3.0", "xrechnung_2.3")));
        Check("an XRechnung of an earlier release is XRechnung, and is told apart by what it follows", older.Format == InvoiceFormat.XRechnungUbl && older.Specification != InvoiceXml.SpecificationOf(InvoiceFormat.XRechnungUbl));
        Throws<ArgumentOutOfRangeException>("no such format has a specification", () => InvoiceXml.SpecificationOf((InvoiceFormat)9));
    }

    private static void Encodings()
    {
        string xml = Encoding.UTF8.GetString(InvoiceXml.Write(Invoices.Full(), InvoiceFormat.Finvoice)).Replace("Rahti", "Rahti €");
        Encoding latin9 = CodePagesEncodingProvider.Instance.GetEncoding("iso-8859-15")!;
        byte[] single = latin9.GetBytes(xml.Replace("utf-8", "ISO-8859-15"));
        Equal("ISO-8859-15, as banks send it", ("Åke Öhman", "Rahti €"), (InvoiceXml.Read(single).Invoice.Buyer.Contact.Name, InvoiceXml.Read(single).Invoice.Allowances[1].Reason));
        byte[] envelope = [.. "<?xml version=\"1.0\" encoding=\"UTF-8\"?><SOAP-ENV:Envelope xmlns:SOAP-ENV=\"http://schemas.xmlsoap.org/soap/envelope/\"><SOAP-ENV:Body/></SOAP-ENV:Envelope>\n"u8, .. single];
        Equal("behind a SOAP envelope", "Åke Öhman", InvoiceXml.Read(envelope).Invoice.Buyer.Contact.Name);
        Equal("UTF-16 with a mark", "Åke Öhman", InvoiceXml.Read([0xFF, 0xFE, .. Encoding.Unicode.GetBytes(xml.Replace("utf-8", "utf-16"))]).Invoice.Buyer.Contact.Name);
        Equal("UTF-8 with a mark", "Åke Öhman", InvoiceXml.Read([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(xml)]).Invoice.Buyer.Contact.Name);
        Throws<InvalidDataException>("bytes that are not the encoding they claim", () => InvoiceXml.Read(Encoding.Latin1.GetBytes(xml)));
        Throws<NotSupportedException>("an unknown encoding", () => InvoiceXml.Read(Encoding.UTF8.GetBytes(xml.Replace("utf-8", "x-klingon"))));
    }

    private static void Hostile()
    {
        Throws<ArgumentNullException>("no file", () => InvoiceXml.Read(null!));
        Throws<ArgumentNullException>("no invoice", () => InvoiceXml.Write(null!, InvoiceFormat.PeppolBis));
        Throws<ArgumentOutOfRangeException>("no such format", () => InvoiceXml.Check(new Invoice(), (InvoiceFormat)9));
        foreach ((string name, string xml) in new[]
        {
            ("nothing", ""), ("not XML", "hello"), ("another XML", "<html/>"), ("an invoice of no namespace", "<Invoice/>"), ("half a message", "<Finvoice><InvoiceDetails>"), ("an empty Finvoice", "<Finvoice/>"),
            ("a document type", "<!DOCTYPE Finvoice [<!ENTITY a \"b\">]><Finvoice>&a;</Finvoice>"), ("an outside entity", "<!DOCTYPE Finvoice [<!ENTITY a SYSTEM \"file:///c:/windows/win.ini\">]><Finvoice>&a;</Finvoice>"),
            ("nesting without end", string.Concat(Enumerable.Repeat("<a>", 100_000))),
        }) Throws<InvalidDataException>($"{name} is refused", () => InvoiceXml.Read(Encoding.UTF8.GetBytes(xml)));
        Throws<NotSupportedException>("ZUGFeRD 1.0 is named", () => InvoiceXml.Read("<CrossIndustryDocument/>"u8.ToArray()));
        Throws<InvalidDataException>("a PDF without an invoice inside", () => { var d = new PdfDocument(); d.AddPage(); InvoiceXml.Read(d.ToArray()); });

        // Any one element broken: an exception of the three, or an invoice, but nothing else.
        var random = new Random(20261227);
        string[] values = ["", "-", "99999999999999999999999999999", "79228162514264337593543950335", "0.0000000000000000000000000001", "NaN", "1e9", "2026-13-40", "\u20AC", "AE", "381", new string('7', 5000)];
        foreach (InvoiceFormat format in Formats)
        {
            byte[] good = InvoiceXml.Write(Invoices.Full(), format);
            int leaves = XElement.Parse(Encoding.UTF8.GetString(good)).Descendants().Count(e => !e.HasElements);
            string? wrong = null;
            for (int i = 0; i < 400 && wrong is null; i++)
            {
                XElement root = XElement.Parse(Encoding.UTF8.GetString(good));
                XElement leaf = root.Descendants().Where(e => !e.HasElements).ElementAt(random.Next(leaves));
                if (random.Next(4) == 0) (leaf.Parent == root ? leaf : leaf.Parent!).Remove(); else leaf.Value = values[random.Next(values.Length)];
                try
                {
                    Invoice read = InvoiceXml.Read(Encoding.UTF8.GetBytes(root.ToString())).Invoice;
                    // Whatever is found in what is left of the invoice is found at a place the invoice has.
                    foreach (InvoiceFormat other in Formats)
                        foreach (InvoiceIssue issue in InvoiceXml.Check(read, other))
                            if (InvoiceRulesTests.Misplaced(read, issue) is { } why) wrong ??= $"{leaf.Name.LocalName}: {issue.Rule} at {issue.Path}: {why}";
                }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException) { }
                catch (Exception e) { wrong = $"{leaf.Name.LocalName}: {e}"; }
            }
            Check($"{format}: a broken element never ends in anything else", wrong is null, wrong ?? "");
        }
    }
}
