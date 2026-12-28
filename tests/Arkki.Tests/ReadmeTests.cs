using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The README's examples, compiled and run, so the README cannot drift from the API.</summary>
internal static class ReadmeTests
{
    public static void Run()
    {
        // Create a document
        var doc = new PdfDocument();
        doc.Info.Title = "Order 1187";
        var fonts = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        var body = new TextStyle(fonts, 10);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
            .SetHeader(body with { Bold = true }, "Item", "Amount");
        table.AddRow(body, "Machining", "258,00");
        new FlowDocument
        {
            PageWidth = PageSize.A4.Width, PageHeight = PageSize.A4.Height,
            Header = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body, HAlign.Right),
            Content = new Column(
                new TextBlock("Order 1187", body with { Size = 18, Bold = true }),
                new TextBlock("Long terms of delivery that wrap and are justified …", body, HAlign.Justify),
                new ListBlock(body, ListMarker.Number).Add("Check the parts").Add("Book the time"),
                table) { Spacing = 8 },
        }.RenderTo(doc);
        _ = new TextBlock([new("Due ", body), new("7.12.2026", body with { Bold = true })]);
        _ = body with { Underline = true };
        _ = new TextSpan("2", body with { Position = TextPosition.Superscript });
        _ = new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev") };
        _ = new TextBlock("Terms of delivery\t12", body) { TabStops = [new TabStop(double.MaxValue, TabAlign.Right, ".")], MinLinesAtBreak = 2 };
        _ = body with { Kerning = true, Ligatures = true };
        {
            static string Sum(int rows) => rows.ToString(System.Globalization.CultureInfo.InvariantCulture);
            table.Footer = part => part.IsLast ? null : [new TextBlock("Carried forward", body), new TextBlock(Sum(part.RowsThrough), body)];
            _ = new TextBlock("Total", body).SpanRows(2).SpanColumns(1);
            _ = new Table([new TableColumn(Len.Star())]) { VerticalAlign = VAlign.Middle };
            var report = new FlowDocument { Content = table };
            var appendix = new FlowDocument { PageWidth = PageSize.A4.Height, PageHeight = PageSize.A4.Width, Content = new TextBlock("Appendix", body) };
            FlowDocument.RenderAll(doc, report, appendix);
            FlowMeasure measure = report.Measure();
            Check("README: a measured flow reports its pages and the room left", measure.PageCount == 1 && measure.LastPageFree > 0);
            Check("README: a diagnosed flow reports its pages", report.Diagnose().ToString().StartsWith("Page 1:", StringComparison.Ordinal));

            // 1.2: columns, decimals, groups.
            _ = new TableColumn(Len.Auto());
            _ = Len.Star() with { Min = Unit.Mm(40) };
            _ = new TableColumn(Len.Mm(30), HAlign.Right) { DecimalSeparator = ',' };
            var bold = body with { Bold = true };
            var grouped = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]);
            grouped.AddGroup(bold, "Konepaja Oy", "Konepaja Oy (continued)");
            grouped.AddRow(body, "Machining", "258,00");
            grouped.EndGroup(bold, "Subtotal", "378,00");
            Equal("README: a group adds its header and subtotal", 3, grouped.RowCount);
            grouped.Stripes = new RowStripes(First: null, Second: Color.Gray(0.94));

            // 1.2: fonts and images.
            Check("README: coverage checks", TestData.Regular.MissingCharacters("Matti").Count == 0 && fonts.Coverage("Matti").IsComplete && doc.FontUsage.Count > 0);
            PdfImage photo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
            _ = new ImageBox(photo, 100, 100) { Fit = ImageFit.Cover };
            _ = new ImageBox(photo, 100, 100) { Crop = new ImageCrop(0.1, 0, 0.1, 0) };
            new PdfDocument().Form.FieldFont = TestData.Regular;
        }
        PdfFont symbols = doc.AddFont(TestData.Regular);
        _ = new FontFamily(fonts.Regular, fonts.Bold) { Fallbacks = [new FontFamily(symbols, symbols)] };
        doc.ThrowOnMissingGlyph = true;
        _ = PageSize.Landscape(PageSize.A4);
        _ = PageSize.Mm(100, 200);

        // Templates as data
        const string json = """
            {
              "version": 1,
              "styles": { "body": { "font": "sans", "size": 10 }, "bold": { "base": "body", "bold": true } },
              "footer": { "type": "text", "text": "Page {{page}} ({{pages}})", "style": "body", "align": "right" },
              "content": { "type": "column", "spacing": 8, "children": [
                { "type": "text", "text": "Order {{number}}", "style": "bold" },
                { "type": "text", "when": "reference", "text": "Your reference: {{reference}}", "style": "body" },
                { "type": "table", "textStyle": "body",
                  "columns": [ { "width": "*" }, { "width": "30mm", "align": "right" } ],
                  "header": { "textStyle": "bold", "cells": [ "Item", "Amount" ] },
                  "rows": [ { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{amount}}" ] } } ] }
              ] }
            }
            """;
        DocumentTemplate template = DocumentTemplate.Parse(json);
        var resources = new TemplateResources().AddFont("sans", fonts);
        var data = new TemplateData()
            .Set("number", "1187")
            .Set("reference", "")
            .Set("lines", [new TemplateData().Set("name", "Machining").Set("amount", "258,00")]);
        template.Bind(resources, data).RenderTo(doc);
        template.Validate(resources);
        string templateText = PdfReader.Open(doc.ToArray()).ExtractText(doc.Pages.Count - 1);
        Check("README template: placeholders, a repeated row and a page number", templateText.Contains("Order 1187") && templateText.Contains("Machining") && templateText.Contains("Page 1 (1)"), templateText);
        Check("README template: the element without its value is left out", !templateText.Contains("Your reference"));
        _ = DocumentTemplate.From(new FlowDocument { Content = new TextBlock("Order {{number}}", body) }, resources).ToJson();

        PdfFont font = fonts.Select(false, false);
        PdfPage page = doc.AddPage(PageSize.A4);
        page.Canvas.Text(font, 12, Unit.Mm(20), Unit.Mm(30), "Exactly here");
        page.Canvas.Barcode(new Code128().Encode("A-1187"), 20, 60, 120, 30);
        page.AddLink(20, 60, 100, 14, new Uri("https://example.com"));
        {
            double x = 20, y = 120;
            PdfCanvas shapes = page.Canvas;   // the README calls it c
            shapes.SetDash(3, 2);
            shapes.Line(0, Unit.Mm(200), PageSize.A4.Width, Unit.Mm(200));
            shapes.SetDash();
            shapes.StrokeRoundedRect(x, y, 120, 40, radius: 6);
            shapes.FillEllipse(x, y, 8, 8);
            shapes.MoveTo(x, y + 5); shapes.LineTo(x + 4, y + 9); shapes.LineTo(x + 10, y);
            shapes.Stroke();
        }

        // Fonts and images: a page of another PDF as a graphic
        byte[] letterheadPdf = TestData.Pdf("arkki-2pages");
        PdfGraphic letterhead = PdfGraphic.Load(letterheadPdf);
        PdfGraphic logo = PdfGraphic.Load(letterheadPdf, pageIndex: 0);
        new FlowDocument
        {
            PageBackground = (canvas, page) => canvas.Graphic(letterhead, 0, 0, PageSize.A4.Width, PageSize.A4.Height),
            Content = new Column(new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20)), new TextBlock("Dear customer", body)),
        }.RenderTo(doc);
        byte[] pdf = doc.ToArray();

        // Fonts and images: barcodes
        var labelDoc = new PdfDocument();
        var labels = new Column(
            new BarcodeBox(new Itf14(), "0950600013435", Unit.Mm(120), Unit.Mm(30)),
            new BarcodeBox(new DataMatrix { Gs1 = true }, "(01)09506000134352(17)271231(10)A1B2", 60, 60),
            new BarcodeBox(new Pdf417 { Columns = 6 }, "Arkki Oy, Satamakatu 1, 00160 Helsinki", 230, 60));
        new FlowDocument { Content = labels }.RenderTo(labelDoc);
        External.QpdfClean("readme barcodes", labelDoc.ToArray());

        // Open, edit and merge
        var edit = PdfDocument.Open(pdf);
        PdfFont stampFont = edit.AddFont(TestData.Regular);
        PdfCanvas c = edit.Pages[0].Canvas;
        c.Save(); c.SetOpacity(0.2); c.TextRotated(stampFont, 60, 150, 500, 45, "DRAFT"); c.Restore();
        edit.AddPage(); edit.AddPage();
        edit.RemovePageAt(3);
        edit.MovePage(0, 2);
        edit.Pages[1].Rotation = 90;
        edit.Outline.Add("Terms", edit.Pages[1]);
        edit.Attach("order.xml", "<order/>"u8.ToArray(), "application/xml");
        byte[] stamped = edit.ToArray();
        _ = PdfDocument.Merge([pdf, stamped]).ToArray();
        _ = PdfDocument.ExtractPages(stamped, 0, 1);

        // Read attachments, bookmarks and text with its place
        PdfReader read = PdfReader.Open(stamped);
        foreach (PdfAttachment a in read.GetAttachments()) _ = $"{a.Name} ({a.MimeType}, {a.Relationship}): {a.Data.Length} bytes";
        foreach (PdfBookmarkInfo b in read.GetBookmarks()) _ = $"{b.Title}: page {b.PageIndex + 1}, {b.Children.Count} under it";
        foreach (PdfReadIssue issue in read.GetReadReport().Issues) _ = issue.ToString();
        Check("README: all text of the edited file is read", read.GetReadReport().IsComplete);
        PdfPageImage small = read.RenderPage(0, new PdfRenderOptions { Width = 300 });
        foreach (PdfRenderIssue issue in small.Issues) _ = issue.ToString();
        Check("README: a page is drawn", read.RenderPage(0).ToPng().Length > 0 && small.ToJpeg().Length > 0 && small.IsComplete);
        PdfImageDifference difference = PdfReader.Open(pdf).RenderPage(0).Compare(read.RenderPage(0));
        if (!difference.IsSame) _ = difference.ToString();
        foreach (PdfBox area in difference.Areas) _ = read.ExtractText(0, area);
        Check("README: the stamped page differs from the one it was made of", !difference.IsSame && difference.Areas.Count > 0, difference.ToString());
        foreach (PdfTagIssue issue in PdfReader.Open(pdf).GetTagReport().Issues) _ = issue.ToString();
        Check("README: a file without tags says so", PdfReader.Open(pdf).GetTagReport().Issues is [{ Kind: PdfTagIssueKind.NotTagged }]);
        var contract = new PdfDocument();
        contract.AddPage().Canvas.Text(contract.AddFont(TestData.Regular), 11, 60, 700, "Signature:");
        byte[] contractPdf = contract.ToArray();
        PdfTextRun label = PdfReader.Open(contractPdf).FindText(0, "Signature:")[0];
        var toSign = PdfDocument.Open(contractPdf);
        toSign.Pages[0].AddSignatureField("signer", label.X + label.Width + 6, label.Y - 20, 180, 40);
        Check("README reading examples run", read.GetAttachments().Count == 1 && read.GetBookmarks().Count == 1 && toSign.ToArray().Length > contractPdf.Length);

        {
            PdfReader found = PdfReader.Open(contractPdf);
            foreach (PdfTextMatch m in found.SearchText("signature:", new PdfTextSearchOptions { IgnoreCase = true }))
                Check("README: searched text has its page and a box", m.PageIndex == 0 && m.Boxes.Count == 1 && $"page {m.PageIndex + 1}, {m.Boxes.Count} line(s): {m.Text}".Length > 0);
            foreach (PdfTextLine line in found.GetTextLines(0)) Equal("README: a line of the page", "Signature:", line.Text);
            foreach (PdfAnnotationInfo a in found.GetAnnotations(0))
                Check("README: an annotation", a.Kind == PdfAnnotationKind.Widget && $"{a.Kind} by {a.Author}: {a.Contents ?? a.Uri} at {a.Bounds.X}, {a.Bounds.Y}".Length > 0);
            PdfActiveContent active = found.GetActiveContent();
            Check("README: nothing active in it", !(active.HasJavaScript || active.HasLaunchActions || !active.IsComplete), string.Join("; ", active.Items));
            string? pageLabel = found.GetPageLabels()?[0];
            foreach (PdfDestination d in found.GetNamedDestinations()) Check("README: no names", false, $"{d.Name}: page {d.PageIndex + 1}");
            PdfRectangle trim = found.GetPageBoxes(0).TrimBox;
            Check("README: labels and boxes", pageLabel is null && trim.Width > 500);
            Equal("README: the text of a part of the page", "Signature:", found.ExtractText(0, new PdfBox(50, 680, 220, 60)));
        }
        using (var stream = new MemoryStream(stamped))
        {
            var strict = new PdfReaderOptions { MaxPages = 500, MaxTotalDecodedBytes = 256L * 1024 * 1024 };
            PdfReader upload = PdfReader.Open(stream, strict);
            Equal("README: a file within the limits opens", read.PageCount, upload.PageCount);
        }

        // PDF/A-3b with the hooks for hybrid invoices
        var hybrid = new PdfDocument { PdfA3b = true };
        hybrid.AddPage().Canvas.Text(hybrid.AddFont(TestData.Regular), 11, 60, 100, "Invoice");
        hybrid.Attach("factur-x.xml", "<invoice/>"u8.ToArray(), "text/xml").Relationship = PdfAttachmentRelationship.Alternative;
        hybrid.AddXmpSchema("urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#", "fx", "Factur-X PDFA Extension Schema")
            .Set("DocumentType", "INVOICE", "The type of the hybrid document")
            .Set("DocumentFileName", "factur-x.xml", "The name of the embedded XML document");
        Check("README hybrid example runs", PdfReader.Open(hybrid.ToArray()).GetAttachments()[0].Relationship == PdfAttachmentRelationship.Alternative);

        // E-invoices
        var (seller, buyer) = (Invoices.Full().Seller, Invoices.Full().Buyer);
        var invoice = new Invoice
        {
            Number = "2026-318", IssueDate = new(2026, 11, 27), DueDate = new(2026, 12, 27),
            BuyerReference = "PO 4471",
            Seller = seller, Buyer = buyer,
        };
        invoice.Accounts.Add(new("FI21 1234 5600 0007 85"));
        invoice.Lines.Add(new() { Name = "Machining", Quantity = 3.5m, Unit = "HUR", UnitPrice = 86, VatRate = 25.5m });
        foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis)) Check("README: nothing wrong with the invoice", false, $"{issue} ({issue.Term}, {issue.Path})");
        byte[] peppol = InvoiceXml.Write(invoice, InvoiceFormat.PeppolBis);
        Equal("README: the same invoice as Finvoice", 377.76m, InvoiceXml.Read(InvoiceXml.Write(invoice, InvoiceFormat.Finvoice)).Invoice.Totals?.Payable);
        PdfDocument invoicePdf = InvoicePdf.Render(invoice, new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold });
        InvoicePdf.Embed(invoicePdf, invoice);
        Equal("README: the PDF carries the invoice", "2026-318", InvoiceXml.Read(invoicePdf.ToArray()).Invoice.Number);
        Equal("README: the message is read", "2026-318", InvoiceXml.Read(peppol).Invoice.Number);

        // Forms
        var formDoc = PdfDocument.Open(TestData.Pdf("form-pypdf"));
        formDoc.Form.SetValue("customer.email", "maija@example.com");
        formDoc.Form.SetChecked("agree", true);
        PdfPage formPage = formDoc.AddPage();
        formPage.AddTextField("email", x: 50, y: 100, width: 200, height: 18);
        formPage.AddCheckBox("newsletter", x: 50, y: 130, size: 12);
        formPage.AddRadioButton("plan", "basic", x: 50, y: 160, size: 12, selected: true);
        formPage.AddRadioButton("plan", "pro", x: 50, y: 180, size: 12);
        formPage.AddComboBox("language", x: 50, y: 210, width: 120, height: 18, ["Suomi", "Svenska", "English"], value: "Suomi");
        formPage.AddListBox("days", x: 50, y: 240, width: 120, height: 40, ["Mon", "Tue", "Wed"], multiSelect: true);
        formDoc.Form.SetValue("plan", "pro");
        formDoc.Form.SetValue("language", "Svenska");
        formDoc.Form.SetValues("days", ["Mon", "Wed"]);
        foreach (PdfFormField f in PdfReader.Open(formDoc.ToArray()).GetFormFields()) _ = $"{f.Name} = {f.Value}";
        var flatDoc = PdfDocument.Open(formDoc.ToArray());
        flatDoc.Form.Flatten("customer.email", "agree");
        flatDoc.Form.Flatten();
        Check("README: a flattened form has no fields left", PdfReader.Open(flatDoc.ToArray()).GetFormFields().Count == 0);

        // Encryption
        doc.Encryption = new PdfEncryption(userPassword: "open", ownerPassword: "owner", permissions: PdfPermissions.Print | PdfPermissions.Copy);
        var reader = PdfReader.Open(doc.ToArray(), password: "open");

        // Signatures
        var pki = new TestPki();
        byte[] signed = PdfSigner.Sign(pdf, pki.Signer, new PdfSignatureOptions { Reason = "Approved", Location = "Helsinki" });
        foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(signed, new X509Certificate2Collection(pki.Root)))
            _ = $"{s.FieldName}: intact {s.IsIntact}, whole {s.CoversWholeDocument}, {s.Level}, trusted {s.ChainTrusted}";

        byte[] visible = PdfSigner.Sign(pdf, pki.Signer, new PdfSignatureOptions
        {
            Reason = "Approved",
            Appearance = new PdfSignatureAppearance { X = 50, Y = 700, Width = 220, Height = 60, Border = true },
        });
        ITimestampClient authority = pki.TimestampAuthority();
        byte[] timestamped = PdfSigner.SignAsync(pdf, pki.Signer, new PdfSignatureOptions { Timestamp = authority }).GetAwaiter().GetResult();
        var issuerCertificates = new X509Certificate2Collection(pki.Root);
        byte[] longTerm = PdfSigner.AddValidationDataAsync(timestamped, pki.Revocation(), issuerCertificates).GetAwaiter().GetResult();
        byte[] archived = PdfSigner.AddDocumentTimestampAsync(longTerm, authority).GetAwaiter().GetResult();
        foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(archived, issuerCertificates))
            _ = $"{s.FieldName}: intact {s.IsIntact}, whole {s.CoversWholeDocument}, {s.Level}, trusted {s.ChainTrusted}, revocation {s.Revocation}";
        formPage.AddSignatureField("approval", 50, 300, 200, 60);
        byte[] locked = PdfSigner.Sign(formDoc.ToArray(), pki.Signer, new PdfSignatureOptions { FieldName = "approval", FieldLock = PdfFieldLock.AllExcept("approval") });
        Check("README: a signature that locks fields", PdfSignatureVerifier.Verify(locked)[0].IsIntact);
        byte[] inField = PdfSigner.Sign(formDoc.ToArray(), pki.Signer, new PdfSignatureOptions { FieldName = "approval", Certification = PdfCertificationLevel.FormFilling });
        byte[] filledSigned = PdfForm.Fill(inField, form =>
        {
            form.SetValue("email", "maija@example.com");
            form.SetChecked("newsletter", true);
        });
        Check("README: a certified file filled by appending keeps its signature", PdfSignatureVerifier.Verify(filledSigned)[0].IsIntact);
        byte[] received = filledSigned;
        foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(received))
            if (s.LaterChanges is PdfLaterChanges.NotPermitted or PdfLaterChanges.Unknown)
                Check("README: filling is a permitted change", false, $"{s.FieldName}: {string.Join(" ", s.LaterChangeProblems)}");
        byte[] external = PdfSigner.SignAsync(pdf, pki.External(pki.Signer), new PdfSignatureOptions()).GetAwaiter().GetResult();

        Check("README examples run", reader.PageCount > 1 && signed.Length > pdf.Length && visible.Length > signed.Length
            && archived.Length > longTerm.Length && inField.Length > 0 && external.Length > pdf.Length);
    }
}
