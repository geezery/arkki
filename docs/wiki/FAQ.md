# FAQ

Short answers, with a link to the page that says more.

<!-- contents: full -->
- [The library](#the-library)
  - [What is Arkki?](#what-is-arkki)
  - [What licence is it under, and can I use it in a closed-source app?](#what-licence-is-it-under-and-can-i-use-it-in-a-closed-source-app)
  - [Which .NET does it need?](#which-net-does-it-need)
  - [Which platforms?](#which-platforms)
  - [What does it depend on?](#what-does-it-depend-on)
  - [Why doesn't it use the fonts installed on the machine?](#why-doesnt-it-use-the-fonts-installed-on-the-machine)
  - [Is the output really the same every time?](#is-the-output-really-the-same-every-time)
  - [Is it thread-safe?](#is-it-thread-safe)
  - [How fast is it?](#how-fast-is-it)
- [What it can do](#what-it-can-do)
  - [Can it convert HTML to PDF?](#can-it-convert-html-to-pdf)
  - [Can it redact?](#can-it-redact)
  - [Can it turn a page into a picture?](#can-it-turn-a-page-into-a-picture)
  - [Does it do Arabic and Hebrew?](#does-it-do-arabic-and-hebrew)
  - [What is not included?](#what-is-not-included)
  - [Can I use a vector logo, or an SVG?](#can-i-use-a-vector-logo-or-an-svg)
  - [Can it make accessible documents (tagged PDF, PDF/UA)?](#can-it-make-accessible-documents-tagged-pdf-pdfua)
  - [Can I archive invoices with their XML?](#can-i-archive-invoices-with-their-xml)
  - [Can it make a Factur-X or ZUGFeRD invoice?](#can-it-make-a-factur-x-or-zugferd-invoice)
  - [Can it read the XML out of an invoice I received?](#can-it-read-the-xml-out-of-an-invoice-i-received)
  - [Can a signature be visible, long-term, or made with a key on a device?](#can-a-signature-be-visible-long-term-or-made-with-a-key-on-a-device)
  - [Which form fields can it handle?](#which-form-fields-can-it-handle)
  - [Can form fields hold Polish, Czech, Greek or Cyrillic text?](#can-form-fields-hold-polish-czech-greek-or-cyrillic-text)
  - [Can I tell whether a signed contract was changed after it was signed?](#can-i-tell-whether-a-signed-contract-was-changed-after-it-was-signed)
  - [Can I find text that a PDF draws in pieces, or that wraps onto the next line?](#can-i-find-text-that-a-pdf-draws-in-pieces-or-that-wraps-onto-the-next-line)
  - [I'm moving from PDFsharp or MigraDoc. Where do I start?](#im-moving-from-pdfsharp-or-migradoc-where-do-i-start)
  - [Can I make a filled form uneditable?](#can-i-make-a-filled-form-uneditable)
  - [Can I fill a form that is already signed?](#can-i-fill-a-form-that-is-already-signed)
- [Trust and safety](#trust-and-safety)
  - [Which encryption does it write and read?](#which-encryption-does-it-write-and-read)
  - [Will Adobe Reader show my signature as trusted?](#will-adobe-reader-show-my-signature-as-trusted)
  - [Is it safe to open files from strangers?](#is-it-safe-to-open-files-from-strangers)
- [Finding your way](#finding-your-way)
  - [Does it ship hyphenation dictionaries?](#does-it-ship-hyphenation-dictionaries)
  - [Is there a complete example?](#is-there-a-complete-example)
  - [Where is the full API?](#where-is-the-full-api)
  - [How do I build and test it myself?](#how-do-i-build-and-test-it-myself)
  - [Where do I report a bug or a security problem?](#where-do-i-report-a-bug-or-a-security-problem)

## The library

### What is Arkki?

A PDF library for .NET in pure managed C#: it creates documents with a
paginating layout engine, opens and edits existing files, fills and creates
forms, encrypts, and signs. The name is Finnish for a sheet of paper.

### What licence is it under, and can I use it in a closed-source app?

Arkki is under the Mozilla Public License 2.0, which lets you use it in
closed-source and commercial applications; if you change Arkki's own source
files and distribute the result, those files stay under the MPL and their
source must be made available. That is a summary and not legal advice: the
[licence text](https://github.com/geezery/arkki/blob/main/LICENSE) is what
counts. The Liberation Sans fonts under `samples/fonts` are licensed separately
under the SIL Open Font License 1.1.

### Which .NET does it need?

.NET 10.

### Which platforms?

Windows, Linux and macOS. Everything is managed code on .NET's own APIs: no
System.Drawing, no native binaries, no browser engine.

### What does it depend on?

The core package, `Arkki.Pdf`, has no dependencies. `Arkki.Pdf.Signing` adds
only Microsoft's `System.Security.Cryptography.Pkcs`, and `Arkki.Pdf.Invoicing` nothing.

### Why doesn't it use the fonts installed on the machine?

Because then the same code would make different documents on different
machines. Fonts are loaded from bytes you pass in and embedded in the file, so
a document looks the same wherever it is made and wherever it is opened. Ship
the font files with your application.

### Is the output really the same every time?

Yes. Output is deterministic: the same input gives the same bytes. Set
`doc.Info.CreationDate`, since an unset one takes the current time, and expect
encrypted files to differ: their keys and salts are random by design. See
[[Concepts]].

### Is it thread-safe?

Fonts (`TrueTypeFont`) and images (`PdfImage`) are immutable and safe to share
across threads. A `PdfDocument` or a `PdfReader` is used by one thread at a
time. Build documents in parallel freely, one document per thread.

### How fast is it?

A 50 000-row table lays out to 1 021 pages in about 1.2 s and 1.5 MB on a
two-core cloud VM. The three-page sample invoice renders in about 5 ms at
roughly 100 kB including the logo and two subset fonts.

## What it can do

### Can it convert HTML to PDF?

No. There is no browser engine in Arkki. You build the document from layout
elements; see [[Layout]]. A layout that has to live in a database and not in
code is a JSON template; see [[Templates]].

### Can it redact?

Yes: `PdfRedactor.Redact` removes text, images and drawings from marked areas of
an existing file, not only from view. See [[Editing and Merging]].

### Can it turn a page into a picture?

Yes, to PNG, JPEG or pixels: `PdfReader.RenderPage`. See [[Pages as Pictures]]. It does not turn pictures into
text (OCR).

### Does it do Arabic and Hebrew?

Yes, text and layout: see [[Right-to-left text|Right-to-Left-Text]].

### What is not included?

Shaping of Indic scripts, and tagging the pages of an untagged PDF. In forms: push
buttons, JavaScript actions, calculated fields and XFA forms. In signing: RSA-PSS
signatures, signature policies, and signing encrypted PDFs; the full list
is on [[Encryption and Signing]]. Annotations other than links and form fields
are read but not written.

### Can I use a vector logo, or an SVG?

Yes, both. `PdfGraphic.FromSvg` makes a graphic of an SVG file, and
`PdfGraphic.Load` of a page of a PDF; either is drawn like an image and stays
vector. A letterhead goes under every page the same way. An SVG file with
filters or other effects Arkki does not draw is refused: export that one to PDF
from the drawing program. See [[Fonts Images Barcodes]].

### Can it make accessible documents (tagged PDF, PDF/UA)?

Yes, new ones. Set `PdfDocument.PdfUA1` before drawing, mark the headings and
describe the pictures; the rest of the structure comes from the layout, and
saving refuses what PDF/UA-1 does not allow. The tags of a file you open are kept
when you edit, merge, split, stamp, flatten or redact it. See [[Accessibility]].

### Can I archive invoices with their XML?

Yes, for new documents. Set `PdfDocument.PdfA` to `PdfAProfile.A3b` or `A3u`
before saving and attach the XML as `application/xml`. An archive without
attachments can be `A2b` or `A2u`. A tagged one is `A2a` or `A3a`, which you set
before drawing. See the
[PDF/A example](https://github.com/geezery/arkki#archive-new-documents-as-pdfa) for the supported content and how to run veraPDF.

### Can it make a Factur-X or ZUGFeRD invoice?

Yes, with the package `Arkki.Pdf.Invoicing`: `InvoicePdf.Embed` writes the XML and
puts it inside a PDF/A-3 file, one `InvoicePdf.Render` made or your own, in any of
the five profiles from Minimum to Extended. The same invoice can be written as
Finvoice, TEAPPSXML, the Estonian e-invoice, Peppol BIS and XRechnung. See [[E-Invoices]].
If your system already has the XML, attach it yourself: the
[Factur-X sample](https://github.com/geezery/arkki/tree/main/samples/Arkki.Samples.FacturX)
shows how.

### Can it read the XML out of an invoice I received?

Yes. `InvoiceXml.Read` (`Arkki.Pdf.Invoicing`) takes the PDF and gives the invoice as
an object, see [[E-Invoices]]. For the bytes alone, `PdfReader.GetAttachments()` lists
the embedded files, and each one's `Data` has them. See [[Editing and Merging]].

### Can a signature be visible, long-term, or made with a key on a device?

Yes to all three. A signature can be drawn on its page with text, a picture
and your own font; a signed file can be taken to PAdES B-LT and B-LTA with
validation data and document timestamps; and the key can stay on a smart card,
in an HSM or with a signing service. See [[Encryption and Signing]].

### Which form fields can it handle?

Text fields, check boxes, radio buttons, combo boxes and list boxes are read,
filled and created; see [[Forms]].

### Can form fields hold Polish, Czech, Greek or Cyrillic text?

Yes: set `doc.Form.FieldFont` (or `form.FieldFont` inside `PdfForm.Fill`) to a
TrueType font that has the letters. Without it, fields are drawn in Helvetica
with Western European letters only. See [[Forms]].

### Can I tell whether a signed contract was changed after it was signed?

Yes. `PdfSignatureVerifier.Verify` reports for every signature whether what was
added after it is allowed by the file's certification and field locks
(`LaterChanges`), and why not when it is not. See [[Encryption and Signing]].

### Can I find text that a PDF draws in pieces, or that wraps onto the next line?

Yes: `PdfReader.SearchText`. See [[Reading]].

### I'm moving from PDFsharp or MigraDoc. Where do I start?

[[Migrating from PDFsharp]] maps their classes to Arkki's.

### Can I make a filled form uneditable?

Yes: `doc.Form.Flatten()` paints the values into the pages and removes the
fields. See [[Forms]].

### Can I fill a form that is already signed?

Yes, with `PdfForm.Fill`, which appends the values to the file so its
signatures stay valid, as long as they allow form filling. See [[Forms]].

## Trust and safety

### Which encryption does it write and read?

It writes AES-256 (PDF 2.0, revision 6) and reads every standard security
handler revision: RC4 40/128-bit, AES-128 and AES-256. See
[[Encryption and Signing]].

### Will Adobe Reader show my signature as trusted?

When the certificate comes from a CA the viewer trusts (for Adobe, the AATL or
EU trusted lists). A certificate you issued yourself gives a valid but
untrusted signature.

### Is it safe to open files from strangers?

The reader is hardened for that. A file that cannot be read fails with
`InvalidDataException`, `PdfPasswordException` or `NotSupportedException`,
never with another exception or a hang. The test suite mutates every sample
file thousands of times and tries hand-made traps: deep nesting, reference
cycles, huge counts and lengths, and a decompression bomb (streams decoding
past 256 MB are refused). `PdfReaderOptions` sets tighter limits for a service,
and `GetActiveContent` reports scripts, links and attachments before a person
opens the file. See [[Security Model]].

## Finding your way

### Does it ship hyphenation dictionaries?

No. Soft hyphens and a compound word's own hyphen are break points, and you can
plug in language rules with `IHyphenator`.

### Is there a complete example?

The [samples folder](https://github.com/geezery/arkki/tree/main/samples) shows
a complete Finnish Finvoice invoice with the credit transfer form, its bank
barcode and its payment QR code, the same invoice as a Factur-X hybrid, and an
account statement of several pages made from one JSON template.
They are examples to copy, not part of the library.

### Where is the full API?

In the [[API Reference]], generated from the code, and in your IDE: the
packages ship their documentation.

### How do I build and test it myself?


```
dotnet build Arkki.slnx -c Release
dotnet run -c Release --project tests/Arkki.Tests
```

### Where do I report a bug or a security problem?

Bugs go to [issues](https://github.com/geezery/arkki/issues). For a
vulnerability, use
[private vulnerability reporting](https://github.com/geezery/arkki/security/advisories/new)
and not a public issue.
