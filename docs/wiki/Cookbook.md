# Cookbook

Whole documents, each made the way an application would make it. Copy one
and change it. Every recipe here is compiled and run by the test suite, and
checked for what it promises (the page count, the text on the page, the
fields in the form), so it works with the version of Arkki it describes.

Recipes for files that already exist (received invoices, contracts to fill
and sign, files to check before opening) are in [[Cookbook Existing Files]].

Some recipes take a few things as given: `doc` (a `PdfDocument`), `fonts` (a
`FontFamily` of a regular and a bold face), `body` (a `TextStyle`), and
`regular` and `boldFace` (`TrueTypeFont`s loaded once, from the regular and the
bold font file). [[Getting Started]] shows how such objects are made.

The rest is your own data: `lines` (records with a `Code`, `Item`, `Quantity`
and `Amount`), `logo` (a `PdfImage`), `parcels` and `customers` (arrays of
texts), `backgroundPdf` (a PDF's bytes), `wide` (any element, such as a wide
table), `json` (a template), `tenants` (pairs of a company's name and its
`Color`) and `Invoice(size)` (a method that builds the content in a font size).

| Recipe | Shows |
|---|---|
| [An invoice](#an-invoice) | Automatic and decimal columns, a total carried over pages, a first-page header, a payment slip on the last page |
| [A letter for a window envelope](#a-letter-for-a-window-envelope) | Exact placement and a flow on the same page |
| [A sheet of labels](#a-sheet-of-labels) | A grid on the canvas, barcodes, a page per sheet |
| [A certificate on a vector background](#a-certificate-on-a-vector-background) | Landscape, centred text, a PDF page as background |
| [A report with a landscape appendix](#a-report-with-a-landscape-appendix) | Sections with their own page size and one page numbering |
| [A form people fill in](#a-form-people-fill-in) | Labels and fields, a field font for any language |
| [A watermark on every page](#a-watermark-on-every-page) | Page overlays, opacity, rotated text |
| [Chapters with bookmarks](#chapters-with-bookmarks) | Page breaks and the outline |
| [Many documents at once](#many-documents-at-once) | Shared fonts, parallel rendering, merging |
| [A password-protected file](#a-password-protected-file) | AES-256 and permissions |
| [One template for every tenant](#one-template-for-every-tenant) | Themes, shared parts, validation |
| [Make it fit on one page](#make-it-fit-on-one-page) | Measuring before rendering |
| [More](#more) | The sample invoices, tables, templates and diagnostics |

## An invoice

Sixty lines over two pages: the code column as wide as the longest code, the
amounts lined up on the comma, a total carried forward at the bottom of each
page, the logo only on the first page, page numbers on the others, and the
bottom of the last page kept free for a payment slip with a bank barcode.

<!-- snippet: cook-invoice -->
```csharp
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
        NumberStyle.Finnish.Number(l.Quantity, 0, 3), Money(l.Amount));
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
```

`Money` is `NumberStyle.Finnish.Number(value)`: a comma, and a no-break space
between the thousands. See [numbers and money](Layout#numbers-and-money). For the
Finnish bank barcode and the SEPA payment QR code see the
[Finvoice sample](https://github.com/geezery/arkki/tree/main/samples/Arkki.Samples.Finvoice).

## A letter for a window envelope

Envelopes have their window in a fixed place, so the address is drawn there
exactly with the canvas, and the letter flows below it.

<!-- snippet: cook-window-letter -->
```csharp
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
```

`TextAnchor.Top` places text by its top edge instead of its baseline, which
is how window positions are given. Canvas coordinates start at the top-left
corner of the page and grow down, in points; `Unit.Mm` converts.

## A sheet of labels

<!-- snippet: cook-labels -->
```csharp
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
```

## A certificate on a vector background

The frame is a page of a PDF made by a designer. As a `PdfGraphic` it stays
vector, sharp at any zoom, and is stored once however many certificates the
file holds.

<!-- snippet: cook-certificate -->
```csharp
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
```

## A report with a landscape appendix

<!-- snippet: cook-sections -->
```csharp
// A portrait report and a landscape appendix, numbered as one document.
TextBlock Numbered(PageContext p) => new($"{p.PageNumber} / {p.PageCount}", body, HAlign.Right);
var report = new FlowDocument { Footer = Numbered, Content = new TextBlock("Annual report …", body) };
var (w, h) = PageSize.Landscape(PageSize.A4);
var appendix = new FlowDocument { PageWidth = w, PageHeight = h, Footer = Numbered, Content = wide };
FlowDocument.RenderAll(doc, report, appendix);
```

## A form people fill in

<!-- snippet: cook-fillable-form -->
```csharp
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
```

The field font makes "sámegiella" and any other value show in every viewer;
without it the appearance uses Helvetica's Western European letters. See
[[Forms]].

## A watermark on every page

<!-- snippet: cook-watermark -->
```csharp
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
```

`PageBackground` draws under the content instead, such as a letterhead. To
stamp an existing file, see [[Editing and Merging]].

## Chapters with bookmarks

<!-- snippet: cook-bookmarks -->
```csharp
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
```

## Many documents at once

A `TrueTypeFont`, a `PdfImage` and a `PdfGraphic` are immutable: load each
once and share it between documents and threads. A `PdfDocument` belongs to
one thread at a time.

<!-- snippet: cook-parallel-batch -->
```csharp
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
```

## A password-protected file

<!-- snippet: cook-encrypted -->
```csharp
// AES-256: the reader needs "4711" to open it, may print, and may not copy or change it.
doc.Encryption = new PdfEncryption("4711", ownerPassword: "a long owner secret",
    PdfPermissions.Print | PdfPermissions.PrintHighQuality);
byte[] pdf = doc.ToArray();
```

The owner password opens the file with every permission. Leave it out and
Arkki makes a random one, so nobody can lift the restrictions. An empty user
password lets anyone open the file with the restrictions in place.
Permissions are honoured by viewers; they are not enforced by the encryption. See
[[Encryption and Signing]].

## One template for every tenant

The layout is one JSON template, kept in a database. Each tenant brings its
own colours through a theme and its own letterhead as a part; `Validate`
checks the combination before anything is rendered.

<!-- snippet: cook-tenant-templates -->
```csharp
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
```

See [[Templates]] for themes and parts.

## Make it fit on one page

`Measure` lays a document out without drawing it. Try layouts until one fits:

<!-- snippet: cook-fits-one-page -->
```csharp
// Try the usual size, then smaller type, until the document fits on one page.
FlowDocument? chosen = null;
foreach (double size in new[] { 10.0, 9, 8, 7 })
{
    var flow = new FlowDocument { Content = Invoice(size) };
    if (flow.Measure().PageCount == 1) { chosen = flow; break; }
}
(chosen ?? new FlowDocument { Content = Invoice(7) }).RenderTo(doc);
```

`Diagnose` tells why a page ended where it did; see [[Diagnostics]].

## More

- [[Tables]]: groups of rows with subtotals, automatic widths, decimal
  alignment.
- [[Templates]]: a whole invoice as JSON.
- [[Diagnostics]]: missing letters and page breaks.
- The [samples folder](https://github.com/geezery/arkki/tree/main/samples):
  a complete Finnish Finvoice invoice with its credit transfer form, bank
  barcode and payment QR code, the same invoice as a Factur-X hybrid with
  its XML inside, and an account statement (`Arkki.Samples.Report`) of
  several pages from one JSON template, with groups, automatic and decimal
  columns, stripes, carried totals and a shared letterhead, in two companies'
  themes.
