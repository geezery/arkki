# What's new in 1.2

Arkki 1.2, released as 1.2.2, is about the whole life of a document: reading what
others send, signing in turns, writing any language into forms, laying out reports, and
keeping many templates in one style. Every addition is opt-in: a document that
uses none of it is written byte for byte as by 1.1.0, and the public API only
grew. Signing and verification change on purpose; see
[Upgrading from 1.1](#upgrading-from-11). The
[changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md)
lists every change.

<!-- contents -->
**On this page:** [An audit of the whole library](#an-audit-of-the-whole-library) ·
[Stripes, font roles and themes as data](#stripes-font-roles-and-themes-as-data) ·
[Reading files from others](#reading-files-from-others) ·
[Signing in turns](#signing-in-turns) ·
[Forms in any language](#forms-in-any-language) ·
[Tables for reports](#tables-for-reports) ·
[Templates for many brands](#templates-for-many-brands) ·
[Pictures and fonts](#pictures-and-fonts) ·
[Knowing why a page ended](#knowing-why-a-page-ended) ·
[Documentation](#documentation) ·
[Fixed](#fixed) ·
[Upgrading from 1.1](#upgrading-from-11)

## An audit of the whole library

Before the release every part of the library was audited for hangs, crashes,
wrong answers and code that is hard to change: 63 problems were found and 60
fixed. Besides the fixes listed under Security and Fixed in the changelog:

| From the audit | What it does | Guide |
|---|---|---|
| `PdfVerificationOptions.ReaderOptions`, `PdfSignatureOptions.ReaderOptions` | The verifier and the signer open a file with the application's password and limits | [[Encryption and Signing]] |
| Revocation | A lifted hold counts as good, a delegated responder only while it is valid, a download stops at 32 MB | [[Encryption and Signing]] |
| Damaged encrypted files | Rebuilt even when their objects are in object streams; old passwords with € or – open | [[Reading]] |
| Merged forms | Two forms with one font name for different fonts keep both fonts | [[Editing and Merging]] |
| Source | Each public type in a file of its own, no library file over 500 lines, tests that check both | |

Three small changes of behaviour, each refusing what was wrong before: a form
lock naming more than 100 000 fields is refused instead of cut,
`BarcodeMatrix[x, y]` outside the symbol throws, and a QR text longer than any
symbol holds is refused before it is encoded. See the
[changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) for the
whole list.

## Stripes, font roles and themes as data

A corpus of documents in the test suite, compiled against the 1.1.0 source as
well, proves that a document or template using nothing new is written byte for
byte as before.

| New | What it does | Guide |
|---|---|---|
| `Table.Stripes`, `RowStripes` | Alternating row backgrounds, counted over pages and in each group | [[Tables]] |
| `TemplateTheme.SetFont`, `"font": "@role"` | Font roles in a theme | [[Templates]] |
| `TemplateTheme.Parse`, `ToJson` | A theme stored as JSON beside the templates | [[Templates]] |
| `"decimal": "{{separator}}"` | The decimal separator from the data | [[Tables]] |
| `Arkki.Samples.Report` | A statement from one template in two companies' themes | [[Cookbook]] |

## Reading files from others

| New | What it does | Guide |
|---|---|---|
| `PdfReader.SearchText` | Finds text drawn in pieces or wrapped onto the next line, with a box for every line it touches; ignores case and character forms on request | [[Reading]] |
| `GetTextLines`, `ExtractText(page, PdfBox)` | A page as lines in reading order; the text of one area | [[Reading]] |
| `GetAnnotations` | Comments, highlights, links and field places, with authors, dates and reply chains | [[Reading]] |
| `GetPageLabels`, `GetNamedDestinations`, `GetPageBoxes` | "iv" and "A-1" page numbers, the places links name, the five page boxes | [[Reading]] |
| `GetActiveContent` | What a file could make a viewer do (scripts, programs, addresses, submissions, media, embedded files), reported, never run | [[Security Model]] |
| `PdfReaderOptions` | Tighter limits and a total decoding budget for files from the internet | [[Security Model]] |
| `PdfDocument.Open(Stream)` | Open from a stream | [[Editing and Merging]] |

An opened file now keeps its page labels and named destinations when saved.

## Signing in turns

| New | What it does | Guide |
|---|---|---|
| `PdfSignatureOptions.FieldLock` | A signature locks all, the named or all but the named fields (FieldMDP) | [[Encryption and Signing]] |
| `PdfSignatureInfo.LaterChanges` | Whether what was added after a signature was allowed, with the reasons when not | [[Encryption and Signing]] |

## Forms in any language

`PdfForm.FieldFont` draws field values in a TrueType font of yours instead of
Helvetica's Western European letters, in new forms and in fills of signed
files. See [[Forms]].

## Tables for reports

| New | What it does |
|---|---|
| `Len.Auto()`, `Len.Min`, `Len.Max` | Columns as wide as their content, and shares held between limits |
| `TableColumn.DecimalSeparator` | Numbers lined up on the decimal comma |
| `Table.AddGroup`, `EndGroup` | Groups of rows whose header follows them over pages and whose subtotal stays with them |

See [[Tables]].

## Templates for many brands

| New | What it does |
|---|---|
| `TemplateTheme`, `"@name"` | Colours and sizes named once and supplied per tenant |
| Parts, `TemplateResources.AddPart` | A letterhead or an address block kept once and used by many templates, with values of its own |
| `"auto"`, `"decimal"`, `"group"` | The new table features in JSON |
| `"fit"`, `"crop"` | The new image fits in JSON |

See [[Templates]].

## Pictures and fonts

- `ImageBox.Fit = ImageFit.Cover` fills a frame; `ImageBox.Crop` cuts the
  sides away first. `ImageBox.AspectRatio` keeps a frame's shape in a column of
  any width, and `ImageBox.Anchor` says which part of the picture it shows. See
  [[Fonts Images Barcodes]].
- `TrueTypeFont.MissingCharacters`, `FontFamily.Coverage` and
  `PdfDocument.FontUsage` find the letters a font lacks. See [[Diagnostics]].

## Knowing why a page ended

`FlowDocument.Diagnose()` reports every page's room and use, and why it
ended: what split or moved, at which row or line, the height it needed and the
room left. The report also says where every element landed
(`PageReport.Elements`) and what is too wide (`PageReport.Overflows`), and
`FlowDocument.DiagnoseAll` covers the sections of `RenderAll`. See
[[Diagnostics]].

## Documentation

- The [[API Reference]]: every public type and member, generated from the
  code and kept in step with it by a test.
- Examples that are compiled and run by the test suite, across the wiki.
- New pages: [[Concepts]], [[Tables]], [[Reading]], [[Diagnostics]],
  [[Security Model]], [[Cookbook]], [[Cookbook Existing Files]],
  [[Performance]], [[Migrating from PDFsharp]] and [[Glossary]].

## Fixed

- A stream with decoding parameters no image has could hang the reader, and
  an object stream claiming billions of objects could exhaust the memory. Both
  are now treated as damage.
- AES-256 files of revision 5 (Adobe's extension to PDF 1.7) open with their
  password.

## Upgrading from 1.1

Update the packages. Code compiled against 1.1.0 keeps working, and documents
come out the same. To use a new feature, opt in where you need it.

One behaviour changes on purpose: `PdfSigner` now refuses, with
`InvalidOperationException`, to sign a field that an earlier signature locked
or a document certified with no changes allowed. In 1.1 it signed, and the
result was a file whose earlier signature no longer stood. Adding validation
data and document timestamps is still allowed. If your application signs
files it receives, catch the exception and tell the user why the file cannot
be signed.

1.2 also closes holes in signature verification that 1.0 and 1.1 have, so
some files 1.1 called valid are no longer. The most serious is a forged file
that 1.1 reported as intact and whole while it showed pages nobody signed; see
the [changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md),
under Security. Two of these changes can touch working code:

- When you pass `PdfVerificationOptions.TrustedRoots`, include the root of
  your time-stamping authority. A timestamp now proves a time only when its
  authority chains to one of the roots; without it, a certificate revoked
  after signing counts as revoked.
- Links, form fields and barcodes refuse NaN and infinite numbers when you
  call them, and barcodes refuse null, where 1.1 wrote them into the file.
