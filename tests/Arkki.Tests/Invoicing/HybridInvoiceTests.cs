using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Reading;
using Arkki.Samples.FacturX;
using Arkki.Samples.Finvoice;
using Arkki.Samples.Showcase;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// A hybrid invoice whose halves agree has no findings, whoever made it, and one whose halves do not has the finding of that
/// very disagreement and no other.
/// </summary>
internal static class HybridInvoiceTests
{
    private const string Fx = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    public static void Run()
    {
        Agreeing();
        Disagreeing();
        Pages();
        Amounts();
        Throws<ArgumentNullException>("no file", () => InvoicePdf.Check(null!));
        Throws<InvalidDataException>("a file that is no PDF", () => InvoicePdf.Check("<Finvoice/>"u8.ToArray()));
        var locked = new PdfDocument { Encryption = new PdfEncryption("avain") };
        locked.AddPage();
        Throws<PdfPasswordException>("a locked PDF", () => InvoicePdf.Check(locked.ToArray()));
    }

    private static string Found(byte[] pdf) => string.Join(", ", InvoicePdf.Check(pdf).Select(i => $"{(i.IsError ? "" : "warning ")}{i.Rule}"));

    /// <summary>No false alarms: the invoices Arkki prints in each language, the sample that lays its own pages out, and those of the showcase.</summary>
    private static void Agreeing()
    {
        Invoice large = Invoices.German();
        large.Lines[0].UnitPrice = 1_037_451.17m;
        Invoice whole = Invoices.German();
        (whole.Lines[0].UnitPrice, whole.Lines[0].VatRate) = (1000, 25);
        Invoice paid = Invoices.German();
        paid.Prepaid = 119;
        (string Name, Invoice Invoice)[] invoices = [("an invoice", Invoices.Full()), ("a credit note", Invoices.Full(InvoiceType.CreditNote)), ("a German invoice", Invoices.German()), ("three rates", InvoiceSumsTests.Mixed()),
            ("an invoice of millions", large), ("a whole amount", whole), ("an invoice that is paid", paid), ("a Finvoice of another sender", InvoiceXml.Read(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "data", "finvoice-sample.xml"))).Invoice)];
        foreach ((string name, Invoice invoice) in invoices)
            foreach (InvoiceLanguage language in Enum.GetValues<InvoiceLanguage>())
                foreach (InvoiceFormat format in new[] { InvoiceFormat.FacturX, InvoiceFormat.XRechnungCii })
                {
                    if (InvoiceXml.Check(invoice, format).Any(i => i.IsError)) continue; // a Finnish invoice lacks what XRechnung asks of a German one
                    PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Language = language });
                    InvoicePdf.Embed(document, invoice, format);
                    Equal($"{name} in {language} as {format}: the halves agree", "", Found(document.ToArray()));
                }

        FinvoiceInvoice sample = TestData.LoadInvoice();
        byte[] Sample(FacturXProfile profile)
        {
            PdfDocument document = FinvoiceRenderer.Render(sample, new InvoiceTheme { RegularFont = TestData.Regular, BoldFont = TestData.Bold, CreationDate = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero) });
            HybridInvoice.Embed(document, CrossIndustryInvoiceWriter.Write(sample), profile);
            return document.ToArray();
        }
        Equal("the Factur-X sample, with pages of its own layout: the halves agree", "", Found(Sample(FacturXProfile.En16931)));
        // The sample writes one XML whatever profile it is told, so a smaller profile in the metadata is a claim the XML does not make.
        Equal("the sample with another profile in its metadata", "ARKKI-HYBRID-PROFILE", Found(Sample(FacturXProfile.Minimum)));
        int hybrids = 0;
        foreach (ShowcaseItem item in ShowcaseCatalog.Items.Where(i => i.HybridInvoice))
        {
            hybrids++;
            Equal($"showcase {item.Name}: the halves agree", "", Found(item.Build()));
        }
        Check("the showcase has hybrid invoices", hybrids >= 2, hybrids.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>A hybrid put together by hand, so that each part can be wrong by itself. Its objects are not packed, so that a test can change a name in the bytes.</summary>
    private static byte[] Hybrid(Invoice shown, byte[]? xml, string name = "factur-x.xml", PdfAttachmentRelationship? relationship = PdfAttachmentRelationship.Alternative,
        (string Type, string File, string Level)? metadata = null, bool none = false, PdfAProfile profile = PdfAProfile.A3b)
    {
        PdfDocument document = InvoicePdf.Render(shown, new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Accessible = false, PdfA = profile });
        document.CompressObjects = false;
        if (xml is not null) document.Attach(name, xml, "text/xml", "Factur-X invoice").Relationship = relationship;
        (string type, string file, string level) = metadata ?? ("INVOICE", name, "EN 16931");
        if (!none) document.AddXmpSchema(Fx, "fx", "Factur-X PDFA Extension Schema").Set("DocumentType", type, "The type").Set("DocumentFileName", file, "The name").Set("Version", "1.0", "The version").Set("ConformanceLevel", level, "The level");
        return document.ToArray();
    }

    private static byte[] Replaced(byte[] pdf, string old, string with)
    {
        string text = Encoding.Latin1.GetString(pdf);
        Check($"the test finds {old} in the file", text.Contains(old, StringComparison.Ordinal) && old.Length == with.Length);
        return Encoding.Latin1.GetBytes(text.Replace(old, with, StringComparison.Ordinal));
    }

    private static void Disagreeing()
    {
        Invoice v = Invoices.Full();
        byte[] xml = InvoiceXml.Write(v, InvoiceFormat.FacturX);
        Equal("a hybrid made by hand: the halves agree", "", Found(Hybrid(v, xml)));
        Equal("no invoice inside", "ARKKI-HYBRID-XML", Found(Hybrid(v, null)));
        Equal("another file inside", "ARKKI-HYBRID-XML", Found(Hybrid(v, "a;b\n"u8.ToArray(), "tunnit.csv")));
        Equal("the invoice under a name of the sender's own", "ARKKI-HYBRID-NAME", Found(Hybrid(v, xml, "lasku-2026-1042.xml")));
        Equal("something else under the right name", "ARKKI-HYBRID-XML", Found(Hybrid(v, "<html/>"u8.ToArray())));
        Check("and the finding says what", InvoicePdf.Check(Hybrid(v, "<CrossIndustryDocument/>"u8.ToArray())).Single().Message.Contains("ZUGFeRD 1.0", StringComparison.Ordinal));
        Equal("a PDF under the name of the XML is not opened as one", "ARKKI-HYBRID-XML", Found(Hybrid(v, Hybrid(v, xml))));
        Equal("an attachment that does not say what it is", "ARKKI-HYBRID-RELATIONSHIP", Found(Replaced(Hybrid(v, xml), "/AFRelationship", "/XFRelationship")));
        Equal("an attachment that is said to be something else", "warning ARKKI-HYBRID-RELATIONSHIP", Found(Hybrid(v, xml, relationship: PdfAttachmentRelationship.Supplement)));
        Equal("the smallest profiles are data, which is right", "", Found(Hybrid(v, xml, relationship: PdfAttachmentRelationship.Data)));
        Equal("a file that is not PDF/A", "ARKKI-HYBRID-PDFA", Found(Hybrid(v, xml, profile: PdfAProfile.None)));
        Equal("a file that is PDF/A of another part", "ARKKI-HYBRID-PDFA", Found(Replaced(Hybrid(v, xml), "<pdfaid:part>3</pdfaid:part>", "<pdfaid:part>2</pdfaid:part>")));
        Equal("metadata without the four properties", "ARKKI-HYBRID-XMP", Found(Hybrid(v, xml, none: true)));
        Check("which are named", InvoicePdf.Check(Hybrid(v, xml, none: true)).Single().Message.Contains("DocumentType, DocumentFileName, Version, ConformanceLevel", StringComparison.Ordinal));
        Equal("no metadata at all", "ARKKI-HYBRID-PDFA", Found(Replaced(Hybrid(v, xml), "/Metadata", "/Xetadata")));
        Equal("metadata that is no XML", "ARKKI-HYBRID-PDFA", Found(Replaced(Hybrid(v, xml), "<x:xmpmeta", "<x:xmpmet<")));
        Equal("metadata for an order", "ARKKI-HYBRID-XMP", Found(Hybrid(v, xml, metadata: ("ORDER", "factur-x.xml", "EN 16931"))));
        Equal("metadata that names another file", "ARKKI-HYBRID-FILENAME", Found(Hybrid(v, xml, metadata: ("INVOICE", "zugferd-invoice.xml", "EN 16931"))));
        Equal("metadata that names another profile", "ARKKI-HYBRID-PROFILE", Found(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "BASIC"))));
        Equal("XRechnung in the metadata and the plain standard in the XML", "ARKKI-HYBRID-PROFILE", Found(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "XRECHNUNG"))));
        Equal("the profile is the same however it is spelled", "", Found(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "en16931"))) + Found(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "COMFORT"))));
        Equal("a profile Arkki does not know is not judged", "", Found(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "PREMIUM"))));
        InvoiceIssue profile = InvoicePdf.Check(Hybrid(v, xml, metadata: ("INVOICE", "factur-x.xml", "BASIC WL"))).Single();
        Equal("the finding of a profile", ("BT-24", null, true), (profile.Term, profile.Path, profile.IsError));
        Equal("all at once", "ARKKI-HYBRID-NAME, warning ARKKI-HYBRID-RELATIONSHIP, ARKKI-HYBRID-PDFA, ARKKI-HYBRID-XMP, ARKKI-HYBRID-FILENAME, ARKKI-HYBRID-PROFILE",
            Found(Hybrid(v, xml, "e-lasku.xml", PdfAttachmentRelationship.Unspecified, metadata: ("ORDER", "factur-x.xml", "MINIMUM"), profile: PdfAProfile.None)));
        Equal("a plain PDF with an invoice attached", "warning ARKKI-HYBRID-RELATIONSHIP, ARKKI-HYBRID-PDFA", Found(Hybrid(v, xml, relationship: null, none: true, profile: PdfAProfile.None)));
        // ZUGFeRD 2.0 had a name and a namespace of its own; the test keeps the length of the file by a space after the shorter one.
        Equal("ZUGFeRD 2.0, with its own name and namespace", "", Found(Replaced(Hybrid(v, xml, "zugferd-invoice.xml"), "\"urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#\"", "\"urn:zugferd:pdfa:CrossIndustryDocument:invoice:2p0#\" ")));
    }

    /// <summary>The pages of one invoice around the XML of another.</summary>
    private static void Pages()
    {
        static string Places(byte[] pdf) => string.Join(", ", InvoicePdf.Check(pdf).Select(i => $"{(i.IsError ? "" : "warning ")}{i.Rule} {i.Term} {i.Path}"));
        Invoice shown = Invoices.Full(), other = Invoices.Full();
        other.Number = "2026-1043";
        Equal("another number in the XML", "warning ARKKI-HYBRID-NUMBER BT-1 Number", Places(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))));
        other = Invoices.Full();
        other.Lines[2].UnitPrice = 21;
        Equal("another amount in the XML", "warning ARKKI-HYBRID-AMOUNT BT-115 Totals.Payable", Places(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))));
        Check("the finding has the amount of the XML", InvoicePdf.Check(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))).Single().Message.Contains("316.59 EUR", StringComparison.Ordinal));
        other = Invoices.Full();
        other.Accounts.Clear();
        other.Accounts.Add(new("FI79 4405 2020 0360 82", "ITELFIHH"));
        Equal("an account of the XML that is on the pages, though not the first there", "", Places(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))));
        other.Accounts[0] = new("DE89 3704 0044 0532 0130 00");
        Equal("another account in the XML", "warning ARKKI-HYBRID-ACCOUNT BT-84 Accounts[0].Number", Places(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))));
        // A credit note is not paid by the one who gets it, and its pages show no account.
        Invoice credit = Invoices.Full(InvoiceType.CreditNote);
        Equal("a credit note shows no account, and none is asked for", "", Places(Hybrid(credit, InvoiceXml.Write(credit, InvoiceFormat.FacturX))));
        other = Invoices.Full();
        (other.Number, other.Prepaid) = ("2026-9999", 0);
        other.Accounts[0] = new("DE89 3704 0044 0532 0130 00");
        other.Accounts.RemoveAt(1);
        Equal("another invoice altogether", "warning ARKKI-HYBRID-NUMBER BT-1 Number, warning ARKKI-HYBRID-AMOUNT BT-115 Totals.Payable, warning ARKKI-HYBRID-ACCOUNT BT-84 Accounts[0].Number", Places(Hybrid(shown, InvoiceXml.Write(other, InvoiceFormat.FacturX))));

        var scan = new PdfDocument { PdfA = PdfAProfile.A3b };
        scan.AddPage().Canvas.FillRect(50, 50, 200, 100);
        scan.Attach("factur-x.xml", InvoiceXml.Write(shown, InvoiceFormat.FacturX), "text/xml").Relationship = PdfAttachmentRelationship.Alternative;
        scan.AddXmpSchema(Fx, "fx", "Factur-X").Set("DocumentType", "INVOICE", "t").Set("DocumentFileName", "factur-x.xml", "n").Set("Version", "1.0", "v").Set("ConformanceLevel", "EN 16931", "l");
        Equal("pages without any text", "warning ARKKI-HYBRID-TEXT  ", Places(scan.ToArray()));
    }

    /// <summary>The amount is found however a page writes it, and is not found in a number that only has it inside.</summary>
    private static void Amounts()
    {
        foreach (string text in new[] { "1234,50", "1 234,50", "1\u00A0234,50", "1\u202F234,50", "1.234,50", "1,234.50", "1'234.50", "1234.50", "EUR 1 234,50.", "Yhteensä 1234,50€", "(1.234,50)", "-1 234,50", "23.12.2026 1 234,50 EUR" })
            Check($"1234.50 is shown by '{text}'", HybridCheck.Shows(text, 1234.50m));
        foreach (string text in new[] { "1234,5", "11234,50", "1234,501", "1 234,05", "12 34,50", "1234", "234,50", "1 234 50", "" })
            Check($"1234.50 is not shown by '{text}'", !HybridCheck.Shows(text, 1234.50m));
        foreach (string text in new[] { "1 250", "1250,-", "1 250 kr", "1.250,00", "1250.00", "Att betala SEK 1 250" })
            Check($"1250 is shown by '{text}'", HybridCheck.Shows(text, 1250m));
        foreach (string text in new[] { "1 250,50", "1250.5", "12 500", "1 2500", "11 250,00 1" })
            Check($"1250 is not shown by '{text}'", !HybridCheck.Shows(text, 1250m));
        Check("a credit is found without its sign, and a million with its marks", HybridCheck.Shows("−87,47", -87.47m) && HybridCheck.Shows("1.234.567,89", 1234567.89m) && HybridCheck.Shows("1 234 567.89", 1234567.89m) && !HybridCheck.Shows("1 234 567.89", 234567.89m + 0.01m));
        Check("nothing is the same as nothing", HybridCheck.Shows("0,00", 0) && HybridCheck.Shows("0", 0) && !HybridCheck.Shows("10,00", 0));
    }
}
