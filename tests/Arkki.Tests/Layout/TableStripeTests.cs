using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Backgrounds that alternate over a table's body rows (<see cref="Table.Stripes"/>), one test per rule of the 1.2.1 plan.</summary>
internal static class TableStripeTests
{
    private static readonly Color Grey = Color.Gray(0.9), Blue = new(0.8, 0.85, 1), Red = new(1, 0.8, 0.8);
    private const string GreyFill = "0.9 0.9 0.9 rg", BlueFill = "0.8 0.85 1 rg", RedFill = "1 0.8 0.8 rg";

    public static void Run()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        Counting(style);
        OverPages(style);
        Groups(style);
        Precedence(style);
        Spans(style);
        Unset(style);
        Templates(style);
        Archival();
    }

    /// <summary>The fill colours of the table's backgrounds, top to bottom, as the canvas writes them.</summary>
    private static List<string> Fills(Fragment f)
    {
        var doc = new PdfDocument();
        PdfCanvas c = doc.AddPage(600, 4000).Canvas;
        f.Draw(c, 0, 0);
        string content = Encoding.ASCII.GetString(c.Content);
        // Each background is a fill colour followed by a rectangle that is filled.
        return [.. Regex.Matches(content, @"([\d. ]+ rg)\s+[\d. -]+ re f").Select(m => m.Groups[1].Value.Trim())];
    }

    private static Table Striped(TextStyle style, int rows, RowStripes stripes)
    {
        var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { Stripes = stripes };
        t.SetHeader(style, "Item", "Amount");
        for (int i = 0; i < rows; i++) t.AddRow(style, $"row {i}", "1");
        return t;
    }

    private static void Counting(TextStyle style)
    {
        Table t = Striped(style, 5, new RowStripes(Grey, Blue));
        t.Footer = part => [new TextBlock("total", style), new TextBlock("5", style)];
        Equal("body rows alternate first, second; header and footer are not striped",
            string.Join(",", [GreyFill, BlueFill, GreyFill, BlueFill, GreyFill]), string.Join(",", Fills(t.Layout(500, 4000).Fragment!)));
        Table nulls = Striped(style, 4, new RowStripes(null, Grey));
        Equal("a null colour is no fill", 2, Fills(nulls.Layout(500, 4000).Fragment!).Count);
    }

    private static void OverPages(TextStyle style)
    {
        // Laid out in pieces: the first row of the second part keeps the colour of its place in the table.
        Table t = Striped(style, 7, new RowStripes(Grey, Blue));
        LayoutResult first = t.Layout(500, 70, 70);
        List<string> top = Fills(first.Fragment!);
        var rest = (Table)first.Remainder!;
        List<string> next = Fills(rest.Layout(500, 4000, 4000).Fragment!);
        int before = top.Count;
        string expectedNext = before % 2 == 0 ? GreyFill : BlueFill;
        Check("a row keeps its colour where the page breaks", next.Count > 0 && next[0] == expectedNext, $"{string.Join(",", top)} | {string.Join(",", next)}");

        // A row taller than a page has one colour on both pages.
        var tall = new Table([new TableColumn(Len.Star())]) { Stripes = new RowStripes(Grey, Blue) };
        tall.AddRow(style, "short");
        tall.AddRow(style, string.Join("\n", Enumerable.Range(0, 40).Select(i => $"line {i}")));
        LayoutResult a = tall.Layout(500, 200, 200);
        LayoutResult b = ((Table)a.Remainder!).Layout(500, 4000, 4000);
        Check("a row split over two pages has one colour on both", Fills(a.Fragment!).Last() == BlueFill && Fills(b.Fragment!).First() == BlueFill,
            $"{string.Join(",", Fills(a.Fragment!))} | {string.Join(",", Fills(b.Fragment!))}");
    }

    private static void Groups(TextStyle style)
    {
        var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { Stripes = new RowStripes(Grey, Blue) };
        t.AddRow(style, "loose", "1");
        t.AddGroup(style, "A");
        t.AddRow(style, "a1", "1");
        t.AddRow(style, "a2", "1");
        t.EndGroup(style, "subtotal", "2");
        t.AddGroup(style, "B");
        t.AddRow(style, "b1", "1");
        t.EndGroup();
        Equal("counting starts again in each group; group headers and closing rows are not striped",
            string.Join(",", [GreyFill, GreyFill, BlueFill, GreyFill]), string.Join(",", Fills(t.Layout(500, 4000).Fragment!)));
    }

    private static void Precedence(TextStyle style)
    {
        var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { Stripes = new RowStripes(Grey, Blue) };
        t.AddRow(style, "a", "1");
        t.AddRow(new RowStyle(Background: Red), new TextBlock("own", style), new TextBlock("1", style));
        t.AddRow(style, "c", "1");
        t.AddRow(new TextBlock("d", style).CellFill(Red), new TextBlock("1", style));
        List<string> fills = Fills(t.Layout(500, 4000).Fragment!);
        Equal("a row's own background wins and the row still counts; a cell fill is drawn over its stripe",
            string.Join(",", [GreyFill, RedFill, GreyFill, BlueFill, RedFill]), string.Join(",", fills));
    }

    private static void Spans(TextStyle style)
    {
        var t = new Table([new TableColumn(Len.Pt(100)), new TableColumn(Len.Pt(100))]) { Stripes = new RowStripes(Grey, Blue) };
        t.AddRow(new TextBlock("tall", style).SpanRows(2), new TextBlock("1", style));
        t.AddRow(new TextBlock("2", style));
        var doc = new PdfDocument();
        PdfCanvas c = doc.AddPage(600, 600).Canvas;
        t.Layout(200, 600).Fragment!.Draw(c, 0, 0);
        string content = Encoding.ASCII.GetString(c.Content);
        // The second row's stripe starts right of the spanning cell; the cell is filled with the first row's grey.
        Check("the second row's stripe leaves out the cell spanning into it", Regex.IsMatch(content, BlueFill.Replace(".", @"\.") + @"\s+100 [\d.]+ 100 [\d.]+ re f"), content);
        Check("the spanning cell takes the stripe of its first row", Regex.Matches(content, GreyFill.Replace(".", @"\.")).Count == 2, content);
    }

    private static void Unset(TextStyle style)
    {
        static byte[] Render(TextStyle s, Action<Table>? set)
        {
            var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
            var st = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
            var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
            t.AddRow(new TextBlock("x", st).SpanRows(2), new TextBlock("1", st));
            t.AddRow(new TextBlock("2", st));
            t.AddRow(new RowStyle(Background: Color.Gray(0.5)), new TextBlock("y", st), new TextBlock("3", st));
            set?.Invoke(t);
            new FlowDocument { Content = t }.RenderTo(doc);
            return doc.ToArray();
        }
        Check("a table without stripes renders as before", Render(style, null).AsSpan().SequenceEqual(Render(style, t => t.Stripes = null)));
    }

    private static void Templates(TextStyle style)
    {
        var resources = new TemplateResources().AddStyle("body", style);
        string json = """
            { "version": 1, "content": { "type": "table", "textStyle": "body", "stripes": { "second": "#e6e6e6" },
              "columns": [ { "width": "*" } ],
              "rows": [ { "cells": [ "a" ] }, { "when": "skipped", "cells": [ "x" ] }, { "repeat": "items", "item": { "cells": [ "{{name}}" ] } } ] } }
            """;
        var data = new TemplateData().Set("skipped", "").Set("items", [new TemplateData().Set("name", "b"), new TemplateData().Set("name", "c")]);
        var table = (Table)DocumentTemplate.Parse(json).Bind(resources, data).Content;
        Check("a template sets the stripes", table.Stripes is { First: null, Second: not null });
        Equal("rows a \"when\" leaves out are not counted", 1, Fills(table.Layout(500, 4000).Fragment!).Count);
        string back = string.Concat(DocumentTemplate.From(new FlowDocument { Content = table }, resources).ToJson().Where(c => !char.IsWhiteSpace(c)));
        Check("the stripes are written back", back.Contains("\"stripes\":{\"second\":\"#e6e6e6\"}"), back);
        Throws<InvalidDataException>("an unknown key in stripes is refused", () => DocumentTemplate.Parse(json.Replace("\"second\"", "\"third\"")).Bind(resources, data));
    }

    /// <summary>A striped table in PDF/A-3b mode; with <paramref name="validate"/> veraPDF checks it (the --pdfa run).</summary>
    internal static void Archival(bool validate = false)
    {
        var doc = new PdfDocument { PdfA3b = true, Info = { CreationDate = TestData.Date, Title = "Striped" } };
        var st = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        Table t = Striped(st, 6, new RowStripes(null, Color.Gray(0.93)));
        new FlowDocument { Content = t }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        Check("a striped table saves as PDF/A-3b", pdf.Length > 0);
        if (validate) PdfA3bTests.Validate("striped table", pdf);
    }
}
