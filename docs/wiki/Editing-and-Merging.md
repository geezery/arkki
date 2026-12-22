# Editing and merging

Arkki opens PDF files other programs made. Saving always writes a new file; the
input is not changed.

## Open a file for changes

`PdfDocument.Open` imports every page along with the document information, the
language, the form fields, the bookmarks and the attachments:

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

The canvas is described in [[Layout]].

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
`Merge`, `ExtractPages` and `ImportPages` take pages only.

An attachment can say what it is to the document:

```csharp
doc.Attach("invoice.xml", xml, "text/xml").Relationship = PdfAttachmentRelationship.Alternative;
```

The values are `Source`, `Data`, `Alternative`, `Supplement` and `Unspecified`.
Left unset, a file is written as data in a PDF/A-3b document and as unspecified
in any other.

## Custom XMP metadata

Standards that mark a PDF as one of theirs, such as Factur-X and ZUGFeRD for
hybrid invoices, ask for properties of their own in the XMP metadata:

```csharp
doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "ord", "Order data")
    .Set("Number", "1187", "The order number")
    .Set("Status", "open");
```

The properties are text. In a PDF/A-3b document Arkki also writes the schema
description PDF/A requires for properties it does not know; the descriptions
you give go there. The
[Factur-X sample](https://github.com/geezery/arkki/tree/main/samples/Arkki.Samples.FacturX)
puts the two together with an XML attachment.

## Read without changing

`PdfReader` reads a file's pages, text, metadata, form fields, attachments and
bookmarks:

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
pass `ignoreCase: true` to ignore case. Text in Type 3 fonts and vertical
writing is not placed.

## What the reader handles

Cross-reference tables and streams, object streams, incremental updates,
damaged cross-references (rebuilt by scanning) and encrypted files (RC4
40/128-bit, AES-128, AES-256 with a user or owner password).

A file that cannot be read fails with one of three exceptions and never with a
hang; see [[Troubleshooting]].
