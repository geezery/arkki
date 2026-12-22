using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>What <see cref="FlowDocument.Diagnose"/> says about where elements landed and which are too wide.</summary>
internal static class LayoutPlacesTests
{
    // An element written outside the library: it knows nothing of reports, and may answer with any width.
    private sealed class Stamp(double width, double height) : Element
    {
        public override LayoutResult Layout(double available, double room) =>
            height > room ? LayoutResult.None(this) : LayoutResult.Full(new StampFragment(width, height));

        private sealed class StampFragment : Fragment
        {
            public StampFragment(double width, double height) { Width = width; Height = height; }
            public override void Draw(PdfCanvas canvas, double x, double y) { }
        }
    }

    public static void Run()
    {
        DrawnWhereReported();
        Boxes();
        TooWide();
        WrappedNumbers();
    }

    internal static TextStyle Style()
    {
        var doc = new PdfDocument();
        return new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
    }

    private static FlowDocument Flow(Element content, double height = 300) =>
        new() { Content = content, PageWidth = 300, PageHeight = height, Margins = new Margins(20, 30, 20, 30) };

    /// <summary>A callback that draws is told where it stands: the report must say the same, whatever it is nested in.</summary>
    private static void DrawnWhereReported()
    {
        TextStyle style = Style();
        var drawn = new List<(int Page, double X, double Y, double Width)>();
        int page = 0;
        Element Mark(double height = 10) => new Custom(height, (_, x, y, w) => drawn.Add((page, x, y, w)));

        var table = new Table([new TableColumn(Len.Pt(60)), new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { VerticalAlign = VAlign.Bottom };
        table.SetHeader(Mark(), Mark(), Mark());
        for (int i = 0; i < 30; i++)
        {
            if (i % 10 == 4) table.AddRow(Mark(12).SpanRows(2), Mark(30), Mark());
            else if (i % 10 == 5) table.AddRow(Mark(), Mark(8));
            else if (i % 10 == 7) table.AddRow(Mark().SpanColumns(2), Mark(20));
            else table.AddRow(Mark(), Mark(14).CellFill(Color.Gray(0.9)), Mark(5));
        }
        var content = new Column(
            Mark(),
            Mark().Padding(3, 4, 5, 6).Border(Color.Black),
            new Row { Spacing = 7, VerticalAlign = VAlign.Middle }.Add(Len.Star(), Mark(40)).Add(Len.Pt(50), Mark()),
            new ListBlock(style, ListMarker.Number).Add(Mark()).Add(new ListBlock(style).Add(Mark())),
            table,
            new KeepWithNext(new KeepTogether(Mark()))) { Spacing = 5 };
        var flow = new FlowDocument
        {
            Content = content, PageWidth = 300, PageHeight = 300, Margins = new Margins(20, 30, 20, 30), LastPageReserve = 40,
            PageBackground = (_, context) => page = context.PageNumber,
            Header = _ => new Row().Add(Len.Star(), Mark()).Add(Len.Star(), Mark(15)),
            Footer = _ => Mark(9),
        };

        LayoutReport report = flow.Diagnose();
        Equal("diagnosing draws nothing", 0, drawn.Count);
        flow.RenderTo(new PdfDocument());
        Check("the marks fill several pages", report.PageCount > 3 && drawn.Count > 90, $"{report.PageCount} pages, {drawn.Count} marks");
        // Rendering draws the header, the content and the footer in the order of the report.
        var reported = report.Pages.SelectMany(p => p.Elements.Where(e => e.Element == "Custom").Select(e => (p.PageNumber, e.X, e.Y, e.Width))).ToList();
        Check("every mark is drawn where the report says", reported.Count == drawn.Count && reported.Zip(drawn).All(p => p.First.PageNumber == p.Second.Page
            && Math.Abs(p.First.X - p.Second.X) < 1e-9 && Math.Abs(p.First.Y - p.Second.Y) < 1e-9 && Math.Abs(p.First.Width - p.Second.Width) < 1e-9),
            $"{reported.Count} reported, {drawn.Count} drawn; first difference {reported.Zip(drawn).FirstOrDefault(p => p.First != p.Second)}");
        Check("each page has a header and a footer among its elements", report.Pages.All(p => p.Elements.Count(e => e.Area == PageArea.Header) == 3 && p.Elements.Count(e => e.Area == PageArea.Footer) == 1));
        Check("nothing overflows", report.Pages.All(p => p.Overflows.Count == 0), report.ToString());
    }

    private static void Boxes()
    {
        TextStyle style = Style();
        PdfImage image = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        double line = style.LineAdvance;
        var content = new Column(
            new TextBlock("One\nTwo", style),
            new Spacer(10),
            new BarcodeBox(new Code128(), "123", 100, 20, HAlign.Right),
            new ImageBox(image, 50, 1000, HAlign.Center),
            new Stamp(260, 12).Padding(0));
        PageReport page = Flow(content).Diagnose().Pages[0];
        string all = string.Join("\n", page.Elements);
        Equal("each element has a box, white space has none", 6, page.Elements.Count);
        ElementBox column = page.Elements[0], text = page.Elements[1], barcode = page.Elements[2], picture = page.Elements[3], box = page.Elements[4], stamp = page.Elements[5];
        Check("the outermost element comes first, with depth 0", column is { Element: "column of 5 elements", Depth: 0, X: 20, Y: 30, Width: 260 }, all);
        Check("a paragraph's box", text is { Element: "text \"One Two\"", Depth: 1, X: 20, Y: 30, Width: 260 } && Math.Abs(text.Height - 2 * line) < 0.001, all);
        Check("a barcode's box is where it is drawn", barcode is { Element: "barcode", X: 180, Width: 100, Height: 20 } && Math.Abs(barcode.Y - (40 + 2 * line)) < 0.001, all);
        Check("an image's box is where it is drawn", picture is { Element: "image", X: 125, Width: 50 }, all);
        Check("an element from outside the library is one box with its type's name", stamp is { Element: "Stamp", Depth: 2, Width: 260, Height: 12 } && box.Element == "box around Stamp", all);
        Equal("a box as text", "text \"One Two\" at (20, 30), 260 × 25 pt", text.ToString());

        // A paragraph over two pages has a box on each, with the height of its lines there.
        LayoutReport split = Flow(new TextBlock(string.Join("\n", Enumerable.Repeat("x", 25)), style)).Diagnose();
        Check("a split element has a box on each page", split.PageCount == 2 && split.Pages.All(p => p.Elements.Count == 1)
            && Math.Abs(split.Pages.Sum(p => p.Elements[0].Height) - 25 * line) < 0.001, string.Join("; ", split.Pages.SelectMany(p => p.Elements)));
    }

    private static LayoutOverflow[] Overflows(Element content) => [.. Flow(content).Diagnose().Pages.SelectMany(p => p.Overflows)];

    private static void TooWide()
    {
        TextStyle style = Style();
        // The page is 260 wide: fixed widths of 320 pass it by 60.
        var wide = new Table([new TableColumn(Len.Pt(200)), new TableColumn(Len.Pt(120))]).AddRow(style, "a", "b");
        LayoutOverflow[] found = Overflows(wide);
        Check("a table whose fixed widths pass its own", found is [{ Element: "table of 1 rows", X: 20, Y: 30, Room: 260, IsWrapped: false }] && Math.Abs(found[0].Excess - 60) < 0.001, string.Join("; ", found.AsEnumerable()));
        Equal("an overflow as text", "too wide at (20, 30): table of 1 rows needs 320 pt, 260 pt were there (60 pt over)", found[0].ToString());
        Check("the text report has the overflow", Flow(wide).Diagnose().ToString().Contains("  too wide at (20, 30): table of 1 rows"));

        var smallest = new Table([new TableColumn(Len.Pt(100)), new TableColumn(Len.Star() with { Min = 90 }), new TableColumn(Len.Auto(min: 80))]).AddRow(style, "a", "b", "c");
        found = Overflows(smallest);
        Check("a table whose smallest widths pass its own", found.Length == 1 && Math.Abs(found[0].Excess - 10) < 0.001, string.Join("; ", found.AsEnumerable()));
        Check("a table that shares its width does not overflow", Overflows(new Table([.. Enumerable.Range(0, 7).Select(i => new TableColumn(Len.Star(i + 1)))]) { CellPaddingX = 0.5 }.AddRow(style, "a", "b", "c", "d", "e", "f", "g")).Length == 0);

        found = Overflows(new Row { Spacing = 10 }.Add(Len.Pt(150), new TextBlock("a", style)).Add(Len.Pt(130), new TextBlock("b", style)));
        Check("a row whose fixed widths pass its own", found is [{ Element: "row" }] && Math.Abs(found[0].Excess - 30) < 0.001, string.Join("; ", found.AsEnumerable()));

        found = Overflows(new Row().Add(Len.Pt(3), new TextBlock("WW", style)).Add(Len.Star(), new TextBlock("b", style)));
        Check("a letter wider than its cell", found is [{ Element: "text \"WW\"", Room: 3 }] && Math.Abs(found[0].Excess - (style.Font.Width("W", 10) - 3)) < 0.001, string.Join("; ", found.AsEnumerable()));

        found = Overflows(new Column(new Stamp(260, 5), new Stamp(300, 5)));
        Check("an element from outside that is wider than its room", found is [{ Element: "Stamp", Excess: 40 }], string.Join("; ", found.AsEnumerable()));
        found = Overflows(new Row().Add(Len.Pt(100), new Stamp(130, 5)).Add(Len.Star(), new Stamp(160, 5)));
        Check("the same in a cell, against the cell's width", found is [{ Element: "Stamp", Room: 100, Excess: 30 }], string.Join("; ", found.AsEnumerable()));

        var header = new FlowDocument { Content = new TextBlock("x", style), PageWidth = 300, Margins = new Margins(20, 30, 20, 30), Header = _ => wide };
        Check("a header that is too wide says so", header.Diagnose().Pages[0].Overflows is [{ Area: PageArea.Header }]);
        Check("ordinary text does not overflow", Overflows(new TextBlock(string.Join(" ", Enumerable.Repeat("Lorem ipsum dolor sit amet", 30)), style, HAlign.Justify)).Length == 0);
    }

    private static void WrappedNumbers()
    {
        TextStyle style = Style();
        Table Amounts(Len width)
        {
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(width, HAlign.Right) { DecimalSeparator = ',' }]);
            return table.AddRow(style, "a", "12,50").AddRow(style, "b", "1 234 567,125");
        }
        LayoutOverflow[] found = Overflows(Amounts(Len.Pt(50)));
        Check("a number too wide for its decimal column is reported as wrapped", found is [{ Element: "text \"1 234 567,125\"", IsWrapped: true, Room: 44 }]
            && Math.Abs(found[0].Room + found[0].Excess - style.Font.Width("1 234 567,125", 10)) < 0.001, string.Join("; ", found.AsEnumerable()));
        Check("an automatic column has room for its numbers", Overflows(Amounts(Len.Auto())).Length == 0);
    }
}
