# What's new in 1.4

Arkki 1.4 draws pages as pictures, writes Arabic and Hebrew, takes SVG files,
and turns an invoice into the formats businesses send each other. It also goes
further with files other programs made: it reads more of them, and changes them
without losing their tags or their PDF/A conformance. The public API only grew,
and a new document that uses none of this is written byte for byte as by 1.3.1.
The [changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) lists
every change.

## Pages as pictures

`PdfReader.RenderPage` draws a page of any ordinary PDF as PNG, JPEG or pixels:
a preview, a thumbnail, a part of a page. It needs no viewer or browser, gives
the same pixels on every machine, and lists what it could not draw as the file
has it. See [[Pages as Pictures]].

## Arabic and Hebrew

Letters join and take their vowel signs, mixed directions follow the Unicode
algorithm, and `Direction = TextDirection.RightToLeft` turns paragraphs, tables,
rows and lists around. Text in these languages is read and searched in the
order it is written in. See [[Right-to-left text|Right-to-Left-Text]].

## SVG

`PdfGraphic.FromSvg` makes a logo, an icon or a chart a vector graphic, for the
canvas, the layout and templates, also in PDF/A and PDF/UA documents. A file
that uses something Arkki does not draw, such as a filter, is refused with the
element and line named. See [[Fonts Images Barcodes]].

## E-invoices

The new package `Arkki.Pdf.Invoicing` writes one `Invoice` as Finvoice 3.0,
Peppol BIS Billing 3.0, XRechnung 3.0 and Factur-X / ZUGFeRD 2, reads them back,
and checks them by the rules of EN 16931 and of each format. It prints the
invoice in four languages and puts the message inside the PDF. It sends
nothing. See [[E-Invoices]].

## Files from other programs

| New | What it does |
|---|---|
| Filters | LZW, ASCII85, ASCIIHex, RunLength, CCITT fax and sequential JPEG are read wherever they stand |
| Text without a ToUnicode map | Read from encodings, glyph names and the font inside the file |
| `PdfReader.GetReadReport` | What of the text could not be read, and why. An unknown character is U+FFFD, never a guess |
| Tags | Kept when a tagged file is edited, merged, split, stamped, flattened or redacted |
| PDF/A | A form in a PDF/A document, and filling and signing that keep a file PDF/A |

See [[Reading]], [[Accessibility]], [[Forms]] and [[Editing and Merging]].

## 1.4.1: checks

The first patch adds ways to check a file, and repairs what a closer look at right-to-left text and at the sums of
invoices found.

| New | What it does |
|---|---|
| `PdfReader.GetTagReport` | What a program can find wrong with the tags of any file: untagged content, pictures without a description, skipped heading levels, tables, lists and links put together wrongly, tags that lead nowhere. See [[Accessibility]] |
| `PdfPageImage.Compare` | Two pictures of a page compared, with the places that differ: a test that holds what a document looks like. See [[Pages as Pictures]] |
| `InvoiceIssue.Term` and `Path` | A finding of `InvoiceXml.Check` says where it is: the term of EN 16931 and the member of the `Invoice` |
| `InvoicePdf.Check` | Where the PDF and the XML of a hybrid invoice do not agree. See [[E-Invoices]] |
| `PdfReader.GetXmpMetadata` | The XMP packet of a file, where it claims its standards |

Hebrew and Arabic marks are shaped in the order fonts are made for, a document's `Language` chooses a font's forms for
Urdu and the like, and numbers, dates and addresses in lines from right to left are read back as they were written.
See [[Right-to-left text|Right-to-Left-Text]]. `InvoiceXml.Check` names some rules more exactly than 1.4.0 did; the
changelog lists them.

## Upgrading from 1.3

Update the packages. Code compiled against 1.3 keeps working. Four things
behave differently:

- **A character nobody can identify is U+FFFD** in extracted text. It was a
  guess, or missing.
- **Hebrew and Arabic come out in reading order.** Before, the letters came as
  they stand on the page.
- **Hebrew and Arabic are drawn from right to left on the canvas too.** Text
  you turned around yourself has to go in the order it is read.
- **Filling or signing a PDF/A file that would end its conformance is refused**
  with `InvalidOperationException`. `AllowBreakingPdfA` on `PdfForm` and on
  `PdfSignatureOptions` lets it through.
