using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Underline and strikethrough, superscript and subscript, links on spans, tab stops with leaders, and lines kept together at a page break.</summary>
internal static class TextFeatureTests
{
    private const double X = 40, Y = 50;

    /// <summary>What a page shows: each string with its font size and baseline start, each filled rectangle, each link.</summary>
    private sealed class Page
    {
        public List<(double Size, double X, double Y, string Hex)> Text { get; } = [];
        public List<(double X, double Y, double W, double H)> Rects { get; } = [];
        public List<(double X1, double Y1, double X2, double Y2, string Uri)> Links { get; } = [];
        public string Pdf { get; init; } = "";
    }

    private sealed class Sheet
    {
        public PdfDocument Doc { get; } = new() { Compression = CompressionLevel.NoCompression };
        public PdfFont Regular { get; }
        public PdfFont Bold { get; }
        public TextStyle Body { get; }
        public double Baseline { get; }
        private int _texts, _rects, _links;

        public Sheet(TrueTypeFont? regular = null)
        {
            Regular = Doc.AddFont(regular ?? TestData.Regular);
            Bold = Doc.AddFont(TestData.Bold);
            Body = new TextStyle(new FontFamily(Regular, Bold), 10);
            Baseline = Y + (Body.LineAdvance - (Regular.Ascent - Regular.Descent) * 10) / 2 + Regular.Ascent * 10;
        }

        public double W(string text, double size = 10) => Regular.Width(text, size);
        public string Hex(string text, PdfFont? font = null) => string.Concat(text.Select(c => (font ?? Regular).Face.GlyphIndex(c).ToString("X4")));

        /// <summary>Draws the element at (40, 50) on a new page and reads the page back.</summary>
        public Page Draw(Element element, double width = 200)
        {
            element.Layout(width, 10000).Fragment!.Draw(Doc.AddPage().Canvas, X, Y);
            string pdf = Encoding.Latin1.GetString(Doc.ToArray());
            // The file holds every page drawn so far, in order: what was there before this call is skipped.
            var page = new Page { Pdf = pdf };
            int texts = _texts, rects = _rects, links = _links;
            double size = 0;
            foreach (Match m in Regex.Matches(pdf, @"/AkF\d+ ([\d.]+) Tf|1 0 0 -1 ([\d.-]+) ([\d.-]+) Tm <([0-9A-F]+)> Tj|([\d.-]+) ([\d.-]+) ([\d.-]+) ([\d.-]+) re f|/Rect \[([\d.-]+) ([\d.-]+) ([\d.-]+) ([\d.-]+)\][^>]*/URI \(([^)]*)\)"))
            {
                if (m.Groups[1].Success) size = D(m.Groups[1]);
                else if (m.Groups[2].Success) { if (texts-- <= 0) page.Text.Add((size, D(m.Groups[2]), D(m.Groups[3]), m.Groups[4].Value)); }
                else if (m.Groups[5].Success) { if (rects-- <= 0) page.Rects.Add((D(m.Groups[5]), D(m.Groups[6]), D(m.Groups[7]), D(m.Groups[8]))); }
                else if (links-- <= 0) page.Links.Add((D(m.Groups[9]), D(m.Groups[10]), D(m.Groups[11]), D(m.Groups[12]), m.Groups[13].Value));
            }
            _texts += page.Text.Count; _rects += page.Rects.Count; _links += page.Links.Count;
            return page;
        }
    }

    private static double D(Group g) => double.Parse(g.Value, CultureInfo.InvariantCulture);
    private static bool Near(double a, double b) => Math.Abs(a - b) < 0.0011;

    public static void Run()
    {
        Decorations();
        Positions();
        Links();
        Tabs();
        LinesAtBreak();
    }

