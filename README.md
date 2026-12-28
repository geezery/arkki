# Arkki

[![Arkki: PDF for .NET, in pure managed C#. Layout engine, forms, encryption and PAdES signatures. No dependencies, no native code.](https://raw.githubusercontent.com/geezery/arkki/main/docs/assets/hero.png)](https://geezery.github.io/arkki/)

[![CI](https://github.com/geezery/arkki/actions/workflows/ci.yml/badge.svg)](https://github.com/geezery/arkki/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Arkki.Pdf?label=Arkki.Pdf)](https://www.nuget.org/packages/Arkki.Pdf)
[![Release](https://img.shields.io/github/v/release/geezery/arkki)](https://github.com/geezery/arkki/releases)
[![License: MPL-2.0](https://img.shields.io/badge/license-MPL--2.0-1f5eff)](https://github.com/geezery/arkki/blob/main/LICENSE)

PDF for .NET, written in C#: create documents with a paginating layout engine, open and edit existing
files, fill and create forms, draw pages as pictures, encrypt, and sign. Pure managed code that runs the same on Windows, Linux and
macOS: no System.Drawing, no native binaries, no browser engine. The core package has no dependencies;
signing adds only Microsoft's `System.Security.Cryptography.Pkcs`, and e-invoices nothing. Licensed under the Mozilla Public
License 2.0.

| Package | Contents |
|---|---|
| `Arkki.Pdf` | Writer, layout engine, TrueType/OpenType fonts, PNG/JPEG images, barcodes, tagged PDF, PDF/A, reader, pages as pictures, merging, page operations, stamping, redaction, forms, links, bookmarks, attachments, encryption |
| `Arkki.Pdf.Signing` | PAdES digital signatures from B-B to B-LTA: invisible and visible, with a local or an external key, RFC 3161 timestamps, long-term validation data, and verification with revocation checking |
| `Arkki.Pdf.Invoicing` | E-invoices from one invoice: Finvoice 3.0, Peppol BIS Billing 3.0, XRechnung and Factur-X / ZUGFeRD, written, read and checked against the rules of EN 16931, and printed as a PDF |

Requires .NET 10.

```sh
dotnet add package Arkki.Pdf
dotnet add package Arkki.Pdf.Signing   # only for digital signatures
dotnet add package Arkki.Pdf.Invoicing   # only for e-invoices
```

The same packages are attached to every [GitHub release](https://github.com/geezery/arkki/releases),
with checksums and build provenance, for installing from a local folder.

[Homepage](https://geezery.github.io/arkki/) · [Wiki](https://github.com/geezery/arkki/wiki) ·
[API reference](https://github.com/geezery/arkki/wiki/API-Reference) · [Cookbook](https://github.com/geezery/arkki/wiki/Cookbook) ·
[Changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) · [Contributing](https://github.com/geezery/arkki/blob/main/CONTRIBUTING.md) · [Security](https://github.com/geezery/arkki/blob/main/SECURITY.md)

## Why Arkki exists

We know of no other PDF library for .NET that does the whole job and is free without conditions. The
complete ones are commercial, or free only under the AGPL, which makes a closed-source product buy the
commercial license, or free only until a company passes a revenue limit. Libraries that used to be
permissively licensed have moved to those terms in their newer versions. What remains free without
conditions covers a part of the job, mostly reading, or wraps a native engine or a browser that then has
to be shipped and patched on every platform. Laying out a document, filling its form, encrypting it and
signing it to the PAdES standard has meant paying.

Arkki is one library for the whole job that is free for everyone:

- **No price, no tiers, no limits.** Every feature is in the open-source packages. There is no paid
  edition, no revenue or seat limit, and no license key.
- **Free in closed-source and commercial products.** The Mozilla Public License 2.0 asks one thing: if you
  change Arkki's own source files and distribute the result, share those files. Your own code stays yours.
- **Nothing to trust but the code.** No native binaries and no third-party packages in the core, so what
  you audit and deploy is this repository and .NET itself.

## Create a document

A document is a tree of layout elements that flows onto as many pages as it needs:

```csharp
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;

var doc = new PdfDocument();
doc.Info.Title = "Order 1187";
var fonts = new FontFamily(doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf")),
                           doc.AddFont(File.ReadAllBytes("Inter-Bold.ttf")));
var body = new TextStyle(fonts, 10);

var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
    .SetHeader(body with { Bold = true }, "Item", "Amount");
table.AddRow(body, "Machining", "258,00");

new FlowDocument
{
    PageWidth = PageSize.A4.Width, PageHeight = PageSize.A4.Height,   // A4 is the default
    Header = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body, HAlign.Right),
    Content = new Column(
        new TextBlock("Order 1187", body with { Size = 18, Bold = true }),
        new TextBlock("Long terms of delivery that wrap and are justified …", body, HAlign.Justify),
        new ListBlock(body, ListMarker.Number).Add("Check the parts").Add("Book the time"),
        table) { Spacing = 8 },
}.RenderTo(doc);

using var file = File.Create("order.pdf");
doc.Save(file);              // or doc.ToArray()
```

Text and layout:

- Paragraphs mix styles: `new TextBlock([new("Due ", body), new("7.12.2026", body with { Bold = true })])`.
- Left, right, centred and justified text. Soft hyphens (U+00AD) and a compound's own hyphen are break points;
  plug in language rules with `IHyphenator` (no dictionaries ship with Arkki).
- Underline, strikethrough, superscript and subscript are part of the style:
  `body with { Underline = true }`, `new TextSpan("2", body with { Position = TextPosition.Superscript })`.
- A span can be a link: `new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev") }` is clickable
  over exactly its text, on every line it wraps to.
- Tab stops with leaders, for a table of contents line and the like:
  `new TextBlock("Terms of delivery\t12", body) { TabStops = [new TabStop(double.MaxValue, TabAlign.Right, ".")] }`.
- `MinLinesAtBreak = 2` keeps a paragraph from leaving one line alone at the bottom or the top of a page.
- Pair kerning and standard ligatures are in the style and off by default, because they change where lines
  break: `body with { Kerning = true, Ligatures = true }`. Ligated text still searches and copies as its letters.
- Arabic and Hebrew: letters join and take their vowel signs, and `Direction = TextDirection.RightToLeft` turns the
  paragraphs, tables, rows and lists of a document around. See
  [Right-to-left text](https://github.com/geezery/arkki/wiki/Right-to-Left-Text).
- Bulleted, numbered and lettered lists with hanging indents and nesting (`ListBlock`).
- Tables with headers repeated on each page, cells spanning columns and rows (`SpanColumns`, `SpanRows`),
  cell fills and borders, row styles, and cells aligned to the top, middle or bottom of their row
  (`VerticalAlign`). A row taller than a page splits between its lines.
- Columns sized to their content: `new TableColumn(Len.Auto())`, held between limits with
  `Len.Star() with { Min = Unit.Mm(40) }`. Numbers lined up on the decimal comma:
  `new TableColumn(Len.Mm(30), HAlign.Right) { DecimalSeparator = ',' }`.
- Striped rows: `table.Stripes = new RowStripes(First: null, Second: Color.Gray(0.94))`, counted by the row's
  place in the table so the colours hold across page breaks.
- Groups of rows: `table.AddGroup(bold, "Konepaja Oy", "Konepaja Oy (continued)")`, the lines, then
  `table.EndGroup(bold, "Subtotal", "378,00")`. The header never ends a page alone, is repeated on the pages the
  group goes on to, and the subtotal stays with the group's last line. See [Tables](https://github.com/geezery/arkki/wiki/Tables).
- A table's `Footer` and `Opening` add a row to the bottom and the top of each page's part, for a total
  carried forward: `table.Footer = part => part.IsLast ? null : [new TextBlock("Carried forward", body), new TextBlock(Sum(part.RowsThrough), body)]`.
- Sections: `FlowDocument.RenderAll(doc, report, appendix)` renders several flows, each with its own page size,
  margins, header and footer, as one document with one page numbering.
- `flow.Measure()` paginates without drawing: `PageCount`, and `LastPageFree`, the room left on the last page.
  `Console.WriteLine(flow.Diagnose())` tells why each page ended: what split or moved to the next page, at
  which row or line, the height it needed and the room that was left.
- What is asked to stay whole but is taller than a page breaks as a last resort instead of failing.
- `Row`, `Column`, `Box` (padding, background, border, rounded corners), `KeepTogether`, `KeepWithNext`,
  `PageBreak`, images and barcodes in the flow.
- `PageBackground` and `PageOverlay` draw under and over every page: a letterhead, a watermark.
- Space before and after paragraphs, or around any element with `.Space(before, after)`; the larger of two neighbours'
  spaces wins. `KeepSpaces` keeps runs of spaces as written, and `.MinHeight(points)` gives a box a least height.
- Italic needs its own font file: `new FontFamily(regular, bold, Italic: italic, BoldItalic: boldItalic)`.

Paper sizes: `PageSize.A0`–`A7`, `B4`, `B5`, `C4`–`C6`, `DL`, `Letter`, `Legal`, `Tabloid`, `Executive`,
`PageSize.Landscape(PageSize.A4)`, or any size with `PageSize.Mm(w, h)`.

The canvas draws directly when you need exact positions:

```csharp
PdfPage page = doc.AddPage(PageSize.A4);
page.Canvas.Text(font, 12, Unit.Mm(20), Unit.Mm(30), "Exactly here");
page.Canvas.Barcode(new Code128().Encode("A-1187"), x, y, width, height);
page.AddLink(x, y, 100, 14, new Uri("https://example.com"));

PdfCanvas c = page.Canvas;
c.SetDash(3, 2);                                        // a dashed "cut here" line
c.Line(0, Unit.Mm(200), PageSize.A4.Width, Unit.Mm(200));
c.SetDash();                                            // solid again
c.StrokeRoundedRect(x, y, 120, 40, radius: 6);          // a rounded box around a total
c.FillEllipse(x, y, 8, 8);                              // a dot
c.MoveTo(x, y + 5); c.LineTo(x + 4, y + 9); c.LineTo(x + 10, y);   // a tick, as a path
c.Stroke();
```

Paths are built with `MoveTo`, `LineTo`, `CurveTo` and `ClosePath` and painted with `Fill`, `Stroke` or
`FillAndStroke`; ellipses, rounded rectangles and polygons come ready-made, and `SetDash`, `SetLineCap` and
`SetLineJoin` style the strokes.

## Templates as data

A layout can live in a database instead of in code: an invoice that each tenant of a system adjusts is a
JSON template, filled with that tenant's data when it is rendered. Binding gives the same `FlowDocument` and
elements as the code above.

```json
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
```

```csharp
DocumentTemplate template = DocumentTemplate.Parse(json);     // once; safe to share between threads

var resources = new TemplateResources().AddFont("sans", fonts);
var data = new TemplateData()
    .Set("number", "1187")
    .Set("reference", "")             // empty or null: the "when" element is left out
    .Set("lines", [new TemplateData().Set("name", "Machining").Set("amount", "258,00")]);
template.Bind(resources, data).RenderTo(doc);
```

- Data that is JSON already needs no copying: `TemplateData.Parse(dataJson)`.
- A template names its fonts, images, page graphics and styles; the application supplies the objects. It
  never names a file.
- Data enters in three ways: a placeholder `{{name}}`, an entry repeated for each item of a list, and an
  element present only `"when"` a value is. A number says what it is, `{{total:money}}` or `{{vat:percent}}`,
  and `"numbers": "fi"` says once how the country writes it. There are no expressions.
- A template can hold form fields too: text fields, check boxes, radio buttons, lists and signature fields,
  also one for each item of the data.
- A table's `"carriedForward"` and `"broughtForward"` rows show the running total the application set on
  the last row before a page break.
- A template is untrusted input. A mistake ends in `InvalidDataException` with its place as a JSON path
  (`$.content.children[2].rows[0]`), and size, nesting and repeats are bounded. `Validate` checks a template
  when a tenant saves it.
- `DocumentTemplate.From` writes a tree built in code as a template to start from. What is code, such as a
  `Custom` element, is refused with `NotSupportedException`.
- One template, many brands: a theme names colours and sizes that the template uses as `"@primary"`,
  `"@heading"`, and each tenant's `TemplateResources.Theme` supplies its own. Parts kept once and used by name
  (`{"type": "part", "name": "address", "with": {...}}`, `TemplateResources.AddPart`) share a letterhead or an
  address block between all your templates. A theme can also map font roles (`"font": "@heading"`) and be kept as
  JSON beside the template (`TemplateTheme.Parse`, `ToJson`).

The format is described in the wiki: [Templates](https://github.com/geezery/arkki/wiki/Templates).

## Fonts and images

- TrueType fonts are embedded as subsets of the glyphs used. So are OpenType fonts with CFF outlines (.otf): one line in Source
  Sans 3 is a file of 9 kB, and 203 kB with `doc.SubsetCffFonts = false`, which embeds the whole font. A `TrueTypeFont` is parsed once and can be shared by any number of documents and threads.
- A family can name fallback families for the characters its own font lacks, such as a Cyrillic name or a
  check mark: `new FontFamily(regular, bold) { Fallbacks = [new FontFamily(symbols, symbols)] }`. A character
  no font has is drawn as an empty box; set `doc.ThrowOnMissingGlyph = true` to get an exception that names the
  character and the font instead. `font.MissingCharacters(name)`, `family.Coverage(name)` and `doc.FontUsage`
  tell before and after which letters a font lacks.
- PNG (with transparency as a soft mask, interlaced or not) and JPEG. PNGs are stored in the cheapest lossless
  form; `PdfImage.Load(data, maxPixelWidth, maxPixelHeight)` shrinks one larger than it prints. A JPEG photo is
  drawn upright, the way its EXIF orientation says. `new ImageBox(photo, w, h) { Fit = ImageFit.Cover }` fills a
  frame and cuts off the overflow; `Crop = new ImageCrop(0.1, 0, 0.1, 0)` cuts the sides away first.
- A page of another PDF as a vector graphic (`PdfGraphic`): a letterhead under every page, or a logo that
  exists only as vector art. It is stored once per document and stays sharp at any size.
- An SVG file as a vector graphic: `PdfGraphic.FromSvg` draws logos, icons and charts with their gradients, patterns,
  clipping, masks, opacity, style sheets and text, also in PDF/A and PDF/UA-1 documents. A file that uses something it
  does not draw, such as a filter, is refused with the place named; nothing is left out in silence.
- Barcodes as vector rectangles: Code 128, EAN-13, ITF-14 with its bearer bars, QR code, Data Matrix
  (plain or GS1) and PDF417; others plug in through `IBarcodeSymbology`.

```csharp
var labels = new Column(
    new BarcodeBox(new Itf14(), "0950600013435", Unit.Mm(120), Unit.Mm(30)),   // a carton's GTIN-14
    new BarcodeBox(new DataMatrix { Gs1 = true }, "(01)09506000134352(17)271231(10)A1B2", 60, 60),
    new BarcodeBox(new Pdf417 { Columns = 6 }, "Arkki Oy, Satamakatu 1, 00160 Helsinki", 230, 60));
```

```csharp
PdfGraphic letterhead = PdfGraphic.Load(File.ReadAllBytes("letterhead.pdf"));  // load once
PdfGraphic logo = PdfGraphic.Load(File.ReadAllBytes("logo.pdf"), pageIndex: 0);

PdfGraphic icon = PdfGraphic.FromSvg(File.ReadAllBytes("icon.svg"));

new FlowDocument
{
    PageBackground = (canvas, page) =>
        canvas.Graphic(letterhead, 0, 0, PageSize.A4.Width, PageSize.A4.Height),
    Content = new Column(
        new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20)),
        new TextBlock("Dear customer", body)),
}.RenderTo(doc);
```

## Open, edit and merge existing PDFs

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("contract.pdf"));

// Stamp: draw over an existing page.
PdfCanvas c = doc.Pages[0].Canvas;
c.Save(); c.SetOpacity(0.2); c.TextRotated(font, 60, 150, 500, 45, "DRAFT"); c.Restore();

// Pages: insert, remove, move, rotate.
doc.RemovePageAt(3);
doc.MovePage(0, 2);
doc.Pages[1].Rotation = 90;

// Bookmarks and attachments.
doc.Outline.Add("Terms", doc.Pages[1]);
doc.Attach("order.xml", File.ReadAllBytes("order.xml"), "application/xml");

File.WriteAllBytes("stamped.pdf", doc.ToArray());

byte[] batch = PdfDocument.Merge(invoicePdfs).ToArray();
PdfDocument firstTwo = PdfDocument.ExtractPages(pdf, 0, 1);
```

`PdfDocument.Open` keeps what the file has: its information, language, form, bookmarks, attachments, page
labels and named destinations come along and are saved with the pages.

The reader (`PdfReader`) handles cross-reference tables and streams, object streams, incremental updates,
damaged cross-references (rebuilt by scanning) and encrypted files (RC4 40/128-bit, AES-128, AES-256 with a
user or owner password). It extracts text (`ExtractText`) and reads metadata (`Info`), attachments, bookmarks
and text with its place on the page:

```csharp
PdfReader reader = PdfReader.Open(pdf);

// A received invoice with its XML inside.
foreach (PdfAttachment a in reader.GetAttachments())
    Console.WriteLine($"{a.Name} ({a.MimeType}, {a.Relationship}): {a.Data.Length} bytes");

// The outline as a tree.
foreach (PdfBookmarkInfo b in reader.GetBookmarks())
    Console.WriteLine($"{b.Title}: page {b.PageIndex + 1}, {b.Children.Count} under it");

// Text with its box, in the canvas's coordinates: put a signature field next to the words "Signature:".
PdfTextRun label = reader.FindText(0, "Signature:")[0];
doc.Pages[0].AddSignatureField("signer", label.X + label.Width + 6, label.Y - 20, 180, 40);
```

`SearchText` finds text also when the page draws it in pieces or wraps it onto the next line, `GetTextLines` gives a
page in reading order, and `ExtractText` with a box reads one part of a page:

```csharp
var loose = new PdfTextSearchOptions { IgnoreCase = true };
foreach (PdfTextMatch m in reader.SearchText("Invoice number 12345", loose))
    Console.WriteLine($"page {m.PageIndex + 1}, {m.Boxes.Count} line(s): {m.Text}");
foreach (PdfTextLine line in reader.GetTextLines(0)) Console.WriteLine(line.Text);
string address = reader.ExtractText(0, new PdfBox(50, 120, 220, 60));     // x, y, width, height
```

A character no part of the file identifies is U+FFFD in the text, never a guess, and `GetReadReport` tells where:

```csharp
foreach (PdfReadIssue issue in reader.GetReadReport().Issues)
    Console.WriteLine(issue);   // page index 0: 3 unidentified character(s) in font Oddity
```

`RenderPage` draws a page as a picture, for a preview, a thumbnail or a printer. The gallery's pictures are made with it.
It is meant for ordinary documents from any program, and tells what it could not draw as the file has it:

```csharp
File.WriteAllBytes("page.png", reader.RenderPage(0).ToPng());      // 96 pixels to the inch

PdfPageImage small = reader.RenderPage(0, new PdfRenderOptions { Width = 300 });
File.WriteAllBytes("small.jpg", small.ToJpeg());
foreach (PdfRenderIssue issue in small.Issues)
    Console.WriteLine(issue);   // 214 character(s) drawn with letters of another font than Calibri
```

A font the file only names is replaced by letters that come with Arkki, or by the font your `FindFont` gives. See
[Pages as pictures](https://github.com/geezery/arkki/wiki/Pages-as-Pictures).

`Compare` tells whether a page looks as it did and where it does not, for a test that holds the looks of a document or
a check that what came back is what was sent. The places are in the page's coordinates, so `ExtractText` gives the
words that changed:

```csharp
PdfImageDifference difference = PdfReader.Open(approved).RenderPage(0).Compare(reader.RenderPage(0));
if (!difference.IsSame)
    Console.WriteLine(difference);   // 403 of 891662 pixels differ, in 1 area.
foreach (PdfBox area in difference.Areas)
    Console.WriteLine(reader.ExtractText(0, area));
```

`GetAnnotations` lists reviewers' comments, marked text and links:

```csharp
foreach (PdfAnnotationInfo a in reader.GetAnnotations(0))
    Console.WriteLine($"{a.Kind} by {a.Author}: {a.Contents ?? a.Uri} at {a.Bounds.X}, {a.Bounds.Y}");
```

`GetActiveContent` tells what a file from outside could do beyond showing pages, without running any of it:

```csharp
PdfActiveContent active = reader.GetActiveContent();
if (active.HasJavaScript || active.HasLaunchActions || !active.IsComplete)
    foreach (PdfActiveContentItem item in active.Items)
        Console.WriteLine(item);   // what, where and when
```

A page is also known by its label, a place by its name and a sheet by its boxes:

```csharp
string? label = reader.GetPageLabels()?[0];     // "iv"; null when the file has no labels
foreach (PdfDestination d in reader.GetNamedDestinations())
    Console.WriteLine($"{d.Name}: page {d.PageIndex + 1}");
PdfRectangle trim = reader.GetPageBoxes(0).TrimBox;             // in the file's coordinates, y up
```

More in the wiki: [Reading](https://github.com/geezery/arkki/wiki/Reading). A service that takes files from strangers can tighten the reader's limits; a file over one is refused with
`InvalidDataException`:

```csharp
var strict = new PdfReaderOptions { MaxPages = 500, MaxTotalDecodedBytes = 256L * 1024 * 1024 };
PdfReader upload = PdfReader.Open(stream, strict);
```

An attachment's bytes are decoded when `Data` is first read. `ExtractTextRuns` gives every run of a page with
its box; a run is text written in one go on one line, and `FindText` finds text that lies within one.

## Redact existing files

A black box drawn over a page hides words from view and leaves them in the file. `PdfRedactor.Redact` removes them:
text, images and drawings in marked areas leave the page's content, and each area is painted over.

```csharp
PdfRedactionResult redacted = PdfRedactor.Redact(File.ReadAllBytes("in.pdf"), plan =>
{
    plan.Text("131052-308T");              // every place it is written, on every page
    plan.Area(0, 72, 108, 200, 16);        // and an area of the first page, in points
});
File.WriteAllBytes("redacted.pdf", redacted.Pdf);
```

- Metadata, document information, bookmarks, attachments, signatures and earlier revisions, which could repeat the
  removed words, are not in the new file; the plan can keep the information, bookmarks and attachments.
- The new file is read back and checked before it is returned. A page Arkki cannot follow exactly ends the call with
  an exception and no file.
- Scans in CCITT fax coding and sequential JPEG are blanked in the area only; JBIG2, JPEG 2000 and progressive JPEG
  pictures are removed whole.

What it claims and what it does not: [Security model](https://github.com/geezery/arkki/wiki/Security-Model).

## Accessible documents: tagged PDF and PDF/UA-1

Set `doc.PdfUA1` before drawing, and Arkki writes the structure a screen reader needs: paragraphs, lists, tables,
links and form fields come from the layout, and you say which texts are headings and what the pictures show. Saving
refuses what PDF/UA-1 does not allow and says what to set.

```csharp
var doc = new PdfDocument { PdfUA1 = true, Language = "en" };
doc.Info.Title = "Annual report";
var body = new TextStyle(new FontFamily(doc.AddFont(regular), doc.AddFont(bold)), 10);
new FlowDocument
{
    Content = new Column(
        new TextBlock("Annual report", body with { Size = 18 }) { HeadingLevel = 1 },
        new ImageBox(logo, 200, 60) { Alt = "The company's logo" },
        new TextBlock("Sales grew in every region.", body)),
}.RenderTo(doc);
```

`doc.Tagged` writes the same structure without the checks, `PdfAProfile.A2a` and `A3a` are PDF/A with it, and
`PdfCanvas.Tag` tags what you draw by hand. The form of the file is Arkki's and its meaning is the author's: more
in the wiki, [Accessibility](https://github.com/geezery/arkki/wiki/Accessibility).

`GetTagReport` checks the tags of any file, one you made or one you received, for what a program can tell: content
that is not tagged, pictures without a description, headings that skip a level, tables, lists and links put together
wrongly, tags that do not lead to their content, a missing title or language.

```csharp
// page index 2: no words in place of a picture or a formula, at Document > Figure
foreach (PdfTagIssue issue in PdfReader.Open(received).GetTagReport().Issues)
    Console.WriteLine(issue);
```

Tags make a long document much bigger. `doc.CompressObjects = true` compresses them, and the other objects of any
document, in object streams (PDF 1.5): a tagged table of 5 000 rows is then 0.6 MB and not 3.9.

## Archive new documents as PDF/A

Set `doc.PdfA` to a profile on a newly generated invoice or report before saving. Arkki embeds an sRGB
output profile and XMP metadata.

| Profile | What it promises | Attachments |
|---|---|---|
| `PdfAProfile.A2b` | The pages look the same for ever | None |
| `PdfAProfile.A2u` | The same, and all text can be searched and copied | None |
| `PdfAProfile.A3b` (also `doc.PdfA3b = true`) | As `A2b` | XML |
| `PdfAProfile.A3u` | As `A2u` | XML |
| `PdfAProfile.A2a`, `A3a` | As `A2u` and `A3u`, and the document is tagged; set it before drawing | None, XML |

For example, to archive a rendered invoice with its source data:

```csharp
doc.PdfA3b = true;
doc.Attach("finvoice.xml", File.ReadAllBytes("finvoice.xml"), "application/xml");
File.WriteAllBytes("invoice-archive.pdf", doc.ToArray());
```

XML attachments (`application/xml` or `text/xml`) are associated as document data; `Arkki.Pdf` does not
check what the XML says. Use fonts that cover the drawn text (one with CFF outlines is
embedded as a subset) and RGB or grayscale images; links are allowed. Form fields are allowed when `doc.Form.FieldFont` is set.
These modes reject imported pages, page graphics (`PdfGraphic`) made of another PDF and encryption, and an existing PDF is not converted
to PDF/A.

A PDF/A file stays PDF/A when `PdfForm.Fill` fills it or `PdfSigner` signs it. What would end that, most often text in
a font that is not embedded, is refused with the reasons; `AllowBreakingPdfA` lets it through.

Two hooks cover the standards that build on this, such as
hybrid invoices (Factur-X, ZUGFeRD): an attachment's relationship to the document, and XMP properties of
your own, for which Arkki writes the schema description PDF/A requires.

```csharp
doc.Attach("factur-x.xml", xml, "text/xml").Relationship = PdfAttachmentRelationship.Alternative;
doc.AddXmpSchema("urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#", "fx",
        "Factur-X PDFA Extension Schema")
    .Set("DocumentType", "INVOICE", "The type of the hybrid document")
    .Set("DocumentFileName", "factur-x.xml", "The name of the embedded XML document");
```

Both hooks work outside PDF/A too. For an invoice you do not need them: `Arkki.Pdf.Invoicing` writes the XML and
uses them for you, see [E-invoices](#e-invoices-arkkipdfinvoicing). `samples/Arkki.Samples.FacturX` does the same by hand, written by
`dotnet run -c Release --project samples/Arkki.Samples.Invoice -- --facturx`.

Run `dotnet run -c Release --project samples/Arkki.Samples.Invoice -- --pdfa` for the complete sample.
To check the output independently, run `verapdf --flavour 3b samples/output/invoice-pdfa.pdf`.
The embedded [Compact ICC sRGB profile](https://github.com/saucecontrol/Compact-ICC-Profiles/tree/bdd84663061bc4ae95ca70decff54f581e27f702)
is provided under CC0 1.0.

## Forms

```csharp
// Fill an existing form by its field names.
var doc = PdfDocument.Open(File.ReadAllBytes("application.pdf"));
doc.Form.SetValue("customer.name", "Maija Meikäläinen");
doc.Form.SetChecked("agree", true);
doc.Form.SetValue("delivery", "courier");          // a radio group, by the button's value
doc.Form.SetValue("country", "Norge");             // a combo or list box, by the option
doc.Form.SetValues("extras", ["Gift wrap", "Insurance"]);   // a list box that takes several

// Or create fields, in the layout with their labels ...
var contact = new Row { Spacing = 12 }
    .Add(Len.Star(), new TextField("name") { Label = new TextBlock("Name", body) })
    .Add(Len.Auto(), new CheckBoxField("member") { Label = new TextBlock("I am a member", body) });

// ... or at exact points of a page.
PdfPage page = doc.AddPage();
page.AddTextField("email", x: 50, y: 100, width: 200, height: 18);
page.AddCheckBox("newsletter", x: 50, y: 130, size: 12);
page.AddRadioButton("plan", "basic", x: 50, y: 160, size: 12, selected: true);
page.AddRadioButton("plan", "pro", x: 50, y: 180, size: 12);
page.AddComboBox("language", x: 50, y: 210, width: 120, height: 18,
    ["Suomi", "Svenska", "English"], value: "Suomi");
page.AddListBox("days", x: 50, y: 240, width: 120, height: 40, ["Mon", "Tue", "Wed"], multiSelect: true);

// Read the fields of any file.
foreach (PdfFormField f in PdfReader.Open(pdf).GetFormFields())
    Console.WriteLine($"{f.Name} = {f.Value}");

// Flatten: the fields become page content and leave the form, so the saved file has nothing to edit.
doc.Form.Flatten();          // or only some: doc.Form.Flatten("customer.name", "agree")

// Fill a signed file by appending to it, so its signatures stay valid.
byte[] filled = PdfForm.Fill(certifiedContract, form =>
{
    form.SetValue("buyer.name", "Maija Meikäläinen");
    form.SetChecked("agree", true);
});
```

Text fields, check boxes, radio buttons, combo boxes and list boxes are read, filled and created; empty
signature fields are created with `page.AddSignatureField` and signed with `Arkki.Pdf.Signing`. Radio buttons
with the same group name form one field, on one page or several; a `label:` names a button for a screen
reader. A created field draws its own thin border, and
a filled field gets a new appearance stream, so both show in every viewer. Field appearances use Helvetica with
Western European characters, unless `doc.Form.FieldFont` (or `form.FieldFont` in a fill) names a TrueType font:
then values in any language the font covers. Not included: push buttons, JavaScript actions, calculated fields and XFA forms.

- **Flattening.** `Form.Flatten()` paints what every field shows into its page and removes the field. Signature
  fields stay, so the flattened file can still be signed in its box; name one in `Flatten(names)` to flatten it
  too, which leaves its empty box, or the picture of its signature, as page content. Hidden fields are removed
  without being drawn.
- **Signed files.** `PdfDocument.Open` followed by a save writes a new file, which ends the validity of the
  signatures it had. `PdfForm.Fill` appends the values as an incremental update instead: the next party fills a
  contract certified with `PdfCertificationLevel.FormFilling` and signs it in turn, and both signatures verify.
  A field the file does not let change (a certification that allows no changes, or a field a signature has
  locked) refuses with `InvalidOperationException`; an encrypted file with `NotSupportedException`.

## Encryption

```csharp
doc.Encryption = new PdfEncryption(userPassword: "open", ownerPassword: "owner",
    permissions: PdfPermissions.Print | PdfPermissions.Copy);
var reader = PdfReader.Open(bytes, password: "open");
```

Arkki writes AES-256 (PDF 2.0, revision 6) and reads every standard security handler revision.

## Digital signatures (`Arkki.Pdf.Signing`)

```csharp
using Arkki.Pdf.Signing;

X509Certificate2 cert = X509CertificateLoader.LoadPkcs12FromFile("signer.p12", password);
byte[] signed = PdfSigner.Sign(pdf, cert,
    new PdfSignatureOptions { Reason = "Approved", Location = "Helsinki" });

// A visible signature: a box on the page with the signer, the time, the reason and the location.
byte[] visible = PdfSigner.Sign(pdf, cert, new PdfSignatureOptions
{
    Reason = "Approved",
    Appearance = new PdfSignatureAppearance { X = 50, Y = 700, Width = 220, Height = 60, Border = true },
});

// PAdES B-T: the signature is timestamped by an RFC 3161 authority.
var authority = new HttpTimestampClient(httpClient, new Uri("https://tsa.example.com"));
byte[] stamped = await PdfSigner.SignAsync(pdf, cert, new PdfSignatureOptions { Timestamp = authority });

// B-LT: the certificates' revocation information goes into the file. B-LTA: a timestamp over all of it.
byte[] longTerm = await PdfSigner.AddValidationDataAsync(stamped,
    new HttpRevocationClient(httpClient), issuerCertificates);
byte[] archived = await PdfSigner.AddDocumentTimestampAsync(longTerm, authority);

foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(archived, trustedRoots))
    Console.WriteLine($"{s.FieldName}: intact {s.IsIntact}, whole {s.CoversWholeDocument}, {s.Level}, " +
                      $"trusted {s.ChainTrusted}, revocation {s.Revocation}");
```

A signature is appended as an incremental update, so earlier signatures stay valid. RSA and ECDSA keys,
SHA-256/384/512.

- **Visible signatures.** `PdfSignatureAppearance` draws the signature on its page: the default description
  or your own text, an image (a scanned signature, a stamp, a logo), a border, an embedded font for text
  Helvetica cannot write (`Font`), or anything at all through `Draw`, which hands you a canvas.
- **Signature fields.** `page.AddSignatureField("approval", x, y, width, height)` marks where a signature
  goes. `FieldName = "approval"` then signs that field, also in a form another program made, and draws
  the signature in its box.
- **Certification.** `Certification = PdfCertificationLevel.FormFilling` makes the first signature the
  author's, and says which later changes keep the document valid.
- **Locked fields.** `FieldLock = PdfFieldLock.Only("price")` (or `All`, `AllExcept`) locks what the signer agreed
  to, while the next party fills the rest and signs in turn.
- **Keys held elsewhere.** A smart card, an HSM, a cloud key vault or a signing service implements
  `IExternalSigner`: Arkki builds the signature and asks only for the signature of one hash.
  `PdfSigner.SignAsync(pdf, externalSigner, options)`.
- **Long-term validation.** `AddValidationDataAsync` fetches the OCSP responses or revocation lists of
  every certificate the signatures and timestamps rely on (`HttpRevocationClient` reads the addresses from
  the certificates) and stores them in the file (B-LT). `AddDocumentTimestampAsync` timestamps the whole
  file (B-LTA); repeat it before the authority's certificate expires to keep the file valid.
- **Verification.** `PdfSignatureVerifier` checks integrity, coverage, the PAdES level (B-B to B-LTA), the
  timestamp, the chain to your roots, and revocation with the information in the file. `VerifyAsync`
  fetches what the file lacks. Document timestamps are reported next to the signatures.
  Unreadable issuer certificates cannot establish a revocation path.
- **Later changes.** `LaterChanges` says whether everything added after a signature is allowed by the certification
  and the locks in the file, and `LaterChangeProblems` says in words what is not:

  ```csharp
  foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(received))
      if (s.LaterChanges is PdfLaterChanges.NotPermitted or PdfLaterChanges.Unknown)
          Console.WriteLine($"{s.FieldName}: {string.Join(" ", s.LaterChangeProblems)}");
  ```

A viewer shows a signature as trusted when the certificate comes from a CA it trusts (for Adobe, the AATL
or EU trusted lists); a certificate you issued yourself gives a valid but untrusted signature. Not
included: RSA-PSS signatures, signature policies, judging how fresh revocation information is,
and signing encrypted files.

## E-invoices (`Arkki.Pdf.Invoicing`)

One `Invoice` becomes the message the customer's system reads and the PDF a person reads:

```csharp
using Arkki.Pdf.Invoicing;

var invoice = new Invoice
{
    Number = "2026-318", IssueDate = new(2026, 11, 27), DueDate = new(2026, 12, 27),
    BuyerReference = "PO 4471",
    Seller = seller, Buyer = buyer,          // InvoiceParty: name, VAT number, address
};
invoice.Accounts.Add(new("FI21 1234 5600 0007 85"));
invoice.Lines.Add(new()
{
    Name = "Machining", Quantity = 3.5m, Unit = "HUR", UnitPrice = 86, VatRate = 25.5m,
});

foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis))
    Console.WriteLine($"{issue} ({issue.Term}, {issue.Path})");   // the rule, what is wrong, and where
byte[] peppol = InvoiceXml.Write(invoice, InvoiceFormat.PeppolBis);
byte[] finvoice = InvoiceXml.Write(invoice, InvoiceFormat.Finvoice);

PdfDocument pdf = InvoicePdf.Render(invoice, new InvoicePdfOptions { Font = regular, BoldFont = bold });
InvoicePdf.Embed(pdf, invoice);              // Factur-X: the XML inside, and PDF/A-3

InvoiceMessage message = InvoiceXml.Read(peppol);    // any of the formats, or a hybrid PDF
```

- **Formats:** Finvoice 3.0, Peppol BIS Billing 3.0, XRechnung 3.0 in UBL and in CII, and Factur-X / ZUGFeRD 2.
- **Checks:** the sums and the mandatory fields by the rules of EN 16931, with the rules of the format. It is not the
  receiver's validator: codes are checked by their form, and of the national rules in Peppol only Germany's are known.
- **PDF:** Finnish, Swedish, English or German, with a SEPA payment QR code and the Finnish bank barcode, accessible
  when you ask. `Embed` works with a layout of your own too.
- **It sends nothing:** give the message to your operator or Peppol access point.

[The wiki's page](https://github.com/geezery/arkki/wiki/E-Invoices) tells more, with the limits.

## Platforms and threads

- Windows, Linux and macOS: everything is managed code on .NET's own APIs. Fonts are loaded
  from bytes you pass in; Arkki never looks for system fonts.
- Fonts (`TrueTypeFont`), images (`PdfImage`) and page graphics (`PdfGraphic`) are immutable and safe to share across threads. A
  `PdfDocument` or a `PdfReader` is used by one thread at a time; build documents in parallel freely.
- Output is deterministic: the same input gives the same bytes. Set `doc.Info.CreationDate` for that; unset, it takes the clock's time.
  Encrypted files differ each time, because their keys and salts are random.

## Performance and size

A 50 000-row table lays out to 1 021 pages in about 1.2 s and 1.5 MB on a two-core cloud VM. The three-page
sample invoice renders in about 5 ms at roughly 100 kB including the logo and two subset fonts. Fonts are
subset, images embedded once, and merging stores identical objects once.

## Robustness

Bad arguments fail at once with `ArgumentException` and its kin. A file that cannot be read fails with
`InvalidDataException` (damaged), `PdfPasswordException` (wrong password) or `NotSupportedException`
(a feature Arkki does not read), never with another exception or a hang. The test suite mutates every sample
file thousands of times and tries hand-made traps: deep nesting, reference cycles, huge counts and lengths,
and a decompression bomb (streams decoding past 256 MB are refused). A JSON template is read the same way.

## Documentation

- [The wiki](https://github.com/geezery/arkki/wiki): guides for layout, tables, templates, forms, reading,
  editing, signing, e-invoices, diagnostics and the security model; a cookbook of complete recipes; concepts, performance,
  a glossary, and a guide for moving from PDFsharp and MigraDoc. The cookbook's recipes and many of the other
  examples are compiled and run by the test suite.
- [The API reference](https://github.com/geezery/arkki/wiki/API-Reference): every public type and member, generated
  from the code and kept in step with it by a test. The same documentation ships in the packages for your IDE.
- [`docs/DESIGN.md`](https://github.com/geezery/arkki/blob/main/docs/DESIGN.md): how the parts fit, for contributors.

## Not included

Shaping of Indic scripts, and tagging the pages of an untagged PDF. Of pages as pictures: JBIG2, JPEG 2000 and
progressive JPEG pictures, ICC colour profiles and overprint. Of SVG: filters, blend modes, animation, text along a path and links to other files.

## Build and test

```
dotnet build Arkki.slnx -c Release
dotnet run -c Release --project tests/Arkki.Tests
```

The tests run anywhere; where `qpdf`, poppler (`pdftotext`, `pdfinfo`, `pdftoppm`, `pdfsig`, `pdffonts`),
Python with `pypdf`, `pyHanko` and `zxing-cpp` are installed, every generated file is also checked by them and
every barcode is read back (CI installs them on Linux and fails if an external check is skipped). `ARKKI_FUZZ_ITERATIONS` and `ARKKI_FUZZ_SEED`
widen the fuzz run.

[The gallery](https://geezery.github.io/arkki/gallery.html) shows some forty documents with their pictures, features
and code: invoices of six countries, reports, forms, tickets, labels, signed agreements and documents that are only
JSON. They are in [`docs/showcase`](https://github.com/geezery/arkki/tree/main/docs/showcase), made by `samples/Arkki.Samples.Showcase`.

The `samples` folder also has a complete Finnish Finvoice invoice with the credit transfer form, its bank barcode
and its payment QR code, the same invoice as a Factur-X hybrid with its XML inside, and an account statement of
several pages from one JSON template in two companies' themes; they are examples to copy, not part of the
library.

## License

MPL-2.0, see [`LICENSE`](https://github.com/geezery/arkki/blob/main/LICENSE). The fonts under `samples/fonts` are licensed separately
under the SIL Open Font License 1.1, and [`THIRD-PARTY-NOTICES.md`](https://github.com/geezery/arkki/blob/main/THIRD-PARTY-NOTICES.md)
names the two pieces of data in the package that others made. See [`CHANGELOG.md`](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) for what changed.
