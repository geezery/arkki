using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>What 1.3 adds to the layout: space around any element, spaces kept as written and boxes with a least height.</summary>
internal static class DocumentGapTests
{
    public static void Run()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        Spaces(style);
        BlockFlow();
        Kept(style);
        Boxes(style);
        Templates();
    }

    private static double Height(Element e, double available = 10000) => e.Layout(200, available).Fragment!.Height;

    private static TextBlock Lines(int n, TextStyle style) => new(string.Join("\n", Enumerable.Range(1, n).Select(i => "line " + i)), style);

    private static void Spaces(TextStyle style)
    {
        double line = style.LineAdvance;
        TextBlock One() => new("one", style);
        Close("the larger of two neighbours' spaces wins", 2 * line + 10, Height(new Column(One().Space(0, 6), new Rule(Color.Black, 0).Space(10), One())), 1e-9);
        Close("space stands around an element that is not text", 2 * line + 30 + 5 + 7, Height(new Column(One(), new Custom(30, (_, _, _, _) => { }).Space(5, 7), One())), 1e-9);
        Close("no space at the top or the bottom of a column", line, Height(new Column(One().Space(20, 20))), 1e-9);
        Close("space takes the place of the paragraph's own", 2 * line + 3, Height(new Column(One(), new TextBlock("x", style) { SpaceBefore = 40 }.Space(3))), 1e-9);
        Close("space passes through the keep wrappers", 2 * line + 9, Height(new Column(One(), One().Space(9).KeepTogether().KeepWithNext())), 1e-9);
        Close("space on list items", 2 * line + 8, Height(new ListBlock(style).Add(One().Space(0, 8)).Add("two")), 1e-9);
        Close("a paragraph's own space still counts for nothing in a list", 2 * line, Height(new ListBlock(style).Add(new TextBlock("a", style) { SpaceAfter = 8 }).Add("two")), 1e-9);

        // The rest of an element that splits has no space above it and keeps the space below.
        LayoutResult r = new Column(Lines(3, style).Space(10, 7), One()).Layout(200, 1.5 * line);
        Close("the rest of a split element keeps its space below", 2 * line + 7 + line, Height(r.Remainder!), 1e-9);

        // The keep is seen through the space around it.
        r = new Column(new Custom(80, (_, _, _, _) => { }), One().KeepWithNext().Space(6, 3), Lines(3, style).KeepTogether()).Layout(200, 80 + 6 + line + 3 + line);
        Close("a heading with space around its keep still goes with the next element", 80.0, r.Fragment!.Height, 1e-9);
        Close("and the space after it goes along", 4 * line + 3, Height(r.Remainder!), 1e-9);
        Check("a page break with space around it still breaks", new Column(One(), new PageBreak().Space(4), One()).Layout(200, 1000).Status == LayoutStatus.Partial);

        // Space around a table cell means nothing and must not hide the span.
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
        table.AddRow(One().SpanColumns(2).Space(5, 5));
        table.AddRow(One(), One());
        Close("a spanning cell with space around it still spans", 2 * (line + 5), Height(table), 1e-9);

        Throws<ArgumentOutOfRangeException>("a negative space fails", () => One().Space(-1));
        Throws<ArgumentOutOfRangeException>("a space that is not a number fails", () => One().Space(0, double.NaN));
        Throws<ArgumentNullException>("space around nothing fails", () => _ = new Spaced(null!, 1));
    }

    /// <summary>
    /// The prose documents of Arkki's first application put a Spacer between blocks, the larger of two paragraphs' spaces
    /// tall, and glue the space under a heading to it. A plain column of spaced elements has to put every line where that did.
    /// </summary>
    private static void BlockFlow()
    {
        List<(double, double, string)> Places(Func<TextStyle, Element> build)
        {
            var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
            new FlowDocument { PageHeight = 300, Content = build(style) }.RenderTo(doc);
            var reader = PdfReader.Open(doc.ToArray());
            return [.. Enumerable.Range(0, reader.PageCount).SelectMany(p => reader.ExtractTextRuns(p).Select(t => (Math.Round(p * 1000 + t.X, 2), Math.Round(t.Y, 2), t.Text)))];
        }

        static List<(Element Element, double Before, double After, bool Keep)> Blocks(TextStyle s)
        {
            var blocks = new List<(Element, double, double, bool)>();
            for (int i = 1; i <= 8; i++)
            {
                blocks.Add((new TextBlock($"Heading {i}", s with { Bold = true }), 12, 4, true));
                blocks.Add((Lines(2 + i % 4, s), 0, 6, false));
                blocks.Add((new ListBlock(s).Add("first").Add("second"), 3, 8, false));
                var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
                table.AddRow(s, "a", "b").AddRow(s, "c", "d");
                blocks.Add((table, 0, 0, false));
            }
            return blocks;
        }

        var spacers = Places(s =>
        {
            var blocks = Blocks(s);
            double Gap(int i) => i == 0 ? 0 : Math.Max(blocks[i - 1].After, blocks[i].Before);
            var column = new Column();
            for (int i = 0; i < blocks.Count; i++)
            {
                if (Gap(i) > 0 && !blocks[i - 1].Keep) column.Add(new Spacer(Gap(i)));
                column.Add(blocks[i].Keep ? new Column(blocks[i].Element, new Spacer(Gap(i + 1))).KeepTogether().KeepWithNext() : blocks[i].Element);
            }
            return column;
        });
        var spaced = Places(s => new Column(Blocks(s).Select(b => b.Keep ? b.Element.KeepWithNext().Space(b.Before, b.After) : b.Element.Space(b.Before, b.After))));
        Check("a column of spaced elements puts every line where spacers did", spacers.SequenceEqual(spaced),
            string.Join("; ", spacers.Zip(spaced).Where(p => p.First != p.Second).Take(3)) + $" ({spacers.Count} and {spaced.Count} runs)");
        Check("the comparison runs over several pages", spaced[^1].Item1 > 2000, spaced[^1].ToString());
    }

    private static void Kept(TextStyle style)
    {
        double space = style.Font.Width(" ", 10), a = style.Font.Width("a", 10);
        TextBlock Text(string text, HAlign align = HAlign.Left) => new(text, style, align) { KeepSpaces = true };
        List<WrappedLine> Wrap(string text, double width) => TextWrapper.Wrap([new TextSpan(text, style)], width, null, null, keepSpaces: true);
        static string Of(WrappedLine line) => string.Concat(line.Pieces.Select(p => p.Text));

        Close("a run of spaces keeps its width", 2 * a + 7 * space, Text("a       a").NaturalWidth, 1e-9);
        Close("spaces at the start and the end count too", a + 5 * space, Text("   a  ").NaturalWidth, 1e-9);
        Close("without it a run is one space", 2 * a + space, new TextBlock("  a       a ", style).NaturalWidth, 1e-9);

        var lines = Wrap("aa   bb", style.Font.Width("aa   ", 10) + 0.01);
        Check("a line breaks after the run, which stays with the word before it", lines.Select(Of).SequenceEqual(["aa   ", "bb"]), string.Join("|", lines.Select(Of)));
        Equal("the run hangs at the end of the line", 3, lines[0].HangingSpaces);
        lines = Wrap("aa   i", style.Font.Width("aa  ", 10) + 0.01);
        Check("a run cut at the edge still ends its line", lines.Select(Of).SequenceEqual(["aa  ", "i"]), string.Join("|", lines.Select(Of)));
        lines = Wrap("a\n   b\n\n c", 500);
        Check("a new line starts with its spaces", lines.Select(Of).SequenceEqual(["a", "   b", "", " c"]), string.Join("|", lines.Select(Of)));
        foreach (double width in (double[])[0.5, 3, 7, 12, 40])
        {
            lines = Wrap("  aaaaaaa    bbb  cc-dd        e   ", width);
            Check($"no letter is lost in a width of {width}", string.Concat(lines.Select(Of)).Replace(" ", "") == "aaaaaaabbbcc-dde", string.Join("|", lines.Select(Of)));
            Check($"no line of kept spaces passes a width of {width}", lines.TrueForAll(l => l.Pieces.Sum(p => p.Width) <= width + 0.01 || Of(l).Length == 1), string.Join("|", lines.Select(Of)));
        }

        // The slip as extracted, and the words of a wrapped line set right: the hanging spaces do not push them in.
        byte[] Render(Element e)
        {
            var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var s = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
            new FlowDocument { Margins = new Margins(0, 0, 0, 0), PageWidth = 200, PageHeight = 200, Content = e is TextBlock t ? new TextBlock(t.Text, s, t.Align) { KeepSpaces = t.KeepSpaces } : e }.RenderTo(doc);
            return doc.ToArray();
        }
        string slip = PdfReader.Open(Render(Text("OSTO          125,50 EUR"))).ExtractText();
        Check("the spaces are in the extracted text", slip.Contains("OSTO          125,50 EUR"), slip);
        if (External.PopplerLayout(Render(Text("OSTO          125,50 EUR"))) is { } poppler)
            Check("poppler reads the kept columns", System.Text.RegularExpressions.Regex.IsMatch(poppler, "OSTO +125,50 EUR"), poppler);
        string word = new('a', 30);
        var run = PdfReader.Open(Render(Text(word + "     " + word, HAlign.Right))).ExtractTextRuns(0)[0];
        Close("the words of a right-aligned line end at the edge", 200 - 30 * a, run.X, 0.01);

        LayoutResult r = Text("a\n  b").Layout(200, style.LineAdvance);
        Check("the rest of a split paragraph keeps its spaces", r.Remainder is TextBlock { KeepSpaces: true });
    }

    private static void Boxes(TextStyle style)
    {
        double line = style.LineAdvance;
        TextBlock One() => new("one", style);
        double Top(Box box)
        {
            var walk = new LayoutWalk();
            walk.Visit(box.Layout(200, 1000).Fragment!, 0, 0, 200);
            return walk.Elements[1].Y;
        }
        Close("a box is at least its least height", 60.0, Height(One().MinHeight(60)), 1e-9);
        Close("the least height includes the padding", 60.0, Height(new Box(One()) { Top = 10, Bottom = 10, MinHeight = 60 }), 1e-9);
        Close("taller content makes the box taller", 5 * line, Height(Lines(5, style).MinHeight(20)), 1e-9);
        Close("the child sits at the top", 0.0, Top(One().MinHeight(60)), 1e-9);
        Close("in the middle", (60 - line) / 2, Top(One().MinHeight(60, VAlign.Middle)), 1e-9);
        Close("at the bottom, above the padding", 60 - line - 4, Top(new Box(One()) { Top = 10, Bottom = 4, MinHeight = 60, VerticalAlign = VAlign.Bottom }), 1e-9);

        LayoutResult r = new Column(One(), One().MinHeight(60)).Layout(200, line + 50);
        Close("a box whose least height does not fit moves whole", line, r.Fragment!.Height, 1e-9);
        Close("and is as tall on the next page", 60.0, Height(r.Remainder!), 1e-9);
        r = Lines(6, style).MinHeight(3 * line, VAlign.Bottom).Layout(200, 4 * line);
        Close("a box that splits is as tall as its content", 4 * line, r.Fragment!.Height, 1e-9);
        Close("and so is its rest", 2 * line, Height(r.Remainder!), 1e-9);

        // The header it replaces: a line and a spacer that fills the header's place.
        Close("a header of a fixed place", Height(new Column(One(), new Spacer(Math.Max(0, 15.6 - line)))), Height(One().MinHeight(15.6)), 1e-9);

        // Taller than any page: it fills one instead of failing.
        var doc = new PdfDocument();
        var s = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        new FlowDocument { Content = new Column(new TextBlock("before", s), new TextBlock("tall", s).MinHeight(5000), new TextBlock("after", s)) }.RenderTo(doc);
        Equal("a box taller than a page fills a page", 3, doc.Pages.Count);

        Throws<ArgumentOutOfRangeException>("a negative least height fails", () => One().MinHeight(-1));
        Throws<ArgumentOutOfRangeException>("a least height without end fails", () => One().MinHeight(double.PositiveInfinity));
        Throws<ArgumentOutOfRangeException>("an unknown alignment fails", () => One().MinHeight(1, (VAlign)9));
    }

    private static void Templates()
    {
        const string json = """
            { "version": 1,
              "styles": { "body": { "font": "sans", "size": 10 } },
              "parts": { "line": { "type": "rule", "color": "#000000" } },
              "content": { "type": "column", "children": [
                { "type": "text", "text": "OSTO     1,00", "style": "body", "spaceAfter": 3, "keepSpaces": true },
                { "type": "rule", "spaceBefore": 5, "spaceAfter": 6, "color": "#000000" },
                { "type": "part", "name": "line", "spaceBefore": "2mm" },
                { "type": "keepWithNext", "spaceBefore": 9, "child": { "type": "text", "text": "Head", "style": "body" } },
                { "type": "table", "spaceAfter": 4, "columns": [ { "width": "*" }, { "width": "*" } ], "rows": [
                  { "cells": [ { "type": "columnSpan", "columns": 2, "spaceBefore": 1, "content": { "type": "text", "text": "wide", "style": "body" } } ] } ] },
                { "type": "box", "minHeight": 40, "verticalAlign": "bottom", "spaceBefore": 8, "child": { "type": "text", "text": "low", "style": "body" } } ] } }
            """;
        byte[] fromTemplate = TemplateSamples.Render(json, new TemplateData());
        byte[] fromCode = TemplateSamples.Render(sans =>
        {
            var body = new TextStyle(sans, 10);
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
            table.AddRow(new TextBlock("wide", body).SpanColumns(2));
            return new FlowDocument
            {
                Content = new Column(
                    new TextBlock("OSTO     1,00", body) { SpaceAfter = 3, KeepSpaces = true },
                    new Rule(Color.Black).Space(5, 6),
                    new Rule(Color.Black).Space(Unit.Mm(2)),
                    new TextBlock("Head", body).KeepWithNext().Space(9),
                    table.Space(0, 4),
                    new TextBlock("low", body).MinHeight(40, VAlign.Bottom).Space(8)),
            };
        });
        Check("the new keys give the bytes of the same tree in code", fromTemplate.AsSpan().SequenceEqual(fromCode), $"{fromTemplate.Length} and {fromCode.Length}");

        // Written back and read again, twice, so that what is written is what was read.
        var doc = new PdfDocument();
        var sans = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        TemplateResources resources = TemplateSamples.Resources(sans);
        string written = DocumentTemplate.From(DocumentTemplate.Parse(json).Bind(resources, new TemplateData()), null, null, resources).ToJson();
        foreach (string key in (string[])["\"keepSpaces\"", "\"spaceBefore\"", "\"minHeight\"", "\"verticalAlign\"", "\"columnSpan\""])
            Check($"a written template has {key}", written.Contains(key), written);
        Check("a template written from the tree gives the same bytes", TemplateSamples.Render(written, new TemplateData()).AsSpan().SequenceEqual(fromTemplate), written);
        string again = DocumentTemplate.From(DocumentTemplate.Parse(written).Bind(resources, new TemplateData()), null, null, resources).ToJson();
        Equal("and is written the same again", written, again);

        var overridden = DocumentTemplate.From(new FlowDocument { Content = new TextBlock("x", new TextStyle(sans, 9)) { SpaceBefore = 30 }.Space(0, 2) }, null, null, resources).ToJson();
        Check("the space around a paragraph is written as its own", overridden.Contains("\"spaceAfter\": 2") && !overridden.Contains("spaceBefore"), overridden);
        Throws<InvalidDataException>("a negative space in a template fails",
            () => TemplateSamples.Render(json.Replace("\"spaceBefore\": 5", "\"spaceBefore\": -5"), new TemplateData()));
    }

    private static void Close(string name, double expected, double actual, double tolerance) =>
        Check(name, Math.Abs(expected - actual) <= tolerance, $"expected {expected}, got {actual}");
}
