using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary><see cref="FlowDocument.Diagnose"/>: the room on each page and why each page ended.</summary>
internal static class LayoutDiagnosticsTests
{
    public static void Run()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        string paragraph = string.Join(" ", Enumerable.Repeat("Lorem ipsum dolor sit amet, consectetur adipiscing elit.", 20));

        // A split paragraph, a table that moves whole, a forced break, and a table split between rows.
        var small = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
        for (int i = 0; i < 6; i++) small.AddRow(style, $"small {i}", "x");
        var big = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
        big.SetHeader(style, "Item", "Amount");
        for (int i = 0; i < 40; i++) big.AddRow(style, $"line {i}", $"{i}");
        var content = new Column(new TextBlock(paragraph, style), new Spacer(60), new KeepTogether(small), new PageBreak(), big) { Spacing = 6 };
        var flow = new FlowDocument { Content = content, PageWidth = 300, PageHeight = 240, Margins = Margins.Mm(10, 10, 10, 10) };

        LayoutReport report = flow.Diagnose();
        Equal("the report has every page", flow.Measure().PageCount, report.PageCount);
        Check("the last page has no break", report.Pages[^1].Break.Count == 0);
        foreach (PageReport page in report.Pages)
            Check($"page {page.PageNumber}: used and free add up", Math.Abs(page.Used + page.Free - page.Available) < 0.01 || page.Used > page.Available, $"{page.Used} {page.Free} {page.Available}");

        string text = report.ToString();
        PageBreakStep first = report.Pages[0].Break[0];
        Check("a paragraph that splits is named with its words", first.Kind == PageBreakKind.Split && first.Element.StartsWith("text \"Lorem ipsum"), text);
        Check("the paragraph says at which line it broke", report.Pages[0].Break.Count == 2 && report.Pages[0].Break[1].Element.StartsWith("line ")
            && report.Pages[0].Break[1].Detail.StartsWith("in text \"Lorem"), text);

        PageBreakStep moved = report.Pages.SelectMany(p => p.Break).First(s => s.Element.StartsWith("kept together"));
        Check("a block kept together moves whole and says what it needs", moved.Kind == PageBreakKind.MovedWhole && moved.Needed > moved.RoomLeft, text);
        Check("a forced break is named", report.Pages.SelectMany(p => p.Break).Any(s => s.Kind == PageBreakKind.ForcedBreak), text);
        PageBreakStep row = report.Pages.SelectMany(p => p.Break).First(s => s.Detail.StartsWith("in table of 40 rows"));
        Check("a table names the row the next page starts at", row.Element.StartsWith("row ") && row.Element.EndsWith(" of 40") && row.Detail.Contains("\"Item\""), text);
        Check("a row that moved says what it needs", row.Kind == PageBreakKind.MovedWhole && row.Needed > row.RoomLeft, text);
        Check("the text report has a line per page", text.Split('\n').Count(l => l.StartsWith("Page ")) == report.PageCount, text);
        Equal("a report is the same each time", text, flow.Diagnose().ToString());

        // Keep with next: the heading moves to the next page with its paragraph.
        var kept = new Column(new TextBlock(paragraph, style), new KeepWithNext(new TextBlock("Heading", style)), new KeepTogether(new TextBlock(paragraph, style)));
        LayoutReport keptReport = new FlowDocument { Content = kept, PageWidth = 300, PageHeight = 400, Margins = Margins.Mm(10, 10, 10, 10) }.Diagnose();
        Check("a heading kept with the next element says so", keptReport.Pages.SelectMany(p => p.Break).Any(s => s.Kind == PageBreakKind.KeptWithNext && s.Element.Contains("Heading")), keptReport.ToString());

        // The last page's reserved area.
        var reserved = new FlowDocument { Content = new TextBlock(paragraph, style), PageWidth = 300, PageHeight = 300, LastPageReserve = 200, Margins = Margins.Mm(10, 10, 10, 10) };
        LayoutReport reservedReport = reserved.Diagnose();
        Check("content moved on for the reserved area says so", reservedReport.Pages.SelectMany(p => p.Break).Any(s => s.Kind == PageBreakKind.ReservedArea), reservedReport.ToString());

        // Diagnosing draws nothing and changes nothing: the document renders as before.
        var plainDoc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        var plainStyle = new TextStyle(new FontFamily(plainDoc.AddFont(TestData.Regular), plainDoc.AddFont(TestData.Bold)), 10);
        FlowDocument Make() => new() { Content = new Column(new TextBlock(paragraph, plainStyle), new TextBlock(paragraph, plainStyle)), PageHeight = 300 };
        Make().RenderTo(plainDoc);
        byte[] before = plainDoc.ToArray();
        var again = new PdfDocument { Info = { CreationDate = TestData.Date } };
        plainStyle = new TextStyle(new FontFamily(again.AddFont(TestData.Regular), again.AddFont(TestData.Bold)), 10);
        FlowDocument diagnosed = Make();
        diagnosed.Diagnose();
        diagnosed.RenderTo(again);
        Check("rendering after diagnosing gives the same bytes", before.AsSpan().SequenceEqual(again.ToArray()));
    }
}
