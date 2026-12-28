using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Tagged documents: what the layout and the canvas write into the structure tree, read back from the file.</summary>
internal static class TaggedPdfTests
{
    public static void Run()
    {
        Paragraphs();
        Breaks();
        Links();
        Lists();
        Tables();
        TableBreaks();
        SpansAcrossPages();
        Pictures();
        ByHand();
        RunningParts();
        PagesMoved();
        Switches();
        Untagged();
        Templates();
    }

    internal static PdfDocument New(out TextStyle body)
    {
        var doc = new PdfDocument { Tagged = true, Language = "en", Info = { Title = "Tagged", CreationDate = TestData.Date } };
        body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        return doc;
    }

    /// <summary>Reads the structure of a document back and checks that the file is sound.</summary>
    internal static StructureDump Read(string name, PdfDocument doc)
    {
        byte[] pdf = doc.ToArray();
        var dump = new StructureDump(pdf);
        Equal($"{name}: the structure and the pages agree", "", string.Join("; ", dump.Problems));
        Check($"{name}: is deterministic", pdf.AsSpan().SequenceEqual(doc.ToArray()));
        External.QpdfClean("tagged " + name, pdf);
        return dump;
    }

    internal static StructureDump Flow(string name, Func<TextStyle, Element> content, double height = 842, double width = 595)
    {
        PdfDocument doc = New(out TextStyle body);
        new FlowDocument { PageWidth = width, PageHeight = height, Margins = new Margins(20, 20, 20, 20), Content = content(body) }.RenderTo(doc);
        return Read(name, doc);
    }

    private static void Paragraphs()
    {
        StructureDump d = Flow("paragraphs", body => new Column(
            new TextBlock("Annual report", body with { Size = 18, Bold = true }) { HeadingLevel = 1, SpaceAfter = 6 },
            new TextBlock("Year 2026", body) { HeadingLevel = 2 }.Space(before: 4),
            new Rule(Color.Black), new Spacer(5),
            new Box(new TextBlock("In a box", body)) { Background = Color.Gray(0.9) },
            new TextBlock("På svenska", body) { Language = "sv-FI" },
            new TextBlock("", body),
            new TextBlock("Lined", body with { Underline = true }),
            new Row().Add(Len.Star(), new TextBlock("left", body)).Add(Len.Star(), new TextBlock("right", body, HAlign.Right))));
        Equal("tagged: headings and paragraphs", "H1'Annual report' H2'Year 2026' P'In a box' P'På svenska'[Lang sv-FI] P'Lined' P'left' P'right'", d.Text);

        const string text = "Accessible documents read well in every program";
        d = Flow("wrapped text", body => new TextBlock(text, body), width: 110);
        Equal("tagged: a line that wraps ends in a space", $"P'{text}'", d.Text);
        d = Flow("justified text", body => new TextBlock(text, body, HAlign.Justify), width: 110);
        Equal("tagged: the words of justified lines are apart", $"P'{text}'", d.Text);
        d = Flow("hyphens", body => new TextBlock("Docu\u00ADmentation of work-order numbers", body, HAlign.Justify), width: 78);
        Equal("tagged: an added hyphen is soft and the word's own is not", "P'Docu\u00ADmentation of work-order numbers'", d.Text);
        d = Flow("a long word", body => new TextBlock("ABCDEFGHIJKLMNOPQRSTUVWXYZ", body), width: 110);
        Equal("tagged: a word broken by letter stays one word", "P'ABCDEFGHIJKLMNOPQRSTUVWXYZ'", d.Text);
        d = Flow("a shaped word", body => new TextBlock("AVA\u00ADTAR AVATAR", body with { Kerning = true, Ligatures = true }), width: 72);
        Equal("tagged: a hyphen after kerned text", "P'AVA\u00ADTAR AVATAR'", d.Text);
        d = Flow("lines", body => new TextBlock("One\nTwo\n\nThree", body));
        Equal("tagged: lines of an address are apart", "P'One Two Three'", d.Text);
        d = Flow("tabs", body => new TextBlock("Terms\t12", body) { TabStops = [new TabStop(200, TabAlign.Right, ".")] });
        Equal("tagged: a tab's leader is not read", "P'Terms'' 12'", d.Text);
        Check("tagged: the leader is decoration", d.Artifacts[0].Contains("....."), d.Artifacts[0]);

        Throws<ArgumentOutOfRangeException>("a heading level is from 1 to 6", () => _ = new TextBlock("x", TestStyle()) { HeadingLevel = 7 });
        Throws<ArgumentException>("a language is a tag", () => _ = new TextBlock("x", TestStyle()) { Language = "in Swedish" });
    }

