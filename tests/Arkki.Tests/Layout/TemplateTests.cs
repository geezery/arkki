using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.TemplateSamples;

namespace Arkki.Tests;

/// <summary>Templates as data: a JSON layout bound to data gives the document code would build, a tree is written back, and a bad template says where it is wrong.</summary>
internal static class TemplateTests
{
    public static void Run()
    {
        SameAsCode();
        Binding();
        RoundTrip();
        Writing();
        PageSetUp();
        BadTemplates();
        Limits();
        Arguments();
    }

    /// <summary>Binding must fail with a message that names the place.</summary>
    private static void Bad2(string name, string json, string where, TemplateData data) =>
        Refused<InvalidDataException>(name, where, () => Render(json, data));

    private static string Text(byte[] pdf) => PdfReader.Open(pdf).ExtractText();

    /// <summary>A template around one content element, with the styles "body" and "bold".</summary>
    private static string Doc(string content, string extra = "") =>
        "{\"version\": 1, " + extra + " \"styles\": {\"body\": {\"font\": \"sans\", \"size\": 10}, \"bold\": {\"base\": \"body\", \"bold\": true}}, \"content\": " + content + "}";

    private static void SameAsCode()
    {
        byte[] fromCode = Render(InvoiceInCode);
        byte[] fromTemplate = Render(Invoice, InvoiceData());
        Check("a bound template gives the bytes of the same document built in code", fromCode.AsSpan().SequenceEqual(fromTemplate),
            $"{fromCode.Length} and {fromTemplate.Length} bytes");
        Check("the same template and data give the same bytes", fromTemplate.AsSpan().SequenceEqual(Render(Invoice, InvoiceData())));
        External.QpdfClean("template invoice", fromTemplate);
        if (External.PopplerText(fromTemplate) is { } poppler) Check("poppler reads the bound values", poppler.Contains("Invoice 1187") && poppler.Contains("Page 1 (1)"), poppler);

        // One parsed template serves many documents, also at the same time.
        DocumentTemplate shared = DocumentTemplate.Parse(Invoice);
        byte[][] parallel = new byte[8][];
        Parallel.For(0, parallel.Length, i => parallel[i] = Render(sans => shared.Bind(Resources(sans), InvoiceData())));
        Check("one template binds in parallel", parallel.All(p => p.AsSpan().SequenceEqual(fromTemplate)));
    }

