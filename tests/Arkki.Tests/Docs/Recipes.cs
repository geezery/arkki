using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The wiki's examples, compiled and run. Each <c>#region</c> is shown on a wiki page exactly as written here
/// (<see cref="DocSnippets"/>); what a region uses but does not make, such as <c>doc</c> and <c>body</c>, the page
/// introduces in its text. The checks after a region make sure the example does what the page says.
/// </summary>
internal static partial class Recipes
{
    public static void RunAll()
    {
        TablesBasics();
        TablesCarried();
        TablesAutoColumns();
        TablesDecimal();
        TablesGroups();
        TablesStripes();
        ImagesFit();
        RunImageRecipes();
        LayoutDiagnose();
        RunDiagnosticsRecipes();
        FontsCoverage();
        LayoutNumbers();
        FormsInLayout();
        FormsFieldFont();
        TemplatesTheme();
        TemplatesJsonData();
        TemplatesNumbers();
        TemplatesFields();
        TemplatesParts();
        TemplatesGroups();
        RunAccessibilityRecipes();
        RunCookbook();
        RunReadingRecipes();
        RunSigningRecipes();
        RunRedactionRecipes();
        RunInvoicingRecipes();
        RunRightToLeftRecipes();
        RunPictureRecipes();
    }

    // The reader's, the signatures' and redaction's recipes live in Recipes.Reading.cs, Recipes.Signing.cs and Recipes.Redaction.cs.
    static partial void RunReadingRecipes();
    static partial void RunSigningRecipes();
    static partial void RunRedactionRecipes();

