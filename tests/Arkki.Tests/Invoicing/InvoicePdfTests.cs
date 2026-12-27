using System.Xml.Linq;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>An invoice as a PDF: what it says in each language, its codes for payment, and the hybrid of PDF and XML.</summary>
internal static class InvoicePdfTests
{
    private static readonly XNamespace Fx = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    public static void Run(bool validate = false)
    {
        foreach (InvoiceFormat format in new[] { InvoiceFormat.FacturX, InvoiceFormat.XRechnungCii })
        {
            byte[] pdf = Hybrid(Invoices.Full(), format, accessible: true);
            if (validate)
            {
                PdfA3bTests.Validate($"Invoice from the model, {format}", pdf, "3a");
                if (format == InvoiceFormat.FacturX) Mustang.Validate($"Invoice from the model, {format}", pdf);
                continue;
            }
            InvoiceMessage read = InvoiceXml.Read(pdf);
            Equal($"{format}: read from inside the PDF", (format, "2026-1042", 315.45m), (read.Format!.Value, read.Invoice.Number, read.Invoice.Totals!.Payable));
            PdfReader reader = PdfReader.Open(pdf);
            PdfAttachment inside = reader.GetAttachments().Single();
            Equal($"{format}: the attachment", (format == InvoiceFormat.FacturX ? "factur-x.xml" : "xrechnung.xml", PdfAttachmentRelationship.Alternative), (inside.Name, inside.Relationship));
            XElement xmp = XmpTests.Packet(pdf)!;
            Equal($"{format}: the metadata", format == InvoiceFormat.FacturX ? "INVOICE|factur-x.xml|1.0|EN 16931" : "INVOICE|xrechnung.xml|3.0|XRECHNUNG",
                string.Join('|', new[] { "DocumentType", "DocumentFileName", "Version", "ConformanceLevel" }.Select(n => xmp.Descendants(Fx + n).Single().Value)));
            External.QpdfClean($"Invoice from the model, {format}", pdf);
        }
        if (validate)
        {
            // The kinds of tax and the credit note, whose XML the validator counts through.
            foreach (VatCategory category in Enum.GetValues<VatCategory>().Except([VatCategory.CanaryIslands, VatCategory.CeutaMelilla]))
                Mustang.Validate($"Invoice from the model, {category}", Hybrid(OfKind(category), InvoiceFormat.FacturX, accessible: false));
            // Not Finvoice, which the validator does not know.
            foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>().Where(f => f != InvoiceFormat.Finvoice))
                foreach ((string name, Invoice invoice) in new[] { ("invoice", Invoices.Full()), ("credit note", Invoices.Full(InvoiceType.CreditNote)), ("German invoice", Invoices.German()) })
                    Mustang.Validate($"{format}, {name}", InvoiceXml.Write(invoice, format), ".xml");
            Mustang.Validate("Credit note from the model", Hybrid(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.FacturX, accessible: false));
            return;
        }

        Texts();
        Codes();
        byte[] once = InvoicePdf.Render(Invoices.Full(), Options()).ToArray();
        Check("the same invoice is the same PDF", once.AsSpan().SequenceEqual(InvoicePdf.Render(Invoices.Full(), Options()).ToArray()));
        Invoice many = Invoices.Full();
        for (int i = 0; i < 120; i++) many.Lines.Add(new() { Name = $"Rivi {i}", Description = "Kuvaus", UnitPrice = i, VatRate = 25.5m });
        PdfReader pages = PdfReader.Open(InvoicePdf.Render(many, Options()).ToArray());
        Check("a long invoice goes on, and its pages say which it is", pages.PageCount > 2 && pages.ExtractText(1).Contains("Lasku 2026-1042") && pages.ExtractText(1).Contains($"Sivu 2/{pages.PageCount}"), pages.ExtractText(1));

