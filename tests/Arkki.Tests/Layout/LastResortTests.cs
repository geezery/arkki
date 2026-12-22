using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Content that cannot start on an empty page: keeps are given up as a last resort, and no empty page is left behind.</summary>
internal static class LastResortTests
{
    // A page with room for exactly sixteen 12.5 pt lines.
    private const double Room = 200;

    /// <summary>Renders a flow on small pages and returns each page's numbered lines ("L07") and other words.</summary>
    internal static string[][] Pages(Func<TextStyle, Element> content, Func<FlowDocument, TextStyle, FlowDocument>? adjust = null)
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var flow = new FlowDocument { PageWidth = 300, PageHeight = Room + 40, Margins = new Margins(20, 20, 20, 20), Content = content(style) };
        (adjust?.Invoke(flow, style) ?? flow).RenderTo(doc);
        var reader = PdfReader.Open(doc.ToArray());
        return [.. Enumerable.Range(0, reader.PageCount).Select(i => Regex.Matches(reader.ExtractText(i), @"[A-Za-z]+\d*").Select(m => m.Value).ToArray())];
    }

    internal static TextBlock Lines(TextStyle style, int count, string prefix = "L", int from = 1) =>
        new(string.Join("\n", Enumerable.Range(from, count).Select(i => $"{prefix}{i:00}")), style);

    private static string Shape(string[][] pages) => string.Join(" | ", pages.Select(p => p.Length == 0 ? "-" : p.Length == 1 ? p[0] : $"{p[0]}..{p[^1]}"));

    public static void Run()
    {
        // A page break in a row's cell ends the page once; it used to come back on every page and never end.
        Equal("a page break in a row", "L01 | L02..L03", Shape(Pages(s => new Column(
            new Row().Add(Len.Star(), Lines(s, 1)).Add(Len.Star(), new PageBreak()), Lines(s, 2, from: 2)))));
        Equal("a page break between the lines of a row's cell", "L01 | L02..L03", Shape(Pages(s => new Column(
            new Row().Add(Len.Star(), new Column(Lines(s, 1), new PageBreak(), Lines(s, 1, from: 2))).Add(Len.Star(), new Spacer(4)), Lines(s, 1, from: 3)))));

        // A block kept together that is taller than a page breaks instead of failing, and fills each page.
        string[][] pages = Pages(s => Lines(s, 40).KeepTogether());
        Equal("a keep-together taller than a page breaks", "L01..L16 | L17..L32 | L33..L40", Shape(pages));

        // A heading and a block that each fit a page but not together: the heading lets go of the block first.
        pages = Pages(s => new Column(Lines(s, 1, "Heading").KeepWithNext(), Lines(s, 16).KeepTogether()));
        Equal("keep-with-next is given up before keep-together", "Heading01 | L01..L16", Shape(pages));

        // When the block is taller than a page anyway, it starts under its heading.
        pages = Pages(s => new Column(Lines(s, 1, "Heading").KeepWithNext(), Lines(s, 20).KeepTogether()));
        Equal("a heading stays with a block that has to break", "Heading01..L15 | L16..L20", Shape(pages));

        // A chain of headings that cannot share a page with what follows stays together.
        pages = Pages(s => new Column(Lines(s, 1, "Part").KeepWithNext(), Lines(s, 1, "Section").KeepWithNext(), Lines(s, 15).KeepTogether()));
        Equal("headings kept with each other stay when the next element cannot join them", "Part01..Section01 | L01..L15", Shape(pages));

        // In the middle of a page: what fits the next page whole still moves there, what never will starts at once.
        pages = Pages(s => new Column(Lines(s, 10, "A"), Lines(s, 12).KeepTogether()));
        Equal("a keep-together that fits a page still moves whole", "A01..A10 | L01..L12", Shape(pages));
        pages = Pages(s => new Column(Lines(s, 10, "A"), Lines(s, 20).KeepTogether()));
        Equal("a keep-together taller than a page starts where it is", "A01..L06 | L07..L20", Shape(pages));

        // Keeps inside a block that has to break are still honoured.
        pages = Pages(s => new Column(Lines(s, 6, "A").KeepTogether(), Lines(s, 6, "B").KeepTogether(), Lines(s, 6, "C").KeepTogether()).KeepTogether());
        Equal("inner blocks stay whole when the outer one breaks", "A01..B06 | C01..C06", Shape(pages));
        pages = Pages(s => new Column(Lines(s, 20, "A"), Lines(s, 30, "B").KeepTogether()).Padding(0).KeepTogether());
        Equal("a broken block's children break in turn", "A01..A16 | A17..B12 | B13..B28 | B29..B30", Shape(pages));

        // White space above something that needs the whole page is dropped instead of taking a page.
        pages = Pages(s => new Column(new Spacer(30), Lines(s, 16).KeepTogether()));
        Equal("white space alone never makes a page", "L01..L16", Shape(pages));

        // A row side by side: whole when it fits a page, cell by cell when it never can.
        pages = Pages(s => new Column(Lines(s, 10, "A"), new Row().Add(Len.Star(), Lines(s, 8, "B")).Add(Len.Star(), Lines(s, 3, "C"))));
        Equal("a row that fits a page moves whole", "A01..A10 | B01..C03", Shape(pages));
        pages = Pages(s => new Row().Add(Len.Star(), Lines(s, 20, "B")).Add(Len.Star(), Lines(s, 3, "C")));
        Equal("a row taller than a page breaks between lines", "B01..C03 | B17..B20", Shape(pages));
        Check("the short cell of a broken row is not repeated", pages[1].All(w => w.StartsWith('B')));
        pages = Pages(s => new Column(Lines(s, 10, "A"), new Row().Add(Len.Star(), Lines(s, 20, "B")).Add(Len.Star(), Lines(s, 18, "C"))));
        Equal("a row taller than a page starts where it is", "A01..C06 | B07..C18", Shape(pages));

        // A paragraph that asks for more lines at a break than a page can give breaks anyway.
        pages = Pages(s => new TextBlock(Lines(s, 40).Text, s) { MinLinesAtBreak = 20 });
        Equal("lines kept at a break are given up on an empty page", "L01..L16 | L17..L20 | L21..L36 | L37..L40", Shape(pages));
        pages = Pages(s => new Column(Lines(s, 10, "A"), new TextBlock(Lines(s, 20).Text, s) { MinLinesAtBreak = 12 }));
        Equal("a paragraph that cannot keep its lines still starts on a page of its own", "A01..A10 | L01..L08 | L09..L20", Shape(pages));

        // A list item is a container like the others.
        pages = Pages(s => new ListBlock(s).Add(Lines(s, 20).KeepTogether()).Add("after"));
        Equal("a list item taller than a page breaks", 2, pages.Length);

        // Table rows kept with the next ones give that up when together they are taller than a page.
        pages = Pages(s =>
        {
            var table = new Table([new TableColumn(Len.Star())]) { CellPaddingY = 0 };
            for (int i = 1; i <= 20; i++) table.AddRow(new RowStyle(KeepWithNext: 1, PaddingTop: 0, PaddingBottom: 0), Lines(s, 1, "R", i));
            return table;
        });
        Equal("rows kept with the next ones give up on an empty page", "R01..R16 | R17..R20", Shape(pages));

        Unbreakable();
        PageSizes();
        Reserve();
    }

    private static void Unbreakable()
    {
        // What cannot break at all still fails, and leaves no page behind.
        static void Fails(string name, Func<TextStyle, Element> content)
        {
            var doc = new PdfDocument();
            var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
            var flow = new FlowDocument { PageWidth = 300, PageHeight = Room + 40, Margins = new Margins(20, 20, 20, 20), Content = content(style) };
            Throws<InvalidOperationException>(name, () => flow.RenderTo(doc));
            Equal(name + ": no page is added", 0, doc.Pages.Count);
            Throws<InvalidOperationException>(name + ", measured", () => flow.Measure());
        }
        Fails("a custom element taller than a page fails", _ => new Custom(Room + 1, (_, _, _, _) => { }));
        Fails("a kept custom element taller than a page fails", s => new Column(Lines(s, 1).KeepWithNext(), new Custom(Room + 1, (_, _, _, _) => { }).KeepTogether()));
        Fails("a line of text taller than a page fails", s => new TextBlock("tall", s with { Size = 400 }));
        Fails("an image taller than a page fails", _ => new ImageBox(PdfImage.Load(PngWriter.Write(2, 2, (_, _) => (10, 20, 30, 255), false)), 400, 400));
        Fails("a table row that cannot break fails", _ => new Table([new TableColumn(Len.Star())]).AddRow(new Custom(Room + 1, (_, _, _, _) => { })));
        Fails("a row that cannot break fails", s => new Row().Add(Len.Star(), new Custom(Room + 1, (_, _, _, _) => { })).Add(Len.Star(), new Spacer(5)));

        // An element written outside the library sees no page height: what it wraps keeps its promises, as before.
        Fails("content inside a foreign container is not broken", s => new Foreign(Lines(s, 40).KeepTogether()));
        string[][] pages = Pages(s => new Column(Lines(s, 10, "A"), new Foreign(Lines(s, 12))));
        Equal("a foreign container still paginates", "A01..L06 | L07..L12", Shape(pages));

        // Asked directly, with no page to know of, elements answer as they always did.
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        Equal("a keep-together laid out directly still refuses to split", LayoutStatus.None, Lines(style, 40).KeepTogether().Layout(260, Room).Status);
        Equal("a row laid out directly still refuses to split", LayoutStatus.None, new Row().Add(Len.Star(), Lines(style, 40)).Layout(260, Room).Status);
        Equal("a table row laid out directly still refuses to split", LayoutStatus.None,
            new Table([new TableColumn(Len.Star())]).AddRow(Lines(style, 40)).Layout(260, Room).Status);
        Equal("a paragraph laid out directly still keeps its lines at a break or waits", LayoutStatus.None,
            new TextBlock("a\nb\nc\nd", style) { MinLinesAtBreak = 3 }.Layout(260, 2.5 * style.LineAdvance).Status);
        Equal("a kept heading laid out directly still moves with the next element", LayoutStatus.None,
            new Column(Lines(style, 1).KeepWithNext(), Lines(style, 16).KeepTogether()).Layout(260, Room).Status);
    }

    private static void PageSizes()
    {
        // A tall header on the first page only: what fits the roomier second page whole waits for it, as before.
        static FlowDocument TallFirstHeader(FlowDocument flow, TextStyle s) => new()
        {
            PageWidth = flow.PageWidth, PageHeight = flow.PageHeight, Margins = flow.Margins, Content = flow.Content, HeaderGap = 0,
            Header = page => page.IsFirst ? new Spacer(100) : null,
        };
        string[][] pages = Pages(s => Lines(s, 12).KeepTogether(), TallFirstHeader);
        Equal("a block waits for the larger page it fits on", "- | L01..L12", Shape(pages));
        pages = Pages(s => Lines(s, 20).KeepTogether(), TallFirstHeader);
        Equal("a block taller than the larger page starts on the smaller one", "L01..L08 | L09..L20", Shape(pages));
        pages = Pages(s => new Column(Lines(s, 4, "A"), Lines(s, 12).KeepTogether()), TallFirstHeader);
        Equal("a block in the middle of the smaller page moves to the larger one", "A01..A04 | L01..L12", Shape(pages));
    }

    private static void Reserve()
    {
        // Content that fills a page and cannot leave anything for the reserved area keeps its page; the
        // area gets the next one. Before, this never ended.
        static FlowDocument Reserved(FlowDocument flow, TextStyle s) => new()
        {
            PageWidth = flow.PageWidth, PageHeight = flow.PageHeight, Margins = flow.Margins, Content = flow.Content, LastPageReserve = 50,
        };
        string[][] pages = Pages(s => Lines(s, 14).KeepTogether(), Reserved);
        Equal("an unbreakable page of content leaves the reserve to a page of its own", "L01..L14 | -", Shape(pages));
        pages = Pages(s => Lines(s, 14), Reserved);
        Equal("content that can break still shares the last page with the reserve", "L01..L12 | L13..L14", Shape(pages));
        pages = Pages(s => new Column(new Spacer(40), Lines(s, 12).KeepTogether()), Reserved);
        Equal("white space above is dropped before the reserve gets its own page", "L01..L12", Shape(pages));
    }

    /// <summary>A container as an application might write one: it only knows the public <see cref="Element.Layout(double, double)"/>.</summary>
    private sealed class Foreign(Element child) : Element
    {
        public override LayoutResult Layout(double width, double height)
        {
            LayoutResult r = child.Layout(width, height);
            if (r.Status == LayoutStatus.None) return LayoutResult.None(this);
            return r.Remainder is null ? r : r with { Remainder = new Foreign(r.Remainder) };
        }
    }
}
