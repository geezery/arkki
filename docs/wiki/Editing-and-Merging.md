# Editing and merging

Arkki opens PDF files other programs made. Saving always writes a new file; the
input is not changed.

<!-- contents -->
**On this page:** [Open a file for changes](#open-a-file-for-changes) ·
[Stamp: draw over a page](#stamp-draw-over-a-page) ·
[Pages: insert, remove, move, rotate](#pages-insert-remove-move-rotate) ·
[Merge, extract and split](#merge-extract-and-split) ·
[Bookmarks, links and attachments](#bookmarks-links-and-attachments) ·
[Custom XMP metadata](#custom-xmp-metadata) ·
[Redact: remove what lies in an area](#redact-remove-what-lies-in-an-area) ·
[Read without changing](#read-without-changing) ·
[What the reader handles](#what-the-reader-handles)

## Open a file for changes

`PdfDocument.Open` imports every page along with the document information, the
language, the form fields, the bookmarks, the attachments and the tags
(see [[Accessibility]]):

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("contract.pdf"));
Console.WriteLine($"{doc.Pages.Count} pages, title {doc.Info.Title}");
File.WriteAllBytes("copy.pdf", doc.ToArray());
```

An encrypted file takes its password as the second argument; see
[[Encryption and Signing]].

Saving writes a new file, so signatures the opened file had are no longer valid
in it. To fill the form of a signed file and keep its signatures, use
`PdfForm.Fill`; see [[Forms]].

## Stamp: draw over a page

An imported page has a canvas like a new one. Whatever you draw lies on top of
the page's own content:

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("contract.pdf"));
PdfFont font = doc.AddFont(File.ReadAllBytes("Inter-Bold.ttf"));

PdfCanvas c = doc.Pages[0].Canvas;
c.Save();
c.SetOpacity(0.2);
c.TextRotated(font, 60, 150, 500, 45, "DRAFT");
c.Restore();

File.WriteAllBytes("stamped.pdf", doc.ToArray());
```

[[Layout]] shows the canvas at work; every method is in the reference,
[[Arkki.Pdf|API-Arkki-Pdf]]. To draw a page of another PDF, such as a letterhead,
load it with `PdfGraphic.Load` and draw it with `canvas.Graphic`; see
[[Fonts Images Barcodes]].

## Pages: insert, remove, move, rotate

Page positions are zero-based.

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("contract.pdf"));

PdfPage cover = doc.InsertPage(0, PageSize.A4);   // a new first page
doc.RemovePageAt(3);
doc.MovePage(0, 2);
doc.Pages[1].Rotation = 90;                       // 0, 90, 180 or 270, clockwise
PdfPage last = doc.AddPage();
```

The canvas of a rotated page still draws in the unrotated page's coordinates.

## Merge, extract and split

```csharp
// invoicePdfs: the bytes of each file, in order
byte[] batch = PdfDocument.Merge(invoicePdfs).ToArray();

PdfDocument firstTwo = PdfDocument.ExtractPages(pdf, 0, 1);

IReadOnlyList<PdfDocument> onePerPage = PdfDocument.Split(pdf);
```

Merging stores identical objects once, so a logo or a font subset repeated in
every invoice of a batch takes its space one time.

To pick pages from several files into one document, import them from readers:

```csharp
var doc = new PdfDocument();
PdfReader terms = PdfReader.Open(File.ReadAllBytes("terms.pdf"));
doc.ImportPage(terms, 0);                                             // one page
doc.ImportPages(PdfReader.Open(File.ReadAllBytes("appendix.pdf")));   // all of them
byte[] combined = doc.ToArray();
```

Pages keep their content, resources and annotations exactly; nothing is
re-rendered.

The forms of merged files become one form. When two of them use one font name
for different fonts, the later font gets a name of its own and its fields keep
typing in it; the same font under the same name is stored once.

## Bookmarks, links and attachments

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("contract.pdf"));

// Bookmarks: the outline viewers show beside the pages. They nest.
PdfBookmark terms = doc.Outline.Add("Terms", doc.Pages[1]);
terms.Add("Delivery", doc.Pages[1], top: 300);

// Links: to a web address, or to a place in this document.
doc.Pages[0].AddLink(50, 700, 100, 14, new Uri("https://example.com"));
doc.Pages[0].AddLink(50, 720, 100, 14, doc.Pages[1], top: 300);

// Attachments: files embedded in the PDF.
doc.Attach("order.xml", File.ReadAllBytes("order.xml"), "application/xml");
```

A file opened with `PdfDocument.Open` keeps the bookmarks and attachments it
had: they are listed in `doc.Outline` and `doc.Attachments` next to the ones you
add, and saved with the pages. A bookmark to a page you removed is dropped.
Page labels ("iv") and the names links use for places are kept too.
`Merge`, `ExtractPages`, `Split` and `ImportPages` take the pages with their
annotations and form fields, and leave the bookmarks, attachments, page labels and
named places behind.

An attachment can say what it is to the document:

```csharp
doc.Attach("invoice.xml", xml, "text/xml").Relationship = PdfAttachmentRelationship.Alternative;
```

The values are `Source`, `Data`, `Alternative`, `Supplement` and `Unspecified`.
Left unset, a file is written as data in a PDF/A-3 document and as unspecified
in any other.

## Custom XMP metadata

Standards that mark a PDF as one of theirs, such as Factur-X and ZUGFeRD for
hybrid invoices, ask for properties of their own in the XMP metadata:

```csharp
doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "ord", "Order data")
    .Set("Number", "1187", "The order number")
    .Set("Status", "open");
```

The properties are text. In a PDF/A document Arkki also writes the schema
description PDF/A requires for properties it does not know; the descriptions
you give go there. The
[Factur-X sample](https://github.com/geezery/arkki/tree/main/samples/Arkki.Samples.FacturX)
puts the two together with an XML attachment, and `InvoicePdf.Embed` does it for you: see [[E-Invoices]].

## Redact: remove what lies in an area

Drawing a black box over a page hides the words from view and leaves them in the
file. `PdfRedactor.Redact` takes them out: the glyphs, image samples and path
segments that lie in the marked areas leave the page's content, each area is
painted over, and the new file is read back and checked before it is returned.
It takes the bytes of a file and returns a new one, as `PdfForm.Fill` does:

<!-- snippet: redact-by-text -->
```csharp
PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
{
    plan.Text("131052-308T");                 // every place it is written, on every page
    plan.Area(0, 72, 108, 200, 16);            // and an area of the first page, in canvas points
});
foreach (PdfRedactionAreaReport area in result.Areas)
    Console.WriteLine($"page {area.PageIndex + 1}: {area.Glyphs} glyphs, "
        + $"{area.ImagesBlanked} images blanked, {area.Paths} paths cut");
Console.WriteLine("removed: " + string.Join(", ", result.RemovedFromDocument));
File.WriteAllBytes("redacted.pdf", result.Pdf);
```

Areas are in the coordinates text search uses, so what search finds can be
marked as it is, with a colour of your choice:

<!-- snippet: redact-search-boxes -->
```csharp
// Mark what search finds, after reading it: a box of a match can be given to Area as it is.
PdfReader reader = PdfReader.Open(pdf);
var matches = reader.SearchText("FI21 1234", new PdfTextSearchOptions { IgnoreCase = true });
PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
{
    foreach (PdfTextMatch match in matches)
        foreach (PdfBox box in match.Boxes) plan.Area(match.PageIndex, box, new Color(0.2, 0.2, 0.2));
});
```

What goes from each page:

| What | How |
|---|---|
| Text | Every glyph whose box reaches into an area leaves its string, in the page and in every form it paints, seen or not; the glyphs after it keep their places. Text whose place cannot be known exactly (a font without a width table, a Type 3 font, vertical writing) goes whole when its line can reach an area. |
| Images | Samples stored plain or in a lossless coding (Flate, LZW, RunLength, CCITT fax) are set to zero where an area covers them, and so are their masks. A sequential JPEG has the 8 × 8 blocks the area touches set flat, so the pixels around them stay exact, and loses its EXIF data. Progressive JPEG, JPEG 2000 and JBIG2 images, and inline images, go whole. |
| Drawings | A path is cut at the area's edge: what lies outside is painted as before, so a long rule keeps both ends. A paint with a pattern that reaches the area, and a shading whose clip does, go whole. |
| Annotations and fields | An annotation whose box touches an area goes; a form field goes with its value and all its widgets. Annotations and fields whose text, caption, address, script or appearance holds a text given to `plan.Text`, as a string or a name, go anywhere in the document. |

The document loses its XMP metadata, information, bookmarks, named destinations,
page labels, attachments, signatures, XFA form, and the scripts and
actions of the document itself. The tags of a tagged file stay, without the elements
whose content went and the texts that told of it. The plan can keep three of the rest by name:

<!-- snippet: redact-keep-items -->
```csharp
PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
{
    plan.Text("131052-308T");
    plan.KeepDocumentInfo = true;   // an entry that holds the text is left out all the same
    plan.KeepBookmarks = true;      // titles and places only; a title that holds the text goes
    plan.KeepAttachments = true;    // attached files are kept as they are, unredacted
});
```

A page whose content Arkki cannot follow exactly (an operator with the wrong
operands, text shown outside a text object, a filter Arkki does not decode) ends the
call with an exception, and no file: nothing is redacted by guess. That is
`InvalidDataException`, or `NotSupportedException` for a filter.
`InvalidOperationException` means that the check of the new file still found
something. The result is not encrypted; an encrypted file is opened with
`PdfRedactor.Redact(pdf, plan => …, new PdfReaderOptions { Password = password })`. What redaction claims, and what it does not, is on
[[Security Model]].

## Read without changing

`PdfReader` reads a file's pages, text, metadata, form fields, attachments and
bookmarks. This is the short version; [[Reading]] covers all of it.

```csharp
PdfReader reader = PdfReader.Open(pdf);
Console.WriteLine($"PDF {reader.Version}, {reader.PageCount} pages, title {reader.Info.Title}");

var (width, height) = reader.GetPageSize(0);
string firstPage = reader.ExtractText(0);
string everything = reader.ExtractText();
```

Extracted text comes in drawing order, with a line break where the baseline
moves. It is meant for search and tests, not for rebuilding a layout.

### Attachments and bookmarks

```csharp
foreach (PdfAttachment a in reader.GetAttachments())
    if (a.Name == "factur-x.xml") File.WriteAllBytes("invoice.xml", a.Data);

foreach (PdfBookmarkInfo b in reader.GetBookmarks())
    Console.WriteLine($"{b.Title}: page {b.PageIndex + 1}, {b.Top} pt from its top");
```

An attachment has its name, description, MIME type and relationship; its bytes
are decoded when `Data` is first read, and one that decodes past 256 MB is
refused. A bookmark has its title, the zero-based page it opens (null for a
heading, or for a bookmark that opens a web address), whether it shows open,
and the bookmarks under it.

### Text with its place on the page

```csharp
foreach (PdfTextRun run in reader.ExtractTextRuns(0))
    Console.WriteLine($"{run.Text} at {run.X}, {run.Y}: {run.Width} x {run.Height}");

// Put a signature field next to the words "Signature:".
PdfTextRun label = reader.FindText(0, "Signature:")[0];
var doc = PdfDocument.Open(pdf);
doc.Pages[0].AddSignatureField("signer", label.X + label.Width + 6, label.Y - 20, 180, 40);
```

A run is text written in one go on one line: a word or a line of a paragraph,
a table cell. Its box is in the coordinates the page's canvas draws in: the
origin at the top-left corner of the visible page (the crop box), y down, in
points, before the page's rotation. So a box can be handed to the canvas or to
`AddSignatureField` of the same page as it is, also on a rotated page. Text
that is itself turned gets the upright box that encloses it.

`FindText` looks inside each run, so it finds text that lies on one line;
pass `ignoreCase: true` to ignore case. For text that wraps or that a page draws
in pieces use `SearchText`, and `GetTextLines` for reading order. Text in Type 3 fonts and vertical
writing is not placed.

## What the reader handles

Cross-reference tables and streams, object streams, incremental updates,
damaged cross-references (rebuilt by scanning) and encrypted files (RC4
40/128-bit, AES-128, AES-256 with a user or owner password).

A file that cannot be read fails with one of three exceptions and never with a
hang; see [[Troubleshooting]].