    private static void Binding()
    {
        string text = Text(Render(Invoice, InvoiceData()));
        Check("a placeholder takes its value", text.Contains("Invoice 1187"));
        Check("a row is repeated for each item", text.Contains("Machining 1") && text.Contains("Machining 2"));
        Check("a repeated row sees the values around it", text.Contains("258,00 EUR"));
        Check("list items repeat", text.Contains("Payment in 14 days") && text.Contains("Penalty interest 8 %"));
        Check("an element is present when its value is", text.Contains("Your reference:") && text.Contains("PO-7"));
        Check("a row is absent when its value is empty", !text.Contains("Discount"));
        Check("the footer knows the page number and count", text.Contains("Page 1 (1)"));

        text = Text(Render(Invoice, InvoiceData(reference: null, discount: "-10,00")));
        Check("an element is absent when its value is null", !text.Contains("Your reference:"));
        Check("a row is present when its value is", text.Contains("Discount") && text.Contains("-10,00"));

        byte[] long_ = Render(Invoice, InvoiceData(lines: 120));
        var reader = PdfReader.Open(long_);
        Check("repeated rows flow over pages", reader.PageCount == 4, reader.PageCount + " pages");
        Check("each page has its own number", reader.ExtractText(1).Contains("Page 2 (4)") && reader.ExtractText(3).Contains("Page 4 (4)"));
        Check("the table header repeats on the next page", reader.ExtractText(1).Contains("Amount"));

        // Children of a column repeat too, a repeat can hold a repeat, and the innermost item is looked in first.
        string nested = Doc("""
            {"type": "column", "children": [
              {"repeat": "groups", "item": {"type": "column", "children": [
                {"type": "text", "text": "{{name}} of {{owner}}", "style": "bold"},
                {"repeat": "members", "item": {"type": "text", "text": "- {{name}}", "style": "body"}},
                {"type": "text", "when": "members", "text": "has members", "style": "body"} ]}} ]}
            """);
        var data = new TemplateData().Set("owner", "Arkki").Set("name", "outer").Set("groups",
        [
            new TemplateData().Set("name", "Alpha").Set("members", [new TemplateData().Set("name", "one"), new TemplateData().Set("name", "two")]),
            new TemplateData().Set("name", "Beta").Set("members", []),
        ]);
        text = Text(Render(nested, data));
        Check("column children repeat, nested", text.Contains("Alpha of Arkki") && text.Contains("- one") && text.Contains("- two") && text.Contains("Beta of Arkki"));
        Equal("an empty list is absent for when", 1, text.Split("has members").Length - 1);

        // A value is not read again: braces in the data are text.
        text = Text(Render(Doc("""{"type": "text", "text": "[{{v}}]", "style": "body"}"""), new TemplateData().Set("v", "{{number}}")));
        Check("placeholders in the data are not filled", text.Contains("[{{number}}]"));

        // Where exactly one element is needed, an absent one leaves an empty place.
        string cell = Doc("""
            {"type": "table", "textStyle": "body", "columns": [{"width": "*"}, {"width": "*"}],
             "rows": [{"cells": [{"type": "text", "when": "missing", "text": "hidden", "style": "body"}, "shown"]}]}
            """);
        text = Text(Render(cell, new TemplateData()));
        Check("an absent cell leaves the row whole", text.Contains("shown") && !text.Contains("hidden"));

        // An absent header is no header.
        string noHeader = Doc("""{"type": "text", "text": "body text", "style": "body"}""", """ "header": {"type": "text", "when": "draft", "text": "DRAFT", "style": "bold"},""");
        Check("a header is present when its value is", Text(Render(noHeader, new TemplateData().Set("draft", "yes"))).Contains("DRAFT"));
        Check("a header is absent when its value is not", !Text(Render(noHeader, new TemplateData())).Contains("DRAFT"));

        // The application's own style, and a template's style of the same name in its place.
        string styled = """{"version": 1, "content": {"type": "text", "text": "styled", "style": "house"}}""";
        byte[] house = Render(sans => DocumentTemplate.Parse(styled).Bind(Resources(sans).AddStyle("house", new TextStyle(sans, 20)), new TemplateData()));
        byte[] code = Render(sans => new FlowDocument { Content = new TextBlock("styled", new TextStyle(sans, 20)) });
        Check("a style the application supplies", house.AsSpan().SequenceEqual(code));
        string overridden = """{"version": 1, "styles": {"house": {"base": "house", "size": 30}}, "content": {"type": "text", "text": "styled", "style": "house"}}""";
        house = Render(sans => DocumentTemplate.Parse(overridden).Bind(Resources(sans).AddStyle("house", new TextStyle(sans, 20)), new TemplateData()));
        code = Render(sans => new FlowDocument { Content = new TextBlock("styled", new TextStyle(sans, 30)) });
        Check("a template's style takes the place of the application's", house.AsSpan().SequenceEqual(code));

        // Texts in the columns a cell spanning rows leaves free take those columns' alignment.
        string spanned = Doc("""
            {"type": "table", "textStyle": "body", "verticalAlign": "bottom", "columns": [{"width": "*"}, {"width": "*", "align": "right"}, {"width": "*", "align": "center"}],
             "rows": [{"cells": [{"type": "rowSpan", "rows": 2, "content": {"type": "text", "text": "tall", "style": "body"}}, "1", "a"]},
                      {"style": {"verticalAlign": "middle"}, "cells": ["2", "b"]}]}
            """);
        byte[] spanInCode = Render(sans =>
        {
            var body = new TextStyle(sans, 10);
            var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star(), HAlign.Right), new TableColumn(Len.Star(), HAlign.Center)]) { VerticalAlign = VAlign.Bottom };
            t.AddRow(new TextBlock("tall", body).SpanRows(2), new TextBlock("1", body, HAlign.Right), new TextBlock("a", body, HAlign.Center));
            t.AddRow(new RowStyle { VerticalAlign = VAlign.Middle }, new TextBlock("2", body, HAlign.Right), new TextBlock("b", body, HAlign.Center));
            return new FlowDocument { Content = t };
        });
        Check("a cell spanning rows, and texts beside it", Render(spanned, new TemplateData()).AsSpan().SequenceEqual(spanInCode));

        // Carried forward and brought forward: the rows between two pages take the values of the last row before the break.
        string running = Doc("""
            {"type": "table", "textStyle": "body", "columns": [{"width": "*"}, {"width": "40mm", "align": "right"}],
             "rows": [{"repeat": "lines", "item": {"cells": ["{{name}}", "{{amount}}"]}}, {"cells": ["Total", "{{total}}"]}],
             "carriedForward": {"textStyle": "bold", "style": {"ruleAbove": "#000000"}, "cells": ["Carried forward to {{next}}", "sum {{running}}"]},
             "broughtForward": {"cells": ["Brought forward", "sum {{running}}"]}}
            """);
        var sums = new TemplateData().Set("total", "all").Set("next", "the next page").Set("running", "R0.")
            .Set("lines", Enumerable.Range(1, 100).Select(i => new TemplateData().Set("name", "Line " + i).Set("amount", "1,00").Set("running", "R" + i + ".")));
        var pages = PdfReader.Open(Render(running, sums));
        string first = pages.ExtractText(0), second = pages.ExtractText(1), final = pages.ExtractText(pages.PageCount - 1);
        int lastOnFirst = Enumerable.Range(1, 100).Last(i => first.Contains("Line " + i + "\n") || first.Contains("Line " + i + " ") || first.EndsWith("Line " + i));
        Check("the table runs over pages", pages.PageCount >= 2 && lastOnFirst < 100, pages.PageCount + " pages");
        Check("carried forward shows the last row's value", first.Contains("Carried forward to the next page") && first.Contains($"sum R{lastOnFirst}."), first);
        Check("brought forward shows the same value", second.Contains("Brought forward") && second.Contains($"sum R{lastOnFirst}."), second);
        Check("the first part has nothing brought forward and the last nothing carried", !first.Contains("Brought forward") && !final.Contains("Carried forward"));
        // The rows after the repeated ones have no value of their own: the last repeated row's is shown.
        var few = new TemplateData().Set("total", "all").Set("next", "p").Set("running", "R0.").Set("lines", [new TemplateData().Set("name", "only").Set("amount", "1").Set("running", "R1.")]);
        string tail = running.Replace("""{"cells": ["Total", "{{total}}"]}""", string.Join(", ", Enumerable.Repeat("""{"cells": ["Total", "{{total}}"]}""", 60)));
        pages = PdfReader.Open(Render(tail, few));
        Check("a break after the last repeated row carries its value", pages.PageCount == 2 && pages.ExtractText(0).Contains("sum R1.") && pages.ExtractText(1).Contains("sum R1."), pages.ExtractText());
        Bad2("a carried forward row needs its value around the table too", running, "$.content.carriedForward.cells[1]", new TemplateData().Set("total", "t").Set("next", "n").Set("lines", []));
        Check("a table on one page has neither", !Text(Render(running, new TemplateData().Set("total", "all").Set("next", "").Set("running", "").Set("lines", [new TemplateData().Set("name", "x").Set("amount", "1").Set("running", "R")])))
            .Contains("forward"));

        // Overlays are code: they come in at binding.
        int under = 0, drawn = 0, last = 0;
        Render(sans =>
        {
            TemplateResources resources = Resources(sans);
            resources.PageBackground = (_, _) => under++;
            resources.PageOverlay = (_, _) => drawn++;
            resources.LastPageOverlay = (_, _) => last++;
            return DocumentTemplate.Parse(Invoice).Bind(resources, InvoiceData(lines: 120));
        });
        Check("the background and the overlays of the resources are drawn", under == 4 && drawn == 4 && last == 1, $"{under}, {drawn} and {last}");

        // A link takes a placeholder, so each invoice can open its own payment page.
        string linked = Doc("""{"type": "text", "text": "Pay here", "style": "body", "link": "https://example.com/pay/{{number}}"}""");
        byte[] withLink = Render(linked, new TemplateData().Set("number", "1187"));
        byte[] linkInCode = Render(sans => new FlowDocument { Content = new TextBlock([new TextSpan("Pay here", new TextStyle(sans, 10)) { Link = new Uri("https://example.com/pay/1187") }]) });
        Check("a link with a placeholder", withLink.AsSpan().SequenceEqual(linkInCode));
    }

    /// <summary>A tree with every element and property a template holds, built in code.</summary>
    private static FlowDocument Everything(FontFamily sans, IHyphenator hyphenator)
    {
        var body = new TextStyle(sans, 9);
        TextStyle bold = body with { Bold = true };
        TextStyle odd = new(sans, 11.5, Bold: true, Ink: Color.Gray(0.35), LineHeight: 1.4, Italic: true);
        TextStyle marked = body with { Underline = true, Strikethrough = true, Kerning = true, Ligatures = true };
        TextStyle raised = body with { Position = TextPosition.Superscript };
        var table = new Table([new TableColumn(Len.Star(2)), new TableColumn(Len.Pt(60.5), HAlign.Right), new TableColumn(Len.Star(), HAlign.Center)])
        {
            CellPaddingX = 4, CellPaddingY = 3, HeaderBackground = Color.Gray(0.9), HeaderRule = Color.Black, RowRule = Color.FromHex("#cccccc"), RuleWidth = 0.6,
        };
        table.SetHeader(new RowStyle(Background: Color.FromHex("#eeeeff"), MinHeight: 20), new TextBlock("Item", bold), new TextBlock("Amount", bold, HAlign.Right), new TextBlock("Note", bold));
        table.AddRow(body, "Machining", "258,00", "ok");
        table.AddRow(new RowStyle(Color.White, Color.Black, Color.Black, 0.8, 5, 6, 18, 1),
            new TextBlock("Spans two", body).SpanColumns(2).CellFill(Color.FromHex("#fff0f0"), Color.Black, 0.7), new TextBlock("x", body).CellFill(null));
        table.AddRow(new RowStyle(MinHeight: 30) { VerticalAlign = VAlign.Bottom }, new TextBlock("Tall", body).SpanRows(2), new TextBlock("1", body), new TextBlock("a", body));
        table.AddRow(new RowStyle { VerticalAlign = VAlign.Top }, new TextBlock("2", body, HAlign.Right), new TextBlock("b", body, HAlign.Center));
        table.AddRow(new TextBlock("Total", bold).SpanColumns(3));
        table.VerticalAlign = VAlign.Middle;
        return new FlowDocument
        {
            PageWidth = PageSize.A5.Width, PageHeight = PageSize.A5.Height, Margins = new Margins(30, 40.5, 30, 36),
            HeaderGap = 6, FooterGap = 3, LastPageReserve = 50,
            Content = new Column(
                new TextBlock("Everything {{number}}", odd, HAlign.Center) { SpaceBefore = 3, SpaceAfter = 9 },
                new TextBlock([new TextSpan("Due ", body), new TextSpan("7.12.2026", bold), new TextSpan(" kirjasto­kortti", odd)], HAlign.Justify) { Hyphenator = hyphenator },
                new TextBlock([new TextSpan("AVATAR office", marked), new TextSpan("2", raised), new TextSpan("x", body with { Position = TextPosition.Subscript }),
                    new TextSpan(" arkki.dev", body) { Link = new Uri("https://arkki.dev/a?b=c") }]) { MinLinesAtBreak = 2 },
                new TextBlock([new TextSpan("mail us", bold) { Link = new Uri("mailto:info@example.com") }]),
                new TextBlock("Terms of delivery\t12\tend", body) { TabStops = [new TabStop(double.MaxValue, TabAlign.Right, "."), new TabStop(100)] },
                new Box(new ImageBox(Vector, 60, 40, HAlign.Center)) { Left = 3, Top = 3, Right = 3, Bottom = 3, Background = Color.Gray(0.9), BorderColor = Color.Black, CornerRadius = 4 },
                new Row { Spacing = 10, VerticalAlign = VAlign.Middle }
                    .Add(Len.Star(), new TextBlock("left", body).Padding(4).Background(Color.Gray(0.95)))
                    .Add(Len.Mm(30), new Box(new TextBlock("right", body)) { Left = 1, Top = 2, Right = 3, Bottom = 4, BorderColor = Color.Black, BorderWidth = 1.5 })
                    .Add(Len.Star(1.5), new ImageBox(Logo, 80, 30, HAlign.Right)),
                new Rule(Color.FromHex("#336699"), 1.25),
                new Rule(Color.Black),
                new Spacer(12.5),
                new TextBlock("Heading", bold).KeepWithNext(),
                table.KeepTogether(),
                new ListBlock(body, ListMarker.LowerLetter, 20) { Spacing = 2, Start = 3, Align = HAlign.Justify }
                    .Add("First")
                    .Add(new ListBlock(bold, ListMarker.Dash).Add("Nested"))
                    .Add(new TextBlock("Third", bold)),
                new PageBreak(),
                new BarcodeBox(new Code128(), "A-1187", 200, 40, HAlign.Center),
                new BarcodeBox(new Ean13(), "640123456789", 120, 50),
                new BarcodeBox(new QrCode(QrErrorCorrection.Q), "https://example.com/{{number}}", 80, 80, HAlign.Right),
                new BarcodeBox(new QrCode(), "plain", 60, 60),
                new BarcodeBox(new Itf14(), "0640123456789", 150, 40),
                new BarcodeBox(new DataMatrix(), "plain", 40, 40),
                new BarcodeBox(new DataMatrix { Gs1 = true }, "(01)06401234567891", 40, 40),
                new BarcodeBox(new Pdf417(), "plain", 150, 40),
                new BarcodeBox(new Pdf417 { ErrorCorrectionLevel = 4, Columns = 5 }, "with options", 150, 60)) { Spacing = 5 },
        };
    }

    /// <summary>A page of a PDF as a graphic: a rule and a word.</summary>
    private static readonly PdfGraphic Vector = MakeVector();

    private static PdfGraphic MakeVector()
    {
        var document = new PdfDocument();
        document.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        PdfCanvas canvas = document.AddPage(120, 80).Canvas;
        canvas.Line(10, 40, 110, 40);
        canvas.Text(document.AddFont(TestData.Regular), 12, 10, 30, "vector");
        return PdfGraphic.Load(document.ToArray());
    }

    private sealed class EveryThird : IHyphenator
    {
        public IEnumerable<int> BreakPoints(string word) => Enumerable.Range(1, word.Length / 3).Select(i => i * 3);
    }

    private static void RoundTrip()
    {
        var hyphenator = new EveryThird();
        string? json = null;
        // The tree's own placeholders are filled on both sides, so the comparison is of the layout alone.
        var data = new TemplateData().Set("number", "{{number}}");
        byte[] fromCode = Render(sans => Everything(sans, hyphenator));
        byte[] fromJson = Render(sans =>
        {
            TemplateResources resources = Resources(sans).AddHyphenator("third", hyphenator).AddStyle("body", new TextStyle(sans, 9)).AddGraphic("vector", Vector);
            json = DocumentTemplate.From(Everything(sans, hyphenator), resources).ToJson();
            return DocumentTemplate.Parse(json).Bind(resources, data);
        });
        Check("a tree written as a template and read back gives the same bytes", fromCode.AsSpan().SequenceEqual(fromJson), $"{fromCode.Length} and {fromJson.Length} bytes");

        Check("a style the resources name is written by that name", json!.Contains("\"style\": \"body\""));
        Check("other styles are defined in the template", json.Contains("\"style1\": {") && json.Contains("\"style2\": {"));
        Check("an exact colour is written as hex and another as numbers", json.Contains("\"#336699\"") && json.Contains("0.35"));
        Check("the written template uses line feeds only", !json.Contains('\r') && json.Contains('\n'));
        Check("letters are written as themselves", DocumentTemplate.Parse("""{"version":1,"content":{"type":"text","text":"Määrä é","style":"s"}}""").ToJson().Contains("Määrä é"));
        Check("parsing and writing again changes nothing", DocumentTemplate.Parse(json).ToJson() == json);
        Check("the UTF-8 form is the same text", Encoding.UTF8.GetString(DocumentTemplate.Parse(json).ToUtf8Json()) == json);
        Check("a byte order mark is accepted", DocumentTemplate.Parse([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(json)]).ToJson() == json);

        // The header and the footer are written from elements.
        fromJson = Render(sans =>
        {
            var small = new TextStyle(sans, 7);
            TemplateResources resources = Resources(sans);
            var template = DocumentTemplate.From(new FlowDocument { Content = new TextBlock("content", small) },
                new TextBlock("Top", small), new TextBlock("Page {{page}} ({{pages}})", small, HAlign.Right), resources);
            return DocumentTemplate.Parse(template.ToUtf8Json()).Bind(resources, new TemplateData());
        });
        fromCode = Render(sans =>
        {
            var small = new TextStyle(sans, 7);
            return new FlowDocument
            {
                Content = new TextBlock("content", small),
                Header = _ => new TextBlock("Top", small),
                Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", small, HAlign.Right),
            };
        });
        Check("a header and a footer written from elements", fromCode.AsSpan().SequenceEqual(fromJson));
    }

    private static void Writing()
    {
        var document = new PdfDocument();
        var sans = new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold));
        var other = new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold));
        var body = new TextStyle(sans, 9);
        TemplateResources resources = Resources(sans);
        FlowDocument Flow(Element content) => new() { Content = content };

        Refused<NotSupportedException>("Custom is refused by name", "Custom", () => DocumentTemplate.From(Flow(new Column(new Custom(10, (_, _, _, _) => { }))), resources));
        Refused<NotSupportedException>("an element of the application's own is refused by name", nameof(OwnElement), () => DocumentTemplate.From(Flow(new OwnElement()), resources));
        Refused<NotSupportedException>("a header in code is refused", "FlowDocument.Header",
            () => DocumentTemplate.From(new FlowDocument { Content = new Spacer(1), Header = _ => null }, resources));
        Refused<NotSupportedException>("a footer in code is refused", "FlowDocument.Footer",
            () => DocumentTemplate.From(new FlowDocument { Content = new Spacer(1), Footer = _ => null }, resources));
        Refused<NotSupportedException>("an overlay is refused", "LastPageOverlay",
            () => DocumentTemplate.From(new FlowDocument { Content = new Spacer(1), LastPageOverlay = (_, _) => { } }, resources));
        Refused<NotSupportedException>("a page background is refused", "PageBackground",
            () => DocumentTemplate.From(new FlowDocument { Content = new Spacer(1), PageBackground = (_, _) => { } }, resources));
        Refused<NotSupportedException>("a table footer in code is refused", "Table.Footer",
            () => DocumentTemplate.From(Flow(new Table([new TableColumn(Len.Star())]) { Footer = _ => null }), resources));
        Refused<ArgumentException>("a graphic the resources do not name", "graphic", () => DocumentTemplate.From(Flow(new ImageBox(Vector, 10, 10)), resources));
        Refused<ArgumentException>("a link of a kind a template does not hold", "$.content.link",
            () => DocumentTemplate.From(Flow(new TextBlock([new TextSpan("x", body) { Link = new Uri("ftp://example.com/") }])), resources));
        Refused<NotSupportedException>("a barcode from a matrix is refused", "matrix",
            () => DocumentTemplate.From(Flow(new BarcodeBox(new Code128().Encode("1"), 50, 20)), resources));
        Refused<NotSupportedException>("a symbology of the application's own is refused by name", nameof(OwnSymbology),
            () => DocumentTemplate.From(Flow(new BarcodeBox(new OwnSymbology(), "1", 50, 20)), resources));
        Refused<ArgumentException>("a font the resources do not name", "font", () => DocumentTemplate.From(Flow(new TextBlock("x", new TextStyle(other, 9))), resources));
        Refused<ArgumentException>("an image the resources do not name", "image",
            () => DocumentTemplate.From(Flow(new ImageBox(PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)), 10, 10)), resources));
        Refused<ArgumentException>("a hyphenator the resources do not name", "hyphenator",
            () => DocumentTemplate.From(Flow(new TextBlock("x", body) { Hyphenator = new EveryThird() }), resources));
        Refused<ArgumentException>("a text with braces that are no placeholder", "{{", () => DocumentTemplate.From(Flow(new TextBlock("a {{ b", body)), resources));
        Refused<ArgumentException>("a value the reader would refuse", "$.content.left", () => DocumentTemplate.From(Flow(new Box(new Spacer(1)) { Left = -5 }), resources));
        Refused<ArgumentException>("the page number outside the header and footer", "{{page}}", () => DocumentTemplate.From(Flow(new TextBlock("{{page}}", body)), resources));

        var loop = new Column();
        loop.Add(loop);
        Refused<ArgumentException>("a tree that holds itself", "nested", () => DocumentTemplate.From(Flow(loop), resources));
        Throws<ArgumentNullException>("From refuses a null document", () => DocumentTemplate.From(null!, resources));
        Throws<ArgumentNullException>("From refuses null resources", () => DocumentTemplate.From(Flow(new Spacer(1)), null!));

        // The second page's part of a table is a tree too: what is left of it is what gets written.
        var table = new Table([new TableColumn(Len.Star())]);
        for (int i = 0; i < 10; i++) table.AddRow(body, "row " + i);
        Element rest = table.Layout(200, 3 * (body.LineAdvance + 5)).Remainder!;
        string json = DocumentTemplate.From(Flow(rest), resources).ToJson();
        Check("the rest of a split table writes its own rows", !json.Contains("row 2") && json.Contains("row 3") && json.Contains("row 9"));
    }

    private sealed class OwnElement : Element
    {
        public override LayoutResult Layout(double width, double height) => new Spacer(1).Layout(width, height);
    }

    private sealed class OwnSymbology : IBarcodeSymbology
    {
        public BarcodeMatrix Encode(string text) => new(3, 1, 1);
    }

    private static void Refused<T>(string name, string mentions, Action action) where T : Exception
    {
        try { action(); Check(name, false, "no exception"); }
        catch (T e) { Check(name, e.Message.Contains(mentions, StringComparison.Ordinal), e.Message); }
        catch (Exception e) { Check(name, false, e.GetType().Name + ": " + e.Message); }
    }

    private static void PageSetUp()
    {
        var document = new PdfDocument();
        TemplateResources resources = Resources(new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold)));
        FlowDocument Bind(string page) => DocumentTemplate.Parse(Doc("""{"type": "spacer", "height": 1}""", page)).Bind(resources, new TemplateData());

        FlowDocument plain = Bind("");
        var defaults = new FlowDocument { Content = new Spacer(1) };
        Check("without a page set-up the document is FlowDocument's own",
            (plain.PageWidth, plain.PageHeight, plain.Margins, plain.HeaderGap, plain.FooterGap, plain.LastPageReserve)
            == (defaults.PageWidth, defaults.PageHeight, defaults.Margins, defaults.HeaderGap, defaults.FooterGap, defaults.LastPageReserve));

        FlowDocument letter = Bind(""" "page": {"size": "Letter", "landscape": true, "margins": "10mm", "headerGap": 2, "footerGap": "3pt", "lastPageReserve": "40mm"},""");
        Check("a named size on its side", (letter.PageWidth, letter.PageHeight) == (792.0, 612.0));
        Check("one margin for all sides", letter.Margins == Margins.Mm(10, 10, 10, 10));
        Check("gaps and the reserve", (letter.HeaderGap, letter.FooterGap, letter.LastPageReserve) == (2.0, 3.0, Unit.Mm(40)));

        FlowDocument custom = Bind(""" "page": {"width": "100mm", "height": 400, "margins": {"left": 5}},""");
        Check("a size in lengths", (custom.PageWidth, custom.PageHeight) == (Unit.Mm(100), 400.0));
        Check("a margin named on its own leaves the others", custom.Margins == defaults.Margins with { Left = 5 });
    }

    private static void BadTemplates()
    {
        var document = new PdfDocument();
        TemplateResources resources = Resources(new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold)));

        // Each mistake is refused with InvalidDataException, and the message names the place.
        void Bad(string name, string json, string where, TemplateData? data = null)
        {
            try
            {
                DocumentTemplate template = DocumentTemplate.Parse(json);
                if (data is null) template.Validate(resources);
                else template.Bind(resources, data);
                Check(name, false, "no exception");
            }
            catch (InvalidDataException e) { Check(name, e.Message.Contains(where, StringComparison.Ordinal), e.Message); }
            catch (Exception e) { Check(name, false, e.GetType().Name + ": " + e.Message); }
        }
        const string text = """{"type": "text", "text": "x", "style": "body"}""";

        Bad("not JSON", "{\n \"version\": 1,\n \"content\": }", "line 3");
        Bad("not an object", "[1, 2]", "$");
        Bad("an empty text", "", "not valid JSON");
        Bad("a comment", "{\"version\": 1, /* no */ \"content\": " + text + "}", "not valid JSON");
        Bad("half a surrogate pair", Doc("""{"type": "text", "text": "\ud800", "style": "body"}"""), "Unicode");
        Bad("no version", """{"content": {"type": "pageBreak"}}""", "version");
        Bad("version zero", """{"version": 0, "content": {"type": "pageBreak"}}""", "$.version");
        Throws<NotSupportedException>("a newer version is not supported", () => DocumentTemplate.Parse("""{"version": 2, "content": {"type": "pageBreak"}}""").Validate(resources));
        Bad("no content", """{"version": 1}""", "\"content\"");
        Bad("an unknown key at the top", Doc(text, "\"contents\": 1,"), "\"contents\"");
        Bad("an unknown key in an element", Doc("""{"type": "text", "text": "x", "style": "body", "colour": "#000000"}"""), "$.content: the key \"colour\"");
        Bad("a key given twice", Doc("""{"type": "text", "text": "x", "text": "y", "style": "body"}"""), "$.content.text: the key is given twice");
        Bad("an unknown element", Doc("""{"type": "html", "text": "x"}"""), "$.content.type");
        Bad("an element without a type", Doc("""{"text": "x"}"""), "$.content: the key \"type\" is missing");
        Bad("an element that is not an object", Doc("[]"), "$.content: must be an object");
        Bad("a wrong type deep in the tree",
            Doc("""{"type": "column", "children": [{"type": "pageBreak"}, {"type": "box", "child": {"type": "text", "text": 5, "style": "body"}}]}"""),
            "$.content.children[1].child.text: must be a text");
        Bad("a text with neither text nor spans", Doc("""{"type": "text", "style": "body"}"""), "$.content");
        Bad("a text with both", Doc("""{"type": "text", "text": "x", "spans": [], "style": "body"}"""), "not both");
        Bad("no spans", Doc("""{"type": "text", "spans": [], "style": "body"}"""), "$.content");
        Bad("a span without a style", Doc("""{"type": "text", "spans": [{"text": "x"}]}"""), "$.content.spans[0]");
        Bad("a missing style", Doc("""{"type": "text", "text": "x", "style": "heading"}"""), "$.content.style: no style is named 'heading'");
        Bad("a style used above its definition", """{"version": 1, "styles": {"a": {"base": "b"}, "b": {"font": "sans"}}, "content": {"type": "pageBreak"}}""", "$.styles.a.base");
        Bad("a style defined twice", """{"version": 1, "styles": {"a": {"font": "sans"}, "a": {"font": "sans"}}, "content": {"type": "pageBreak"}}""", "$.styles.a: the style is defined twice");
        Bad("a style without a font", """{"version": 1, "styles": {"a": {"size": 9}}, "content": {"type": "pageBreak"}}""", "$.styles.a");
        Bad("a missing font", """{"version": 1, "styles": {"a": {"font": "serif"}}, "content": {"type": "pageBreak"}}""", "$.styles.a.font: no font is named 'serif'; the application supplies: sans");
        Bad("a font size of zero", """{"version": 1, "styles": {"a": {"font": "sans", "size": 0}}, "content": {"type": "pageBreak"}}""", "$.styles.a");
        Bad("a style name that is no name", """{"version": 1, "styles": {"a b": {"font": "sans"}}, "content": {"type": "pageBreak"}}""", "$.styles");
        Bad("a missing image", Doc("""{"type": "image", "image": "stamp", "maxWidth": 10, "maxHeight": 10}"""), "$.content.image: no image is named 'stamp'; the application supplies: logo");
        Bad("a file path is only a name that is missing", Doc("""{"type": "image", "image": "C:\\logo.png", "maxWidth": 10, "maxHeight": 10}"""), "$.content.image");
        Bad("a missing graphic", Doc("""{"type": "image", "graphic": "letterhead", "maxWidth": 10, "maxHeight": 10}"""), "$.content.graphic: no graphic is named 'letterhead'; the application supplies no graphics");
        Bad("an image and a graphic", Doc("""{"type": "image", "image": "logo", "graphic": "logo", "maxWidth": 10, "maxHeight": 10}"""), "not both");
        Bad("a link that runs a script", Doc("""{"type": "text", "text": "x", "style": "body", "link": "javascript:alert(1)"}"""), "$.content.link");
        Bad("a link to a file", Doc("""{"type": "text", "text": "x", "style": "body", "link": "file:///etc/passwd"}"""), "$.content.link");
        Bad("a link that is no address", Doc("""{"type": "text", "text": "x", "style": "body", "link": "example.com"}"""), "$.content.link");
        Bad("a link from the data that is no address", Doc("""{"type": "text", "text": "x", "style": "body", "link": "{{url}}"}"""), "$.content.link", new TemplateData().Set("url", "javascript:alert(1)"));
        Bad("a link beside spans", Doc("""{"type": "text", "style": "body", "link": "https://example.com", "spans": [{"text": "x"}]}"""), "$.content");
        Bad("a tab stop with an empty leader", Doc("""{"type": "text", "text": "x", "style": "body", "tabStops": [{"position": 10, "leader": ""}]}"""), "$.content.tabStops[0]");
        Bad("no lines at a break", Doc("""{"type": "text", "text": "x", "style": "body", "minLinesAtBreak": 0}"""), "$.content.minLinesAtBreak");
        Bad("a text position that is none", Doc("""{"type": "text", "text": "x", "style": {"base": "body", "position": "above"}}"""), "$.content.style.position");
        Bad("a PDF417 level out of range", Doc("""{"type": "barcode", "symbology": "pdf417", "errorCorrectionLevel": 9, "text": "1", "width": 50, "height": 20}"""), "$.content.errorCorrectionLevel");
        Bad("a missing hyphenator", Doc("""{"type": "text", "text": "x", "style": "body", "hyphenator": "fi"}"""), "$.content.hyphenator: no hyphenator is named 'fi'; the application supplies no hyphenators");
        Bad("a negative length", Doc("""{"type": "spacer", "height": -1}"""), "$.content.height");
        Bad("a length in an unknown unit", Doc("""{"type": "spacer", "height": "2cm"}"""), "$.content.height");
        Bad("a length beyond any page", Doc("""{"type": "spacer", "height": 1e9}"""), "$.content.height");
        Bad("a length that overflows", Doc("""{"type": "spacer", "height": 1e999}"""), "$.content.height");
        Bad("a bad colour", Doc("""{"type": "rule", "color": "red"}"""), "$.content.color");
        Bad("a colour part above one", Doc("""{"type": "rule", "color": [0, 2, 0]}"""), "$.content.color");
        Bad("a bad alignment", Doc("""{"type": "text", "text": "x", "style": "body", "align": "middle"}"""), "$.content.align: must be one of: left, center, right, justify");
        Bad("a bad width", Doc("""{"type": "row", "cells": [{"width": "0*", "content": {"type": "pageBreak"}}]}"""), "$.content.cells[0].width");
        Bad("a row cell without content", Doc("""{"type": "row", "cells": [{"width": "*"}]}"""), "$.content.cells[0]: the key \"content\" is missing");
        Bad("children that are no array", Doc("""{"type": "column", "children": {}}"""), "$.content.children: must be an array");
        Bad("a table without columns", Doc("""{"type": "table", "columns": [], "rows": []}"""), "$.content.columns");
        Bad("too few cells", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}, {"width": "*"}], "rows": [{"cells": ["a", "b"]}, {"cells": ["a"]}]}"""), "$.content.rows[1]");
        Bad("too many cells", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}], "rows": [{"cells": ["a", "b"]}]}"""), "$.content.rows[0].cells[1]");
        Bad("a text cell without a text style", Doc("""{"type": "table", "columns": [{"width": "*"}], "rows": [{"cells": ["a"]}]}"""), "$.content.rows[0].cells[0]");
        Bad("a header that does not cover the columns", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}, {"width": "*"}], "header": {"cells": ["a"]}, "rows": []}"""), "$.content.header");
        Bad("an unknown key in a row style", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}], "rows": [{"style": {"colour": 1}, "cells": ["a"]}]}"""), "$.content.rows[0].style");
        Bad("a span of no rows", Doc("""{"type": "rowSpan", "rows": 0, "content": {"type": "pageBreak"}}"""), "$.content.rows");
        Bad("a vertical alignment that is none", Doc("""{"type": "row", "verticalAlign": "center", "cells": []}"""), "$.content.verticalAlign: must be one of: top, middle, bottom");
        Bad("a mistake in a carried forward row", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}], "rows": [], "carriedForward": {"cells": ["{{nothing}}"]}}"""), "$.content.carriedForward.cells[0]", new TemplateData());
        Bad("a brought forward row with too many cells", Doc("""{"type": "table", "textStyle": "body", "columns": [{"width": "*"}], "rows": [], "broughtForward": {"cells": ["a", "b"]}}"""), "$.content.broughtForward.cells[1]");
        Bad("a span of no columns", Doc("""{"type": "columnSpan", "columns": 0, "content": {"type": "pageBreak"}}"""), "$.content.columns");
        Bad("an unknown symbology", Doc("""{"type": "barcode", "symbology": "aztec", "text": "1", "width": 50, "height": 20}"""), "$.content.symbology");
        Bad("a text the barcode cannot hold", Doc("""{"type": "barcode", "symbology": "ean13", "text": "12", "width": 50, "height": 20}"""), "$.content.text: the ean13 barcode cannot hold this text");
        Bad("data the barcode cannot hold", Doc("""{"type": "barcode", "symbology": "ean13", "text": "{{ean}}", "width": 50, "height": 20}"""), "$.content.text", new TemplateData().Set("ean", "abc"));
        Bad("an error correction level on a linear barcode", Doc("""{"type": "barcode", "symbology": "code128", "errorCorrection": "H", "text": "1", "width": 50, "height": 20}"""), "\"errorCorrection\"");
        Bad("braces that start no placeholder", Doc("""{"type": "text", "text": "a {{ b", "style": "body"}"""), "$.content.text");
        Bad("a placeholder with an expression", Doc("""{"type": "text", "text": "{{a + b}}", "style": "body"}"""), "$.content.text");
        Bad("the page number in the content", Doc("""{"type": "text", "text": "{{page}}", "style": "body"}"""), "$.content.text: {{page}} is known only in the header and the footer");
        Bad("a mistake in the footer stops the binding", Doc(text, """ "footer": {"type": "text", "text": "{{missing}}", "style": "body"},"""), "$.footer.text", new TemplateData());
        Bad("a mistake behind a when is found by a check", Doc("""{"type": "column", "children": [{"type": "text", "when": "x", "text": "x", "style": "nope"}]}"""), "$.content.children[0].style");
        Bad("a when that is no name", Doc("""{"type": "text", "when": "a b", "text": "x", "style": "body"}"""), "$.content.when");
        Bad("a repeat without an item", Doc("""{"type": "column", "children": [{"repeat": "lines"}]}"""), "$.content.children[0]: the key \"item\" is missing");
        Bad("a repeat with an unknown key", Doc("""{"type": "column", "children": [{"repeat": "lines", "item": {"type": "pageBreak"}, "max": 3}]}"""), "$.content.children[0]: the key \"max\"");
        Bad("a repeat where one element is needed", Doc("""{"type": "box", "child": {"repeat": "lines", "item": {"type": "pageBreak"}}}"""), "$.content.child");
        Bad("a page with no room", Doc(text, """ "page": {"size": "A7", "margins": "40mm"},"""), "$.page: the size and the margins leave no room");
        Bad("a size and a width", Doc(text, """ "page": {"size": "A4", "width": 100, "height": 100},"""), "$.page");
        Bad("an unknown size", Doc(text, """ "page": {"size": "A9"},"""), "$.page.size");
        Bad("a width without a height", Doc(text, """ "page": {"width": 100},"""), "$.page: the key \"height\" is missing");

        // What only the data can tell is found at binding.
        string row = Doc("""{"type": "column", "children": [{"repeat": "lines", "item": {"type": "text", "text": "{{name}}", "style": "body"}}]}""");
        Bad("a missing value", Doc("""{"type": "text", "text": "No {{nummber}}", "style": "body"}"""), "$.content.text: the data has no value named 'nummber'", new TemplateData().Set("number", "1"));
        Bad("a missing list", row, "$.content.children[0].repeat: the data has no list named 'lines'", new TemplateData());
        Bad("a text where a list is needed", row, "$.content.children[0].repeat", new TemplateData().Set("lines", "x"));
        Bad("a list where a text is needed", Doc("""{"type": "text", "text": "{{lines}}", "style": "body"}"""), "$.content.text", new TemplateData().Set("lines", []));
        Bad("a missing value in a repeated item", row, "$.content.children[0].item.text", new TemplateData().Set("lines", [new TemplateData()]));

        // A check passes what only data could show to be wrong.
        DocumentTemplate.Parse(row).Validate(resources);
        DocumentTemplate.Parse(Invoice).Validate(resources);
        Check("a good template passes the check", true);
    }

    private static void Limits()
    {
        var document = new PdfDocument();
        TemplateResources resources = Resources(new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold)));
        void Refuses(string name, string mentions, Action action) => Refused<InvalidDataException>(name, mentions, action);

        Refuses("a template over 4 MiB as bytes", "larger than", () => DocumentTemplate.Parse(new byte[4 * 1024 * 1024 + 1]));
        Refuses("a template over 4 MiB as text", "larger than", () => DocumentTemplate.Parse(new string(' ', 4 * 1024 * 1024 + 1)));

        string Nest(int depth) => Doc(string.Concat(Enumerable.Repeat("""{"type": "box", "child": """, depth)) + """{"type": "pageBreak"}""" + new string('}', depth));
        DocumentTemplate.Parse(Nest(60)).Validate(resources);
        Refuses("elements nested too deep", "nested more than 64 deep", () => DocumentTemplate.Parse(Nest(70)).Validate(resources));
        Refuses("JSON nested beyond reason", "not valid JSON", () => DocumentTemplate.Parse(new string('[', 100_000)));

        // A repeat inside a repeat multiplies: 200 × 200 × 200 items would be eight million elements, far past the limit.
        string cube = Doc("""
            {"type": "column", "children": [{"repeat": "n", "item": {"type": "column", "children": [{"repeat": "n", "item":
              {"type": "column", "children": [{"repeat": "n", "item": {"type": "pageBreak"}}]}}]}}]}
            """);
        var data = new TemplateData();
        data.Set("n", Enumerable.Repeat(data, 200));
        Refuses("a repeat that multiplies past the limit", "250000 elements", () => DocumentTemplate.Parse(cube).Bind(resources, data));

        string big = Doc("""{"type": "column", "children": [{"repeat": "n", "item": {"type": "text", "text": "{{t}}{{t}}{{t}}{{t}}", "style": "body"}}]}""");
        var texts = new TemplateData().Set("t", new string('x', 100_000));
        texts.Set("n", Enumerable.Repeat(new TemplateData(), 50));
        Refuses("text that grows past the limit", "16000000 characters", () => DocumentTemplate.Parse(big).Bind(resources, texts));

        Refuses("a barcode text beyond any symbol", "at most 8000",
            () => DocumentTemplate.Parse(Doc("""{"type": "barcode", "symbology": "code128", "text": "{{t}}", "width": 50, "height": 20}""")).Bind(resources, texts));

        Refuses("an object with too many keys", "more than 64 keys",
            () => DocumentTemplate.Parse(Doc("{" + string.Join(",", Enumerable.Range(0, 70).Select(i => $"\"k{i}\": 1")) + "}")).Validate(resources));
    }

    private static void Arguments()
    {
        var document = new PdfDocument();
        var sans = new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold));
        DocumentTemplate template = DocumentTemplate.Parse(Doc("""{"type": "pageBreak"}"""));

        Throws<ArgumentNullException>("Parse refuses null", () => DocumentTemplate.Parse((string)null!));
        Throws<ArgumentNullException>("Bind refuses null resources", () => template.Bind(null!, new TemplateData()));
        Throws<ArgumentNullException>("Bind refuses null data", () => template.Bind(Resources(sans), null!));
        Throws<ArgumentNullException>("Validate refuses null resources", () => template.Validate(null!));

        Throws<ArgumentException>("data refuses a name with a space", () => new TemplateData().Set("a b", "x"));
        Throws<ArgumentException>("data refuses an empty name", () => new TemplateData().Set("", "x"));
        Throws<ArgumentException>("data refuses the page number's name", () => new TemplateData().Set("page", "x"));
        Throws<ArgumentException>("data refuses the page count's name", () => new TemplateData().Set("pages", []));
        Throws<ArgumentNullException>("data refuses a null name", () => new TemplateData().Set(null!, "x"));
        Throws<ArgumentNullException>("data refuses a null list", () => new TemplateData().Set("lines", (IEnumerable<TemplateData>)null!));
        Throws<ArgumentException>("data refuses a null item", () => new TemplateData().Set("lines", [null!]));

        Throws<ArgumentException>("resources refuse a name twice", () => new TemplateResources().AddFont("sans", sans).AddFont("sans", sans));
        Throws<ArgumentException>("resources refuse a name a template cannot write", () => new TemplateResources().AddImage("my logo", Logo));
        Throws<ArgumentNullException>("resources refuse a null font", () => new TemplateResources().AddFont("sans", null!));
        Throws<ArgumentNullException>("resources refuse a null style", () => new TemplateResources().AddStyle("body", null!));
        Throws<ArgumentNullException>("resources refuse a null hyphenator", () => new TemplateResources().AddHyphenator("fi", null!));

        // The list is copied when it is set.
        var items = new List<TemplateData> { new TemplateData().Set("name", "one") };
        TemplateData data = new TemplateData().Set("lines", items);
        items.Add(new TemplateData().Set("name", "two"));
        string row = Doc("""{"type": "column", "children": [{"repeat": "lines", "item": {"type": "text", "text": "{{name}}", "style": "body"}}]}""");
        Check("a list is copied when it is set", !Text(Render(row, data)).Contains("two"));
    }
}
