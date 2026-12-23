# FAQ

**What is Arkki?**
A PDF library for .NET in pure managed C#: it creates documents with a
paginating layout engine, opens and edits existing files, fills and creates
forms, encrypts, and signs. The name is Finnish for a sheet of paper.

**What licence is it under, and can I use it in a closed-source app?**
Arkki is under the Mozilla Public License 2.0, which lets you use it in
closed-source and commercial applications; if you change Arkki's own source
files and distribute the result, those files stay under the MPL and their
source must be made available. That is a summary and not legal advice: the
[licence text](https://github.com/geezery/arkki/blob/main/LICENSE) is what
counts. The Liberation Sans fonts under `samples/fonts` are licensed separately
under the SIL Open Font License 1.1.

**Which .NET does it need?**
.NET 10.

**Which platforms?**
Windows, Linux and macOS. Everything is managed code on .NET's own APIs: no
System.Drawing, no native binaries, no browser engine.

**What does it depend on?**
The core package, `Arkki.Pdf`, has no dependencies. `Arkki.Pdf.Signing` adds
only Microsoft's `System.Security.Cryptography.Pkcs`.

**Why doesn't it use the fonts installed on the machine?**
Because then the same code would make different documents on different
machines. Fonts are loaded from bytes you pass in and embedded in the file, so
a document looks the same wherever it is made and wherever it is opened. Ship
the font files with your application.

**Is the output really the same every time?**
Yes. Output is deterministic: the same input gives the same bytes. Set
`doc.Info.CreationDate`, since an unset one takes the current time, and expect
encrypted files to differ: their keys and salts are random by design. See
[[Concepts]].

**Is it thread-safe?**
Fonts (`TrueTypeFont`) and images (`PdfImage`) are immutable and safe to share
across threads. A `PdfDocument` or a `PdfReader` is used by one thread at a
time. Build documents in parallel freely, one document per thread.

**How fast is it?**
A 50 000-row table lays out to 1 021 pages in about 1.2 s and 1.5 MB on a
two-core cloud VM. The three-page sample invoice renders in about 5 ms at
roughly 100 kB including the logo and two subset fonts.

**Can it convert HTML to PDF?**
No. There is no browser engine in Arkki. You build the document from layout
elements; see [[Layout]]. A layout that has to live in a database and not in
code is a JSON template; see [[Templates]].

**Can it redact?**
Yes: `PdfRedactor.Redact` removes text, images and drawings from marked areas of
an existing file, not only from view. See [[Editing and Merging]].

**What is not included?**
Right-to-left and complex-script shaping (Arabic, Indic), keeping the tags of an
opened tagged PDF, rendering pages to images, and SVG. In forms: push
buttons, JavaScript actions, calculated fields and XFA forms. In signing: RSA-PSS with an
external signer, signature policies, and signing encrypted PDFs; the full list
is on [[Encryption and Signing]]. Annotations other than links and form fields
are read but not written.

**Can I use a vector logo, or an SVG?**
As a PDF. Export the logo to PDF from the drawing program and load the page
with `PdfGraphic.Load`; it is drawn like an image and stays vector. A
letterhead goes under every page the same way. SVG files themselves are not
read. See [[Fonts Images Barcodes]].

**Can it make accessible documents (tagged PDF, PDF/UA)?**
Yes, new ones. Set `PdfDocument.PdfUA1` before drawing, mark the headings and
describe the pictures; the rest of the structure comes from the layout, and
saving refuses what PDF/UA-1 does not allow. See [[Accessibility]].

**Can I archive invoices with their XML?**
Yes, for new documents. Set `PdfDocument.PdfA` to `PdfAProfile.A3b` or `A3u`
before saving and attach the XML as `application/xml`. An archive without
attachments can be `A2b` or `A2u`, and a tagged one `A2a` or `A3a`. See the [PDF/A example](https://github.com/geezery/arkki#archive-new-documents-as-pdfa)
for the supported content and how to run veraPDF.

**Can it make a Factur-X or ZUGFeRD invoice?**
The library has the hooks and a sample puts them together: a PDF/A-3b document,
the XML attached with the relationship `Alternative`, and the standard's
properties in the XMP metadata with their schema description. See the
[Factur-X sample](https://github.com/geezery/arkki/tree/main/samples/Arkki.Samples.FacturX).
Arkki does not write or validate the invoice XML itself; that comes from your
invoicing system.

**Can it read the XML out of an invoice I received?**
Yes. `PdfReader.GetAttachments()` lists the embedded files, and each one's
`Data` gives its bytes. See [[Editing and Merging]].

**Can a signature be visible, long-term, or made with a key on a device?**
Yes to all three. A signature can be drawn on its page with text, a picture
and your own font; a signed file can be taken to PAdES B-LT and B-LTA with
validation data and document timestamps; and the key can stay on a smart card,
in an HSM or with a signing service. See [[Encryption and Signing]].

**Which form fields can it handle?**
Text fields, check boxes, radio buttons, combo boxes and list boxes are read,
filled and created; see [[Forms]].

**Can form fields hold Polish, Czech, Greek or Cyrillic text?**
Yes: set `doc.Form.FieldFont` (or `form.FieldFont` inside `PdfForm.Fill`) to a
TrueType font that has the letters. Without it, fields are drawn in Helvetica
with Western European letters only. See [[Forms]].

**Can I tell whether a signed contract was changed after it was signed?**
Yes. `PdfSignatureVerifier.Verify` reports for every signature whether what was
added after it is allowed by the file's certification and field locks
(`LaterChanges`), and why not when it is not. See [[Encryption and Signing]].

**Can I find text that a PDF draws in pieces, or that wraps onto the next line?**
Yes: `PdfReader.SearchText`. See [[Reading]].

**I'm moving from PDFsharp or MigraDoc. Where do I start?**
[[Migrating from PDFsharp]] maps their classes to Arkki's.

**Can I make a filled form uneditable?**
Yes: `doc.Form.Flatten()` paints the values into the pages and removes the
fields. See [[Forms]].

**Can I fill a form that is already signed?**
Yes, with `PdfForm.Fill`, which appends the values to the file so its
signatures stay valid, as long as they allow form filling. See [[Forms]].

**Which encryption does it write and read?**
It writes AES-256 (PDF 2.0, revision 6) and reads every standard security
handler revision: RC4 40/128-bit, AES-128 and AES-256. See
[[Encryption and Signing]].

**Will Adobe Reader show my signature as trusted?**
When the certificate comes from a CA the viewer trusts (for Adobe, the AATL or
EU trusted lists). A certificate you issued yourself gives a valid but
untrusted signature.

**Is it safe to open files from strangers?**
The reader is hardened for that. A file that cannot be read fails with
`InvalidDataException`, `PdfPasswordException` or `NotSupportedException`,
never with another exception or a hang. The test suite mutates every sample
file thousands of times and tries hand-made traps: deep nesting, reference
cycles, huge counts and lengths, and a decompression bomb (streams decoding
past 256 MB are refused). `PdfReaderOptions` sets tighter limits for a service,
and `GetActiveContent` reports scripts, links and attachments before a person
opens the file. See [[Security Model]].

**Does it ship hyphenation dictionaries?**
No. Soft hyphens and a compound word's own hyphen are break points, and you can
plug in language rules with `IHyphenator`.

**Is there a complete example?**
The [samples folder](https://github.com/geezery/arkki/tree/main/samples) shows
a complete Finnish Finvoice invoice with the credit transfer form, its bank
barcode and its payment QR code, and the same invoice as a Factur-X hybrid.
They are examples to copy, not part of the library.

**Where is the full API?**
In the [[API Reference]], generated from the code, and in your IDE: the
packages ship their documentation.

**How do I build and test it myself?**

```
dotnet build Arkki.slnx -c Release
dotnet run -c Release --project tests/Arkki.Tests
```

**Where do I report a bug or a security problem?**
Bugs go to [issues](https://github.com/geezery/arkki/issues). For a
vulnerability, use
[private vulnerability reporting](https://github.com/geezery/arkki/security/advisories/new)
and not a public issue.
