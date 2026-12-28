using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>PDF/UA-1 and level A of PDF/A: what they write, what they refuse, and tagged form fields.</summary>
internal static class PdfUATests
{
    public static void Run(bool validate = false)
    {
        Report(validate);
        Form(validate);
        Refusals();
        Descriptions();
    }

    private static PdfDocument New(out TextStyle body, PdfAProfile profile = PdfAProfile.None, bool ua = true)
    {
        var doc = new PdfDocument { PdfUA1 = ua, PdfA = profile, Language = "en", Info = { Title = "Accessible", CreationDate = TestData.Date } };
        body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        return doc;
    }

    /// <summary>One of everything the layout tags, over several pages.</summary>
    private static PdfDocument Everything(PdfAProfile profile, bool ua)
    {
        PdfDocument doc = New(out TextStyle body, profile, ua);
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        var link = new Uri("https://example.com/");
        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Star(), HAlign.Right) { DecimalSeparator = '.' }, new TableColumn(Len.Star())])
        {
            Footer = p => p.IsLast ? [new TextBlock("Total", body)] : [new TextBlock("Carried forward", body)],
            Stripes = new RowStripes(null, Color.Gray(0.95)), HeaderRule = Color.Black, RowRule = Color.Gray(0.8),
        }.SetHeader(body with { Bold = true }, "Product", "Price", "Note").AddGroup(body, "Fruit", "Fruit (continued)");
        for (int i = 0; i < 20; i++) table.AddRow(body, "Product " + i, i + ".50", "");
        table.EndGroup(body, "Subtotal").AddRow(new TextBlock("Tall", body).SpanRows(2), new TextBlock("Wide", body).SpanColumns(2).CellFill(Color.Gray(0.9)))
            .AddRow(new TextBlock("a", body), new TextBlock(string.Join(" ", Enumerable.Repeat("a cell that takes many lines", 40)), body));
        new FlowDocument
        {
            PageWidth = 300, PageHeight = 260, Margins = new Margins(20, 20, 20, 20),
            Header = _ => new Row().Add(Len.Star(), new ImageBox(logo, 60, 15)).Add(Len.Star(), new TextBlock("Header", body, HAlign.Right)),
            Footer = p => new TextBlock([new($"Page {p.PageNumber}/{p.PageCount} ", body), new("example.com", body) { Link = link }]),
            PageOverlay = (c, _) => { c.Save(); c.SetOpacity(0.1); c.TextRotated(body.Font, 40, 60, 200, 45, "DRAFT"); c.Restore(); },
            Content = new Column(
                new TextBlock("Annual report", body with { Size = 18 }) { HeadingLevel = 1 },
                new TextBlock([new("Read more at ", body), new("our site", body with { Underline = true }) { Link = link }, new(", it is docu\u00ADmented there in words that take more than one line.", body)], HAlign.Justify),
                new TextBlock("Contents\t1", body) { TabStops = [new TabStop(250, TabAlign.Right, ".")] },
                new TextBlock("På svenska", body) { HeadingLevel = 2, Language = "sv" },
                new ListBlock(body, ListMarker.Number).Add("first").Add(new ListBlock(body).Add("nested")).Add(string.Join(" ", Enumerable.Repeat("second", 60))),
                table,
                new TextBlock("Pictures", body) { HeadingLevel = 2 },
                new ImageBox(logo, 100, 40) { Alt = "The company's logo" }, new ImageBox(logo, 40, 40) { Fit = ImageFit.Cover, Decorative = true },
                new BarcodeBox(new QrCode(), "https://example.com/", 60, 60) { Alt = "QR code of example.com" },
                new Custom(20, (c, x, y, w) => { c.BeginTag(PdfTag.P); c.Text(body.Font, 10, x, y + 12, "Drawn by hand"); c.EndTag(); c.Line(x, y + 18, x + w, y + 18); })) { Spacing = 6 },
        }.RenderTo(doc);
        doc.Outline.Add("Annual report", doc.Pages[0]);
        doc.Pages[0].AddLink(20, 20, 60, 15, doc.Pages[1]);
        return doc;
    }

    private static void Report(bool validate)
    {
        foreach (var (name, profile, ua) in ((string, PdfAProfile, bool)[])[("PDF/UA-1", PdfAProfile.None, true), ("PDF/A-2a", PdfAProfile.A2a, false), ("PDF/A-3a", PdfAProfile.A3a, false), ("PDF/UA-1 and PDF/A-3a", PdfAProfile.A3a, true)])
        {
            PdfDocument doc = Everything(profile, ua);
            if (ua && profile != PdfAProfile.None) doc.AddXmpSchema("https://example.com/ns/", "ex", "Example").Set("number", "1");
            byte[] pdf = doc.ToArray();
            var dump = new StructureDump(pdf);
            Equal($"{name}: the structure and the pages agree", "", string.Join("; ", dump.Problems));
            Check($"{name}: is deterministic", pdf.AsSpan().SequenceEqual(doc.ToArray()));
            string xmp = Encoding.UTF8.GetString(XmpTests.RawPacket(pdf));
            Equal($"{name}: names PDF/UA in the metadata", ua, xmp.Contains("<pdfuaid:part>1</pdfuaid:part>"));
            Equal($"{name}: names level A in the metadata", profile != PdfAProfile.None, xmp.Contains("<pdfaid:conformance>A</pdfaid:conformance>"));
            // Every tagged document with a title shows it in the window, where a reader hears it when the file opens.
            Equal($"{name}: shows the title", true, Encoding.Latin1.GetString(pdf).Contains("/DisplayDocTitle true"));
            External.QpdfClean(name, pdf);
            if (!validate) continue;
            if (ua) PdfA3bTests.Validate(name, pdf, "ua1");
            if (profile != PdfAProfile.None) PdfA3bTests.Validate(name, pdf, profile == PdfAProfile.A2a ? "2a" : "3a");
        }
    }

    private static PdfDocument FormDocument(bool ua)
    {
        var doc = new PdfDocument { Tagged = true, PdfUA1 = ua, Language = "en", Info = { Title = "Order form", CreationDate = TestData.Date } };
        PdfFont font = doc.AddFont(TestData.Regular);
        if (ua) doc.Form.FieldFont = TestData.Regular;
        PdfPage page = doc.AddPage(300, 400);
        PdfCanvas c = page.Canvas;
        c.BeginTag(PdfTag.H1); c.Text(font, 14, 20, 30, "Order form"); c.EndTag();
        c.BeginTag(PdfTag.P);
        c.Text(font, 10, 20, 60, "Name");
        page.AddTextField("customer.name", 80, 48, 150, 16, "Maija Meikäläinen").Description = "Your name";
        c.EndTag();
        page.AddCheckBox("terms", 20, 80, 12, isChecked: true).Description = "I accept the terms";
        page.AddRadioButton("size", "small", 20, 100, 12, "Small", selected: true).Description = "Size";
        page.AddRadioButton("size", "large", 40, 100, 12, "Large");
        page.AddComboBox("colour", 20, 120, 100, 16, ["Red", "Blue"], "Red").Description = "Colour";
        page.AddListBox("extras", 20, 145, 100, 40, ["Bow", "Card"], "Card").Description = "Extras";
        page.AddSignatureField("signature", 20, 200, 150, 40).Description = "Your signature";
        c.BeginTag(PdfTag.P); c.Text(font, 10, 20, 260, "Thank you"); c.EndTag();
        return doc;
    }

    private static void Form(bool validate)
    {
        PdfDocument doc = FormDocument(ua: true);
        byte[] pdf = doc.ToArray();
        var dump = new StructureDump(pdf);
        Equal("a tagged form: the structure and the pages agree", "", string.Join("; ", dump.Problems));
        Equal("a tagged form: a field is in the open tag, or after the page", "H1'Order form' P'Name'(Form@Widget) P'Thank you' Form@Widget Form@Widget[Alt Small] Form@Widget[Alt Large] Form@Widget Form@Widget Form@Widget", dump.Text);
        string raw = Encoding.Latin1.GetString(pdf);
        Check("a tagged form with a font of its own names no font that is not embedded", !raw.Contains("Helv") && !raw.Contains("ZaDb"));
        Dictionary<string, PdfFormField> read = PdfDocument.Open(pdf).Form.Fields.ToDictionary(f => f.Name);
        Equal("a field's description is read back", "Your name|I accept the terms|Size|Colour|Extras|Your signature",
            string.Join("|", ((string[])["customer.name", "terms", "size", "colour", "extras", "signature"]).Select(n => read[n].Description)));
        Check("the values too", read["customer.name"].Value == "Maija Meikäläinen" && read["terms"].IsChecked && read["size"].Value == "small" && read["colour"].Value == "Red");
        byte[] filled = PdfForm.Fill(pdf, f => f.SetChecked("terms", false));
        Check("a tagged form can be filled", !PdfDocument.Open(filled).Form["terms"].IsChecked && new StructureDump(filled).Problems.Count == 0);
        External.QpdfClean("a tagged form", pdf);
        if (validate) PdfA3bTests.Validate("a form with every kind of field", pdf, "ua1");
        if (validate) PdfA3bTests.Validate("and once it is filled", filled, "ua1");

        // Signing the field appends to the file, and what it holds of structure stays as it is. The signature's text needs
        // an embedded font too, or the signed file is no longer PDF/UA-1.
        byte[] signed = Arkki.Pdf.Signing.PdfSigner.Sign(pdf, new TestPki().Signer, new Arkki.Pdf.Signing.PdfSignatureOptions { FieldName = "signature", SigningTime = TestData.Date, Appearance = new Arkki.Pdf.Signing.PdfSignatureAppearance { Font = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf")) } });
        Equal("a tagged form that is signed keeps its structure", dump.Text, new StructureDump(signed).Text);
        External.QpdfClean("a tagged form, signed", signed);
        if (validate) PdfA3bTests.Validate("a tagged form, signed", signed, "ua1");

        var plain = new StructureDump(FormDocument(ua: false).ToArray());
        Equal("a tagged form with no font of its own", 0, plain.Problems.Count);
        PdfDocument flat = FormDocument(ua: false);
        flat.Form.Flatten("terms");
        Throws<InvalidOperationException>("the fields of a tagged document are not flattened", () => flat.ToArray());
    }

    private static void Refusals()
    {
        PdfImage logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        void Refuses(string what, string reason, Action<PdfDocument, TextStyle> make)
        {
            PdfDocument doc = New(out TextStyle body);
            make(doc, body);
            if (doc.Pages.Count == 0) doc.AddPage();
            using var output = new MemoryStream();
            string message = "";
            try { doc.Save(output); }
            catch (InvalidOperationException e) { message = e.Message; }
            Check($"PDF/UA-1 refuses {what}, before writing", message.Contains(reason, StringComparison.Ordinal) && output.Length == 0, message);
        }
        void Flow(PdfDocument doc, Element content) => new FlowDocument { Content = content }.RenderTo(doc);

        Refuses("a document with no title", "Info.Title", (d, _) => d.Info.Title = " ");
        Refuses("a document with no language", "PdfDocument.Language", (d, _) => d.Language = null);
        Refuses("a language that is none", "'in English'", (d, _) => d.Language = "in English");
        Refuses("a picture with no description", "set Alt on the ImageBox on page 2", (d, _) => Flow(d, new Column(new PageBreak(), new ImageBox(logo, 10, 10))));
        Refuses("a barcode with no description", "set Alt on the BarcodeBox on page 1", (d, _) => Flow(d, new BarcodeBox(new Code128(), "1", 50, 10)));
        Refuses("a figure drawn with no description", "BeginTag(PdfTag.Figure) on page 1", (d, _) => { PdfCanvas c = d.AddPage().Canvas; c.BeginTag(PdfTag.Figure); c.FillRect(1, 1, 2, 2); c.EndTag(); });
        Refuses("a first heading of level 2", "\"Deep\" on page 1 is of level 2: set HeadingLevel to 1", (d, b) => Flow(d, new TextBlock("Deep", b) { HeadingLevel = 2 }));
        Refuses("a skipped level", "\"Deep\" on page 1 is of level 3 after one of level 1: set HeadingLevel to 2 or less", (d, b) => Flow(d, new Column(new TextBlock("Top", b) { HeadingLevel = 1 }, new TextBlock("Deep", b) { HeadingLevel = 3 })));
        Refuses("the pages of another file", "only new pages", (d, _) => d.ImportPages(PdfReader.Open(TestData.Pdf("arkki-2pages"))));
        Refuses("a page graphic", "PdfGraphic", (d, _) => Flow(d, new ImageBox(PdfGraphic.Load(TestData.Pdf("arkki-2pages")), 50, 50) { Alt = "x" }));
        Refuses("a missing glyph", "LiberationSans lacks some: U+8ACB", (d, b) => Flow(d, new TextBlock("請", b)));
        Refuses("encryption that locks a screen reader out", "ExtractForAccessibility", (d, _) => d.Encryption = new PdfEncryption("x", null, PdfPermissions.Print));
        Refuses("a schema of its own name", "pdfuaid", (d, _) => d.AddXmpSchema("http://www.aiim.org/pdfua/ns/id/", "ua").Set("part", "2"));
        Refuses("a field with no description", "'a.name'", (d, _) => { d.Form.FieldFont = TestData.Regular; d.AddPage().AddTextField("a.name", 1, 1, 50, 10); });
        Refuses("field text in a font that is not embedded", "PdfForm.FieldFont", (d, _) => d.AddPage().AddTextField("name", 1, 1, 50, 10).Description = "Name");
        Refuses("a value the field font lacks", "U+8ACB", (d, _) => { d.Form.FieldFont = TestData.Regular; d.AddPage().AddTextField("name", 1, 1, 50, 10, "請").Description = "Name"; });

        PdfDocument allowed = New(out TextStyle body);
        Flow(allowed, new Column(new TextBlock("One", body) { HeadingLevel = 1 }, new TextBlock("Two", body) { HeadingLevel = 2 }, new TextBlock("One again", body) { HeadingLevel = 1 }));
        allowed.Encryption = new PdfEncryption("user", "owner", PdfPermissions.ExtractForAccessibility);
        var dump = new StructureDump(allowed.ToArray(), "user");
        Check("an encrypted document that can be read aloud is allowed, and levels may go up at once", dump.Problems.Count == 0 && dump.Text == "H1'One' H2'Two' H1'One again'", dump.Text);
        PdfDocument both = New(out _, PdfAProfile.A3a);
        both.AddPage().AddCheckBox("x", 1, 1, 9).Description = "x";
        Check("PDF/A of level A allows form fields", both.ToArray().Length > 0);
    }

    private static void Descriptions()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        PdfFormField field = doc.AddPage().AddTextField("name", 1, 1, 50, 10);
        byte[] before = doc.ToArray();
        field.Description = "  ";
        Check("a blank description is none, and leaves the bytes as they were", field.Description is null && before.AsSpan().SequenceEqual(doc.ToArray()));
        field.Description = "Nimi";
        PdfDocument opened = PdfDocument.Open(doc.ToArray());
        Equal("a description is written in any document", "Nimi", opened.Form["name"].Description);
        Throws<InvalidOperationException>("a field of an opened file keeps its own", () => opened.Form["name"].Description = "x");
    }
}