    private static void Decorations()
    {
        TrueTypeFont face = TestData.Regular;
        Equal("underline metrics come from the post table", "-67 150", $"{face.UnderlinePosition} {face.UnderlineThickness}");
        Equal("strikethrough metrics come from the OS/2 table", "530 102", $"{face.StrikeoutPosition} {face.StrikeoutThickness}");
        byte[] file = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));
        TrueTypeFont bare = TrueTypeFont.Load(new FontBuilder(file).Without("post", "OS/2").Build());
        Equal("a font without the tables gets sound lines", "-153 102 614 102",
            $"{bare.UnderlinePosition} {bare.UnderlineThickness} {bare.StrikeoutPosition} {bare.StrikeoutThickness}");
        byte[] post = (byte[])new FontBuilder(file).Table("post").Clone();
        post[8] = 0x7F; post[10] = 0; post[11] = 0; // an underline far above the text, with no thickness
        TrueTypeFont absurd = TrueTypeFont.Load(new FontBuilder(file).With("post", post).Build());
        Equal("absurd values in the font are replaced", "-153 102", $"{absurd.UnderlinePosition} {absurd.UnderlineThickness}");

        var s = new Sheet();
        double k = 10.0 / face.UnitsPerEm;
        Page page = s.Draw(new TextBlock("Hello world", s.Body with { Underline = true }));
        Equal("underline: one line", 1, page.Rects.Count);
        var u = page.Rects[0];
        Check("the underline runs under the whole text, spaces too", Near(u.X, X) && Near(u.W, s.W("Hello world")), $"{u}");
        Check("the underline is placed and sized by the font", Near(u.Y, s.Baseline + 67 * k) && Near(u.H, 150 * k), $"{u}");

        s = new Sheet();
        page = s.Draw(new TextBlock([new("kept ", s.Body), new("struck", s.Body with { Strikethrough = true }), new(" kept", s.Body)]));
        Equal("strikethrough: one line", 1, page.Rects.Count);
        var st = page.Rects[0];
        Check("the strikethrough covers its span only", Near(st.X, X + s.W("kept ")) && Near(st.W, s.W("struck")), $"{st}");
        Check("the strikethrough is placed and sized by the font", Near(st.Y, s.Baseline - 530 * k) && Near(st.H, 102 * k), $"{st}");
        Check("the text itself is drawn as without the line", page.Text.Count == 3 && page.Text[1].Hex == s.Hex("struck") && Near(page.Text[1].X, X + s.W("kept ")));

        // Justified: the line follows the stretched spaces to the right edge.
        s = new Sheet();
        string words = "one two three four five six seven eight nine ten eleven twelve";
        page = s.Draw(new TextBlock(words, s.Body with { Underline = true }, HAlign.Justify), 150);
        Check("a justified underline reaches the right edge on every line but the last",
            page.Rects.Count >= 2 && page.Rects.Take(page.Rects.Count - 1).All(r => Near(r.X, X) && Near(r.W, 150)) && page.Rects[^1].W < 149, string.Join(" ", page.Rects));

        s = new Sheet();
        page = s.Draw(new TextBlock("both", s.Body with { Underline = true, Strikethrough = true, Ink = Color.FromHex("#C00000") }, HAlign.Right));
        Check("underline and strikethrough together, on right-aligned text", page.Rects.Count == 2 && page.Rects.All(r => Near(r.X, X + 200 - s.W("both"))), string.Join(" ", page.Rects));

        s = new Sheet();
        Check("no lines without the options", s.Draw(new TextBlock("plain", s.Body)).Rects.Count == 0);
    }

    private static void Positions()
    {
        var s = new Sheet();
        TextStyle super = s.Body with { Position = TextPosition.Superscript }, sub = s.Body with { Position = TextPosition.Subscript };
        var block = new TextBlock([new("10 m", s.Body), new("2", super), new(" H", s.Body), new("2", sub), new("O", s.Body)]);
        Equal("superscript and subscript leave the line's height alone", s.Body.LineAdvance, block.Layout(200, 1000).Fragment!.Height);
        Page page = s.Draw(block);
        Equal("five pieces", 5, page.Text.Count);
        Check("a superscript is smaller and raised", Near(page.Text[1].Size, 6) && Near(page.Text[1].Y, s.Baseline - 3.5) && Near(page.Text[1].X, X + s.W("10 m")), $"{page.Text[1]}");
        Check("what follows starts after the smaller glyph", Near(page.Text[2].X, X + s.W("10 m") + s.W("2", 6)) && Near(page.Text[2].Size, 10) && Near(page.Text[2].Y, s.Baseline));
        Check("a subscript is smaller and lowered", Near(page.Text[3].Size, 6) && Near(page.Text[3].Y, s.Baseline + 1.5), $"{page.Text[3]}");

        s = new Sheet();
        page = s.Draw(new TextBlock([new("note", s.Body with { Underline = true }), new("1", s.Body with { Underline = true, Strikethrough = true, Position = TextPosition.Superscript })]));
        double k = 10.0 / TestData.Regular.UnitsPerEm;
        Check("the underline stays level under a superscript", page.Rects.Count == 3 && Near(page.Rects[0].Y, page.Rects[1].Y) && Near(page.Rects[0].H, page.Rects[1].H), string.Join(" ", page.Rects));
        Check("the strikethrough follows the raised glyph", Near(page.Rects[2].Y, s.Baseline - 3.5 - 530 * k * 0.6) && Near(page.Rects[2].H, 102 * k * 0.6), $"{page.Rects[2]}");
        Throws<ArgumentOutOfRangeException>("an unknown text position fails", () => _ = s.Body with { Position = (TextPosition)9 });
    }

    private static void Links()
    {
        var uri = new Uri("https://example.com/terms?id=1");
        var s = new Sheet();
        Page page = s.Draw(new TextBlock([new("Read ", s.Body), new TextSpan("the terms", s.Body) { Link = uri }, new(" first.", s.Body)]));
        Equal("a link on a span: one link", 1, page.Links.Count);
        var l = page.Links[0];
        double pageHeight = PageSize.A4.Height, top = s.Baseline - s.Regular.Ascent * 10, bottom = s.Baseline - s.Regular.Descent * 10;
        Equal("the link opens the address", uri.AbsoluteUri, l.Uri);
        Check("the link covers exactly its text", Near(l.X1, X + s.W("Read ")) && Near(l.X2, X + s.W("Read the terms")), $"{l}");
        Check("the link is as tall as the font", Near(l.Y2, pageHeight - top) && Near(l.Y1, pageHeight - bottom), $"{l}");

        // A link that wraps is clickable on each of its lines, and nowhere else.
        s = new Sheet();
        string longText = "a long link text that wraps over several lines of the paragraph";
        var wrapped = new TextBlock([new("See ", s.Body), new TextSpan(longText, s.Body) { Link = uri }, new(" for more.", s.Body)]);
        var lines = TextWrapper.Wrap(wrapped.Spans, 100);
        page = s.Draw(wrapped, 100);
        int linkedLines = lines.Count(line => line.Pieces.Any(p => p.Link is not null));
        Check("a wrapped link has one area per line", linkedLines >= 3 && page.Links.Count == linkedLines, $"{page.Links.Count} links on {linkedLines} lines");
        Check("the areas together are as wide as the link's text on its lines",
            Near(page.Links.Sum(a => a.X2 - a.X1), lines.Sum(line => line.Pieces.Where(p => p.Link is not null).Sum(p => p.Width))));
        Check("a line's link starts at the left edge after a wrap", Near(page.Links[1].X1, X));

        // One link over a style change is one area; two links side by side are two.
        s = new Sheet();
        TextStyle bold = s.Body with { Bold = true };
        var other = new Uri("mailto:info@example.com");
        page = s.Draw(new TextBlock([new TextSpan("Arkki", bold) { Link = uri }, new TextSpan(" home", s.Body) { Link = uri }, new TextSpan("mail", s.Body) { Link = other }]));
        Equal("links: areas", 2, page.Links.Count);
        Check("a link over two styles is one area", Near(page.Links[0].X2 - page.Links[0].X1, s.Bold.Width("Arkki", 10) + s.W(" home")), $"{page.Links[0]}");
        Check("the next link starts where the first ends", Near(page.Links[1].X1, page.Links[0].X2) && page.Links[1].Uri == other.AbsoluteUri);

        s = new Sheet();
        page = s.Draw(new TextBlock([new("x ", s.Body), new TextSpan("y", s.Body) { Link = uri }], HAlign.Right));
        Check("a link on right-aligned text", Near(page.Links[0].X2, X + 200) && Near(page.Links[0].X1, X + 200 - s.W("y")), $"{page.Links[0]}");

        s = new Sheet();
        page = s.Draw(new TextBlock([new TextSpan("one two three four five six seven eight nine ten", s.Body) { Link = uri }], HAlign.Justify), 120);
        Check("a link on justified lines reaches the right edge", page.Links.Count >= 2 && Near(page.Links[0].X1, X) && Near(page.Links[0].X2, X + 120), $"{page.Links[0]}");

        var span = new TextSpan("a", s.Body) { Link = uri };
        Equal("a copied span keeps its link", uri, (span with { Text = "b" }).Link);
        Throws<ArgumentException>("a relative link fails at once", () => _ = new TextSpan("a", s.Body) { Link = new Uri("terms.html", UriKind.Relative) });

        // In a flow the link lands on the page its line lands on, and the file is sound.
        var doc = new PdfDocument();
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        new FlowDocument { Content = new TextBlock([new("Web: ", body), new TextSpan("example.com", body with { Underline = true, Ink = Color.FromHex("#0044CC") }) { Link = uri }]) }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("a link in a paragraph", pdf);
        string? uris = External.PyPdf(pdf, "r = pypdf.PdfReader(sys.argv[1])\nprint([a.get_object()['/A']['/URI'] for a in r.pages[0]['/Annots']])");
        if (uris is not null) Check("pypdf finds the link", uris.Contains(uri.AbsoluteUri), uris);
        doc.PdfA3b = true;
        Check("PDF/A takes a link in text, and the link says that it prints", System.Text.Encoding.Latin1.GetString(doc.ToArray()).Contains("/F 4 /A << /S /URI"));
    }

    private static void Tabs()
    {
        // Without tab stops a tab is what it always was: a character of the word, which the font has no glyph for.
        var s = new Sheet();
        var legacy = TextWrapper.Wrap([new TextSpan("a\tb c", s.Body)], 500);
        Equal("no stops: the tab stays in the word", "a\tb c", string.Concat(legacy[0].Pieces.Select(p => p.Text)));
        Check("no stops: the line is not a tabbed line", !legacy[0].HasTab && legacy[0].Pieces.Count == 1);
        Check("no stops: the tab is as wide as the font's empty box", !TestData.Regular.HasGlyph('\t') && Near(s.W("a\tb"), s.W("ab") + TestData.Regular.Advance(0) * 10.0 / TestData.Regular.UnitsPerEm));
        Page page = s.Draw(new TextBlock("a\tb c", s.Body));
        Check("no stops: the tab is drawn as the empty box, glyph 0", page.Text.Count == 1 && page.Text[0].Hex == s.Hex("a") + "0000" + s.Hex("b c"), page.Text[0].Hex);
        Check("no stops: an empty stop list is the same", new TextBlock("a\tb", s.Body) { TabStops = [] }.Layout(500, 100).Fragment!.Height == s.Body.LineAdvance
            && TextWrapper.Wrap([new TextSpan("a\tb", s.Body)], 500, null, [])[0].Pieces[0].Text == "a\tb");

        // A table of contents line: the page number ends at the right edge, dots fill the gap.
        s = new Sheet();
        TabStop[] toc = [new TabStop(double.MaxValue, TabAlign.Right, ".")];
        page = s.Draw(new Column(new TextBlock("Terms of delivery\t12", s.Body) { TabStops = toc }, new TextBlock("Prices\t7", s.Body) { TabStops = toc }));
        Equal("contents lines: title, dots and number, twice", 6, page.Text.Count);
        double step = s.W(".");
        Check("the number ends at the right edge", Near(page.Text[2].X, X + 200 - s.W("12")) && page.Text[2].Hex == s.Hex("12") && Near(page.Text[5].X, X + 200 - s.W("7")));
        int dots = page.Text[1].Hex.Length / 4;
        Check("the leader is dots only", page.Text[1].Hex == s.Hex(new string('.', dots)) && dots > 10);
        Check("the dots stay between the title and the number", page.Text[1].X >= X + s.W("Terms of delivery") - 0.001 && page.Text[1].X + dots * step <= page.Text[2].X + 0.001);
        Check("the dots fill the gap: one more would not fit", page.Text[1].X - step < X + s.W("Terms of delivery") && page.Text[1].X + (dots + 1) * step > page.Text[2].X);
        double Grid(double x) => (x - X) / step - Math.Round((x - X) / step);
        Check("the dots of two lines stand under each other", Math.Abs(Grid(page.Text[1].X)) < 0.01 && Math.Abs(Grid(page.Text[4].X)) < 0.01, $"{Grid(page.Text[1].X)} {Grid(page.Text[4].X)}");

        // Left-aligned stops: text starts at the stop.
        s = new Sheet();
        page = s.Draw(new TextBlock("a\tb\tc", s.Body) { TabStops = [new TabStop(120), new TabStop(50)] });
        Check("text after a tab starts at the next stop, whatever order the stops were given in", page.Text.Count == 3 && Near(page.Text[1].X, X + 50) && Near(page.Text[2].X, X + 120),
            string.Join(" ", page.Text.Select(t => t.X)));

        s = new Sheet();
        var past = TextWrapper.Wrap([new TextSpan("abc\td", s.Body)], 200, null, [new TabStop(5)]);
        Equal("a tab with no stop to its right is a space", "abc d", string.Concat(past[0].Pieces.Select(p => p.Text)));
        var tight = TextWrapper.Wrap([new TextSpan("a\tthis text is wider than the room before the stop", s.Body)], 400, null, [new TabStop(60, TabAlign.Right)]);
        Check("text too long for a right-aligned stop starts where the tab was", tight.Count == 1 && tight[0].Pieces[1].IsTab && tight[0].Pieces[1].Gap == 0);
        var wrap = TextWrapper.Wrap([new TextSpan("x\tsome text that goes on past the end of the line", s.Body)], 150, null, [new TabStop(60)]);
        Check("text after a tab wraps to the left edge", wrap.Count > 1 && wrap[0].HasTab && !wrap[1].HasTab && wrap[0].Pieces.Sum(p => p.Width) <= 150.001);
        var edge = TextWrapper.Wrap([new TextSpan("a\tb", s.Body)], 100, null, [new TabStop(500, TabAlign.Right)]);
        Check("a stop past the right edge sits at the edge", Near(edge[0].Pieces.Sum(p => p.Width), 100));

        // A right-aligned or justified paragraph sets a tabbed line from the left.
        page = s.Draw(new TextBlock("a\tb", s.Body, HAlign.Right) { TabStops = [new TabStop(50)] });
        Check("a tabbed line is set from the left edge", Near(page.Text[0].X, X) && Near(page.Text[1].X, X + 50));

        // A signature line: an underlined tab.
        s = new Sheet();
        page = s.Draw(new TextBlock([new("Signature: ", s.Body), new("\t", s.Body with { Underline = true })]) { TabStops = [new TabStop(180)] });
        Check("an underlined tab draws a line to the stop", page.Rects.Count == 1 && Near(page.Rects[0].X + page.Rects[0].W, X + 180) && Near(page.Rects[0].X, X + s.W("Signature:")), string.Join(" ", page.Rects));

        var split = new TextBlock("a\tb\nc\td", s.Body) { TabStops = toc };
        Equal("the rest of a split paragraph keeps its stops", 1, ((TextBlock)split.Layout(200, s.Body.LineAdvance).Remainder!).TabStops.Count);

        Throws<ArgumentOutOfRangeException>("a negative tab position fails", () => new TabStop(-1));
        Throws<ArgumentOutOfRangeException>("a tab position that is not a number fails", () => new TabStop(double.NaN));
        Throws<ArgumentOutOfRangeException>("an unknown tab alignment fails", () => new TabStop(10, (TabAlign)5));
        Throws<ArgumentException>("an empty leader fails", () => new TabStop(10, TabAlign.Left, ""));
        Throws<ArgumentException>("a leader with a tab in it fails", () => new TabStop(10, TabAlign.Left, ".\t"));
        Throws<ArgumentNullException>("a null stop list fails", () => _ = new TextBlock("x", s.Body) { TabStops = null! });
        Throws<ArgumentException>("a null stop fails", () => _ = new TextBlock("x", s.Body) { TabStops = [null!] });

        // On real pages, read back by other tools.
        var doc = new PdfDocument();
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        new FlowDocument
        {
            Content = new Column(new TextBlock("1 Terms of delivery\t12", body) { TabStops = toc }, new TextBlock("2 Prices\t7", body) { TabStops = toc }),
        }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("tab stops with leaders", pdf);
        string text = PdfReader.Open(pdf).ExtractText(0);
        Check("a contents line reads back with its number", text.Contains("Terms of delivery") && text.Contains("12") && text.Contains("...."), text);
    }

    private static void LinesAtBreak()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        double line = style.LineAdvance;
        TextBlock Lines(int n, int min = 2) => new(string.Join("\n", Enumerable.Range(1, n).Select(i => "line " + i)), style) { MinLinesAtBreak = min };
        double Height(Element e, double available = 10000) => e.Layout(200, available).Fragment!.Height;

        Equal("the default splits after any line", 1, new TextBlock("x", style).MinLinesAtBreak);
        Equal("default: one line may stay", line, Height(Lines(5, 1), 1.5 * line));
        Equal("default: one line may go on", 4 * line, Height(Lines(5, 1), 4.5 * line));

        LayoutResult r = Lines(5).Layout(200, 4.5 * line);
        Equal("a paragraph does not send a single line on", 3 * line, r.Fragment!.Height);
        Equal("two lines start the next page", 2 * line, Height(r.Remainder!));
        Equal("the rest keeps the option", 2, ((TextBlock)r.Remainder!).MinLinesAtBreak);
        Equal("a paragraph does not leave a single line behind", LayoutStatus.None, Lines(5).Layout(200, 1.5 * line).Status);
        Equal("two lines may stay", 2 * line, Height(Lines(5), 2.5 * line));
        Equal("three lines cannot split two and two", LayoutStatus.None, Lines(3).Layout(200, 2.5 * line).Status);
        Equal("four lines split two and two", 2 * line, Height(Lines(4), 3.5 * line));
        Equal("a paragraph that fits is not touched", 3 * line, Height(Lines(3), 3 * line));
        Equal("with three, three lines go on", 4 * line, Height(Lines(7, 3), 6.5 * line));
        Throws<ArgumentOutOfRangeException>("zero lines at a break fails", () => _ = new TextBlock("x", style) { MinLinesAtBreak = 0 });

        // In a column the paragraph that cannot leave a single line moves whole.
        r = new Column(new Spacer(3 * line), Lines(3)).Layout(200, 5 * line);
        Equal("a column sends the whole paragraph on", 3 * line, r.Fragment!.Height);
        Equal("and it arrives whole", 3 * line, Height(r.Remainder!));

        // Keep-with-next re-lays a kept paragraph a hair shorter to send its last line on: now two lines go.
        r = new Column(Lines(5).KeepWithNext(), Lines(3, 1).KeepTogether()).Layout(200, 6 * line);
        Equal("a kept paragraph gives up two lines", 3 * line, r.Fragment!.Height);
        Equal("the two lines start the next page with the next element", 5 * line, Height(r.Remainder!));
        r = new Column(new Spacer(line), Lines(3).KeepWithNext(), Lines(3, 1).KeepTogether()).Layout(200, 6 * line);
        Equal("a kept paragraph too short to give up two lines moves whole", line, r.Fragment!.Height);
        Equal("and both arrive", 6 * line, Height(r.Remainder!));

        // On real pages: no page ends or starts with a single line of the paragraph.
        var flows = new PdfDocument();
        var body = new TextStyle(new FontFamily(flows.AddFont(TestData.Regular), flows.AddFont(TestData.Bold)), 10);
        int perPage = (int)Math.Floor((PageSize.A4.Height - 80 + 0.001) / body.LineAdvance);
        new FlowDocument
        {
            Margins = new Margins(40, 40, 40, 40),
            Content = new Column(
                new TextBlock(string.Join("\n", Enumerable.Repeat("filler", perPage - 1)), body),
                new TextBlock("first\nsecond\nthird\nfourth", body) { MinLinesAtBreak = 2 },
                new TextBlock(string.Join("\n", Enumerable.Repeat("filler", perPage - 7)), body),
                new TextBlock("alpha\nbeta\ngamma\ndelta", body) { MinLinesAtBreak = 2 }),
        }.RenderTo(flows);
        var reader = PdfReader.Open(flows.ToArray());
        Equal("the flow takes three pages", 3, reader.PageCount);
        Check("the paragraph that had room for one line starts the next page", reader.ExtractText(1).TrimStart().StartsWith("first", StringComparison.Ordinal) && !reader.ExtractText(0).Contains("first"), reader.ExtractText(1));
        Check("the paragraph that had room for three lines leaves two and takes two", reader.ExtractText(1).Contains("beta") && !reader.ExtractText(1).Contains("gamma")
            && reader.ExtractText(2).TrimStart().StartsWith("gamma", StringComparison.Ordinal), reader.ExtractText(2));
    }
}
