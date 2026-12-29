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
        // Every profile of the Cross Industry Invoice goes inside a PDF, each under the name and the relationship its profile has.
        foreach ((InvoiceFormat format, string level) in new[] { (InvoiceFormat.FacturXMinimum, "MINIMUM"), (InvoiceFormat.FacturXBasicWl, "BASIC WL"), (InvoiceFormat.FacturXBasic, "BASIC"), (InvoiceFormat.FacturX, "EN 16931"),
            (InvoiceFormat.FacturXExtended, "EXTENDED"), (InvoiceFormat.XRechnungCii, "XRECHNUNG") })
        {
            byte[] pdf = Hybrid(Invoices.For(format), format, accessible: true);
            if (validate)
            {
                PdfA3bTests.Validate($"Invoice from the model, {format}", pdf, "3a");
                Mustang.Validate($"Invoice from the model, {format}", pdf);
                continue;
            }
            InvoiceMessage read = InvoiceXml.Read(pdf);
            Equal($"{format}: read from inside the PDF", (format, "2026-1042", format is InvoiceFormat.FacturXBasic or InvoiceFormat.FacturXBasicWl ? 315.43m : 315.45m), (read.Format!.Value, read.Invoice.Number, read.Invoice.Totals!.Payable));
            PdfReader reader = PdfReader.Open(pdf);
            PdfAttachment inside = reader.GetAttachments().Single();
            // The two profiles without lines are not the whole invoice, so their message is data beside the page and no alternative to it.
            bool xrechnung = format == InvoiceFormat.XRechnungCii, part = format is InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl;
            Equal($"{format}: the attachment", (xrechnung ? "xrechnung.xml" : "factur-x.xml", part ? PdfAttachmentRelationship.Data : PdfAttachmentRelationship.Alternative), (inside.Name, inside.Relationship));
            XElement xmp = XmpTests.Packet(pdf)!;
            Equal($"{format}: the metadata", xrechnung ? "INVOICE|xrechnung.xml|3.0|XRECHNUNG" : $"INVOICE|factur-x.xml|1.0|{level}",
                string.Join('|', new[] { "DocumentType", "DocumentFileName", "Version", "ConformanceLevel" }.Select(n => xmp.Descendants(Fx + n).Single().Value)));
            External.QpdfClean($"Invoice from the model, {format}", pdf);
        }
        if (validate)
        {
            // The kinds of tax and the credit note, whose XML the validator counts through.
            foreach (VatCategory category in Enum.GetValues<VatCategory>().Except([VatCategory.CanaryIslands, VatCategory.CeutaMelilla]))
                Mustang.Validate($"Invoice from the model, {category}", Hybrid(OfKind(category), InvoiceFormat.FacturX, accessible: false));
            // Only what the validator knows: UBL and the Cross Industry Invoice.
            foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>().Where(Validated))
                foreach ((string name, Invoice invoice) in new[] { ("invoice", Invoices.For(format)), ("credit note", Invoices.For(format, InvoiceType.CreditNote)), ("German invoice", Invoices.German()) })
                    Mustang.Validate($"{format}, {name}", InvoiceXml.Write(invoice, format), ".xml");
            Mustang.Validate("Credit note from the model", Hybrid(Invoices.Full(InvoiceType.CreditNote), InvoiceFormat.FacturX, accessible: false));
            // Finvoice, which Mustang does not know, is held against the schema of its publisher.
            foreach ((string name, Invoice invoice) in new[] { ("invoice", Invoices.Full()), ("credit note", Invoices.Full(InvoiceType.CreditNote)), ("German invoice", Invoices.German()) }.Concat(Others().Select(o => (o.Name, o.Make()))))
                Schemas.Validate($"Finvoice, {name}", InvoiceXml.Write(invoice, InvoiceFormat.Finvoice), Schemas.Finvoice);
            foreach ((string name, Func<Invoice> make) in Others())
                foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>().Where(Validated))
                {
                    Invoice invoice = Fitted(make(), format);
                    // Peppol takes an invoice and a credit note, and of the other kinds only the prepayment.
                    if (format == InvoiceFormat.PeppolBis && invoice.Type is InvoiceType.Partial or InvoiceType.Corrected or InvoiceType.SelfBilled) continue;
                    Mustang.Validate($"{format}, {name}", InvoiceXml.Write(invoice, format), ".xml");
                }
            return;
        }

        // What the validator is asked about is written and read back here too, where there is no validator.
        foreach ((string name, Func<Invoice> make) in Others())
            foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>())
            {
                Invoice invoice = Fitted(make(), format);
                if (format == InvoiceFormat.PeppolBis && invoice.Type is InvoiceType.Partial or InvoiceType.Corrected or InvoiceType.SelfBilled) continue;
                Invoice back = InvoiceXml.Read(InvoiceXml.Write(invoice, format)).Invoice;
                Equal($"{format}, {name}: comes back with its sums and rows", (invoice.Number, invoice.Type, Sums(invoice), format is InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl ? 0 : invoice.Lines.Count),
                    (back.Number, back.Type, Sums(back), back.Lines.Count));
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

    /// <summary>
    /// Invoices the validator has more to say of: each kind there is, one of another sender on its way from Finvoice to the
    /// European formats, a delivery of which only a part is said, none at all, and an invoice of many rows.
    /// </summary>
    private static IEnumerable<(string Name, Func<Invoice> Make)> Others()
    {
        foreach (InvoiceType type in Enum.GetValues<InvoiceType>().Except([InvoiceType.Invoice, InvoiceType.CreditNote])) yield return ($"an invoice of the kind {type}", () => Invoices.Full(type));
        yield return ("a Finvoice of another sender", () => InvoiceXml.Read(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "data", "finvoice-sample.xml"))).Invoice);
        yield return ("a delivery with a name only", () => With(v => v.DeliveryAddress = null));
        yield return ("a delivery with an address only", () => With(v => v.DeliveryName = null));
        yield return ("no delivery", () => With(v => (v.DeliveryName, v.DeliveryAddress, v.DeliveryDate) = (null, null, null)));
        yield return ("an invoice of many rows", () => With(v => { for (int i = 0; i < 120; i++) v.Lines.Add(new() { Name = $"Rivi {i}", UnitPrice = i, VatRate = 25.5m }); }));
        yield return ("a corrected German invoice", () => { Invoice v = Invoices.German(); v.Type = InvoiceType.Corrected; v.PrecedingInvoices.Add(new("R-0", new(2026, 10, 1))); return v; });

        static Invoice With(Action<Invoice> change) { Invoice v = Invoices.Full(); change(v); return v; }
    }

    /// <summary>True for the formats Mustang validates; Finvoice, the Estonian e-invoice and TEAPPSXML it does not know.</summary>
    private static bool Validated(InvoiceFormat format) => format is not (InvoiceFormat.Finvoice or InvoiceFormat.EstonianEInvoice or InvoiceFormat.TeappsXml);

    /// <summary>
    /// An invoice as a format can carry it: the profiles Basic and Basic WL of Factur-X have no place for a rounding, the
    /// Estonian e-invoice has twenty characters for the buyer's reference and needs the registry code of the seller, and
    /// TEAPPSXML needs the seller's electronic address.
    /// </summary>
    private static Invoice Fitted(Invoice invoice, InvoiceFormat format)
    {
        if (format is InvoiceFormat.FacturXBasic or InvoiceFormat.FacturXBasicWl) invoice.Rounding = 0;
        if (format == InvoiceFormat.TeappsXml) invoice.Seller.ElectronicAddress ??= new("003712345671", "0216");
        if (format != InvoiceFormat.EstonianEInvoice) return invoice;
        if (invoice.BuyerReference is { Length: > 20 } reference) invoice.BuyerReference = reference[..20].Trim();
        invoice.Seller.CompanyId ??= new("HRB 1");
        return invoice;
    }

    private static (decimal, decimal, decimal) Sums(Invoice v) => (v.Sums.Net, v.Sums.Vat, v.Sums.Payable);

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
        // The headings of the table of taxes stand on one line each, also the longest, which is the German one.
        foreach (InvoiceLanguage language in Enum.GetValues<InvoiceLanguage>())
        {
            PdfReader printed = PdfReader.Open(InvoicePdf.Render(Invoices.Full(), Options(language)).ToArray());
            string heading = language switch
            {
                InvoiceLanguage.Finnish => "Veron peruste", InvoiceLanguage.Swedish => "Underlag", InvoiceLanguage.English => "Taxable amount", InvoiceLanguage.Estonian => "Maksustatav summa", InvoiceLanguage.French => "Base HT", _ => "Bemessungsgrundlage",
            };
            Check($"{language}: the heading of the tax table is on one line", printed.FindText(0, heading).Count > 0, printed.ExtractText(0));
        }
        foreach ((InvoiceLanguage language, string[] words) in new (InvoiceLanguage, string[])[]
        {
            (InvoiceLanguage.Finnish, ["Lasku", "23.12.2026", "RF18 5390 0754 7034", "FI21 1234 5600 0007 85", "Maksettavaa EUR", "315,45", "Kausialennus 5 %", "Mallitilaaja Oy Ab", "kpl"]),
            (InvoiceLanguage.Swedish, ["Faktura", "2026-12-23", "Att betala EUR", "315,45"]), (InvoiceLanguage.English, ["Invoice", "23 Dec 2026", "To pay EUR", "315.45"]), (InvoiceLanguage.German, ["Rechnung", "23.12.2026", "Zahlbetrag EUR", "315,45"]),
            (InvoiceLanguage.Estonian, ["Arve", "23.12.2026", "Tasuda EUR", "315,45", "Käibemaks", "Makseandmed"]), (InvoiceLanguage.French, ["Facture", "23/12/2026", "Net à payer EUR", "315,45", "Total HT", "Paiement"]),
        })
        {
            byte[] pdf = InvoicePdf.Render(Invoices.Full(), Options(language)).ToArray();
            string text = PdfReader.Open(pdf).ExtractText();
            string[] missing = [.. words.Where(w => !text.Contains(w))];
            Check($"{language}: the words and the numbers", missing.Length == 0, string.Join(", ", missing) + "\n" + text);
        }
        string credit = PdfReader.Open(InvoicePdf.Render(Invoices.Full(InvoiceType.CreditNote), Options()).ToArray()).ExtractText();
        Check("a credit note says so, names the invoice, and asks for no payment", credit.Contains("Hyvityslasku") && credit.Contains("2026-1001") && !credit.Contains("Maksettavaa") && !credit.Contains("FI21"), credit);
        // A Finnish reference number is printed in groups of five; an Estonian one has the same check digit and is one piece.
        Invoice estonian = EstonianInvoiceTests.Estonian();
        estonian.PaymentReference = "12345672";
        Invoice finnish = Invoices.Full();
        finnish.PaymentReference = "12345672";
        Equal("a reference number as its country writes it", (true, true), (PdfReader.Open(InvoicePdf.Render(estonian, Options(InvoiceLanguage.Estonian)).ToArray()).ExtractText().Contains("12345672", StringComparison.Ordinal),
            PdfReader.Open(InvoicePdf.Render(finnish, Options()).ToArray()).ExtractText().Contains("123 45672", StringComparison.Ordinal)));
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