        Throws<ArgumentNullException>("Render: no invoice", () => InvoicePdf.Render(null!, Options()));
        Throws<ArgumentNullException>("Render: no options", () => InvoicePdf.Render(new Invoice(), null!));
        Throws<ArgumentOutOfRangeException>("options: no such language", () => _ = new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Language = (InvoiceLanguage)9 });
        Throws<ArgumentOutOfRangeException>("Embed: Finvoice does not go inside a PDF", () => InvoicePdf.Embed(new PdfDocument(), Invoices.Full(), InvoiceFormat.Finvoice));
        Throws<InvalidOperationException>("Embed: an invoice with errors", () => InvoicePdf.Embed(new PdfDocument(), new Invoice()));
        Check("an empty invoice can be looked at", PdfReader.Open(InvoicePdf.Render(new Invoice(), Options()).ToArray()).PageCount == 1);
    }

    internal static Invoice OfKind(VatCategory category)
    {
        Invoice v = Invoices.German(category, category == VatCategory.Standard ? 19 : 0);
        if (category == VatCategory.OutsideScope) (v.Seller.VatNumber, v.Buyer.VatNumber, v.Seller.CompanyId) = (null, null, new("HRB 1"));
        if (category == VatCategory.Exempt) v.VatExemptions.Add(new(category, "Steuerfrei nach § 4 UStG", "VATEX-EU-132"));
        if (category == VatCategory.IntraCommunity) (v.DeliveryDate, v.DeliveryAddress) = (new(2026, 11, 1), new() { Street = "Tie 1", PostCode = "00100", Town = "Helsinki", Country = "FI" });
        return v;
    }

    private static byte[] Hybrid(Invoice invoice, InvoiceFormat format, bool accessible)
    {
        PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Accessible = accessible, PdfA = accessible ? PdfAProfile.A3a : PdfAProfile.None });
        InvoicePdf.Embed(document, invoice, format);
        return document.ToArray();
    }

    private static InvoicePdfOptions Options(InvoiceLanguage language = InvoiceLanguage.Finnish) => new() { Font = TestData.Regular, BoldFont = TestData.Bold, Language = language };

    private static void Texts()
    {
        foreach ((InvoiceLanguage language, string[] words) in new (InvoiceLanguage, string[])[]
        {
            (InvoiceLanguage.Finnish, ["Lasku", "23.12.2026", "RF18 5390 0754 7034", "FI21 1234 5600 0007 85", "Maksettavaa EUR", "315,45", "Kausialennus 5 %", "Mallitilaaja Oy Ab", "kpl"]),
            (InvoiceLanguage.Swedish, ["Faktura", "2026-12-23", "Att betala EUR", "315,45"]), (InvoiceLanguage.English, ["Invoice", "23 Dec 2026", "To pay EUR", "315.45"]), (InvoiceLanguage.German, ["Rechnung", "23.12.2026", "Zahlbetrag EUR", "315,45"]),
        })
        {
            byte[] pdf = InvoicePdf.Render(Invoices.Full(), Options(language)).ToArray();
            string text = PdfReader.Open(pdf).ExtractText();
            string[] missing = [.. words.Where(w => !text.Contains(w))];
            Check($"{language}: the words and the numbers", missing.Length == 0, string.Join(", ", missing) + "\n" + text);
        }
        string credit = PdfReader.Open(InvoicePdf.Render(Invoices.Full(InvoiceType.CreditNote), Options()).ToArray()).ExtractText();
        Check("a credit note says so, names the invoice, and asks for no payment", credit.Contains("Hyvityslasku") && credit.Contains("2026-1001") && !credit.Contains("Maksettavaa") && !credit.Contains("FI21"), credit);
        string reverse = PdfReader.Open(InvoicePdf.Render(OfKind(VatCategory.ReverseCharge), Options(InvoiceLanguage.English)).ToArray()).ExtractText();
        Check("the reason for no tax is on the paper", reverse.Contains("AE: Reverse charge"), reverse);
    }

    private static void Codes()
    {
        Invoice v = Invoices.Full();
        Equal("QR code: a structured reference", "BCD|001|1|SCT|NDEAFIHH|Esimerkki Konepaja Oy|FI2112345600000785|EUR315.45||RF18539007547034", PaymentCodes.Qr(v)?.Replace('\n', '|'));
        Equal("bank barcode: version 5 for an RF reference", "5" + "2112345600000785" + "00031545" + "18" + "000000000539007547034" + "261223", PaymentCodes.BankBarcode(v));
        v.PaymentReference = "1004202611878";
        // The guide of the banks: version, account without FI, euros and cents, three zeros, the reference in twenty digits, the due date.
        Equal("bank barcode: version 4 for a national reference", "4" + "2112345600000785" + "00031545" + "000" + "00000001004202611878" + "261223", PaymentCodes.BankBarcode(v));
        v.PaymentReference = "Lasku 2026-1042";
        Equal("QR code: a message when there is no reference", "|Lasku 2026-1042", PaymentCodes.Qr(v)?.Replace('\n', '|')[^16..]);
        Check("no bank barcode without a reference", PaymentCodes.BankBarcode(v) is null);
        v.Currency = "SEK";
        Check("no codes in another currency", PaymentCodes.Qr(v) is null && PaymentCodes.BankBarcode(v) is null);
        Check("check digits: references", Iban.IsFinnishReference("1004 2026 11878") && !Iban.IsFinnishReference("1004202611879") && Iban.IsRf("RF18539007547034") && !Iban.IsRf("RF19539007547034"));
        Check("check digits: accounts", Iban.IsValid("SE45 5000 0000 0583 9825 7466") && Iban.IsValid("NO93 8601 1117 947") && !Iban.IsValid("SE45 5000 0000 0583 9825 7467"));
    }
}