    // What the examples take as given: a document, a font family of a regular and a bold face, and a body style.
    private static (PdfDocument Doc, FontFamily Fonts, TextStyle Body) Given()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        var fonts = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        return (doc, fonts, new TextStyle(fonts, 10));
    }

    private static void TablesBasics()
    {
        var (doc, _, body) = Given();
        var bold = body with { Bold = true };
        #region tables-basics
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
            .SetHeader(bold, "Item", "Amount");          // repeated on every page
        table.HeaderRule = Color.Black;
        table.RowRule = Color.Gray(0.85);
        table.AddRow(body, "Machining", "258,00");       // text cells, aligned as their columns say
        table.AddRow(new TextBlock("Delivered to site", body).SpanColumns(2));
        #endregion
        new FlowDocument { Content = table }.RenderTo(doc);
        Check("recipe tables-basics renders", PdfReader.Open(doc.ToArray()).ExtractText(0).Contains("Delivered to site"));
    }

    private static void TablesCarried()
    {
        var (doc, _, body) = Given();
        var bold = body with { Bold = true };
        decimal[] amounts = [.. Enumerable.Range(1, 120).Select(i => i * 1.25m)];
        var statement = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]).SetHeader(bold, "Entry", "Amount");
        foreach (decimal a in amounts) statement.AddRow(body, "Payment", a.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        string Sum(int rows) => amounts.Take(rows).Sum().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        #region tables-carried
        statement.Footer = part => part.IsLast
            ? [new TextBlock("Total", bold), new TextBlock(Sum(part.RowsThrough), bold, HAlign.Right)]
            : [new TextBlock("Carried forward", body), new TextBlock(Sum(part.RowsThrough), body, HAlign.Right)];
        statement.Opening = part => part.IsFirst
            ? null
            : [new TextBlock("Brought forward", body), new TextBlock(Sum(part.RowsBefore), body, HAlign.Right)];
        #endregion
        new FlowDocument { Content = statement }.RenderTo(doc);
        PdfReader r = PdfReader.Open(doc.ToArray());
        Check("recipe tables-carried carries a total forward", r.PageCount > 1 && r.ExtractText(1).Contains("Brought forward"));
    }

    private static void TablesAutoColumns()
    {
        var (doc, _, body) = Given();
        var bold = body with { Bold = true };
        #region tables-auto-columns
        // The code column is as wide as its longest code, the amount column as wide as its widest amount,
        // and the description takes the rest, but never less than 40 mm.
        var table = new Table([
                new TableColumn(Len.Auto()),
                new TableColumn(Len.Star() with { Min = Unit.Mm(40) }),
                new TableColumn(Len.Auto(min: Unit.Mm(20)), HAlign.Right)])
            .SetHeader(bold, "Code", "Description", "Amount");
        table.AddRow(body, "A-1", "Hex bolts M8 × 40, zinc plated", "12,40");
        table.AddRow(body, "WX-20410", "Washers", "1 250,00");
        #endregion
        new FlowDocument { Content = table }.RenderTo(doc);
        Check("recipe tables-auto-columns renders", PdfReader.Open(doc.ToArray()).ExtractText(0).Contains("WX-20410"));
    }

    private static void TablesDecimal()
    {
        var (doc, _, body) = Given();
        #region tables-decimal
        var amounts = new Table([
            new TableColumn(Len.Star()),
            new TableColumn(Len.Mm(35), HAlign.Right) { DecimalSeparator = ',' }]);
        amounts.AddRow(body, "Hourly work", "1 280,5");
        amounts.AddRow(body, "Travel", "45");
        amounts.AddRow(body, "Materials", "312,125");
        // The commas stand one above the other; "45" ends where they are.
        #endregion
        new FlowDocument { Content = amounts }.RenderTo(doc);
        Check("recipe tables-decimal renders", PdfReader.Open(doc.ToArray()).ExtractText(0).Contains("312,125"));
    }

    private static void TablesGroups()
    {
        var (doc, _, body) = Given();
        var bold = body with { Bold = true };
        var customers = new[] { ("Konepaja Oy", new[] { ("Machining", "258,00"), ("Welding", "120,00") }, "378,00") };
        #region tables-groups
        var report = new Table([
                new TableColumn(Len.Star()),
                new TableColumn(Len.Mm(30), HAlign.Right) { DecimalSeparator = ',' }])
            .SetHeader(bold, "Item", "Amount");
        foreach (var (customer, lines, subtotal) in customers)
        {
            // The header stays with the group's first line and is repeated, as "(continued)", on later pages.
            report.AddGroup(bold, customer, $"{customer} (continued)",
                new RowStyle(Background: Color.Gray(0.93)));
            foreach (var (item, amount) in lines) report.AddRow(body, item, amount);
            // The subtotal stays on the page of the group's last line.
            report.EndGroup(new RowStyle(RuleAbove: Color.Black),
                new TextBlock("Subtotal", bold), new TextBlock(subtotal, bold));
        }
        #endregion
        new FlowDocument { Content = report }.RenderTo(doc);
        string text = PdfReader.Open(doc.ToArray()).ExtractText(0);
        Check("recipe tables-groups renders", text.Contains("Konepaja Oy") && text.Contains("Subtotal"), text);
    }

    private static void TablesStripes()
    {
        var (doc, _, body) = Given();
        #region tables-stripes
        // Every second line on a light grey, counted by the line's place in the table, so the
        // colours do not jump where a page breaks; each group starts again with the first colour.
        var lines = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
        {
            Stripes = new RowStripes(First: null, Second: Color.Gray(0.94)),
        };
        for (int i = 1; i <= 40; i++) lines.AddRow(body, $"Line {i}", $"{i},00");
        #endregion
        new FlowDocument { Content = lines }.RenderTo(doc);
        Check("recipe tables-stripes renders", PdfReader.Open(doc.ToArray()).ExtractText(0).Contains("Line 40"));
    }

    private static void ImagesFit()
    {
        var (doc, _, _) = Given();
        PdfImage photo = PdfImage.Load(File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", "orientation-1.jpg")));
        #region images-fit
        // A passport-style portrait: the frame is filled exactly, the photo centred and cut to it.
        var portrait = new ImageBox(photo, Unit.Mm(30), Unit.Mm(40)) { Fit = ImageFit.Cover };

        // A product shot without its white margins: a tenth off each side, then fitted whole.
        var product = new ImageBox(photo, Unit.Mm(60), Unit.Mm(60), HAlign.Center)
        {
            Crop = new ImageCrop(0.1, 0.1, 0.1, 0.1),
        };
        #endregion
        new FlowDocument { Content = new Column(portrait, product) }.RenderTo(doc);
        Check("recipe images-fit renders", doc.ToArray().Length > 0);
    }

    private static void LayoutDiagnose()
    {
        var (_, _, body) = Given();
        var content = new Column(Enumerable.Range(0, 80).Select(i => (Element)new TextBlock($"Line {i}", body)));
        var flow = new FlowDocument { Content = content };
        #region layout-diagnose
        LayoutReport report = flow.Diagnose();
        Console.WriteLine(report);   // every page: the room, what was used, and why it ended

        foreach (PageReport page in report.Pages)
            if (page.Free > 200)
                Console.WriteLine($"Page {page.PageNumber} is less than full: {page.Break.FirstOrDefault()}");
        #endregion
        Check("recipe layout-diagnose reports pages", report.PageCount == flow.Measure().PageCount);
    }

    private static void FontsCoverage()
    {
        var (doc, fonts, _) = Given();
        TrueTypeFont regular = TestData.Regular;
        string customerName = "Ağaoğlu Şükrü";
        #region fonts-coverage
        // Before: does the font have every letter of a name that came from outside?
        IReadOnlyList<System.Text.Rune> missing = regular.MissingCharacters(customerName);
        if (missing.Count > 0) Console.WriteLine($"Not in the font: {string.Join(" ", missing)}");

        // With fallbacks: which letters another family draws, and which none does.
        FontCoverage coverage = fonts.Coverage(customerName, bold: true);
        foreach (var (character, font) in coverage.FromFallbacks)
            Console.WriteLine($"{character} from {font.Face.PostScriptName}");

        // After: what each font of the document drew, and what it lacked.
        foreach (PdfFontUsage usage in doc.FontUsage) Console.WriteLine(usage);
        #endregion
        Check("recipe fonts-coverage: Liberation Sans has Turkish letters", missing.Count == 0 && coverage.IsComplete);
    }

    private static void LayoutNumbers()
    {
        var (doc, _, body) = Given();
        #region layout-numbers
        NumberStyle fi = NumberStyle.Finnish;
        string total = fi.Money(1234.5m);             // 1 234,50 €
        string quantity = fi.Number(2.500m, 0, 3);    // 2,5: from none to three decimals
        string vat = fi.Percent(25.5m);               // 25,5 %

        string inPounds = NumberStyle.English.Money(1234.5m, "£");              // £1,234.50
        NumberStyle swiss = NumberStyle.English with { GroupSeparator = "’", Currency = "CHF" };

        var prices = new Table([new TableColumn(Len.Star()),
            new TableColumn(Len.Auto(), HAlign.Right) { DecimalSeparator = fi.DecimalSeparator }]);
        prices.AddRow(body, "Machining", fi.Number(258));
        #endregion
        prices.AddRow(body, total, quantity).AddRow(body, vat, inPounds);
        new FlowDocument { Content = prices }.RenderTo(doc);
        Equal("recipe layout-numbers", "CHF 1’234.50", swiss.Money(1234.5m).Replace('\u00A0', ' '));
        Check("recipe layout-numbers: what its comments say", PdfReader.Open(doc.ToArray()).ExtractText(0).Replace('\u00A0', ' ') is var text && text.Contains("1 234,50 €") && text.Contains("25,5 %") && text.Contains("£1,234.50"));
    }

    private static void FormsInLayout()
    {
        var (doc, _, body) = Given();
        #region forms-layout
        TextStyle small = body with { Size = 8, Bold = true };
        var form = new Column(
            new TextField("customer.name") { Label = new TextBlock("Name", small) },
            new ComboBoxField("country", ["Finland", "Sweden"]) { Label = new TextBlock("Country", small) },
            new TextField("notes") { Label = new TextBlock("Notes", small), Lines = 4, MaxLength = 400 },
            // The buttons of a group share one description: what is asked, not what each button says.
            new RadioButtonField("plan", "basic") { Label = new TextBlock("Basic", body), Description = "Plan" },
            new RadioButtonField("plan", "pro") { Label = new TextBlock("Pro", body) },
            new CheckBoxField("terms") { Label = new TextBlock("I accept the terms of delivery", body) },
            new SignatureField("buyer") { Label = new TextBlock("Signature", small) })
        { Spacing = 8 };
        new FlowDocument { Content = form }.RenderTo(doc);
        #endregion
        Equal("recipe forms-layout makes the fields", 6, PdfReader.Open(doc.ToArray()).GetFormFields().Count);
    }

    private static void FormsFieldFont()
    {
        var (doc, _, _) = Given();
        TrueTypeFont regular = TestData.Regular;
        #region forms-field-font
        doc.Form.FieldFont = regular;   // a TrueTypeFont; Helvetica when it is not set
        PdfPage page = doc.AddPage();
        page.AddTextField("signer", 72, 100, 240, 20, "Łukasz Żółkiewski");
        #endregion
        byte[] contract = doc.ToArray();
        #region forms-fill-field-font
        byte[] filled = PdfForm.Fill(contract, form =>
        {
            form.FieldFont = regular;
            form.SetValue("signer", "Šárka Dvořáková");
        });
        #endregion
        #region forms-pdfa
        var archive = new PdfDocument { PdfA = PdfAProfile.A2b, Form = { FieldFont = regular } };
        archive.AddPage().AddTextField("signer", 72, 100, 240, 20);
        byte[] archived = archive.ToArray();

        byte[] stillPdfA = PdfForm.Fill(archived, form =>
        {
            form.FieldFont = regular;   // without it: InvalidOperationException, which says why
            form.SetValue("signer", "Šárka Dvořáková");
        });
        #endregion
        Check("recipe forms-pdfa fills", stillPdfA.Length > archived.Length);
        Equal("recipe forms-fill-field-font fills", "Šárka Dvořáková", PdfReader.Open(filled).GetFormFields()[0].Value);
    }

    private static void TemplatesTheme()
    {
        var (_, fonts, _) = Given();
        #region templates-theme
        var theme = new TemplateTheme()
            .SetColor("primary", new Color(0.10, 0.25, 0.43))
            .SetColor("muted", Color.Gray(0.45))
            .SetSize("heading", 18)
            .SetSize("gap", Unit.Mm(4));
        var resources = new TemplateResources { Theme = theme }.AddFont("sans", fonts);
        #endregion
        string json = """
            { "version": 1, "styles": { "h1": { "font": "sans", "size": "@heading", "ink": "@primary", "bold": true } },
              "content": { "type": "column", "spacing": "@gap", "children": [ { "type": "text", "text": "Invoice", "style": "h1" },
                { "type": "rule", "color": "@muted" } ] } }
            """;
        FlowDocument flow = DocumentTemplate.Parse(json).Bind(resources, new TemplateData());
        Equal("recipe templates-theme applies the size", 18.0, ((TextBlock)((Column)flow.Content).Children[0]).Style.Size);
    }

    private static void TemplatesJsonData()
    {
        #region templates-json-data
        TemplateData data = TemplateData.Parse("""
            {
              "number": "1187",
              "customer": { "name": "Maija", "city": "Turku" },
              "paid": false,
              "lines": [ { "name": "Machining", "amount": 258.00 }, { "name": "Freight", "amount": 12.00 } ]
            }
            """);
        data.Set("today", "23.12.2026");                               // code can add to it
        #endregion
        Check("recipe templates-json-data", data.TryGet("customer.city", out object city) && city is "Turku" && data.TryGet("lines", out object lines) && lines is TemplateData[] { Length: 2 }
            && data.TryGet("today", out _));
    }

    private static void TemplatesNumbers()
    {
        var (_, fonts, _) = Given();
        var resources = new TemplateResources().AddFont("sans", fonts);
        #region templates-numbers
        DocumentTemplate template = DocumentTemplate.Parse("""
            {
              "version": 1,
              "numbers": "fi",
              "styles": { "body": { "font": "sans", "size": 10 } },
              "content": { "type": "text", "style": "body",
                "text": "{{total:money}}, VAT {{vat:percent}}, {{quantity:number 0-3}} h" }
            }
            """);
        var data = new TemplateData().Set("total", 1234.5m).Set("vat", 25.5m).Set("quantity", 1.50m);
        FlowDocument bound = template.Bind(resources, data);     // 1 234,50 €, VAT 25,5 %, 1,5 h
        #endregion
        Equal("recipe templates-numbers", "1\u00A0234,50\u00A0€, VAT 25,5\u00A0%, 1,5 h", ((TextBlock)bound.Content!).Text);
    }

    private static void TemplatesFields()
    {
        var (doc, fonts, _) = Given();
        var resources = new TemplateResources().AddFont("sans", fonts);
        #region templates-fields
        DocumentTemplate template = DocumentTemplate.Parse("""
            {
              "version": 1,
              "styles": { "body": { "font": "sans", "size": 10 } },
              "content": { "type": "column", "spacing": 8, "children": [
                { "type": "textField", "name": "email", "value": "{{email}}",
                  "label": "Email", "labelStyle": "body" },
                { "repeat": "jobs", "item": { "type": "checkBox", "name": "job.{{id}}",
                  "label": "{{name}}", "labelStyle": "body" } },
                { "type": "signatureField", "name": "customer",
                  "label": "Signature", "labelStyle": "body" } ] }
            }
            """);
        TemplateData data = TemplateData.Parse("""
            { "email": "maija@example.com",
              "jobs": [ { "id": "brakes", "name": "New brakes" }, { "id": "oil", "name": "Oil change" } ] }
            """);
        template.Bind(resources, data).RenderTo(doc);     // email, job.brakes, job.oil and customer
        #endregion
        Equal("recipe templates-fields", "email,job.brakes,job.oil,customer", string.Join(",", doc.Form.Fields.Select(f => f.Name)));
    }

    private static void TemplatesParts()
    {
        var (_, fonts, _) = Given();
        #region templates-parts
        // Kept once by the application, used by every template that names it.
        var resources = new TemplateResources()
            .AddFont("sans", fonts)
            .AddPart("address", """
                { "type": "column", "children": [
                    { "type": "text", "text": "{{name}}",
                      "style": { "font": "sans", "size": 10, "bold": true } },
                    { "type": "text", "text": "{{street}}\n{{city}}",
                      "style": { "font": "sans", "size": 10 } } ] }
                """);
        #endregion
        string json = """
            { "version": 1, "content": { "type": "row", "spacing": 20, "cells": [
                { "width": "*", "content": { "type": "part", "name": "address", "with": { "name": "{{sellerName}}", "street": "{{sellerStreet}}", "city": "{{sellerCity}}" } } },
                { "width": "*", "content": { "type": "part", "name": "address", "with": { "name": "{{buyerName}}", "street": "{{buyerStreet}}", "city": "{{buyerCity}}" } } } ] } }
            """;
        var data = new TemplateData().Set("sellerName", "Arkki Oy").Set("sellerStreet", "Satamakatu 1").Set("sellerCity", "00160 Helsinki")
            .Set("buyerName", "Konepaja Oy").Set("buyerStreet", "Teollisuustie 1").Set("buyerCity", "33100 Tampere");
        DocumentTemplate template = DocumentTemplate.Parse(json);
        template.Validate(resources);
        FlowDocument flow = template.Bind(resources, data);
        Check("recipe templates-parts binds", flow.Content is Row);
    }

    private static void TemplatesGroups()
    {
        var (_, fonts, _) = Given();
        var resources = new TemplateResources().AddFont("sans", fonts).AddStyle("body", new TextStyle(fonts, 10)).AddStyle("bold", new TextStyle(fonts, 10, Bold: true));
        #region templates-groups
        const string json = """
            { "version": 1,
              "content": { "type": "table", "textStyle": "body",
                "columns": [ { "width": "auto" }, { "width": "*" },
                             { "width": "30mm", "align": "right", "decimal": "," } ],
                "header": { "textStyle": "bold", "cells": [ "Code", "Item", "Amount" ] },
                "rows": [
                  { "repeat": "customers", "item": { "group": {
                      "header": { "textStyle": "bold", "cells": [ "{{name}}" ] },
                      "continued": { "textStyle": "bold", "cells": [ "{{name}} (continued)" ] },
                      "rows": [ { "repeat": "lines",
                                  "item": { "cells": [ "{{code}}", "{{item}}", "{{amount}}" ] } } ],
                      "footer": { "style": { "ruleAbove": "#000000" },
                                  "cells": [ "", "Subtotal", "{{subtotal}}" ] } } } } ] } }
            """;
        #endregion
        var data = new TemplateData().Set("customers", [new TemplateData().Set("name", "Konepaja Oy").Set("subtotal", "378,00")
            .Set("lines", [new TemplateData().Set("code", "M-1").Set("item", "Machining").Set("amount", "258,00")])]);
        var table = (Table)DocumentTemplate.Parse(json).Bind(resources, data).Content;
        Equal("recipe templates-groups binds a header, a line and a subtotal", 3, table.RowCount);
    }
}
