using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The recipes of docs/wiki/Cookbook.md: whole documents, each made the way a real application would.
internal static partial class Recipes
{
    public static void RunCookbook()
    {
        CookInvoice();
        CookWindowLetter();
        CookLabels();
        CookCertificate();
        CookSections();
        CookFillableForm();
        CookWatermark();
        CookBookmarks();
        CookParallelBatch();
        CookEncrypted();
        CookTenantTemplates();
        CookFitsOnePage();
    }

    private sealed record Line(string Code, string Item, decimal Quantity, decimal Price)
    {
        public decimal Amount => Quantity * Price;
    }

    private static string Money(decimal value) => value.ToString("#,##0.00", Fi);

    private static readonly NumberFormatInfo Fi = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "\u00A0" };

    private static void CookInvoice()
    {
        TrueTypeFont regular = TestData.Regular, boldFace = TestData.Bold;
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        Line[] lines = [.. Enumerable.Range(1, 60).Select(i => new Line($"P-{i:000}", $"Service item {i}", i % 3 + 1, 12.5m * i))];
        #region cook-invoice
        var doc = new PdfDocument();
        doc.Info.Title = "Invoice 1187";
        var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(boldFace));
        var body = new TextStyle(fonts, 9);
        var bold = body with { Bold = true };

        // The lines: automatic code column, amounts lined up on the comma, a total carried over page breaks.
        var table = new Table([
                new TableColumn(Len.Auto()),
                new TableColumn(Len.Star()),
                new TableColumn(Len.Auto(min: Unit.Mm(12)), HAlign.Right),
                new TableColumn(Len.Mm(28), HAlign.Right) { DecimalSeparator = ',' }])
            { HeaderRule = Color.Black, RowRule = Color.Gray(0.85) }
            .SetHeader(bold, "Code", "Item", "Qty", "Amount");
        foreach (Line l in lines)
            table.AddRow(body, l.Code, l.Item,
                l.Quantity.ToString(CultureInfo.InvariantCulture), Money(l.Amount));
        string Total(int rows) => Money(lines.Take(rows).Sum(l => l.Amount));
        table.Footer = part => part.IsLast
            ? [new TextBlock("Total", bold).SpanColumns(3), new TextBlock(Total(part.RowsThrough), bold)]
            : [new TextBlock("Carried forward", body).SpanColumns(3),
               new TextBlock(Total(part.RowsThrough), body)];
        table.FooterStyle = new RowStyle(RuleAbove: Color.Black);

        var flow = new FlowDocument
        {
            Header = page => page.PageNumber == 1
                ? new Row { Spacing = 12 }
                    .Add(Len.Star(), new TextBlock("INVOICE 1187", body with { Size = 16, Bold = true }))
                    .Add(Len.Auto(), new ImageBox(logo, Unit.Mm(40), Unit.Mm(14), HAlign.Right))
                : new TextBlock($"Invoice 1187, page {page.PageNumber} of {page.PageCount}", body, HAlign.Right),
            Footer = page => new TextBlock("Arkki Oy · Satamakatu 1, 00160 Helsinki · Business ID 1234567-8",
                body, HAlign.Center),
            Content = new Column(
                new TextBlock("Konepaja Oy\nTeollisuustie 1\n33100 Tampere", body) { SpaceAfter = 12 },
                table) { Spacing = 6 },
            // Keep the bottom 95 mm of the last page for the payment slip, drawn on the canvas.
            LastPageReserve = Unit.Mm(95),
            LastPageOverlay = (canvas, page) =>
            {
                double bottom = PageSize.A4.Height;
                canvas.SetDash(3, 2);
                canvas.Line(0, bottom - Unit.Mm(95), PageSize.A4.Width, bottom - Unit.Mm(95));
                canvas.SetDash();
                canvas.Text(fonts.Bold, 9, Unit.Mm(20), bottom - Unit.Mm(85),
                    $"Due 7.1.2027 · EUR {Total(lines.Length)}");
                canvas.Barcode(new Code128().Encode("RF18539007547034"),
                    Unit.Mm(20), bottom - Unit.Mm(30), Unit.Mm(105), Unit.Mm(12));
            },
        };
        flow.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        #endregion
        PdfReader r = PdfReader.Open(pdf);
        Check("cook-invoice: several pages, a carried total and the grand total on the last",
            r.PageCount > 1 && r.ExtractText(0).Contains("Carried forward") && r.ExtractText(r.PageCount - 1).Contains("Due 7.1.2027"));
    }

    private static void CookWindowLetter()
    {
        var (doc, fonts, body) = Given();
        #region cook-window-letter
        // A C5/DL window envelope shows the address 20 mm from the left and 45 mm from the top of the
        // page, so the address is drawn there exactly, and the letter flows below it.
        var letter = new FlowDocument
        {
            Margins = Margins.Mm(25, 20, 20, 20),
            // The first page's text starts at 100 mm, below the window: the margin's 20 mm, 76 mm of
            // space and the header gap's 4 mm. Later pages use the whole page.
            Header = page => page.IsFirst ? new Spacer(Unit.Mm(76)) : null,
            PageOverlay = (canvas, page) =>
            {
                if (!page.IsFirst) return;
                string[] address = ["Maija Meikäläinen", "Kauppatie 2 A 5", "00100 HELSINKI"];
                for (int i = 0; i < address.Length; i++)
                    canvas.Text(fonts.Regular, 10, Unit.Mm(20), Unit.Mm(50 + 5 * i), address[i], TextAnchor.Top);
            },
            Content = new Column(
                new TextBlock("Dear Maija,", body) { SpaceAfter = 8 },
                new TextBlock("Thank you for your order. Your parts are on their way.", body, HAlign.Justify)),
        };
        letter.RenderTo(doc);
        #endregion
        PdfReader r = PdfReader.Open(doc.ToArray());
        Equal("cook-window-letter: the address and the letter are on one page", 1, r.PageCount);
        double Top(string text) => r.SearchText(text).Single().Boxes[0].Y;
        Check("cook-window-letter: the letter starts at 100 mm, below the address",
            Top("00100 HELSINKI") < Unit.Mm(66) && Math.Abs(Top("Dear Maija") - Unit.Mm(100)) < 6, $"{Top("Dear Maija")}");
    }

    private static void CookLabels()
    {
        var (doc, fonts, _) = Given();
        string[] parcels = [.. Enumerable.Range(1, 30).Select(i => $"JJFI{6000000 + i:0000000}")];
        #region cook-labels
        // 3 × 8 labels of 70 × 37 mm on an A4 sheet; a page per 24 parcels.
        const int Across = 3, Down = 8;
        double w = Unit.Mm(70), h = Unit.Mm(37);
        for (int i = 0; i < parcels.Length; i++)
        {
            if (i % (Across * Down) == 0) doc.AddPage(PageSize.A4);
            PdfCanvas c = doc.Pages[^1].Canvas;
            double x = i % Across * w, y = i / Across % Down * h;
            c.Text(fonts.Bold, 9, x + Unit.Mm(5), y + Unit.Mm(4), parcels[i], TextAnchor.Top);
            c.Barcode(new Code128().Encode(parcels[i]),
                x + Unit.Mm(5), y + Unit.Mm(10), w - Unit.Mm(10), Unit.Mm(14));
            c.Text(fonts.Regular, 7, x + Unit.Mm(5), y + Unit.Mm(27),
                "Arkki Oy, Satamakatu 1, Helsinki", TextAnchor.Top);
        }
        #endregion
        Equal("cook-labels: 30 labels take two sheets", 2, doc.Pages.Count);
    }

    private static void CookCertificate()
    {
        var (doc, fonts, body) = Given();
        byte[] backgroundPdf = MakeBackground();
        #region cook-certificate
        // A landscape certificate on a vector background kept as a PDF page, with everything centred.
        PdfGraphic frame = PdfGraphic.Load(backgroundPdf);
        var (width, height) = PageSize.Landscape(PageSize.A4);
        new FlowDocument
        {
            PageWidth = width, PageHeight = height,
            Margins = Margins.Mm(30, 45, 30, 30),
            PageBackground = (canvas, page) => canvas.Graphic(frame, 0, 0, width, height),
            Content = new Column(
                new TextBlock("Certificate of Completion", body with { Size = 28, Bold = true }, HAlign.Center),
                new TextBlock("awarded to", body with { Size = 12 }, HAlign.Center),
                new TextBlock("Maija Meikäläinen", body with { Size = 22, Italic = true }, HAlign.Center),
                new TextBlock("for completing PDF Production in .NET, 21 December 2026",
                    body with { Size = 12 }, HAlign.Center)) { Spacing = 14 },
        }.RenderTo(doc);
        #endregion
        Check("cook-certificate: one landscape page", doc.Pages.Count == 1 && doc.Pages[0].Width > doc.Pages[0].Height);
    }

    private static byte[] MakeBackground()
    {
        var d = new PdfDocument();
        var (w, h) = PageSize.Landscape(PageSize.A4);
        PdfCanvas c = d.AddPage(w, h).Canvas;
        c.SetStrokeColor(new Color(0.6, 0.5, 0.2));
        c.SetLineWidth(6);
        c.StrokeRoundedRect(20, 20, w - 40, h - 40, 12);
        return d.ToArray();
    }

    private static void CookSections()
    {
        var (doc, _, body) = Given();
        var wide = new Table([.. Enumerable.Range(0, 10).Select(_ => new TableColumn(Len.Star()))]);
        wide.AddRow(body, [.. Enumerable.Range(0, 10).Select(i => $"Q{i}")]);
        #region cook-sections
        // A portrait report and a landscape appendix, numbered as one document.
        TextBlock Numbered(PageContext p) => new($"{p.PageNumber} / {p.PageCount}", body, HAlign.Right);
        var report = new FlowDocument { Footer = Numbered, Content = new TextBlock("Annual report …", body) };
        var (w, h) = PageSize.Landscape(PageSize.A4);
        var appendix = new FlowDocument { PageWidth = w, PageHeight = h, Footer = Numbered, Content = wide };
        FlowDocument.RenderAll(doc, report, appendix);
        #endregion
        Check("cook-sections: a portrait and a landscape page", doc.Pages.Count == 2 && doc.Pages[1].Width > doc.Pages[1].Height);
    }

    private static void CookFillableForm()
    {
        var (doc, fonts, _) = Given();
        TrueTypeFont regular = TestData.Regular;
        #region cook-fillable-form
        // A form people fill in a viewer: labels drawn with the canvas, fields beside them, any language.
        doc.Form.FieldFont = regular;
        PdfPage page = doc.AddPage();
        PdfCanvas c = page.Canvas;
        string[] labels = ["Name", "Street address", "Postcode and city", "Email"];
        for (int i = 0; i < labels.Length; i++)
        {
            double y = Unit.Mm(30 + 12 * i);
            c.Text(fonts.Regular, 10, Unit.Mm(20), y + 13, labels[i]);
            string name = labels[i].ToLowerInvariant().Replace(' ', '-');
            page.AddTextField($"applicant.{name}", Unit.Mm(60), y, Unit.Mm(110), 18);
        }
        page.AddCheckBox("consent", Unit.Mm(20), Unit.Mm(85), 12);
        c.Text(fonts.Regular, 10, Unit.Mm(20) + 18, Unit.Mm(85) + 10, "I agree to the terms");
        page.AddComboBox("language", Unit.Mm(60), Unit.Mm(95), Unit.Mm(50), 18,
            ["suomi", "svenska", "English", "sámegiella"], "suomi");
        #endregion
        Equal("cook-fillable-form: six fields", 6, PdfReader.Open(doc.ToArray()).GetFormFields().Count);
    }

    private static void CookWatermark()
    {
        var (doc, fonts, body) = Given();
        #region cook-watermark
        // "DRAFT" across every page, over the content, at 15 % opacity.
        new FlowDocument
        {
            Content = new TextBlock(
                string.Join("\n\n", Enumerable.Repeat("A paragraph of the draft contract.", 60)), body),
            PageOverlay = (canvas, page) =>
            {
                canvas.Save();
                canvas.SetOpacity(0.15);
                canvas.SetFillColor(new Color(0.8, 0, 0));
                canvas.TextRotated(fonts.Bold, 110, Unit.Mm(40), Unit.Mm(220), 45, "DRAFT");
                canvas.Restore();
            },
        }.RenderTo(doc);
        #endregion
        Check("cook-watermark: every page has it", Enumerable.Range(0, PdfReader.Open(doc.ToArray()).PageCount).All(p => PdfReader.Open(doc.ToArray()).ExtractText(p).Contains("DRAFT")));
    }

    private static void CookBookmarks()
    {
        var (doc, _, body) = Given();
        #region cook-bookmarks
        // One section per chapter: a page break between them, and a bookmark to each chapter's first page.
        // A document with bookmarks opens with the bookmark panel showing.
        string[] chapters = ["Scope", "Delivery", "Payment", "Warranty"];
        var content = new Column();
        foreach (string chapter in chapters)
        {
            if (content.Children.Count > 0) content.Add(new PageBreak());
            content.Add(new TextBlock(chapter, body with { Size = 16, Bold = true }) { SpaceAfter = 8 });
            content.Add(new TextBlock($"The terms of {chapter.ToLowerInvariant()} …", body));
        }
        int firstPage = doc.Pages.Count;
        new FlowDocument { Content = content }.RenderTo(doc);
        for (int i = 0; i < chapters.Length; i++) doc.Outline.Add(chapters[i], doc.Pages[firstPage + i]);
        #endregion
        Equal("cook-bookmarks: four bookmarks", 4, PdfReader.Open(doc.ToArray()).GetBookmarks().Count);
    }

    private static void CookParallelBatch()
    {
        TrueTypeFont regular = TestData.Regular, boldFace = TestData.Bold;
        string[] customers = [.. Enumerable.Range(1, 16).Select(i => $"Customer {i}")];
        #region cook-parallel-batch
        // Fonts and images are parsed once and shared; each document is built on its own thread.
        var files = new byte[customers.Length][];
        Parallel.For(0, customers.Length, i =>
        {
            var doc = new PdfDocument();
            var body = new TextStyle(new FontFamily(doc.AddFont(regular), doc.AddFont(boldFace)), 10);
            new FlowDocument { Content = new TextBlock($"Statement for {customers[i]}", body) }.RenderTo(doc);
            files[i] = doc.ToArray();
        });
        byte[] all = PdfDocument.Merge(files).ToArray();   // one file to print, identical objects stored once
        #endregion
        Equal("cook-parallel-batch: one page per customer", 16, PdfReader.Open(all).PageCount);
    }

    private static void CookEncrypted()
    {
        var (doc, _, body) = Given();
        new FlowDocument { Content = new TextBlock("Salary statement", body) }.RenderTo(doc);
        #region cook-encrypted
        // AES-256: the reader needs "4711" to open it, may print, and may not copy or change it.
        doc.Encryption = new PdfEncryption("4711", ownerPassword: "a long owner secret",
            PdfPermissions.Print | PdfPermissions.PrintHighQuality);
        byte[] pdf = doc.ToArray();
        #endregion
        Throws<PdfPasswordException>("cook-encrypted: a wrong password is refused", () => PdfReader.Open(pdf, "wrong"));
        Check("cook-encrypted: opens with the password", PdfReader.Open(pdf, "4711").ExtractText(0).Contains("Salary"));
    }

    private static void CookTenantTemplates()
    {
        TrueTypeFont regular = TestData.Regular, boldFace = TestData.Bold;
        var tenants = new[] { ("Arkki Oy", new Color(0.10, 0.25, 0.43)), ("Konepaja Oy", new Color(0.55, 0.1, 0.1)) };
        string json = """
            { "version": 1,
              "styles": { "h1": { "font": "sans", "size": "@title", "ink": "@brand", "bold": true }, "body": { "font": "sans", "size": 10 } },
              "header": { "type": "part", "name": "letterhead" },
              "content": { "type": "column", "spacing": 6, "children": [
                { "type": "text", "text": "Order confirmation {{number}}", "style": "h1" },
                { "type": "text", "text": "Thank you, {{customer}}.", "style": "body" } ] } }
            """;
        #region cook-tenant-templates
        // One template for every tenant: each brings its colours, its letterhead and its fonts.
        DocumentTemplate template = DocumentTemplate.Parse(json);
        foreach (var (company, brand) in tenants)
        {
            var doc = new PdfDocument();
            var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(boldFace));
            var theme = new TemplateTheme().SetColor("brand", brand).SetSize("title", 16);
            var resources = new TemplateResources { Theme = theme }
                .AddFont("sans", fonts)
                .AddPart("letterhead", $$"""
                    { "type": "text", "text": "{{company}}", "align": "right",
                      "style": { "font": "sans", "size": 8, "ink": "@brand" } }
                    """);
            template.Validate(resources);
            var data = new TemplateData().Set("number", "1187").Set("customer", "Maija");
            template.Bind(resources, data).RenderTo(doc);
            File.WriteAllBytes(Path.Combine(Path.GetTempPath(), $"{company}.pdf"), doc.ToArray());
        }
        #endregion
        foreach (var (company, _) in tenants)
        {
            string path = Path.Combine(Path.GetTempPath(), $"{company}.pdf");
            Check($"cook-tenant-templates: {company}'s letterhead", PdfReader.Open(File.ReadAllBytes(path)).ExtractText(0).Contains(company));
            File.Delete(path);
        }
    }

    private static void CookFitsOnePage()
    {
        var (doc, _, body) = Given();
        Element Invoice(double size) => new Column(Enumerable.Range(0, 50).Select(i => (Element)new TextBlock($"Line {i}", body with { Size = size })));
        #region cook-fits-one-page
        // Try the usual size, then smaller type, until the document fits on one page.
        FlowDocument? chosen = null;
        foreach (double size in new[] { 10.0, 9, 8, 7 })
        {
            var flow = new FlowDocument { Content = Invoice(size) };
            if (flow.Measure().PageCount == 1) { chosen = flow; break; }
        }
        (chosen ?? new FlowDocument { Content = Invoice(7) }).RenderTo(doc);
        #endregion
        Equal("cook-fits-one-page: one page", 1, doc.Pages.Count);
    }
}
