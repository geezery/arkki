using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Tests;

/// <summary>The invoice template the template tests share, the same invoice built in code, and what both are rendered with.</summary>
internal static class TemplateSamples
{
    public static readonly PdfImage Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));

    /// <summary>A tenant's invoice: every kind of binding, and a header and footer with page numbers.</summary>
    public const string Invoice = """
        {
          "version": 1,
          "page": { "size": "A4", "margins": { "left": "20mm", "top": "15mm", "right": "15mm", "bottom": "15mm" }, "headerGap": "4mm", "footerGap": 8 },
          "styles": {
            "body": { "font": "sans", "size": 9 },
            "bold": { "base": "body", "bold": true },
            "title": { "base": "bold", "size": 18, "ink": "#1a3c6e" },
            "small": { "base": "body", "size": 7, "ink": [0.4, 0.4, 0.4] }
          },
          "header": { "type": "row", "cells": [
            { "width": "*", "content": { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "12mm" } },
            { "width": "60mm", "content": { "type": "text", "text": "{{seller}}", "style": "bold", "align": "right" } } ] },
          "footer": { "type": "text", "text": "Page {{page}} ({{ pages }})", "style": "small", "align": "center" },
          "content": { "type": "column", "spacing": 8, "children": [
            { "type": "text", "text": "Invoice {{number}}", "style": "title" },
            { "type": "text", "when": "reference", "style": "body", "spans": [ { "text": "Your reference: " }, { "text": "{{reference}}", "style": "bold" } ] },
            { "type": "table", "textStyle": "body", "headerRule": "#000000", "rowRule": "#cccccc",
              "columns": [ { "width": "*" }, { "width": "20mm", "align": "right" }, { "width": "30mm", "align": "right" } ],
              "header": { "textStyle": "bold", "cells": [ "Item", "Qty", "Amount" ] },
              "rows": [
                { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{qty}}", "{{amount}} {{currency}}" ] } },
                { "when": "discount", "cells": [ { "type": "columnSpan", "columns": 2, "content": { "type": "text", "text": "Discount", "style": "body" } }, "{{discount}}" ] },
                { "style": { "ruleAbove": "#000000", "paddingTop": 4 }, "textStyle": "bold",
                  "cells": [ { "type": "columnSpan", "columns": 2, "content": { "type": "text", "text": "Total", "style": "bold" } }, "{{total}} {{currency}}" ] }
              ] },
            { "type": "list", "style": "body", "marker": "number", "items": [ { "repeat": "notes", "item": "{{text}}" } ] },
            { "type": "barcode", "symbology": "code128", "text": "{{number}}", "width": "60mm", "height": "10mm" }
          ] }
        }
        """;

    /// <summary>The data of invoice 1187 with <paramref name="lines"/> rows.</summary>
    public static TemplateData InvoiceData(int lines = 2, string? reference = "PO-7", string? discount = null) => new TemplateData()
        .Set("seller", "Konepaja Oy")
        .Set("number", "1187")
        .Set("reference", reference)
        .Set("currency", "EUR")
        .Set("discount", discount)
        .Set("total", "516,00")
        .Set("lines", Enumerable.Range(1, lines).Select(i => new TemplateData().Set("name", "Machining " + i).Set("qty", "2").Set("amount", "258,00")))
        .Set("notes", [new TemplateData().Set("text", "Payment in 14 days"), new TemplateData().Set("text", "Penalty interest 8 %")]);

    /// <summary>The invoice of <see cref="Invoice"/> and <see cref="InvoiceData"/> with two lines, built the way code builds it.</summary>
    public static FlowDocument InvoiceInCode(FontFamily sans)
    {
        var body = new TextStyle(sans, 9);
        TextStyle bold = body with { Bold = true };
        TextStyle title = bold with { Size = 18, Ink = Color.FromHex("#1a3c6e") };
        TextStyle small = body with { Size = 7, Ink = new Color(0.4, 0.4, 0.4) };
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(20), HAlign.Right), new TableColumn(Len.Mm(30), HAlign.Right)])
        {
            HeaderRule = Color.Black, RowRule = Color.FromHex("#cccccc"),
        };
        table.SetHeader(new TextBlock("Item", bold), new TextBlock("Qty", bold, HAlign.Right), new TextBlock("Amount", bold, HAlign.Right));
        for (int i = 1; i <= 2; i++)
            table.AddRow(new TextBlock("Machining " + i, body), new TextBlock("2", body, HAlign.Right), new TextBlock("258,00 EUR", body, HAlign.Right));
        table.AddRow(new RowStyle(RuleAbove: Color.Black, PaddingTop: 4), new TextBlock("Total", bold).SpanColumns(2), new TextBlock("516,00 EUR", bold, HAlign.Right));
        return new FlowDocument
        {
            Margins = Margins.Mm(20, 15, 15, 15),
            HeaderGap = Unit.Mm(4),
            FooterGap = 8,
            Header = _ => new Row()
                .Add(Len.Star(), new ImageBox(Logo, Unit.Mm(40), Unit.Mm(12)))
                .Add(Len.Mm(60), new TextBlock("Konepaja Oy", bold, HAlign.Right)),
            Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", small, HAlign.Center),
            Content = new Column(
                new TextBlock("Invoice 1187", title),
                new TextBlock([new TextSpan("Your reference: ", body), new TextSpan("PO-7", bold)]),
                table,
                new ListBlock(body, ListMarker.Number).Add("Payment in 14 days").Add("Penalty interest 8 %"),
                new BarcodeBox(new Code128(), "1187", Unit.Mm(60), Unit.Mm(10))) { Spacing = 8 },
        };
    }

    /// <summary>Renders what <paramref name="build"/> makes from a new document's fonts, with a fixed date so that equal layouts give equal bytes.</summary>
    public static byte[] Render(Func<FontFamily, FlowDocument> build)
    {
        var document = new PdfDocument();
        document.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        build(new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold))).RenderTo(document);
        return document.ToArray();
    }

    /// <summary>The resources the sample templates name: the font "sans" and the image "logo".</summary>
    public static TemplateResources Resources(FontFamily sans) => new TemplateResources().AddFont("sans", sans).AddImage("logo", Logo);

    /// <summary>Binds and renders a template.</summary>
    public static byte[] Render(string json, TemplateData data) =>
        Render(sans => DocumentTemplate.Parse(json).Bind(Resources(sans), data));
}
