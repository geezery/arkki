using System.Xml.Linq;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Samples.FacturX;
using Arkki.Samples.Finvoice;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The Factur-X sample: the three things that make a PDF a hybrid invoice, and the XML inside it.</summary>
internal static class FacturXTests
{
    private static readonly XNamespace Fx = HybridInvoice.XmpNamespace;
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace PdfaId = "http://www.aiim.org/pdfa/ns/id/";
    private static readonly XNamespace PdfaSchema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace PdfaProperty = "http://www.aiim.org/pdfa/ns/property#";

    public static void Run(bool validate = false)
    {
        FinvoiceInvoice invoice = TestData.LoadInvoice();
        byte[] xml = CrossIndustryInvoiceWriter.Write(invoice);
        byte[] pdf = Render(invoice, xml, FacturXProfile.En16931);
        if (validate)
        {
            PdfA3bTests.Validate("Factur-X hybrid invoice", pdf);
            Mustang.Validate("Factur-X hybrid invoice", pdf);
            return;
        }

        // The PDF side: the attachment, its relationship, and the metadata.
        PdfReader reader = PdfReader.Open(pdf);
        PdfAttachment embedded = reader.GetAttachments().Single();
        Equal("Factur-X: the XML has the standard's file name and type", ("factur-x.xml", "text/xml"), (embedded.Name, embedded.MimeType));
        Equal("Factur-X: the XML is an alternative form of the invoice", PdfAttachmentRelationship.Alternative, embedded.Relationship);
        Check("Factur-X: the embedded bytes are the XML", embedded.Data.AsSpan().SequenceEqual(xml));
        Equal("Factur-X: the catalog associates the XML with the document", 1, (reader.Resolve(reader.Catalog?.Get("AF")) as PdfArray)?.Items.Count);

        XElement xmp = XmpTests.Packet(pdf)!;
        Equal("Factur-X: the four properties", "INVOICE|factur-x.xml|1.0|EN 16931",
            string.Join("|", new[] { "DocumentType", "DocumentFileName", "Version", "ConformanceLevel" }.Select(n => xmp.Descendants(Fx + n).Single().Value)));
        Equal("Factur-X: PDF/A-3b identification", "3B", xmp.Descendants(PdfaId + "part").Single().Value + xmp.Descendants(PdfaId + "conformance").Single().Value);
        XElement schema = xmp.Descendants(PdfaSchema + "namespaceURI").Single(e => e.Value == HybridInvoice.XmpNamespace).Parent!;
        Equal("Factur-X: the extension schema names the prefix", "fx", schema.Element(PdfaSchema + "prefix")!.Value);
        Equal("Factur-X: the extension schema describes the four properties", "DocumentType|DocumentFileName|Version|ConformanceLevel",
            string.Join("|", schema.Descendants(PdfaProperty + "name").Select(n => n.Value)));

        Check("Factur-X: deterministic", pdf.AsSpan().SequenceEqual(Render(invoice, CrossIndustryInvoiceWriter.Write(invoice), FacturXProfile.En16931)));
        Equal("Factur-X: the pages are the invoice", FinvoiceRenderer.Render(invoice, Theme()).Pages.Count, reader.PageCount);
        External.QpdfClean("Factur-X hybrid invoice", pdf);
        var shown = External.Run("qpdf", pdf, "--show-attachment=factur-x.xml", "{file}");
        if (shown is not null) Check("qpdf reads the embedded XML", shown.Value.Output.Contains("CrossIndustryInvoice"), shown.Value.Output);

        // A profile without the whole invoice is data, not an alternative.
        Equal("Factur-X: the smallest profiles are data", PdfAttachmentRelationship.Data,
            PdfReader.Open(Render(invoice, xml, FacturXProfile.Minimum)).GetAttachments().Single().Relationship);
        Equal("Factur-X: profile names", "BASIC WL|urn:factur-x.eu:1p0:minimum",
            HybridInvoice.ConformanceLevel(FacturXProfile.BasicWl) + "|" + HybridInvoice.GuidelineId(FacturXProfile.Minimum));

        // A received hybrid: the XML comes back out by its name, and opening and saving the file keeps it.
        PdfReader copy = PdfReader.Open(PdfDocument.Open(pdf).ToArray());
        Check("Factur-X: the XML survives open and save", copy.GetAttachments().Single(a => a.Name == HybridInvoice.FileName).Data.AsSpan().SequenceEqual(xml));

        // The XML side: what a receiving program reads.
        XDocument cii = XDocument.Parse(System.Text.Encoding.UTF8.GetString(xml));
        string One(string name) => cii.Descendants(Ram + name).First().Value;
        Equal("XML: profile", "urn:cen.eu:en16931:2017", cii.Descendants(Ram + "GuidelineSpecifiedDocumentContextParameter").Single().Value);
        Equal("XML: number, type and date", "20261187|380|20261123", $"{cii.Root!.Elements().ElementAt(1).Element(Ram + "ID")!.Value}|{One("TypeCode")}|{cii.Descendants(Ram + "IssueDateTime").Single().Value}");
        Equal("XML: one line per invoice row", invoice.Rows.Count, cii.Descendants(Ram + "IncludedSupplyChainTradeLineItem").Count());
        Equal("XML: first line", "KP-1001|86|HUR:3|258.00",
            $"{One("SellerAssignedID")}|{One("ChargeAmount")}|{cii.Descendants(Ram + "BilledQuantity").First().Attribute("unitCode")!.Value}:{One("BilledQuantity")}|{One("LineTotalAmount")}");
        Equal("XML: seller and buyer", "Esimerkki Konepaja Oy|FI12345671|Mallitilaaja Oy Ab",
            $"{cii.Descendants(Ram + "SellerTradeParty").Single().Element(Ram + "Name")!.Value}|{cii.Descendants(Ram + "SellerTradeParty").Descendants(Ram + "SpecifiedTaxRegistration").Single().Value}|{cii.Descendants(Ram + "BuyerTradeParty").Single().Element(Ram + "Name")!.Value}");
        XElement totals = cii.Descendants(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation").Single();
        Equal("XML: totals", "100884.58|25715.49|126600.07",
            $"{totals.Element(Ram + "TaxBasisTotalAmount")!.Value}|{totals.Element(Ram + "TaxTotalAmount")!.Value}|{totals.Element(Ram + "GrandTotalAmount")!.Value}");
        Equal("XML: both VAT rates", "25.5|13.5", string.Join("|", cii.Descendants(Ram + "ApplicableHeaderTradeSettlement").Single().Elements(Ram + "ApplicableTradeTax").Select(t => t.Element(Ram + "RateApplicablePercent")!.Value)));
        Equal("XML: where and when to pay", $"{invoice.PaymentIban}|20261207", $"{One("IBANID")}|{cii.Descendants(Ram + "DueDateDateTime").Single().Value}");
        Check("XML: the same bytes on every platform", !xml.Contains((byte)'\r') && xml[0] == (byte)'<');
    }

    private static InvoiceTheme Theme() => new()
    {
        RegularFont = TestData.Regular, BoldFont = TestData.Bold,
        Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)),
        CreationDate = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.FromHours(2)),
    };

    private static byte[] Render(FinvoiceInvoice invoice, byte[] xml, FacturXProfile profile)
    {
        PdfDocument document = FinvoiceRenderer.Render(invoice, Theme());
        HybridInvoice.Embed(document, xml, profile);
        return document.ToArray();
    }
}
