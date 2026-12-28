using Arkki.Pdf;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// What a screen reader is given beyond what a validator checks: the state of a box that is no longer a field, and an
/// invoice whose buyer is one block and whose rows are headed by what was sold.
/// </summary>
internal static class ReadAloudTests
{
    public static void Run()
    {
        Untagged();
        InPlace();
        RadioButtons();
        Bookmarks();
        Tables();
        Spans();
        ByHand();
        Decorations();
        Links();
        Lists();
        FlattenedBoxes();
        Invoice();
        RequiredFields();
    }

    /// <summary>What is meant to be read has a tag, and what is not says so: under PDF/UA-1 nothing is decoration by default but lines and fills.</summary>
    private static void Untagged()
    {
        string Saved(bool ua, Action<PdfCanvas, PdfFont> draw)
        {
            var doc = new PdfDocument { PdfUA1 = ua, Tagged = true, Language = "en", Info = { Title = "T", CreationDate = TestData.Date } };
            PdfFont font = doc.AddFont(TestData.Regular);
            draw(doc.AddPage().Canvas, font);
            try { doc.ToArray(); return ""; }
            catch (InvalidOperationException e) { return e.Message; }
        }
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        string words = Saved(true, (c, f) => c.Text(f, 10, 50, 50, "Total 120,00"));
        Check("untagged: words with no tag are refused, with the page and the words", words.Contains("page 1") && words.Contains("\"Total 120,00\"") && words.Contains("Artifact"), words);
        Check("untagged: a picture too", Saved(true, (c, _) => c.Image(logo, 50, 50, 60, 20)).Contains("an image"));
        Check("untagged: and a bar code", Saved(true, (c, _) => c.Barcode(new Arkki.Pdf.Barcodes.DataMatrix().Encode("x"), 50, 50, 40, 40)).Contains("a bar code"));
        Equal("untagged: in a tag they are content", "", Saved(true, (c, f) => c.Tag(PdfTag.P, () => c.Text(f, 10, 50, 50, "Total 120,00"))));
        Equal("untagged: in an artifact scope they are decoration that says so", "", Saved(true, (c, f) => c.Artifact(() => { c.Text(f, 10, 50, 50, "COPY"); c.Image(logo, 50, 80, 60, 20); })));
        Equal("untagged: lines, fills and spaces need neither", "", Saved(true, (c, f) => { c.Line(10, 10, 90, 10); c.FillRect(10, 20, 30, 30); c.Text(f, 10, 50, 50, " "); }));
        Equal("untagged: a document that is tagged without the standard is written as before", "", Saved(false, (c, f) => c.Text(f, 10, 50, 50, "Total 120,00")));
        // An element of one's own draws with no tag open: its words need one.
        var flow = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "T", CreationDate = TestData.Date } };
        PdfFont body = flow.AddFont(TestData.Regular);
        new FlowDocument { Content = new Custom(20, (c, x, y, _) => c.Text(body, 10, x, y + 10, "By hand")) }.RenderTo(flow);
        Throws<InvalidOperationException>("untagged: the words of an element of one's own", () => flow.ToArray());
    }

    private static string? Attribute(StructureDump d, PdfDict element, string key) =>
        (d.Reader.Resolve(element.Get("A")) as PdfDict)?.Get(key) switch { PdfName n => n.Encoded, PdfNumber n => n.Text, PdfString s => PdfSerializer.DecodeText(s.Bytes), _ => null };

    /// <summary>What is drawn and tagged on a page of an opened file is read with that page, not after the last one.</summary>
    private static void InPlace()
    {
        PdfDocument source = TaggedPdfTests.New(out TextStyle body);
        var content = new Column();
        for (int page = 1; page <= 3; page++)
        {
            if (page > 1) content.Add(new PageBreak());
            content.Add(new TextBlock($"Page {page} of the contract", body));
        }
        new FlowDocument { Content = content }.RenderTo(source);
        PdfDocument opened = PdfDocument.Open(source.ToArray());
        opened.Tagged = true;
        PdfFont font = opened.AddFont(TestData.Regular);
        PdfCanvas first = opened.Pages[0].Canvas, second = opened.Pages[1].Canvas, added = opened.AddPage().Canvas;
        second.Tag(PdfTag.P, () => second.Text(font, 10, 50, 700, "Initialled on page 2"));
        first.Tag(PdfTag.P, () => first.Text(font, 10, 50, 700, "Approved on page 1"));
        added.Tag(PdfTag.P, () => added.Text(font, 10, 50, 50, "An annex"));
        StructureDump d = TaggedPdfTests.Read("drawn on an opened file", opened);
        Equal("in place: each note is read with its page", "P'Page 1 of the contract' P'Approved on page 1' P'Page 2 of the contract' P'Initialled on page 2' P'Page 3 of the contract' P'An annex'", d.Text);
    }

    /// <summary>Each button of a group has its own label as its name; the question is the group's.</summary>
    private static void RadioButtons()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Content = new Column(
                new RadioButtonField("way", "post") { Label = new TextBlock("By post", body), Description = "How it is sent" },
                new RadioButtonField("way", "self") { Label = new TextBlock("I fetch it myself", body), Description = "How it is sent" }),
        }.RenderTo(doc);
        StructureDump d = TaggedPdfTests.Read("radio buttons", doc);
        Equal("radio buttons: each is named by its label", "By post|I fetch it myself", string.Join('|', Of(d, "Form").Select(f => Text(d, f, "Alt"))));
        Equal("radio buttons: the group keeps its question", "How it is sent", d.Reader.GetFormFields().Single().Description);

        // Placed by hand, a button is given its name; one without a name has none, as before.
        PdfDocument Placed(bool tagged)
        {
            PdfDocument own = tagged ? TaggedPdfTests.New(out _) : new PdfDocument();
            PdfPage page = own.AddPage(300, 200);
            page.AddRadioButton("way", "post", 40, 40, 12, "By post", selected: true).Description = "How it is sent";
            page.AddRadioButton("way", "self", 40, 60, 12, label: "I fetch it myself");
            page.AddRadioButton("way", "other", 40, 80, 12);
            return own;
        }
        StructureDump placed = TaggedPdfTests.Read("radio buttons by hand", Placed(tagged: true));
        Equal("radio buttons by hand: each is named by the words given", "By post|I fetch it myself|", string.Join('|', Of(placed, "Form").Select(f => Text(placed, f, "Alt"))));
        PdfFormField group = placed.Reader.GetFormFields().Single();
        Check("radio buttons by hand: the group is as it was", group.Description == "How it is sent" && group.Value == "post" && string.Join(',', group.Options) == "post,self,other");
        // A document without tags has nowhere to say the name: it is the same file with or without it.
        byte[] plain = Placed(tagged: false).ToArray();
        Check("radio buttons by hand: without tags the name is not written", !System.Text.Encoding.Latin1.GetString(plain).Contains("/Alt") && PdfReader.Open(plain).GetFormFields().Single().Options.Count == 3);
    }

    /// <summary>The headings become bookmarks, each under the heading above it, at the page where it stands.</summary>
    private static void Bookmarks()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        Element Heading(string text, int level) => new TextBlock(text, body with { Bold = true }) { HeadingLevel = level };
        var content = new Column(Heading("Report", 1), Heading("First part", 2), Heading("A detail", 3));
        for (int i = 0; i < 90; i++) content.Add(new TextBlock($"Line {i}", body));
        content.Add(Heading("Second part", 2));
        content.Add(Heading("  ", 2));
        new FlowDocument { BookmarkHeadings = 2, Content = content, Header = _ => new TextBlock("Running head", body) { HeadingLevel = null } }.RenderTo(doc);
        IReadOnlyList<PdfBookmarkInfo> marks = PdfReader.Open(doc.ToArray()).GetBookmarks();
        Equal("bookmarks: the first heading, with those of the second level under it", "Report: First part, Second part", $"{marks.Single().Title}: {string.Join(", ", marks[0].Children.Select(c => c.Title))}");
        Check("bookmarks: each leads to the page of its heading", marks[0].PageIndex == 0 && marks[0].Children[1].PageIndex > 0, $"{marks[0].Children[1].PageIndex}");
        PdfDocument none = TaggedPdfTests.New(out TextStyle text);
        new FlowDocument { Content = new TextBlock("Report", text) { HeadingLevel = 1 } }.RenderTo(none);
        Equal("bookmarks: none unless asked for", 0, PdfReader.Open(none.ToArray()).GetBookmarks().Count);
        Throws<ArgumentOutOfRangeException>("bookmarks: a level is 0 to 6", () => _ = new FlowDocument { BookmarkHeadings = 7, Content = new Column() });
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "bookmarkHeadings": 2, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "text", "text": "Report", "style": "s", "heading": 1 } }""");
        FlowDocument bound = template.Bind(new TemplateResources().AddFont("sans", new FontFamily(new PdfDocument().AddFont(TestData.Regular), new PdfDocument().AddFont(TestData.Bold))), new TemplateData());
        Check("bookmarks: a template says them and writes them back", bound.BookmarkHeadings == 2 && template.ToJson().Contains("\"bookmarkHeadings\": 2"), template.ToJson());
    }

    /// <summary>A table says what it is about, and in one with groups each cell names the headers it stands under.</summary>
    private static void Tables()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Pt(80), HAlign.Right)])
        {
            Caption = new TextBlock("Table 1. Sales", body with { Bold = true }), Summary = "Sales by customer, a group for each with its total",
        };
        table.SetHeader(body, "Item", "Amount");
        table.AddGroup(body, "Customer A").AddRow(body, "Bolts", "10").AddRow(body, "Nuts", "5").EndGroup(body, "Total", "15");
        table.AddGroup(body, "Customer B").AddRow(body, "Bolts", "7");
        new FlowDocument { Content = new Column(new TextBlock("Before", body), table, new TextBlock("After", body)) }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        StructureDump d = TaggedPdfTests.Read("a table with a caption and groups", doc);
        PdfDict element = Of(d, "Table").Single();
        Equal("tables: the summary", "Sales by customer, a group for each with its total", Attribute(d, element, "Summary"));
        Check("tables: the caption is the table's first part", d.Text.Contains("Table(Caption", StringComparison.Ordinal) && d.Text.Contains("Table 1. Sales"), d.Text);
        Check("tables: the caption is drawn above the rows", d.Reader.ExtractText(0).IndexOf("Table 1. Sales", StringComparison.Ordinal) is > 0 and var at && at < d.Reader.ExtractText(0).IndexOf("Item", StringComparison.Ordinal), d.Reader.ExtractText(0));
        // Ids: the two column headers, the two group headers, and a row header for each of the four rows under them.
        string Id(PdfDict e) => d.Reader.Resolve(e.Get("ID")) is PdfString s ? System.Text.Encoding.ASCII.GetString(s.Bytes) : "";
        string[] Named(PdfDict e) => (d.Reader.Resolve(e.Get("A")) as PdfDict)?.Get("Headers") is PdfArray list ? [.. list.Items.OfType<PdfString>().Select(s => System.Text.Encoding.ASCII.GetString(s.Bytes))] : [];
        PdfDict[] heads = [.. Of(d, "TH")];
        Equal("tables: every header cell has an id of its own", heads.Length, heads.Select(Id).Where(i => i.Length > 0).Distinct().Count());
        string Words(PdfDict e) => d.TextOf(e);
        PdfDict groupA = heads.Single(h => Words(h).Contains("Customer A")), groupB = heads.Single(h => Words(h).Contains("Customer B")), amount = heads.Single(h => Words(h).Contains("Amount"));
        PdfDict ten = Of(d, "TD").Single(c => Words(c).Contains("'10'")), seven = Of(d, "TD").Single(c => Words(c).Contains("'7'")), total = Of(d, "TD").Single(c => Words(c).Contains("'15'"));
        Check("tables: an amount names its column, its row and its group", Named(ten).Contains(Id(amount)) && Named(ten).Contains(Id(groupA)) && Named(ten).Length == 3 && !Named(ten).Contains(Id(groupB)), string.Join(' ', Named(ten)));
        Check("tables: the next group's rows name the next group", Named(seven).Contains(Id(groupB)) && !Named(seven).Contains(Id(groupA)), string.Join(' ', Named(seven)));
        Check("tables: a group's total is in the group", Named(total).Contains(Id(groupA)), string.Join(' ', Named(total)));
        // Every cell of such a table names its headers, the empty ones that fill a short row too, and every header has a scope.
        Check("tables: no cell is left without its headers", Of(d, "TD").All(c => Named(c).Length > 0), string.Join(" | ", Of(d, "TD").Where(c => Named(c).Length == 0).Select(Words)));
        Check("tables: every header cell has a scope", heads.All(h => Attribute(d, h, "Scope") is not null));
        Check("tables: the ids can be looked up", (d.Reader.Resolve(d.Reader.Catalog!.Get("StructTreeRoot")) as PdfDict)?.Get("IDTree") is not null);
        // A table without groups is tagged as it always was: rows and columns say it all.
        PdfDocument plain = TaggedPdfTests.New(out TextStyle text);
        new FlowDocument { Content = new Table([new TableColumn(Len.Star())]).SetHeader(text, "Item").AddRow(text, "Bolts") }.RenderTo(plain);
        string written = System.Text.Encoding.Latin1.GetString(plain.ToArray());
        Check("tables: one without groups has no ids", !written.Contains("/IDTree") && !written.Contains("/Headers") && !written.Contains("/Summary"));
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "table", "columns": [ { "width": "*" } ], "textStyle": "s", "summary": "One column", "caption": { "type": "text", "text": "Table 1", "style": "s" }, "rows": [ { "cells": [ "a" ] } ] } }""");
        var bound = (Table)template.Bind(new TemplateResources().AddFont("sans", new FontFamily(new PdfDocument().AddFont(TestData.Regular), new PdfDocument().AddFont(TestData.Bold))), new TemplateData()).Content;
        Equal("tables: a template says them", ("One column", "Table 1"), (bound.Summary, bound.Caption?.Text));
        Check("tables: and writes them back", template.ToJson() is var json && json.Contains("\"summary\"") && json.Contains("\"caption\""), template.ToJson());
    }

    /// <summary>A part of a paragraph says its language, what is read in its place, what it is short for, and that it is struck out.</summary>
    private static void Spans()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Content = new TextBlock([new TextSpan("Lasku / ", body), new TextSpan("Faktura", body) { Language = "sv" }, new TextSpan(" incl. ", body),
                new TextSpan("VAT", body) { Expansion = "value added tax" }, new TextSpan(" at ", body), new TextSpan("-3", body) { ActualText = "minus 3" },
                new TextSpan(", was ", body), new TextSpan("100", body with { Strikethrough = true }), new TextSpan(" and is 80.", body)]),
        }.RenderTo(doc);
        StructureDump d = TaggedPdfTests.Read("spans read aloud", doc);
        PdfDict[] spans = [.. Of(d, "Span")];
        Equal("spans: one for each part that says something", 4, spans.Length);
        Equal("spans: a language", "sv", spans.Select(s => Text(d, s, "Lang")).Single(t => t is not null));
        Equal("spans: what an abbreviation is short for", "value added tax", spans.Select(s => Text(d, s, "E")).Single(t => t is not null));
        Equal("spans: what is read in its place", "minus 3", spans.Select(s => Text(d, s, "ActualText")).Single(t => t is not null));
        Equal("spans: struck out", "LineThrough", spans.Select(s => Attribute(d, s, "TextDecorationType")).Single(t => t is not null));
        Check("spans: the words are all in the paragraph still", d.Reader.ExtractText(0).Contains("Lasku / Faktura incl. VAT at -3, was 100 and is 80."), d.Reader.ExtractText(0));
        Throws<ArgumentException>("spans: a language is a tag", () => _ = new TextSpan("x", body) { Language = "not a tag" });
        // Without tags the properties change nothing that is seen.
        byte[] Plain(bool said)
        {
            var plain = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var style = new TextStyle(new FontFamily(plain.AddFont(TestData.Regular), plain.AddFont(TestData.Bold)), 10);
            new FlowDocument { Content = new TextBlock([new TextSpan("Lasku / ", style), new TextSpan("Faktura", style) { Language = said ? "sv" : null, Expansion = said ? "invoice" : null }, new TextSpan(" 1", style)]) }.RenderTo(plain);
            return plain.ToArray();
        }
        Equal("spans: an untagged page reads the same with them", PdfReader.Open(Plain(false)).ExtractText(0), PdfReader.Open(Plain(true)).ExtractText(0));
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "text", "style": "s", "spans": [ { "text": "Faktura", "language": "sv" }, { "text": "VAT", "expansion": "value added tax" }, { "text": "-3", "actualText": "minus 3" } ] } }""");
        var resources = new TemplateResources().AddFont("sans", new FontFamily(new PdfDocument().AddFont(TestData.Regular), new PdfDocument().AddFont(TestData.Bold)));
        var bound = (TextBlock)template.Bind(resources, new TemplateData()).Content;
        Equal("spans: a template says them", ("sv", "value added tax", "minus 3"), (bound.Spans[0].Language, bound.Spans[1].Expansion, bound.Spans[2].ActualText));
        Check("spans: and writes them back", template.ToJson() is var json && json.Contains("\"language\": \"sv\"") && json.Contains("\"expansion\"") && json.Contains("\"actualText\""), template.ToJson());
    }

    /// <summary>Tags by hand: a table whose headers head rows, cells over several rows, and the kinds of text a canvas could not name.</summary>
    private static void ByHand()
    {
        var doc = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "By hand", CreationDate = TestData.Date } };
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfCanvas c = doc.AddPage().Canvas;
        int y = 40;
        void Say(string text) => c.Text(font, 10, 40, y += 14, text);
        c.Tag(PdfTag.H1, () => Say("By hand"));
        c.BeginTag(PdfTag.Table, new PdfTagOptions { Summary = "Sales by region, a row for each quarter" });
        c.Tag(PdfTag.TR, () => { c.Tag(PdfTag.TH, new PdfTagOptions { Scope = PdfHeaderScope.Both }, () => Say("Quarter")); c.Tag(PdfTag.TH, new PdfTagOptions { ColSpan = 2 }, () => Say("Sales")); });
        c.Tag(PdfTag.TR, () => { c.Tag(PdfTag.TH, new PdfTagOptions { Scope = PdfHeaderScope.Row }, () => Say("Q1")); c.Tag(PdfTag.TD, new PdfTagOptions { RowSpan = 2 }, () => Say("12")); c.Tag(PdfTag.TD, () => Say("7")); });
        c.EndTag();
        c.Tag(PdfTag.P, new PdfTagOptions { Language = "fi", ActualText = "kyll\u00E4", Expansion = "k" }, () => Say("x"));
        c.Tag(PdfTag.Part, () => c.Tag(PdfTag.Art, () =>
        {
            c.Tag(PdfTag.BlockQuote, () => c.Tag(PdfTag.P, () => Say("Quoted")));
            c.Tag(PdfTag.P, () => { Say("Said "); c.Tag(PdfTag.Quote, () => Say("so")); c.Tag(PdfTag.Reference, () => Say("1")); c.Tag(PdfTag.Code, () => Say("x = 1")); });
            c.Tag(PdfTag.Note, () => Say("1 A note"));
            c.Tag(PdfTag.Formula, "x equals one", () => Say("x = 1"));
        }));
        c.Tag(PdfTag.TOC, () => c.Tag(PdfTag.TOCI, () => c.Tag(PdfTag.Reference, () => Say("By hand, page 1"))));
        StructureDump d = TaggedPdfTests.Read("tags by hand, more of them", doc);
        Equal("by hand: the scopes of headers", "Both|Column|Row", string.Join('|', Of(d, "TH").Select(h => Attribute(d, h, "Scope"))));
        Equal("by hand: cells over rows and columns", "2|2", $"{Of(d, "TH").Select(h => Attribute(d, h, "ColSpan")).Single(s => s is not null)}|{Of(d, "TD").Select(t => Attribute(d, t, "RowSpan")).Single(s => s is not null)}");
        Equal("by hand: a table says what it is about", "Sales by region, a row for each quarter", Attribute(d, Of(d, "Table").Single(), "Summary"));
        PdfDict said = Of(d, "P").First(p => Text(d, p, "ActualText") is not null);
        Equal("by hand: a language, a text in its place and an expansion", ("fi", "kyll\u00E4", "k"), (Text(d, said, "Lang"), Text(d, said, "ActualText"), Text(d, said, "E")));
        Equal("by hand: the kinds of text", "Art,BlockQuote,Code,Formula,Note,Part,Quote,Reference,Reference,TOC,TOCI",
            string.Join(',', d.Elements.Select(e => ((PdfName)e.Get("S")!).Encoded).Where(t => t is "Art" or "BlockQuote" or "Code" or "Formula" or "Note" or "Part" or "Quote" or "Reference" or "TOC" or "TOCI").Order(StringComparer.Ordinal)));
        Throws<InvalidOperationException>("by hand: an entry belongs in a list of contents", () => new PdfDocument { Tagged = true }.AddPage().Canvas.BeginTag(PdfTag.TOCI));
        Throws<ArgumentOutOfRangeException>("by hand: a cell takes at least one row", () => _ = new PdfTagOptions { RowSpan = 0 });
        var formula = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "F" } };
        PdfFont f = formula.AddFont(TestData.Regular);
        PdfCanvas fc = formula.AddPage().Canvas;
        fc.Tag(PdfTag.H1, () => fc.Text(f, 10, 40, 40, "F"));
        fc.Tag(PdfTag.Formula, () => fc.Text(f, 10, 40, 60, "x = 1"));
        Throws<InvalidOperationException>("by hand: a formula needs its words", () => formula.ToArray());
    }

    /// <summary>What the layout draws as decoration says of which kind it is.</summary>
    private static void Decorations()
    {
        var doc = new PdfDocument { Tagged = true, Language = "en", Compression = System.IO.Compression.CompressionLevel.NoCompression, Info = { Title = "D", CreationDate = TestData.Date } };
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var table = new Table([new TableColumn(Len.Star())]).SetHeader(body, "Item");
        for (int i = 0; i < 120; i++) table.AddRow(body, $"Row {i}");
        new FlowDocument
        {
            PageBackground = (c, _) => c.FillRect(0, 0, 10, 10), Header = _ => new TextBlock("Head", body), Footer = p => new TextBlock($"Page {p.PageNumber}", body), Content = table,
        }.RenderTo(doc);
        string content = System.Text.Encoding.Latin1.GetString(doc.ToArray());
        foreach (string kind in (string[])["/Type /Background", "/Type /Pagination /Subtype /Header", "/Type /Pagination /Subtype /Footer", "/Type /Pagination"])
            Check($"decorations: {kind}", content.Contains($"/Artifact << {kind} >> BDC", StringComparison.Ordinal));
        // What a caller marks as decoration has no kind, as before.
        var own = new PdfDocument { Tagged = true, Compression = System.IO.Compression.CompressionLevel.NoCompression };
        PdfFont font = own.AddFont(TestData.Regular);
        PdfCanvas canvas = own.AddPage().Canvas;
        canvas.Artifact(() => canvas.Text(font, 10, 40, 40, "COPY"));
        Check("decorations: one's own has no kind", System.Text.Encoding.Latin1.GetString(own.ToArray()).Contains("/Artifact BMC"));
    }

    private static void Links()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Footer = _ => new TextBlock([new TextSpan("example.com", body) { Link = new Uri("https://example.com/") }]),
            Content = new TextBlock([new TextSpan("Pay ", body), new TextSpan("here", body) { Link = new Uri("https://pay.example/1187"), LinkDescription = "Pay invoice 1187" },
                new TextSpan(" or read ", body), new TextSpan("the terms", body) { Link = new Uri("https://example.com/terms") }]),
        }.RenderTo(doc);
        StructureDump d = TaggedPdfTests.Read("links read aloud", doc);
        string?[] names = [.. Of(d, "Link").Select(l => Text(d, l, "Alt")).Order(StringComparer.Ordinal)];
        // The link with a description is named by it; the one whose words say enough has no other name; the footer's,
        // which has no words in the tree at all, is named by what its annotation says of it.
        Equal("links: a description is the link's name, and a link without words has one too", 3, names.Length);
        Check("links: the names", names[0] is null && names.Contains("Pay invoice 1187") && names.Count(n => n is { Length: > 0 }) == 2, string.Join('|', names));
        // The annotation and the element say the same of a link.
        string contents = string.Join('|', Enumerable.Range(0, d.Reader.PageCount).SelectMany(p => d.Reader.GetAnnotations(p)).Where(a => a.Kind == PdfAnnotationKind.Link).Select(a => a.Contents).Order(StringComparer.Ordinal));
        Check("links: the annotation says what the element says", names.Where(n => n is not null).All(n => contents.Contains(n!, StringComparison.Ordinal)), contents);
    }

    private static void Lists()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument { Content = new Column(new ListBlock(body, ListMarker.None).Add("one").Add("two"), new ListBlock(body, ListMarker.Dash).Add("three"), new ListBlock(body, ListMarker.Number).Add("four")) }.RenderTo(doc);
        var d = new StructureDump(doc.ToArray());
        Equal("lists: one without markers says so", "None|Disc|Decimal", string.Join('|', Of(d, "L").Select(l => ((d.Reader.Resolve(l.Get("A")) as PdfDict)?.Get("ListNumbering") as PdfName)?.Encoded)));
    }

    /// <summary>A field that must be filled says so in its flags, which is where a screen reader looks; nothing else changes.</summary>
    private static void RequiredFields()
    {
        byte[] Form(bool required)
        {
            PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
            PdfPage page = doc.AddPage();
            page.Canvas.Tag(PdfTag.P, () =>
            {
                page.AddTextField("name", 40, 40, 200, 18).Required = required;
                page.AddTextField("notes", 40, 70, 200, 50, multiline: true).Required = required;
                page.AddCheckBox("agree", 40, 130, 12).Required = required;
                page.AddRadioButton("way", "post", 40, 150, 12, selected: true).Required = required;
                page.AddRadioButton("way", "courier", 60, 150, 12);
                page.AddComboBox("land", 40, 170, 120, 18, ["Suomi", "Norge"]).Required = required;
                page.AddSignatureField("sign", 40, 200, 200, 40).Required = required;
            });
            foreach (PdfFormField f in doc.Form.Fields) f.Description = f.Name;
            new FlowDocument { Content = new Column(new TextField("layout") { Label = new TextBlock("Layout", body), Required = required }, new CheckBoxField("box") { Label = new TextBlock("Box", body) }) }.RenderTo(doc);
            return doc.ToArray();
        }
        byte[] plain = Form(false), marked = Form(true);
        PdfReader read = PdfReader.Open(marked);
        Equal("required: every field that was marked says so, and no other", "agree,land,layout,name,notes,sign,way", string.Join(',', read.GetFormFields().Where(f => f.Required).Select(f => f.Name).Order(StringComparer.Ordinal)));
        Check("required: none by default", PdfReader.Open(plain).GetFormFields().All(f => !f.Required));
        // The flags of a text field: 2, and 4098 with the multiline bit; of a radio group 49154.
        string text = System.Text.Encoding.Latin1.GetString(marked);
        Check("required: the flags are written", text.Contains("/Ff 2 ") && text.Contains("/Ff 4098") && text.Contains("/Ff 49154"), "");
        Throws<InvalidOperationException>("required: a field of an opened file keeps what it has", () => PdfDocument.Open(marked).Form["name"].Required = false);
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "textField", "name": "who", "label": "Name", "labelStyle": "s", "required": true } }""");
        Check("required: a template says it and writes it back", ((TextField)template.Bind(new TemplateResources().AddFont("sans", new FontFamily(new PdfDocument().AddFont(TestData.Regular), new PdfDocument().AddFont(TestData.Bold))), new TemplateData()).Content).Required
            && template.ToJson().Contains("\"required\": true", StringComparison.Ordinal));
    }

    private static IEnumerable<PdfDict> Of(StructureDump d, string type) => d.Elements.Where(e => e.Get("S") is PdfName { Encoded: var s } && s == type);

    private static string? Text(StructureDump d, PdfDict element, string key) => d.Reader.Resolve(element.Get(key)) is PdfString s ? PdfSerializer.DecodeText(s.Bytes) : null;

    private static void FlattenedBoxes()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Content = new Column(
                new CheckBoxField("yes", true) { Label = new TextBlock("Accepted", body), Description = "Accepted" },
                new CheckBoxField("no") { Label = new TextBlock("Wants a copy", body), Description = "Wants a copy" },
                new TextField("name", "Ada") { Label = new TextBlock("Name", body), Description = "Name" }),
        }.RenderTo(doc);
        PdfDocument flat = PdfDocument.Open(doc.ToArray());
        flat.Form.Flatten();
        var d = new StructureDump(flat.ToArray());
        // A box that is no longer a field is a tick or nothing: the element says which, in a character every reader knows.
        Equal("flattened: a ticked box, an empty one, and a text that reads itself", "\u2611|\u2610|", string.Join('|', Of(d, "Form").Select(f => Text(d, f, "ActualText"))));
    }

    private static void Invoice()
    {
        var options = new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Accessible = true };
        var d = new StructureDump(InvoicePdf.Render(Invoices.Full(), options).ToArray());
        string text = d.Reader.ExtractText(0);
        Check("invoice: the test knows the buyer", text.Contains("Mallitilaaja Oy Ab") && text.Contains("Satamakatu 4 B 17"), text);
        // The buyer's name and address are one paragraph, as they are one thing; before, each line was its own.
        Check("invoice: the buyer is one block", d.Text.Contains("Mallitilaaja Oy Ab Satamakatu 4 B 17", StringComparison.Ordinal), d.Text);
        // Each row of the invoice is named by what was sold.
        Check("invoice: a row is headed by its product", d.Text.Contains($"TH(P'{Invoices.Full().Lines[0].Name}'", StringComparison.Ordinal), d.Text);
    }
}
