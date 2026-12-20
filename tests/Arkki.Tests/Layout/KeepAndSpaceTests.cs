using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Keep-with-next across white space and split elements, paragraph spacing, the footer gap and top-anchored canvas text.</summary>
internal static class KeepAndSpaceTests
{
    public static void Run()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        double line = style.LineAdvance;
        TextBlock Lines(int n) => new(string.Join("\n", Enumerable.Range(1, n).Select(i => "line " + i)), style);
        TextBlock Heading(string text) => new(text, style with { Bold = true });
        double Height(Element e, double available = 10000) => e.Layout(200, available).Fragment!.Height;

        KeepWithNext(style, line, Lines, Heading, Height);
        Spacing(style, line, Lines, Height);
        FooterGap();
        TextAnchors();
    }

    private static void KeepWithNext(TextStyle style, double line, Func<int, TextBlock> Lines, Func<string, TextBlock> Heading, Func<Element, double, double> Height)
    {
        // The space between a heading and its paragraph moves with them instead of starting the next page.
        var spaced = new Column(new Spacer(80), Heading("Heading").KeepWithNext(), new Spacer(10), Lines(3).KeepTogether());
        LayoutResult r = spaced.Layout(200, 80 + line + 10 + line);
        Equal("keep-with-next looks past the spacer after it", 80.0, r.Fragment!.Height);
        Equal("the heading and its space start the next page", line + 10 + 3 * line, Height(r.Remainder!, 10000));

        var chained = new Column(new Spacer(80), Heading("Part").KeepWithNext(), new Spacer(4),
            Heading("Section").KeepWithNext(), new Spacer(4), Lines(3).KeepTogether());
        Equal("headings kept with each other move together", 80.0, Height(chained, 80 + 2 * line + 8 + 2 * line));

        var nested = new Column(new Spacer(80), Heading("Heading").KeepWithNext(), new Column(new Spacer(10), Lines(3).KeepTogether()));
        Equal("white space alone does not start the next element", 80.0, Height(nested, 80 + line + 10 + line));

        Equal("the next element's first line is enough", 2 * line, Height(new Column(Heading("Heading").KeepWithNext(), Lines(5)), 2.5 * line));

        // A kept element that can split leaves its start on the page and only takes its last line along.
        r = new Column(Lines(5).KeepWithNext(), Lines(3).KeepTogether()).Layout(200, 6 * line);
        Equal("a kept paragraph stays but for its last line", 4 * line, r.Fragment!.Height);
        Equal("its last line starts the next page with the next element", 4 * line, Height(r.Remainder!, 10000));
        Equal("only the nearest kept element gives up a line", 4 * line,
            Height(new Column(Heading("Heading").KeepWithNext(), Lines(4).KeepWithNext(), Lines(3).KeepTogether()), 6 * line));
        Equal("a kept element that cannot split moves whole", 80.0,
            Height(new Column(new Spacer(80), Lines(2).KeepTogether().KeepWithNext(), Lines(3).KeepTogether()), 80 + 4 * line));

        // What continues on the next page still keeps with the next element.
        Check("a kept element that does not fit still keeps on the next page", Lines(3).KeepWithNext().Layout(200, line / 2).Remainder is KeepWithNext);
        Check("the rest of a split kept element still keeps", Lines(3).KeepWithNext().Layout(200, line).Remainder is KeepWithNext);

        // On real pages: the heading that would end page 1 starts page 2.
        var flows = new PdfDocument();
        var flowStyle = new TextStyle(new FontFamily(flows.AddFont(TestData.Regular), flows.AddFont(TestData.Bold)), 10);
        var margins = new Margins(40, 40, 40, 40);
        int fill = (int)Math.Floor((PageSize.A4.Height - 80) / flowStyle.LineAdvance) - 1;
        new FlowDocument
        {
            Margins = margins,
            Content = new Column(
                new TextBlock(string.Join("\n", Enumerable.Repeat("filler", fill)), flowStyle),
                new TextBlock("Heading", flowStyle).KeepWithNext(),
                new Spacer(6),
                new TextBlock("one\ntwo\nthree", flowStyle).KeepTogether()),
        }.RenderTo(flows);
        var reader = PdfReader.Open(flows.ToArray());
        Equal("the flow takes two pages", 2, reader.PageCount);
        Check("page 2 starts with the heading", reader.ExtractText(1).TrimStart().StartsWith("Heading", StringComparison.Ordinal), reader.ExtractText(1));
    }

    private static void Spacing(TextStyle style, double line, Func<int, TextBlock> Lines, Func<Element, double, double> Height)
    {
        TextBlock After(double space) => new("above", style) { SpaceAfter = space };
        TextBlock Before(double space) => new("below", style) { SpaceBefore = space };

        Equal("the larger of two paragraph spaces wins", 2 * line + 10, Height(new Column(After(6), Before(10)), 10000));
        Equal("the space after wins when it is larger", 2 * line + 8, Height(new Column(After(8), Before(3)), 10000));
        Equal("column spacing takes part in the comparison", 2 * line + 12, Height(new Column(After(6), Before(10)) { Spacing = 12 }, 10000));
        Equal("no space at the top or bottom of a column", line, Height(new Column(new TextBlock("alone", style) { SpaceBefore = 10, SpaceAfter = 10 }), 10000));
        Equal("a nested column passes its children's spaces on", 2 * line + 8, Height(new Column(new Column(After(8)), Before(2)), 10000));
        Equal("spaces pass through keep wrappers", 2 * line + 8,
            Height(new Column(After(8).KeepWithNext(), Before(2).KeepTogether()), 10000));

        // A paragraph split over two pages keeps its space after on the second.
        var split = new TextBlock("a\nb\nc", style) { SpaceBefore = 10, SpaceAfter = 7 };
        LayoutResult r = split.Layout(200, 1.5 * line);
        Equal("the rest of a split paragraph keeps its space after", 2 * line + 7 + line, Height(new Column(r.Remainder!, Lines(1)), 10000));
        Equal("the rest of a split paragraph has no space before", 0.0, ((TextBlock)r.Remainder!).SpaceBefore);

        Throws<ArgumentOutOfRangeException>("a negative space before fails", () => _ = new TextBlock("x", style) { SpaceBefore = -1 });
        Throws<ArgumentOutOfRangeException>("a space after that is not a number fails", () => _ = new TextBlock("x", style) { SpaceAfter = double.NaN });
    }

    private static void FooterGap()
    {
        // One-line header and footer, a 20 pt header gap, and exactly as many lines as fit with no footer gap.
        int Pages(double? footerGap)
        {
            var d = new PdfDocument();
            var s = new TextStyle(new FontFamily(d.AddFont(TestData.Regular), d.AddFont(TestData.Bold)), 10);
            double available = PageSize.A4.Height - 80 - 2 * s.LineAdvance - 20;
            int lines = (int)Math.Floor((available + 0.001) / s.LineAdvance);
            new FlowDocument
            {
                Margins = new Margins(40, 40, 40, 40),
                Header = _ => new TextBlock("header", s),
                Footer = _ => new TextBlock("footer", s),
                HeaderGap = 20,
                FooterGap = footerGap,
                Content = new TextBlock(string.Join("\n", Enumerable.Repeat("x", lines)), s),
            }.RenderTo(d);
            return d.Pages.Count;
        }
        Equal("a zero footer gap gives the footer's gap to the content", 1, Pages(0));
        Equal("without a footer gap the header gap is used above the footer", 2, Pages(null));
        Equal("a footer gap of its own is used above the footer", 2, Pages(20));
        Throws<ArgumentOutOfRangeException>("a negative footer gap fails", () => _ = new FlowDocument { Content = new Spacer(0), FooterGap = -1 });
    }

    private static void TextAnchors()
    {
        static byte[] Drawn(Action<PdfCanvas, PdfFont> draw)
        {
            var d = new PdfDocument { Info = { CreationDate = TestData.Date } };
            PdfFont font = d.AddFont(TestData.Regular);
            draw(d.AddPage().Canvas, font);
            return d.ToArray();
        }
        static bool Same(Action<PdfCanvas, PdfFont> a, Action<PdfCanvas, PdfFont> b) => Drawn(a).AsSpan().SequenceEqual(Drawn(b));

        Check("top-anchored text is moved down by the ascent",
            Same((c, f) => c.Text(f, 12, 50, 100, "Arkki", TextAnchor.Top), (c, f) => c.Text(f, 12, 50, 100 + f.Ascent * 12, "Arkki")));
        Check("top-anchored right-aligned text",
            Same((c, f) => c.TextRight(f, 12, 200, 100, "258,00", TextAnchor.Top), (c, f) => c.TextRight(f, 12, 200, 100 + f.Ascent * 12, "258,00")));
        Check("top-anchored centred text",
            Same((c, f) => c.TextCentered(f, 12, 300, 100, "Arkki", TextAnchor.Top), (c, f) => c.TextCentered(f, 12, 300, 100 + f.Ascent * 12, "Arkki")));
        Check("a baseline anchor changes nothing",
            Same((c, f) => c.Text(f, 12, 50, 100, "Arkki", TextAnchor.Baseline), (c, f) => c.Text(f, 12, 50, 100, "Arkki")));
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfCanvas canvas = doc.AddPage().Canvas;
        Throws<ArgumentOutOfRangeException>("an unknown text anchor fails", () => canvas.Text(font, 12, 0, 0, "x", (TextAnchor)7));
        Throws<ArgumentNullException>("a top-anchored text needs a font", () => canvas.Text(null!, 12, 0, 0, "x", TextAnchor.Top));
    }
}
