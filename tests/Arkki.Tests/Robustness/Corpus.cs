using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;

namespace Arkki.Tests;

/// <summary>
/// Documents and templates whose bytes must never change: <see cref="CorpusTests"/> keeps their SHA-256. The part
/// marked 1.1.0 uses only what Arkki 1.1.0 had, so it compiles against that release too, which is how its hashes were
/// shown to be 1.1.0's own (with ARKKI_110 defined, the rest is left out). The parts after it use what
/// the release they name had, with nothing from later ones. Every document sets its creation date, since an unset one takes the clock.
/// </summary>
internal static class Corpus
{
    private static readonly DateTimeOffset Date = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    public static IEnumerable<(string Name, byte[] Pdf)> Build(string root)
    {
        TrueTypeFont regular = TrueTypeFont.Load(File.ReadAllBytes(Path.Combine(root, "samples", "fonts", "LiberationSans-Regular.ttf")));
        TrueTypeFont bold = TrueTypeFont.Load(File.ReadAllBytes(Path.Combine(root, "samples", "fonts", "LiberationSans-Bold.ttf")));
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(Path.Combine(root, "samples", "data", "logo.png")));

        (PdfDocument Doc, FontFamily Fonts, TextStyle Body) New()
        {
            var doc = new PdfDocument();
            doc.Info.CreationDate = Date;
            doc.Info.Title = "Corpus";
            var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(bold));
            return (doc, fonts, new TextStyle(fonts, 10));
        }

        // ---- 1.1.0 ----

        {
            var (doc, _, body) = New();
            var bold10 = body with { Bold = true };
            new FlowDocument
            {
                Header = p => new TextBlock($"Page {p.PageNumber} of {p.PageCount}", body, HAlign.Right),
                Footer = p => new TextBlock("Corpus · text", body, HAlign.Center),
                Content = new Column(
                    new TextBlock("A heading", bold10 with { Size = 16 }) { SpaceAfter = 6 },
                    new TextBlock(string.Join(" ", Enumerable.Repeat("Justified text that wraps over several lines and pages.", 30)), body, HAlign.Justify) { MinLinesAtBreak = 2 },
                    new TextBlock([new TextSpan("Due ", body), new TextSpan("7.1.2027", bold10 with { Underline = true }), new TextSpan(" m", body),
                        new TextSpan("2", body with { Position = TextPosition.Superscript }), new TextSpan(" arkki.dev", body) { Link = new Uri("https://arkki.dev") }]),
                    new TextBlock("Terms\t12", body) { TabStops = [new TabStop(300, TabAlign.Right, ".")] },
                    new TextBlock("Kerning and ligatures: AVATAR office", body with { Kerning = true, Ligatures = true }),
                    new ListBlock(body, ListMarker.Number).Add("first").Add(new ListBlock(body, ListMarker.LowerLetter).Add("nested")),
                    new KeepTogether(new Box(new TextBlock("kept", body)) { Background = Color.Gray(0.9), CornerRadius = 4, Left = 4, Right = 4, Top = 4, Bottom = 4 }),
                    new Row { Spacing = 6 }.Add(Len.Star(), new TextBlock("left", body)).Add(Len.Mm(40), new ImageBox(logo, Unit.Mm(40), Unit.Mm(15), HAlign.Right))) { Spacing = 8 },
            }.RenderTo(doc);
            yield return ("1.1.0 text", doc.ToArray());
        }
        {
            var (doc, _, body) = New();
            decimal[] amounts = [.. Enumerable.Range(1, 120).Select(i => i * 1.25m)];
            string Sum(int n) => amounts.Take(n).Sum().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(25), HAlign.Right), new TableColumn(Len.Mm(30), HAlign.Right)])
            {
                HeaderRule = Color.Black, RowRule = Color.Gray(0.8), VerticalAlign = VAlign.Middle,
                Footer = part => part.IsLast ? null : [new TextBlock("Carried forward", body).SpanColumns(2), new TextBlock(Sum(part.RowsThrough), body, HAlign.Right)],
                Opening = part => part.IsFirst ? null : [new TextBlock("Brought forward", body).SpanColumns(2), new TextBlock(Sum(part.RowsBefore), body, HAlign.Right)],
            };
            t.SetHeader(body with { Bold = true }, "Item", "Qty", "Amount");
            t.AddRow(new TextBlock("spans two rows", body).SpanRows(2), new TextBlock("1", body).CellFill(Color.Gray(0.95), Color.Black), new TextBlock("1.25", body));
            t.AddRow(new TextBlock("2", body), new TextBlock("2.50", body));
            for (int i = 3; i <= amounts.Length; i++)
                t.AddRow(i % 10 == 0 ? new RowStyle(Background: Color.Gray(0.9), KeepWithNext: 1) : null,
                    new TextBlock($"Line {i}", body), new TextBlock("1", body), new TextBlock(amounts[i - 1].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), body));
            new FlowDocument { Content = t }.RenderTo(doc);
            yield return ("1.1.0 table", doc.ToArray());
        }
        {
            var (doc, fonts, _) = New();
            PdfCanvas c = doc.AddPage(PageSize.A4).Canvas;
            c.Text(fonts.Regular, 12, 50, 50, "Canvas");
            c.TextRotated(fonts.Bold, 30, 100, 300, 30, "Rotated");
            c.SetStrokeColor(new Color(0.2, 0.3, 0.6));
            c.SetLineWidth(2);
            c.SetDash(3, 2);
            c.Line(50, 80, 300, 80);
            c.SetDash();
            c.StrokeRoundedRect(50, 100, 120, 40, 6);
            c.SetFillColor(Color.Gray(0.5));
            c.FillEllipse(200, 100, 30, 30);
            c.MoveTo(50, 160); c.LineTo(80, 190); c.CurveTo(90, 200, 100, 170, 120, 160); c.ClosePath(); c.FillAndStroke();
            c.Save(); c.SetOpacity(0.3); c.Image(logo, 50, 220, 120, 40); c.Restore();
            c.Barcode(new Code128().Encode("A-1187"), 50, 300, 150, 30);
            c.Barcode(new QrCode().Encode("https://arkki.dev"), 250, 300, 60, 60);
            c.Barcode(new DataMatrix().Encode("Arkki"), 330, 300, 40, 40);
            c.Barcode(new Pdf417().Encode("Arkki Oy"), 50, 400, 200, 50);
            c.Barcode(new Ean13().Encode("640123456789"), 300, 400, 100, 40);
            c.Barcode(new Itf14().Encode("0640123456789"), 50, 480, 200, 50);
            c.Link(50, 50, 100, 14, new Uri("https://example.com"));
            yield return ("1.1.0 canvas", doc.ToArray());
        }
        {
            var (doc, _, _) = New();
            PdfPage page = doc.AddPage();
            page.AddTextField("name", 72, 72, 200, 18, "Matti Meikäläinen");
            page.AddTextField("notes", 72, 100, 200, 50, "One\nTwo", fontSize: 9, multiline: true);
            page.AddCheckBox("agree", 72, 160, 12, isChecked: true);
            page.AddRadioButton("pay", "card", 72, 180, 12, selected: true);
            page.AddRadioButton("pay", "bank", 92, 180, 12);
            page.AddComboBox("city", 72, 200, 120, 18, ["Helsinki", "Tampere"], "Tampere");
            page.AddListBox("lang", 72, 230, 120, 40, ["fi", "sv", "en"], "sv");
            page.AddSignatureField("sign", 72, 300, 150, 40);
            yield return ("1.1.0 form", doc.ToArray());
        }
        {
            var (doc, fonts, body) = New();
            const string json = """
                { "version": 1,
                  "page": { "size": "A4", "margins": { "left": "20mm", "top": "15mm", "right": "15mm", "bottom": "15mm" } },
                  "styles": { "body": { "font": "sans", "size": 9 }, "bold": { "base": "body", "bold": true }, "title": { "base": "bold", "size": 18, "ink": "#1a3c6e" } },
                  "header": { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "12mm" },
                  "footer": { "type": "text", "text": "Page {{page}} ({{pages}})", "style": "body", "align": "center" },
                  "content": { "type": "column", "spacing": 8, "children": [
                    { "type": "text", "text": "Invoice {{number}}", "style": "title" },
                    { "type": "text", "when": "reference", "text": "Your reference: {{reference}}", "style": "body" },
                    { "type": "table", "textStyle": "body", "headerRule": "#000000",
                      "columns": [ { "width": "*" }, { "width": "30mm", "align": "right" } ],
                      "header": { "textStyle": "bold", "cells": [ "Item", "Amount" ] },
                      "rows": [ { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{amount}}" ] } },
                                { "style": { "ruleAbove": "#000000" }, "textStyle": "bold", "cells": [ "Total", "{{total}}" ] } ] },
                    { "type": "barcode", "symbology": "qr", "text": "{{number}}", "width": 60, "height": 60 } ] } }
                """;
            var data = new TemplateData().Set("number", "1187").Set("reference", "PO-7").Set("total", "516,00")
                .Set("lines", Enumerable.Range(1, 40).Select(i => new TemplateData().Set("name", $"Machining {i}").Set("amount", "12,90")));
            DocumentTemplate.Parse(json).Bind(new TemplateResources().AddFont("sans", fonts).AddImage("logo", logo), data).RenderTo(doc);
            yield return ("1.1.0 template", doc.ToArray());
        }
        {
            byte[][] parts = [.. Build110Merge(regular, logo)];
            PdfDocument merged = PdfDocument.Merge(parts);
            merged.Info.CreationDate = Date;
            yield return ("1.1.0 merged", merged.ToArray());
        }

