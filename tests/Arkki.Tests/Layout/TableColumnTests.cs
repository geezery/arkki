using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Automatic and limited column widths, and columns aligned on a decimal separator.</summary>
internal static class TableColumnTests
{
    public static void Run()
    {
        Resolve();
        AutoTable();
        Decimals();
        Templates();
        ReviewedCases();
        NestedTable();
        DecimalCases();
        Arguments();
    }

    private static void Resolve()
    {
        double[] Widths(double available, Func<int, double>? natural, params Len[] lens) => Len.Resolve(lens, available, natural);

        Equal("plain shares are unchanged", "100,300", string.Join(",", Widths(400, null, Len.Star(), Len.Star(3))));
        Equal("an automatic column takes its content's width", "80,320", string.Join(",", Widths(400, i => 80, Len.Auto(), Len.Star())));
        Equal("an automatic column keeps its minimum", "120,280", string.Join(",", Widths(400, i => 80, Len.Auto(min: 120), Len.Star())));
        Equal("an automatic column keeps its maximum", "50,350", string.Join(",", Widths(400, i => 80, Len.Auto(max: 50), Len.Star())));
        Equal("a share keeps its maximum and gives the rest away", "100,300", string.Join(",", Widths(400, null, Len.Star() with { Max = 100 }, Len.Star())));
        Equal("a share keeps its minimum", "150,250", string.Join(",", Widths(400, null, Len.Star() with { Min = 150 }, Len.Star(3))));
        // Too wide: two automatic columns of 300 and 100 with minimums 100 and 50 share 200 by what they can spare.
        double[] squeezed = Widths(200, i => i == 0 ? 300 : 100, Len.Auto(min: 100), Len.Auto(min: 50));
        Equal("squeezed automatic columns fill the room", 200.0, Math.Round(squeezed.Sum(), 6));
        Check("each gives up in proportion to what it can spare", Math.Abs((300 - squeezed[0]) / 200 - (100 - squeezed[1]) / 50) < 1e-9, string.Join(",", squeezed));
        Equal("a share next to squeezed automatic columns keeps its minimum", 40.0, Widths(200, i => 300, Len.Auto(), Len.Star() with { Min = 40 })[1]);
        Throws<ArgumentException>("a smallest width on a fixed width is refused", () => _ = Len.Pt(30) with { Min = 50 });
        Throws<ArgumentException>("a largest width on a fixed width is refused", () => _ = Len.Mm(30) with { Max = 50 });
        Check("a fixed width may restate having no limits", (Len.Pt(30) with { Min = 0, Max = double.PositiveInfinity }) == Len.Pt(30));
    }