    private static TextStyle TestStyle() { New(out TextStyle body); return body; }

    private static void Breaks()
    {
        string text = string.Join(" ", Enumerable.Range(1, 60).Select(i => "word" + i));
        StructureDump d = Flow("a paragraph over pages", body => new Column(new TextBlock(text, body) { HeadingLevel = 1 }, new TextBlock("after", body)), height: 80, width: 150);
        Check("tagged: the paragraph takes several pages", d.Reader.PageCount >= 3, d.Reader.PageCount.ToString());
        Equal("tagged: a paragraph over pages is one element", 1, d.Elements.Count(e => d.Reader.Resolve(e.Get("S")) is Arkki.Pdf.Reading.PdfName { Encoded: "H1" }));
        Check("tagged: and reads as one", d.Text.Replace("''", "") == $"H1'{text}' P'after'", d.Text);

        // One element used twice, and one flow drawn twice, are read twice: only a page break continues an element.
        d = Flow("an element used twice", body =>
        {
            var line = new TextBlock("same", body);
            return new Column(line, line, new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]).AddRow(line, line));
        });
        Equal("tagged: an element used twice is two", "P'same' P'same' Table(TR(TD(P'same') TD(P'same')))", d.Text);
        PdfDocument doc = New(out TextStyle b);
        var flow = new FlowDocument { PageWidth = 150, PageHeight = 80, Margins = new Margins(20, 20, 20, 20), Content = new TextBlock(string.Join(" ", Enumerable.Repeat("word", 20)), b) };
        flow.RenderTo(doc);
        flow.RenderTo(doc);
        Equal("tagged: a flow drawn twice is two paragraphs", 2, Read("a flow drawn twice", doc).Elements.Count);
    }

    private static void Links()
    {
        var uri = new Uri("https://example.com/a");
        StructureDump d = Flow("links", body => new TextBlock([new("See ", body), new("our site", body) { Link = uri }, new(" or ", body),
            new("here", body with { Underline = true }) { Link = uri, LinkDescription = "The price list" }, new(".", body)], HAlign.Left));
        Equal("tagged: links in a paragraph", "P'See '(Link'our site'@Link)' or '(Link'here'@Link[Alt The price list])'.'", d.Text);
        Equal("tagged: a link's annotation says its text, or its description", "our site|The price list", string.Join("|", Contents(d)));

        d = Flow("a link over lines and pages", body => new TextBlock([new("See ", body), new(string.Join(" ", Enumerable.Repeat("long link text", 8)), body with { Bold = true }) { Link = uri }, new(" end", body)]), height: 80, width: 110);
        Check("tagged: a link over lines and pages is one", d.Reader.PageCount > 1 && d.Elements.Count == 2, d.Text);
        Check("tagged: with an area on every line", Contents(d).Count >= 4 && Contents(d).Distinct().Single() == string.Join(" ", Enumerable.Repeat("long link text", 8)), string.Join("|", Contents(d)));

        PdfDocument doc = New(out TextStyle style);
        PdfPage page = doc.AddPage(), next = doc.AddPage(), gone = doc.AddPage();
        page.AddLink(10, 10, 50, 10, uri);
        page.AddLink(10, 30, 50, 10, next);
        page.AddLink(10, 50, 50, 10, gone);
        page.Canvas.BeginTag(PdfTag.P);
        page.Canvas.BeginTag(PdfTag.Link, "Go on");
        page.Canvas.Text(style.Font, 10, 10, 80, "Next");
        page.Canvas.Link(10, 70, 50, 10, next);
        page.Canvas.EndTag();
        page.Canvas.EndTag();
        doc.RemovePageAt(2);
        d = Read("links by hand", doc);
        Equal("tagged: links by hand; one to a removed page is gone", "Link@Link[Alt https://example.com/a] Link@Link[Alt 2] P(Link'Next'@Link[Alt Go on])", d.Text);
        Equal("tagged: what they say", "https://example.com/a|2|Go on", string.Join("|", Contents(d)));
    }

    /// <summary>What the link annotations say of themselves, page by page.</summary>
    private static List<string> Contents(StructureDump d) => [.. d.Reader.Pages.SelectMany(p =>
        (d.Reader.Resolve(p.Dict.Get("Annots")) as Arkki.Pdf.Reading.PdfArray)?.Items ?? []).Select(a => d.Reader.TextOf((Arkki.Pdf.Reading.PdfString)d.Reader.Resolve(((Arkki.Pdf.Reading.PdfDict)d.Reader.Resolve(a)!).Get("Contents"))!))];

    private static void Lists()
    {
        StructureDump d = Flow("lists", body => new ListBlock(body, ListMarker.Number).Add("first")
            .Add(new ListBlock(body).Add("nested").Add("too")).Add(new Column(new TextBlock("second", body), new TextBlock("more", body))));
        Equal("tagged: a list with one nested in it",
            "L(LI(Lbl'1.' LBody(P'first' L(LI(Lbl'•' LBody(P'nested')) LI(Lbl'•' LBody(P'too')))[ListNumbering Disc])) LI(Lbl'2.' LBody(P'second' P'more')))[ListNumbering Decimal]", d.Text);
        d = Flow("a list that starts with a nested one", body => new ListBlock(body, ListMarker.LowerLetter).Add(new ListBlock(body, ListMarker.Dash).Add("inner")));
        Equal("tagged: a nested list with no item before it", "L(LI(LBody(L(LI(Lbl'–' LBody(P'inner')))[ListNumbering Disc])))[ListNumbering LowerAlpha]", d.Text);

        d = Flow("a list over pages", body =>
        {
            var list = new ListBlock(body);
            for (int i = 0; i < 4; i++) list.Add(string.Join(" ", Enumerable.Repeat($"item{i}", 9)));
            return list.Add(new ListBlock(body).Add(string.Join(" ", Enumerable.Repeat("nested", 12))));
        }, height: 90, width: 130);
        Check("tagged: a list over pages is one list", d.Reader.PageCount >= 4 && Count(d, "L") == 2 && Count(d, "LI") == 5 && Count(d, "Lbl") == 5 && Count(d, "LBody") == 5 && Count(d, "P") == 5, d.Text);
    }

    internal static int Count(StructureDump d, string type) => d.Elements.Count(e => d.Reader.Resolve(e.Get("S")) is Arkki.Pdf.Reading.PdfName n && n.Encoded == type);

    private static void Tables()
    {
        StructureDump d = Flow("tables", body => new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Star(), HAlign.Right) { DecimalSeparator = ',' }, new TableColumn(Len.Star())])
            { HeaderBackground = Color.Gray(0.8), RowRule = Color.Black, Footer = p => p.IsLast ? [new TextBlock("Total", body)] : null }
            .SetHeader(body, "Name", "Sum", "Note")
            .AddRow(body, "Apples", "1,50", "")
            .AddRow(new TextBlock("Pears", body).SpanRows(2), new TextBlock("wide", body).SpanColumns(2).CellFill(Color.Gray(0.9)))
            .AddRow(new TextBlock("2,5", body), new TextBlock("x", body)));
        Equal("tagged: a table", "Table(TR(TH(P'Name')[Scope Column] TH(P'Sum')[Scope Column] TH(P'Note')[Scope Column]) "
            + "TR(TH(P'Apples')[Scope Row] TD(P'1,50') TD) TR(TH(P'Pears')[Scope Row RowSpan 2] TD(P'wide')[ColSpan 2]) TR(TD(P'2,5') TD(P'x')) "
            + "TR(TH(P'Total')[Scope Row] TD[ColSpan 2]))", d.Text);
        d = Flow("a table in a cell", body => new Table([new TableColumn(Len.Star())]).AddRow(new Table([new TableColumn(Len.Star())]).AddRow(body, "inner")));
        Equal("tagged: a table in a table", "Table(TR(TD(Table(TR(TD(P'inner'))))))", d.Text);
    }

    private static void TableBreaks()
    {
        StructureDump d = Flow("a table over pages", body =>
        {
            var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())])
            {
                Footer = p => [new TextBlock(p.IsLast ? "Total" : "Carried", body), new TextBlock(p.RowsThrough.ToString(), body)],
                Opening = p => p.RowsBefore == 0 ? null : [new TextBlock("Brought", body), new TextBlock(p.RowsBefore.ToString(), body)],
            };
            t.SetHeader(body, "Item", "Sum").AddGroup(body with { Bold = true }, "Group", "Group (continued)");
            for (int i = 0; i < 12; i++) t.AddRow(body, "row" + i, "1");
            return t.EndGroup(body, "Subtotal");
        }, height: 170);
        Check("tagged: the table takes several pages", d.Reader.PageCount >= 3, d.Reader.PageCount.ToString());
        Equal("tagged: a table over pages is one table with its header and total once",
            "Table(TR(TH(P'Item')[Scope Column] TH(P'Sum')[Scope Column]) TR(TH(P'Group')[Scope Row ColSpan 2]) "
            + string.Join(" ", Enumerable.Range(0, 12).Select(i => $"TR(TD(P'row{i}') TD(P'1'))")) + " TR(TD(P'Subtotal') TD) TR(TD(P'Total') TD(P'14')))", d.Text);
        Check("tagged: what the table repeats is decoration", d.Artifacts[0].Contains("Carried") && d.Artifacts[1].StartsWith("ItemSumBrought") && d.Artifacts[1].Contains("Group (continued)"), string.Join("|", d.Artifacts));
    }

    private static void SpansAcrossPages()
    {
        string tall = string.Join(" ", Enumerable.Range(1, 40).Select(i => "tall" + i));
        StructureDump d = Flow("a split row", body => new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())])
            .SetHeader(body, "A", "B").AddRow(new TextBlock(tall, body), new TextBlock("short", body)).AddRow(body, "next", "row"), height: 100, width: 200);
        Check("tagged: a row over pages is one row", d.Reader.PageCount >= 3 && d.Text.Replace("''", "") ==
            $"Table(TR(TH(P'A')[Scope Column] TH(P'B')[Scope Column]) TR(TD(P'{tall}') TD(P'short')) TR(TD(P'next') TD(P'row')))", d.Text);

        d = Flow("a spanning cell over pages", body =>
        {
            var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
            t.AddRow(new TextBlock(tall, body).SpanRows(12), new TextBlock("r0", body));
            for (int i = 1; i < 12; i++) t.AddRow(new TextBlock("r" + i, body));
            return t.AddRow(body, "last", "row");
        }, height: 100, width: 200);
        Check("tagged: a cell spanning rows over pages is one cell", d.Reader.PageCount >= 3 && d.Text.Replace("''", "") ==
            $"Table(TR(TD(P'{tall}')[RowSpan 12] TD(P'r0')) {string.Join(" ", Enumerable.Range(1, 11).Select(i => $"TR(TD(P'r{i}'))"))} TR(TD(P'last') TD(P'row')))", d.Text);
    }

    private static void Pictures()
    {
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        StructureDump d = Flow("pictures", body => new Column(
            new ImageBox(logo, 100, 30) { Alt = "Arkki's logo" },
            new ImageBox(logo, 100, 30) { Decorative = true },
            new ImageBox(logo, 50, 50) { Fit = ImageFit.Cover, Alt = "Cropped" },
            new ImageBox(logo, 100, 30),
            new BarcodeBox(new QrCode(), "https://example.com", 60, 60, HAlign.Right) { Alt = "Payment code" },
            new BarcodeBox(new Code128(), "123", 60, 20) { Decorative = true }));
        Equal("tagged: pictures", "Figure''[Alt Arkki's logo] Figure''[Alt Cropped] Figure'' Figure''[Alt Payment code]", d.Text);
        double[] box = [.. ((Arkki.Pdf.Reading.PdfArray)((Arkki.Pdf.Reading.PdfDict)d.Reader.Resolve(d.Elements[1].Get("A"))!).Get("BBox")!).Items.Select(v => Math.Round(((Arkki.Pdf.Reading.PdfNumber)v).Value, 2))];
        Check("tagged: a cropped picture's box is what is seen of it", box[0] == 20 && box[2] == 70 && Math.Abs(box[3] - box[1] - 50) < 0.02, string.Join(" ", box));
        Throws<ArgumentException>("a decoration has no description", () => _ = new ImageBox(logo, 1, 1) { Alt = "x", Decorative = true });
        Throws<ArgumentException>("in either order", () => _ = new BarcodeBox(new Code128(), "1", 9, 9) { Decorative = true, Alt = "x" });
        Throws<ArgumentException>("a description is not blank", () => _ = new ImageBox(logo, 1, 1) { Alt = " " });
    }

    private static void ByHand()
    {
        foreach (PdfTag[] open in new PdfTag[][] { [PdfTag.Sect], [PdfTag.Div], [PdfTag.L], [PdfTag.L, PdfTag.LI], [PdfTag.Table], [PdfTag.Table, PdfTag.TR] })
        {
            PdfDocument grouped = New(out TextStyle style);
            PdfCanvas g = grouped.AddPage(200, 200).Canvas;
            foreach (PdfTag tag in open) g.BeginTag(tag);
            g.FillRect(0, 0, 10, 10);
            Throws<InvalidOperationException>($"text straight into a {open[^1]} is refused, not lost", () => g.Text(style.Font, 10, 10, 10, "words"));
            Throws<InvalidOperationException>("turned text too", () => g.TextRotated(style.Font, 10, 10, 10, 45, "words"));
            g.BeginArtifact();
            g.Text(style.Font, 10, 10, 10, "decoration");
            g.EndArtifact();
        }

        PdfDocument doc = New(out TextStyle body);
        PdfCanvas c = doc.AddPage(200, 200).Canvas;
        c.Text(body.Font, 10, 10, 10, "loose");
        c.BeginTag(PdfTag.Sect);
        c.Line(0, 0, 10, 10);
        c.BeginTag(PdfTag.H1);
        c.Text(body.Font, 10, 10, 30, "Title");
        c.BeginArtifact();
        c.Text(body.Font, 10, 10, 40, "aside");
        c.BeginTag(PdfTag.P);
        c.EndTag();
        c.EndArtifact();
        c.Save();
        c.Text(body.Font, 10, 40, 30, "!");
        c.Restore();
        c.EndTag();
        c.BeginTag(PdfTag.Figure, "A chart");
        c.FillRect(20, 60, 30, 40);
        c.MoveTo(10, 100); c.LineTo(80, 50); c.CurveTo(90, 50, 95, 60, 90, 70); c.Stroke();
        c.TextRotated(body.Font, 10, 100, 150, 90, "Axis");
        c.EndTag();
        c.BeginTag(PdfTag.Table);
        c.BeginTag(PdfTag.TR);
        c.BeginTag(PdfTag.TH); c.Text(body.Font, 10, 10, 120, "Head"); c.EndTag();
        c.BeginTag(PdfTag.TD); c.Text(body.Font, 10, 10, 130, "Cell"); c.EndTag();
        c.EndTag();
        c.EndTag();
        c.EndTag();
        StructureDump d = Read("by hand", doc);
        Equal("tagged: what the canvas tags", "Sect(H1'Title''!' Figure'Axis'[Alt A chart] Table(TR(TH'Head'[Scope Column] TD'Cell')))", d.Text);
        Equal("tagged: the rest is decoration", "looseaside", d.Artifacts[0]);
        double[] box = [.. ((Arkki.Pdf.Reading.PdfArray)((Arkki.Pdf.Reading.PdfDict)d.Reader.Resolve(d.Elements[2].Get("A"))!).Get("BBox")!).Items.Select(v => ((Arkki.Pdf.Reading.PdfNumber)v).Value)];
        double wide = body.Font.Width("Axis", 10);
        Check("tagged: a figure's box holds all that is drawn of it", box[0] == 10 && Math.Abs(box[1] - 50) < 0.01 && Math.Abs(box[2] - (100 - body.Font.Descent * 10)) < 0.01 && Math.Abs(box[3] - 150) < 0.01 && wide < 100, string.Join(" ", box));

        // Drawing goes on after a save: the open sequence was ended and a new one begins.
        c.BeginTag(PdfTag.P);
        c.Text(body.Font, 10, 10, 170, "later");
        Throws<InvalidOperationException>("a tag left open is refused", () => doc.ToArray());
        c.EndTag();
        Check("tagged: drawing can go on after a save", Read("drawn on after a save", doc).Text.EndsWith("P'later'"));

        Throws<InvalidOperationException>("EndTag with nothing open", c.EndTag);
        Throws<InvalidOperationException>("EndArtifact with nothing open", c.EndArtifact);
        c.BeginArtifact();
        Throws<InvalidOperationException>("EndTag does not end an artifact scope", c.EndTag);
        c.EndArtifact();
        Throws<InvalidOperationException>("a cell belongs in a row", () => c.BeginTag(PdfTag.TD));
        c.BeginTag(PdfTag.L);
        Throws<InvalidOperationException>("a list holds items", () => c.BeginTag(PdfTag.P));
        c.BeginTag(PdfTag.Caption);
        c.EndTag();
        c.EndTag();
        Throws<ArgumentOutOfRangeException>("an unknown tag", () => c.BeginTag((PdfTag)99));
        var callback = new FlowDocument { Content = new Custom(10, (canvas, _, _, _) => canvas.BeginTag(PdfTag.P)) };
        Throws<InvalidOperationException>("a callback ends the tags it begins", () => callback.RenderTo(New(out _)));
        callback = new FlowDocument { Content = new Custom(10, (_, _, _, _) => { }), PageOverlay = (canvas, _) => canvas.EndArtifact() };
        Throws<InvalidOperationException>("and no others", () => callback.RenderTo(New(out _)));
    }

    private static void RunningParts()
    {
        PdfDocument doc = New(out TextStyle body);
        var site = new Uri("https://example.com/");
        new FlowDocument
        {
            PageWidth = 300, PageHeight = 200, Margins = new Margins(10, 10, 10, 10),
            PageBackground = (c, _) => { c.BeginTag(PdfTag.P); c.Text(body.Font, 8, 5, 8, "background"); c.EndTag(); },
            Header = _ => new TextBlock("header", body) { HeadingLevel = 1 },
            Footer = p => new TextBlock([new($"page {p.PageNumber} ", body), new("Example Ltd", body) { Link = site }]),
            Content = new Column(new TextBlock("one", body), new PageBreak(), new TextBlock("two", body), new Custom(10, (c, x, y, _) => c.Text(body.Font, 8, x, y + 8, "custom")),
                new Custom(10, (c, x, y, _) => { c.BeginTag(PdfTag.P); c.Text(body.Font, 8, x, y + 8, "tagged"); c.EndTag(); })),
            LastPageOverlay = (c, _) => { c.BeginTag(PdfTag.P); c.Text(body.Font, 8, 5, 90, "pay here"); c.EndTag(); },
            PageOverlay = (c, _) => { c.BeginTag(PdfTag.P); c.Text(body.Font, 8, 5, 95, "draft"); c.EndTag(); },
        }.RenderTo(doc);
        StructureDump d = Read("running parts", doc);
        Equal("tagged: what repeats on the pages is no part of the text, and its link is there once", "P'one' Link@Link@Link[Alt Example Ltd] P'two' P'tagged' P'pay here'", d.Text);
        Equal("tagged: the link of a footer says its text", "Example Ltd", Contents(d).Distinct().Single());
        Equal("tagged: the running parts are decoration", "backgroundheadercustompage 2 Example Ltddraft", d.Artifacts[1]);
    }

    private static void PagesMoved()
    {
        PdfDocument doc = New(out TextStyle body);
        for (int i = 1; i <= 3; i++)
        {
            PdfCanvas c = doc.AddPage(100, 100).Canvas;
            c.BeginTag(PdfTag.P); c.Text(body.Font, 10, 10, 20, "page" + i); c.EndTag();
        }
        doc.MovePage(2, 0);
        doc.RemovePageAt(1);
        PdfCanvas cover = doc.InsertPage(0, (100, 100)).Canvas;
        cover.BeginTag(PdfTag.H1); cover.Text(body.Font, 10, 10, 20, "Cover"); cover.EndTag();
        Equal("tagged: the structure follows the order of the pages", "H1'Cover' P'page3' P'page2'", Read("moved pages", doc).Text);
    }

    private static void Switches()
    {
        var doc = new PdfDocument();
        Check("a document is not tagged by default", doc is { Tagged: false, PdfUA1: false });
        doc.PdfUA1 = true;
        doc.Tagged = false;
        Check("PDF/UA-1 is always tagged", doc.Tagged);
        doc.PdfUA1 = false;
        Check("and the document is not without it", !doc.Tagged);
        doc.PdfA = PdfAProfile.A2a;
        Check("level A is tagged", doc.Tagged);
        doc.PdfA3b = false;
        doc.PdfA = PdfAProfile.None;
        doc.AddPage().Canvas.Line(0, 0, 1, 1);
        Throws<InvalidOperationException>("tagging starts before drawing", () => doc.Tagged = true);
        Throws<InvalidOperationException>("also through PDF/UA", () => doc.PdfUA1 = true);
        Throws<InvalidOperationException>("and through level A", () => doc.PdfA = PdfAProfile.A3a);
        Check("a refused switch changes nothing", doc is { Tagged: false, PdfUA1: false, PdfA: PdfAProfile.None });
        doc.PdfA = PdfAProfile.A3b;

        PdfDocument tagged = New(out _);
        tagged.ImportPages(Arkki.Pdf.Reading.PdfReader.Open(TestData.Pdf("arkki-2pages")));
        Throws<InvalidOperationException>("a tagged document has no page without tags", () => tagged.ToArray());
    }

    private static void Templates()
    {
        const string json = """
            { "version": 1,
              "styles": { "body": { "font": "sans", "size": 10 } },
              "content": { "type": "column", "children": [
                { "type": "text", "text": "Hinnasto", "style": "body", "heading": 1, "language": "fi" },
                { "type": "text", "text": "here", "style": "body", "link": "https://example.com/", "linkDescription": "Prices of {{name}}" },
                { "type": "text", "spans": [ { "text": "or ", "style": "body" }, { "text": "there", "style": "body", "link": "https://example.com/", "linkDescription": "More" } ] },
                { "type": "image", "image": "logo", "maxWidth": 50, "maxHeight": 50, "alt": "Logo of {{name}}" },
                { "type": "image", "image": "logo", "maxWidth": 50, "maxHeight": 50, "decorative": true },
                { "type": "barcode", "symbology": "code128", "text": "A-1", "width": 80, "height": 20, "alt": "Number A-1" },
                { "type": "table", "textStyle": "body", "columns": [ { "width": "*", "rowHeader": true }, { "width": "*" } ], "rows": [ { "cells": [ "name", "value" ] } ] } ] } }
            """;
        (byte[] Pdf, string Written) Make(string template)
        {
            var doc = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "Template", CreationDate = TestData.Date } };
            var resources = TemplateSamples.Resources(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));
            FlowDocument flow = DocumentTemplate.Parse(template).Bind(resources, new TemplateData().Set("name", "Arkki"));
            flow.RenderTo(doc);
            return (doc.ToArray(), DocumentTemplate.From(flow, null, null, resources).ToJson());
        }
        var (pdf, written) = Make(json);
        var dump = new StructureDump(pdf);
        Equal("tagged: a template", "H1'Hinnasto'[Lang fi] P(Link'here'@Link[Alt Prices of Arkki]) P'or '(Link'there'@Link[Alt More]) Figure''[Alt Logo of Arkki] Figure''[Alt Number A-1] Table(TR(TH(P'name')[Scope Row] TD(P'value')))", dump.Text);
        Equal("tagged: a template's links", "Prices of Arkki|More", string.Join("|", Contents(dump)));
        Check("tagged: the keys are written back and mean the same", Make(written).Pdf.AsSpan().SequenceEqual(pdf), written);
        foreach (var (what, from, to) in ((string, string, string)[])[("a heading level", "\"heading\": 1", "\"heading\": 7"), ("a language", "\"fi\"", "\"in Finnish\""), ("a decoration with a description", "\"decorative\": true", "\"decorative\": true, \"alt\": \"x\"")])
            Throws<InvalidDataException>($"a template with a wrong key: {what}", () => Make(json.Replace(from, to)));
    }

    private static void Untagged()
    {
        // The new properties say nothing in a document that is not tagged: its bytes are the same without them.
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        byte[] Make(bool told)
        {
            var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
            new FlowDocument
            {
                Content = new Column(
                    told ? new TextBlock("Title", body) { HeadingLevel = 1, Language = "en" } : new TextBlock("Title", body),
                    new TextBlock([told ? new TextSpan("link", body) { Link = new Uri("https://example.com"), LinkDescription = "x" } : new TextSpan("link", body) { Link = new Uri("https://example.com") }]),
                    told ? new ImageBox(logo, 50, 50) { Alt = "logo" } : new ImageBox(logo, 50, 50),
                    new Table([told ? new TableColumn(Len.Star()) { RowHeader = true } : new TableColumn(Len.Star())]).AddRow(body, "cell"),
                    new Custom(10, (c, x, y, _) => { if (told) c.BeginTag(PdfTag.Figure, "x"); c.Line(x, y, x + 5, y); if (told) c.EndTag(); })),
            }.RenderTo(doc);
            return doc.ToArray();
        }
        byte[] plain = Make(told: false);
        Check("untagged: the bytes do not change", plain.AsSpan().SequenceEqual(Make(told: true)));
        Check("untagged: no structure is written", !Encoding.Latin1.GetString(plain).Contains("Struct"));
    }
}