#if !ARKKI_110
        // ---- 1.2.0 ----

        {
            var (doc, fonts, body) = New();
            const string json = """
                { "version": 1,
                  "theme": { "colors": { "brand": "#19416e" }, "sizes": { "h": 14, "gap": "3mm" } },
                  "styles": { "body": { "font": "sans", "size": 9 }, "title": { "font": "sans", "size": "@h", "ink": "@brand", "bold": true } },
                  "parts": { "address": { "type": "column", "children": [ { "type": "text", "text": "{{who}}", "style": "title" }, { "type": "rule", "color": "@brand" } ] } },
                  "header": { "type": "part", "name": "address", "with": { "who": "Arkki Oy" } },
                  "content": { "type": "column", "spacing": "@gap", "children": [
                    { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "15mm", "fit": "cover", "crop": [0.1, 0, 0.1, 0.2] },
                    { "type": "table", "textStyle": "body",
                      "columns": [ { "width": "auto" }, { "width": "*", "minWidth": 40 }, { "width": "30mm", "align": "right", "decimal": "," } ],
                      "header": { "cells": [ "Code", "Item", "Amount" ] },
                      "rows": [ { "repeat": "customers", "item": { "group": {
                          "header": { "cells": [ "{{name}}" ] }, "continued": { "cells": [ "{{name}} (continued)" ] },
                          "rows": [ { "repeat": "lines", "item": { "cells": [ "{{code}}", "{{item}}", "{{amount}}" ] } } ],
                          "footer": { "style": { "ruleAbove": "@brand" }, "cells": [ "", "Subtotal", "{{subtotal}}" ] } } } } ] } ] } }
                """;
            var data = new TemplateData().Set("customers", Enumerable.Range(1, 6).Select(c => new TemplateData().Set("name", $"Customer {c}").Set("subtotal", "1 234,5")
                .Set("lines", Enumerable.Range(1, 12).Select(i => new TemplateData().Set("code", $"C{c}-{i:000}").Set("item", "Work").Set("amount", i % 2 == 0 ? "12,25" : "1 200,5")))));
            DocumentTemplate.Parse(json).Bind(new TemplateResources().AddFont("sans", fonts).AddImage("logo", logo), data).RenderTo(doc);
            yield return ("1.2.0 template", doc.ToArray());
        }
        {
            var (doc, _, _) = New();
            doc.Form.FieldFont = regular;
            PdfPage page = doc.AddPage();
            page.AddTextField("name", 72, 72, 200, 18, "Łukasz Čapek Šarūnas");
            page.AddComboBox("city", 72, 100, 120, 18, ["Łódź", "Kraków"], "Łódź");
            yield return ("1.2.0 field font", doc.ToArray());
        }

        // ---- 1.2.2 ----

        {
            var (doc, _, body) = New();
            doc.PdfA3b = true;
            doc.Info.Author = "Arkki Oy";
            doc.Language = "en";
            doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "ord", "Order data").Set("Number", "1187", "The order number");
            doc.Attach("data.xml", "<data/>"u8.ToArray(), "application/xml", "The data");
            new FlowDocument { Content = new Column(new TextBlock("Archived", body), new ImageBox(logo, 120, 40)) }.RenderTo(doc);
            doc.Pages[0].Canvas.SetOpacity(0.5);
            doc.Pages[0].Canvas.FillRect(50, 300, 40, 40);
            doc.Outline.Add("The page", doc.Pages[0]);
            yield return ("1.2.2 PDF/A-3b", doc.ToArray());
        }
        {
            // Until 1.4.0 a CFF font was embedded whole unless a document asked for a subset. The owner turned that
            // round (2026-12-28), so this document asks for the whole font, which is written byte for byte as it was.
            var doc = new PdfDocument { SubsetCffFonts = false, Info = { CreationDate = Date, Title = "Corpus" } };
            PdfFont cff = doc.AddFont(TrueTypeFont.Load(File.ReadAllBytes(Path.Combine(root, "tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf"))));
            doc.AddPage(PageSize.A5).Canvas.Text(cff, 12, 40, 40, "The whole CFF font");
            yield return ("1.2.2 CFF font", doc.ToArray());
        }

        // ---- 1.3.0 ----

        {
            var (doc, _, body) = New();
            new FlowDocument
            {
                Content = new Column(
                    new Box(new TextBlock("in the middle", body)) { MinHeight = 60, VerticalAlign = VAlign.Middle, BorderColor = Color.Black }.Space(6, 12),
                    new TextBlock("TOTAL      12,50", body) { KeepSpaces = true }),
            }.RenderTo(doc);
            yield return ("1.3.0 layout", doc.ToArray());
        }
        {
            var doc = new PdfDocument { Info = { CreationDate = Date, Title = "Corpus" }, SubsetCffFonts = true };
            PdfFont cff = doc.AddFont(TrueTypeFont.Load(File.ReadAllBytes(Path.Combine(root, "tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf"))));
            doc.AddPage(PageSize.A5).Canvas.Text(cff, 12, 40, 40, "A part of the CFF font");
            yield return ("1.3.0 CFF subset", doc.ToArray());
        }
        {
            var doc = new PdfDocument { PdfUA1 = true, PdfA = PdfAProfile.A2a, Language = "en" };
            doc.Info.CreationDate = Date;
            doc.Info.Title = "Corpus";
            var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(bold));
            var body = new TextStyle(fonts, 10);
            var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Mm(30), HAlign.Right)]).SetHeader(body with { Bold = true }, "Item", "Amount");
            for (int i = 1; i <= 80; i++) table.AddRow(body, $"Line {i}", $"{i},00");
            new FlowDocument
            {
                Header = p => new TextBlock($"Page {p.PageNumber}", body),
                Content = new Column(
                    new TextBlock("A heading", body with { Size = 16 }) { HeadingLevel = 1 },
                    new TextBlock([new TextSpan("See ", body), new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev"), LinkDescription = "The homepage" }]),
                    new ListBlock(body, ListMarker.Number).Add("first").Add("second"),
                    new ImageBox(logo, 120, 40) { Alt = "The logo" }, table) { Spacing = 8 },
            }.RenderTo(doc);
            yield return ("1.3.0 tagged", doc.ToArray());
        }
        {
            var (doc, _, body) = New();
            new FlowDocument { Content = new Column(new TextBlock("The code 131052-308T goes, the rest stays.", body), new Rule(Color.Black), new ImageBox(logo, 120, 40)) { Spacing = 8 } }.RenderTo(doc);
            yield return ("1.3.0 redaction", PdfRedactor.Redact(doc.ToArray(), plan =>
            {
                plan.Text("131052-308T");
                plan.Area(0, 100, 70, 60, 40);
            }).Pdf);
        }

        // ---- 1.3.1 ----

        {
            var (doc, sans, _) = New();
            doc.CompressObjects = true;
            DocumentTemplate.Parse("""
                { "version": 1, "numbers": "fi", "styles": { "body": { "font": "sans", "size": 9 } },
                  "content": { "type": "column", "spacing": 6, "children": [
                    { "type": "text", "text": "{{total:money}}, {{vat:percent}}, {{hours:number 0-3}} h", "style": "body" },
                    { "type": "textField", "name": "who", "value": "{{who}}", "lines": 2, "label": "Name", "labelStyle": "body" },
                    { "type": "checkBox", "name": "yes", "checked": true, "label": "Yes", "labelStyle": "body" },
                    { "type": "radioButton", "name": "way", "value": "post", "selected": true },
                    { "type": "comboBox", "name": "city", "options": [ "Turku", "Oulu" ], "value": "Oulu" },
                    { "type": "listBox", "name": "days", "options": [ "Mon", "Tue" ], "values": [ "Tue" ] },
                    { "type": "signatureField", "name": "sign" } ] } }
                """).Bind(new TemplateResources().AddFont("sans", sans), new TemplateData().Set("total", 1234.5m).Set("vat", 25.5m).Set("hours", 1.50m).Set("who", "Maija")).RenderTo(doc);
            yield return ("1.3.1 template fields", doc.ToArray());
        }
#endif
    }

    private static IEnumerable<byte[]> Build110Merge(TrueTypeFont regular, PdfImage logo)
    {
        for (int i = 0; i < 3; i++)
        {
            var doc = new PdfDocument();
            doc.Info.CreationDate = Date;
            PdfCanvas c = doc.AddPage(PageSize.A5).Canvas;
            c.Text(doc.AddFont(regular), 12, 40, 40, $"Part {i}");
            c.Image(logo, 40, 60, 100, 30);
            yield return doc.ToArray();
        }
    }
}