    private static (PdfDocument Doc, TextStyle Style) Doc()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        return (doc, new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10));
    }

    private static IReadOnlyList<PdfTextRun> Render(PdfDocument doc, Element content)
    {
        new FlowDocument { Content = content, Margins = Margins.Mm(10, 10, 10, 10) }.RenderTo(doc);
        return PdfReader.Open(doc.ToArray()).ExtractTextRuns(0);
    }

    private static void AutoTable()
    {
        var (doc, style) = Doc();
        var table = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star()), new TableColumn(Len.Auto(), HAlign.Right)]);
        table.SetHeader(style, "Code", "Description", "Qty");
        table.AddRow(style, "A-1", "Bolts", "12");
        table.AddRow(style, "B-1234567", "Washers, galvanised", "1 200");
        IReadOnlyList<PdfTextRun> runs = Render(doc, table);
        // The reader joins the widest code and the description next to it into one run: they are a padding apart.
        PdfTextRun code = runs.First(r => r.Text.StartsWith("B-1234567")), description = runs.First(r => r.Text == "Bolts");
        double codeWidth = style.Font.Width("B-1234567", 10);
        Equal("the automatic column is as wide as its widest cell", Math.Round(code.X + codeWidth + 2 * 3, 2), Math.Round(description.X, 2));
        PdfTextRun qty = runs.First(r => r.Text == "1 200");
        double right = PageSize.A4.Width - Unit.Mm(10);
        Equal("the last automatic column ends at the table's edge", Math.Round(right - 3, 2), Math.Round(qty.X + qty.Width, 2));

        // A long table: the widths stay the same on every page.
        var (longDoc, s) = Doc();
        var tall = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star())]);
        for (int i = 0; i < 200; i++) tall.AddRow(s, i == 150 ? "a much longer code" : $"{i}", "x");
        new FlowDocument { Content = tall }.RenderTo(longDoc);
        PdfReader reader = PdfReader.Open(longDoc.ToArray());
        double first = reader.ExtractTextRuns(0).First(r => r.Text == "x").X, later = reader.ExtractTextRuns(reader.PageCount - 1).First(r => r.Text == "x").X;
        Equal("an automatic column is measured over the whole table", first, later);
    }

    private static void Decimals()
    {
        var (doc, style) = Doc();
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(40), HAlign.Right) { DecimalSeparator = ',' }])
        {
            Footer = part => part.IsLast ? [new TextBlock("Total", style), new TextBlock("1 313,755", style)] : null,
        };
        table.SetHeader(style, "Item", "Amount");
        string[] amounts = ["1,5", "12,25", "100", "1 200,005"];
        foreach (string a in amounts) table.AddRow(style, "x", a);
        IReadOnlyList<PdfTextRun> runs = Render(doc, table);

        double Separator(string text)
        {
            PdfTextRun run = runs.First(r => r.Text == text);
            int at = text.IndexOf(',');
            return Math.Round(run.X + style.Font.Width(at < 0 ? text : text[..at], 10), 2);
        }
        double expected = Separator("1,5");
        foreach (string a in amounts) Equal($"the separator of {a} lines up", expected, Separator(a));
        Equal("the footer's total lines up too", expected, Separator("1 313,755"));
        PdfTextRun widest = runs.First(r => r.Text == "1 200,005");
        double right = PageSize.A4.Width - Unit.Mm(10) - 3;
        Equal("the widest fraction ends at the right edge", Math.Round(right, 2), Math.Round(widest.X + widest.Width, 2));
        PdfTextRun header = runs.First(r => r.Text == "Amount");
        Equal("the header keeps its own alignment", Math.Round(right, 2), Math.Round(header.X + header.Width, 2));

        var plain = new Table([new TableColumn(Len.Star(), HAlign.Right)]);
        plain.AddRow(style, "12,5");
        Check("without a separator the column aligns as before", plain.Rows.First().Cells[0] is TextBlock);
    }

    private static void Templates()
    {
        var fonts = new PdfDocument();
        var resources = new TemplateResources().AddStyle("body", new TextStyle(new FontFamily(fonts.AddFont(TestData.Regular), fonts.AddFont(TestData.Bold)), 10));
        string json = """
            { "version": 1, "page": { "size": "A4" }, "content": { "type": "table", "textStyle": "body",
              "columns": [ { "width": "auto", "minWidth": 20, "maxWidth": 200 }, { "width": "*", "maxWidth": 300 },
                           { "width": "30mm", "align": "right", "decimal": "," } ],
              "rows": [ { "cells": ["a", "b", "1,5"] } ] } }
            """;
        DocumentTemplate template = DocumentTemplate.Parse(json);
        var table = (Table)template.Bind(resources, new TemplateData()).Content;
        Check("a template sets an automatic width with limits", table.Columns[0].Width is { IsAuto: true, Min: 20, Max: 200 });
        Check("a template sets a share's maximum", table.Columns[1].Width is { IsStar: true, Max: 300 });
        Equal("a template sets the decimal separator", ',', table.Columns[2].DecimalSeparator);
        string written = string.Concat(template.ToJson().Where(c => !char.IsWhiteSpace(c)));
        string again = string.Concat(DocumentTemplate.From(template.Bind(resources, new TemplateData()), resources).ToJson().Where(c => !char.IsWhiteSpace(c)));
        Check("the columns are written back", again.Contains("\"width\":\"auto\",\"minWidth\":20,\"maxWidth\":200") && again.Contains("\"decimal\":\",\""), again);
        Check("a cell aligned on the separator is written as its text", again.Contains("\"1,5\"") || again.Contains("1,5"), again);
        Throws<InvalidDataException>("a decimal separator of two characters", () => DocumentTemplate.Parse(json.Replace("\"decimal\": \",\"", "\"decimal\": \",,\"")).Bind(resources, new TemplateData()));
        Throws<InvalidDataException>("limits on a fixed width", () => DocumentTemplate.Parse(json.Replace("\"width\": \"30mm\",", "\"width\": \"30mm\", \"minWidth\": 5,")).Bind(resources, new TemplateData()));
        Throws<InvalidDataException>("a negative minimum", () => DocumentTemplate.Parse(json.Replace("\"minWidth\": 20", "\"minWidth\": -1")).Bind(resources, new TemplateData()));
        _ = written;
    }

    private static void ReviewedCases()
    {
        var (doc, style) = Doc();
        // The carried total is wider than every amount: the automatic column makes room for it.
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Auto(), HAlign.Right)])
        {
            Footer = part => [new TextBlock("Total", style), new TextBlock("1 234 567,00", style, HAlign.Right)],
        };
        table.AddRow(style, "x", "1,00");
        double[] widths = Len.Resolve(table.Columns.Select(c => c.Width).ToList(), 400, null);
        var lines = PdfReader.Open(RenderBytes(doc, table)).ExtractText(0);
        Check("a footer wider than the body fits its automatic column", lines.Contains("1 234 567,00"), lines);

        // A padding changed after measuring is measured again.
        var (doc2, style2) = Doc();
        var padded = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star())]);
        padded.AddRow(style2, "A fairly long first cell", "x");
        new FlowDocument { Content = padded }.Measure();
        padded.CellPaddingX = 20;
        string text = PdfReader.Open(RenderBytes(doc2, padded)).ExtractText(0);
        Check("a padding changed after measuring does not wrap the automatic column", text.Contains("A fairly long first cell"), text);

        // Content that takes any width it is given takes the room, not "not a number".
        var image = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        var row = new Row().Add(Len.Auto(), new ImageBox(image, double.PositiveInfinity, 40) { Fit = ImageFit.Cover }).Add(Len.Pt(100), new Spacer(1));
        LayoutResult r = row.Layout(400, 400);
        Check("an endless natural width lays out to the room left", r.Status == LayoutStatus.Full && double.IsFinite(r.Fragment!.Height));

        // A row's limits hold in its natural width and survive a template.
        var limited = new Row().Add(Len.Auto(max: 30), new TextBlock("A sentence much longer than thirty points", style));
        Check("a row's natural width keeps its cells' largest widths", limited.NaturalWidth <= 30.001, limited.NaturalWidth.ToString());
        var fonts = new PdfDocument();
        var resources = new TemplateResources().AddStyle("body", new TextStyle(new FontFamily(fonts.AddFont(TestData.Regular), fonts.AddFont(TestData.Bold)), 10));
        var flow = new FlowDocument { Content = new Row().Add(Len.Auto(min: 20, max: 50), new TextBlock("a", style)).Add(Len.Star() with { Min = 300 }, new TextBlock("b", style)) };
        string json = string.Concat(DocumentTemplate.From(flow, resources.AddStyle("s", style)).ToJson().Where(c => !char.IsWhiteSpace(c)));
        Check("a row's limits are written", json.Contains("\"width\":\"auto\",\"minWidth\":20,\"maxWidth\":50") && json.Contains("\"minWidth\":300"), json);
        var back = (Row)DocumentTemplate.Parse(json).Bind(resources, new TemplateData()).Content;
        Check("and read back", back.Cells[0].Width is { IsAuto: true, Min: 20, Max: 50 } && back.Cells[1].Width is { IsStar: true, Min: 300 });
    }

    private static void DecimalCases()
    {
        var (doc, style) = Doc();
        var bold = style with { Bold = true };
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(45), HAlign.Right) { DecimalSeparator = ',' }]);
        string[] numbers = ["-1 234,50", "(12,5)", "12,50 €", "1,5 %", "7", ""];
        foreach (string n in numbers) table.AddRow(style, "x", n);
        table.AddRow(new TextBlock("x", style), new TextBlock("99,125", bold));
        IReadOnlyList<PdfTextRun> runs = Render(doc, table);
        double At(string text, TextStyle s)
        {
            PdfTextRun run = runs.First(r => r.Text == text);
            int at = text.LastIndexOf(',');
            return Math.Round(run.X + s.Font.Width(at < 0 ? text : text[..at], 10), 2);
        }
        double line = At("-1 234,50", style);
        foreach (string n in numbers.Where(n => n.Length > 0)) Equal($"'{n}' stands on the separator", line, At(n, style));
        Equal("a row in another style stands on the separator too", line, At("99,125", bold));

        // From the data: one template for "," and ".".
        var resources = new TemplateResources().AddStyle("body", style);
        string json = """
            {"version":1,"content":{"type":"table","textStyle":"body","columns":[{"width":"*"},{"width":"30mm","decimal":"{{separator}}"}],"rows":[{"cells":["a","1.5"]}]}}
            """;
        DocumentTemplate template = DocumentTemplate.Parse(json);
        template.Validate(resources);
        Equal("the separator comes from the data", '.', ((Table)template.Bind(resources, new TemplateData().Set("separator", ".")).Content).Columns[1].DecimalSeparator);
        Equal("and another language's", ',', ((Table)template.Bind(resources, new TemplateData().Set("separator", ",")).Content).Columns[1].DecimalSeparator);
        Throws<InvalidDataException>("data that is not one visible character is refused", () => template.Bind(resources, new TemplateData().Set("separator", ", ")));
    }

    private static void NestedTable()
    {
        var (_, style) = Doc();
        var inner = new Table([new TableColumn(Len.Pt(40)), new TableColumn(Len.Auto()), new TableColumn(Len.Star() with { Max = 10 })]);
        inner.AddRow(style, "a", "wide content here", "much too wide for ten points");
        double expected = 40 + style.Font.Width("wide content here", 10) + 2 * 3 + 10;
        Check("a nested table reports its natural width", Math.Abs(inner.NaturalWidth - expected) < 0.01, $"{inner.NaturalWidth} vs {expected}");
        var outer = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star())]);
        outer.AddRow(inner, new TextBlock("x", style));
        Check("an automatic column around a nested table is not zero wide", outer.NaturalWidth >= expected);
    }

    private static byte[] RenderBytes(PdfDocument doc, Element content)
    {
        new FlowDocument { Content = content, Margins = Margins.Mm(10, 10, 10, 10) }.RenderTo(doc);
        return doc.ToArray();
    }

    private static void Arguments()
    {
        Throws<ArgumentOutOfRangeException>("a negative minimum", () => _ = Len.Auto(min: -1));
        Throws<ArgumentOutOfRangeException>("a maximum that is not a number", () => _ = Len.Star() with { Max = double.NaN });
        Throws<ArgumentException>("a space as the separator", () => _ = new TableColumn(Len.Star()) { DecimalSeparator = ' ' });
        Throws<ArgumentException>("a null column", () => _ = new Table([null!]));
        Check("an automatic width equals another with the same limits", Len.Auto(1, 2) == Len.Auto(1, 2) && Len.Auto() != Len.Pt(0));
    }
}
