using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.LastResortTests;

namespace Arkki.Tests;

/// <summary>Several flows rendered as the sections of one document, and measuring a flow without drawing it.</summary>
internal static class SectionTests
{
    public static void Run()
    {
        Sections();
        Measuring();
    }

    private static void Sections()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var lastOverlays = new List<int>();
        var headersSeen = new List<PageContext>();
        Element Footer(PageContext page) => new TextBlock($"Page{page.PageNumber}of{page.PageCount}", style);

        // A portrait report of two pages and a landscape appendix of two, numbered as one document.
        var report = new FlowDocument
        {
            PageWidth = 300, PageHeight = 240, Margins = new Margins(20, 20, 20, 20), HeaderGap = 0,
            Content = Lines(style, 20, "R"),
            Footer = Footer,
            LastPageOverlay = (_, page) => lastOverlays.Add(page.PageNumber),
        };
        var appendix = new FlowDocument
        {
            PageWidth = 400, PageHeight = 140, Margins = new Margins(10, 10, 10, 10), HeaderGap = 0,
            Content = Lines(style, 10, "X"),
            Header = page => { headersSeen.Add(page); return new TextBlock("Appendix", style); },
            Footer = Footer,
            LastPageOverlay = (_, page) => lastOverlays.Add(page.PageNumber),
        };
        FlowDocument.RenderAll(doc, report, appendix);

        Equal("sections add their pages in order", 4, doc.Pages.Count);
        Check("each section keeps its page size",
            doc.Pages[0].Width == 300 && doc.Pages[1].Height == 240 && doc.Pages[2].Width == 400 && doc.Pages[3].Height == 140);
        var reader = PdfReader.Open(doc.ToArray());
        string[] texts = [.. Enumerable.Range(0, 4).Select(reader.ExtractText)];
        Check("page numbers and the page count run over all sections",
            texts[0].Contains("Page1of4") && texts[1].Contains("Page2of4") && texts[2].Contains("Page3of4") && texts[3].Contains("Page4of4"), string.Join(" / ", texts));
        Check("each section has its own header", !texts[1].Contains("Appendix") && texts[2].Contains("Appendix") && texts[3].Contains("Appendix"));
        Check("a section starts on a new page", texts[1].Contains("R20") && !texts[1].Contains("X01") && texts[2].Contains("X01"));
        Equal("each section's last-page overlay runs on its own last page", "2,4", string.Join(",", lastOverlays));
        Check("a section's header is measured with the document's page numbers", headersSeen.Exists(p => p is { PageNumber: 3, PageCount: 0 }) && !headersSeen.Exists(p => p.PageNumber < 3));

        // One section rendered alone is the flow itself, byte for byte.
        static byte[] One(bool all)
        {
            var d = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var s = new TextStyle(new FontFamily(d.AddFont(TestData.Regular), d.AddFont(TestData.Bold)), 10);
            var flow = new FlowDocument { Content = Lines(s, 80), Footer = page => new TextBlock($"{page.PageNumber}/{page.PageCount}", s), LastPageReserve = 100 };
            if (all) FlowDocument.RenderAll(d, flow); else flow.RenderTo(d);
            return d.ToArray();
        }
        Check("one section alone renders as RenderTo does", One(true).AsSpan().SequenceEqual(One(false)));

        // A list of sections works as well as naming them one by one.
        var listed = new PdfDocument();
        var listStyle = new TextStyle(new FontFamily(listed.AddFont(TestData.Regular), listed.AddFont(TestData.Bold)), 10);
        var list = new List<FlowDocument> { new() { Content = Lines(listStyle, 1) }, new() { Content = Lines(listStyle, 1) } };
        FlowDocument.RenderAll(listed, list);
        Equal("sections can come as a list", 2, listed.Pages.Count);
        Throws<ArgumentNullException>("sections need a document", () => FlowDocument.RenderAll(null!, report));
        Throws<ArgumentNullException>("sections need a list", () => FlowDocument.RenderAll(doc, null!));
        Throws<ArgumentException>("at least one section is needed", () => FlowDocument.RenderAll(doc));
        Throws<ArgumentException>("a null section fails", () => FlowDocument.RenderAll(doc, report, null!));
        Throws<ArgumentNullException>("a flow needs a document", () => report.RenderTo(null!));

        // A section that fails leaves the document as it was.
        int before = doc.Pages.Count;
        var broken = new FlowDocument { Content = new Custom(5000, (_, _, _, _) => { }) };
        Throws<InvalidOperationException>("a section that cannot be laid out fails", () => FlowDocument.RenderAll(doc, report, broken));
        Equal("no section's pages are added when one fails", before, doc.Pages.Count);
    }

    private static void Measuring()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        double line = style.LineAdvance;
        FlowDocument Flow(int lines, double reserve = 0, bool footer = false) => new()
        {
            PageWidth = 300, PageHeight = 240, Margins = new Margins(20, 20, 20, 20), HeaderGap = 10,
            Content = Lines(style, lines), LastPageReserve = reserve,
            Footer = footer ? _ => new TextBlock("footer", style) : null,
        };

        FlowMeasure one = Flow(5).Measure();
        Equal("content that fits takes one page", 1, one.PageCount);
        Equal("the height used on the last page", 5 * line, one.LastPageUsed);
        Equal("the room left on the last page", 200 - 5 * line, one.LastPageFree);
        Equal("measuring adds no pages", 0, doc.Pages.Count);

        FlowMeasure three = Flow(40).Measure();
        Equal("pages are counted", 3, three.PageCount);
        Equal("the last page's height is what is left over", 8 * line, three.LastPageUsed);
        Equal("a full page has no room left", 0.0, Flow(16).Measure().LastPageFree);

        FlowMeasure reserved = Flow(5, reserve: 50, footer: true).Measure();
        Equal("the footer and the reserve are not free room", 200 - line - 10 - 50 - 5 * line, reserved.LastPageFree);
        Equal("content pushed off by the reserve counts as a page", 2, Flow(14, reserve: 50).Measure().PageCount);

        // The measure agrees with what rendering then does.
        foreach (int lines in new[] { 1, 16, 17, 100 })
        {
            int before = doc.Pages.Count;
            FlowDocument flow = Flow(lines, footer: true);
            int measured = flow.Measure().PageCount;
            flow.RenderTo(doc);
            Equal($"measured and rendered page counts agree for {lines} lines", doc.Pages.Count - before, measured);
        }
        Equal("an empty flow is one empty page", new FlowMeasure(1, 0, 200), new FlowDocument
            { PageWidth = 300, PageHeight = 240, Margins = new Margins(20, 20, 20, 20), Content = new Spacer(0) }.Measure());
    }
}
