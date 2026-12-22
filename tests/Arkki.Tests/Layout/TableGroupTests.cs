using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Groups of table rows: headers kept with their rows, repeated on later pages, and closing rows kept with them.</summary>
internal static class TableGroupTests
{
    public static void Run()
    {
        foreach (int pageHeight in new[] { 160, 190, 230, 300 }) Paged(pageHeight);
        Templates();
        WithPageRows();
        LongGroup();
        Arguments();
    }

    private static TextStyle Style(PdfDocument doc) => new(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);

    private static Table Report(TextStyle style)
    {
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(25), HAlign.Right) { DecimalSeparator = ',' }]);
        table.SetHeader(style, "Item", "Amount");
        for (int g = 0; g < 4; g++)
        {
            table.AddGroup(style, $"Customer {g}", $"Customer {g} (continued)");
            for (int i = 0; i < 3 + 2 * g; i++) table.AddRow(style, $"Line {g}.{i}", $"{i},50");
            table.EndGroup(style, $"Subtotal {g}", $"{g}0,00");
        }
        return table;
    }

    private static void Paged(int pageHeight)
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        TextStyle style = Style(doc);
        new FlowDocument { Content = Report(style), PageWidth = 300, PageHeight = pageHeight, Margins = Margins.Mm(5, 5, 5, 5) }.RenderTo(doc);
        PdfReader reader = PdfReader.Open(doc.ToArray());
        string tag = $"page height {pageHeight}";
        Check($"{tag}: the report takes several pages", reader.PageCount > 1, reader.PageCount.ToString());

        var pageOf = new Dictionary<string, int>();
        for (int p = 0; p < reader.PageCount; p++)
        {
            string[] lines = [.. reader.ExtractTextRuns(p).Where(r => !r.Text.Contains(',')).Select(r => r.Text)];
            foreach (string l in lines) pageOf.TryAdd(l, p);
            string last = lines[^1];
            Check($"{tag}: page {p + 1} does not end with a group's header", !(last.StartsWith("Customer") && !last.EndsWith("(continued)")), string.Join(" / ", lines));
            if (p > 0)
            {
                string first = lines.FirstOrDefault(l => l != "Item") ?? "";
                bool continues = lines.Contains(first) && first.StartsWith("Line") || first.StartsWith("Subtotal");
                Check($"{tag}: page {p + 1} does not start inside a group without naming it", !continues, string.Join(" / ", lines));
                if (first.EndsWith("(continued)"))
                {
                    int g = first[9] - '0';
                    Check($"{tag}: page {p + 1} continues customer {g}, which started before", pageOf[$"Customer {g}"] < p);
                }
            }
        }
        for (int g = 0; g < 4; g++)
        {
            int lastLine = pageOf[$"Line {g}.{2 + 2 * g}"];
            Equal($"{tag}: subtotal {g} stays with its last line", lastLine, pageOf[$"Subtotal {g}"]);
            Equal($"{tag}: customer {g}'s header stays with its first line", pageOf[$"Customer {g}"], pageOf[$"Line {g}.0"]);
        }
    }

    private static void Templates()
    {
        var fonts = new PdfDocument();
        var resources = new TemplateResources().AddStyle("body", Style(fonts));
        string json = """
            { "version": 1, "page": { "size": "A4" }, "content": { "type": "table", "textStyle": "body",
              "columns": [ { "width": "*" }, { "width": "30mm", "align": "right" } ],
              "rows": [
                { "repeat": "customers", "item": { "group": {
                    "header": { "cells": [ { "type": "columnSpan", "columns": 2, "content": { "type": "text", "text": "{{name}}", "style": "body" } } ] },
                    "continued": { "cells": [ "{{name}} (continued)" ] },
                    "rows": [ { "repeat": "lines", "item": { "cells": [ "{{item}}", "{{amount}}" ] } } ],
                    "footer": { "style": { "ruleAbove": "#000000" }, "cells": [ "Subtotal", "{{total}}" ] } } } },
                { "cells": [ "Total", "{{grand}}" ] } ] } }
            """;
        TemplateData Customer(string name, int lines) => new TemplateData().Set("name", name).Set("total", "9,00")
            .Set("lines", [.. Enumerable.Range(0, lines).Select(i => new TemplateData().Set("item", $"{name} {i}").Set("amount", "1,00"))]);
        var data = new TemplateData().Set("grand", "18,00").Set("customers", [Customer("Alpha", 2), Customer("Beta", 1)]);
        DocumentTemplate template = DocumentTemplate.Parse(json);
        template.Validate(resources);
        Check("a template with groups validates", true);
        FlowDocument flow = template.Bind(resources, data);
        var table = (Table)flow.Content;
        Equal("a group template makes header, rows and footer for each customer, then the total", (2 + 2) + (2 + 1) + 1, table.RowCount);

        // The fonts are the document's they are drawn in.
        PdfDocument doc = fonts;
        flow.RenderTo(doc);
        string text = PdfReader.Open(doc.ToArray()).ExtractText(0);
        Check("the groups render", text.Contains("Alpha") && text.Contains("Beta 0") && text.Contains("Subtotal") && text.Contains("Total"), text);

        string back = string.Concat(DocumentTemplate.From(flow, resources).ToJson().Where(c => !char.IsWhiteSpace(c)));
        Check("groups are written back as groups", back.Split("\"group\":").Length == 3 && back.Contains("\"continued\":") && back.Contains("\"footer\":"), back);
        FlowDocument again = DocumentTemplate.Parse(DocumentTemplate.From(flow, resources).ToJson()).Bind(resources, new TemplateData());
        Equal("the written template reads back to the same rows", table.RowCount, ((Table)again.Content).RowCount);

        Throws<InvalidDataException>("a group inside a group is refused", () => DocumentTemplate.Parse(json.Replace(
            "\"rows\": [ { \"repeat\": \"lines\"", "\"rows\": [ { \"group\": { \"header\": { \"cells\": [\"x\"] } } }, { \"repeat\": \"lines\"")).Bind(resources, data));
        Throws<InvalidDataException>("a group without a header is refused", () => DocumentTemplate.Parse(json.Replace("\"header\":", "\"head\":")).Bind(resources, data));
    }

    /// <summary>A group that breaks in a table with every row that stands between pages: their order at the top of the next page.</summary>
    private static void WithPageRows()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        TextStyle style = Style(doc);
        var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(60))])
        {
            Opening = part => part.IsFirst ? null : [new TextBlock("Brought forward", style), new TextBlock("bf", style)],
            Footer = part => part.IsLast ? null : [new TextBlock("Carried forward", style), new TextBlock("cf", style)],
        };
        t.SetHeader(style, "Item", "Amount");
        t.AddGroup(style, "Customer", "Customer (continued)");
        for (int i = 0; i < 30; i++) t.AddRow(style, $"line {i}", "1");
        t.EndGroup(style, "Subtotal", "30");
        new FlowDocument { Content = t, PageWidth = 300, PageHeight = 260, Margins = Margins.Mm(5, 5, 5, 5) }.RenderTo(doc);
        PdfReader reader = PdfReader.Open(doc.ToArray());
        Check("the group runs over several pages", reader.PageCount > 1);
        string[] second = [.. reader.GetTextLines(1).Select(l => l.Text)];
        int header = Array.FindIndex(second, l => l.StartsWith("Item")), brought = Array.FindIndex(second, l => l.StartsWith("Brought")),
            continued = Array.FindIndex(second, l => l.StartsWith("Customer (continued)")), line = Array.FindIndex(second, l => l.StartsWith("line"));
        Check("the next page starts with the header, then brought forward, then the group's name, then its rows",
            header == 0 && brought == 1 && continued == 2 && line == 3, string.Join(" / ", second));
        string[] first = [.. reader.GetTextLines(0).Select(l => l.Text)];
        Check("the first page ends with carried forward", first[^1].StartsWith("Carried forward"), string.Join(" / ", first));
    }

    /// <summary>A group header whose first row is taller than a page: the keep is given up rather than waiting for ever.</summary>
    private static void LongGroup()
    {
        var doc = new PdfDocument();
        TextStyle style = Style(doc);
        var t = new Table([new TableColumn(Len.Star())]);
        t.AddRow(style, "before");
        t.AddGroup(style, "Group");
        t.AddRow(style, string.Join("\n", Enumerable.Range(0, 60).Select(i => $"line {i}")));
        t.EndGroup();
        FlowMeasure m = new FlowDocument { Content = t, PageHeight = 300 }.Measure();
        Check("a group whose first row is taller than a page still lays out", m.PageCount > 1);
    }

    private static void Arguments()
    {
        var doc = new PdfDocument();
        TextStyle style = Style(doc);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]);
        Throws<InvalidOperationException>("ending a group that was not started", () => table.EndGroup(style, "x"));
        table.AddRow(new TextBlock("tall", style).SpanRows(2), new TextBlock("a", style));
        Throws<InvalidOperationException>("a group cannot start inside a cell spanning rows", () => table.AddGroup(style, "G"));
        table.AddRow(new TextBlock("b", style));
        table.AddGroup(style, "G");
        Throws<ArgumentException>("a group header wider than the table", () => table.AddGroup(null, [new TextBlock("1", style), new TextBlock("2", style), new TextBlock("3", style)]));
        table.EndGroup();
        Check("a group with nothing in it still lays out", table.Layout(400, 800).Status == LayoutStatus.Full);
    }
}
