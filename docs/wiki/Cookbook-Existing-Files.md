# Cookbook: existing files

Short recipes for PDF files you already have. Each is compiled and run by Arkki's tests.
Files are byte arrays here: `File.ReadAllBytes(path)` reads one, and
`File.WriteAllBytes(path, bytes)` writes the result.

```csharp
using Arkki.Pdf;
using Arkki.Pdf.Reading;
// The signature recipes need the package Arkki.Pdf.Signing and these:
using Arkki.Pdf.Signing;
using System.Security.Cryptography.X509Certificates;
```

**Receive:**
[check a file](#check-a-received-file-before-anyone-opens-it) ·
[invoice XML](#read-the-invoice-xml-out-of-a-factur-x-file) ·
[one box on every page](#read-the-same-box-on-every-page) ·
[search many files](#find-which-files-mention-a-text) ·
[comments](#list-the-reviewers-comments) ·
[page sizes](#find-pages-that-are-not-a4)

**Change:**
[merge](#merge-files-with-a-bookmark-for-each) ·
[split](#split-a-file-by-its-page-labels) ·
[stamp](#stamp-copy-on-every-page) ·
[fill and flatten](#fill-a-form-and-make-it-final) ·
[new password](#replace-an-old-password-with-strong-encryption) ·
[smaller](#make-a-file-smaller)

To remove text or pictures for good, see redaction in [[Editing and Merging]].

**Sign:**
[place a field](#put-a-signature-field-next-to-a-label) ·
[two signers](#have-two-people-sign-one-file) ·
[verify](#verify-and-report-the-signatures) ·
[archive](#make-a-signature-last-b-lta)

## Check a received file before anyone opens it

Use it at the door: for mail attachments, uploads and invoices from new suppliers.

<!-- snippet: files-check -->
```csharp
PdfReader reader = PdfReader.Open(received, new PdfReaderOptions
{
    MaxPages = 1000,
    MaxTotalDecodedBytes = 256L * 1024 * 1024,
});
PdfActiveContent report = reader.GetActiveContent();

if (!report.IsComplete) Console.WriteLine("A part of the file cannot be read.");
foreach (PdfActiveContentItem item in report.Items.Where(i => i.Kind != PdfActiveContentKind.Uri))
    Console.WriteLine(item);
```

Links to web addresses are left out of this list, because most documents have some. What
to make of each finding is told in [[Reading]].

## Read the invoice XML out of a Factur-X file

Use it when an invoice arrives as a hybrid PDF (Factur-X, ZUGFeRD, XRechnung) and your
system wants the data, not the picture.

<!-- snippet: files-invoice-xml -->
```csharp
PdfReader reader = PdfReader.Open(received);
PdfAttachment? invoice = reader.GetAttachments()
    .FirstOrDefault(a => a.Name.ToLowerInvariant()
        is "factur-x.xml" or "zugferd-invoice.xml" or "xrechnung.xml");
byte[]? xml = invoice?.Data;        // null: an ordinary PDF, without data for a program
```

To get the invoice as an object and not as bytes, give the PDF to `InvoiceXml.Read`: see [[E-Invoices]].

The XML is a stranger's data as well: read it with a parser that does not follow external
entities, which is .NET's default.

## Read the same box on every page

Use it for forms and invoices of one layout, where the number is always in the same place.

<!-- snippet: files-box-every-page -->
```csharp
var numberBox = new PdfBox(X: 135, Y: 45, Width: 120, Height: 22);     // points from the top-left corner

PdfReader reader = PdfReader.Open(batch);
for (int page = 0; page < reader.PageCount; page++)
{
    string number = reader.ExtractText(page, numberBox).Trim();
    Console.WriteLine($"page {page + 1}: {number}");
}
```

To find the box once, print `reader.SearchText("12345")[0].Boxes[0]` for a page whose
number you know, and add a margin.

## Find which files mention a text

Use it to search an archive without an index. A file that cannot be read is reported, and
the search goes on.

<!-- snippet: files-search-many -->
```csharp
foreach (var (name, pdf) in archive)
{
    try
    {
        var pages = PdfReader.Open(pdf)
            .SearchText("konepaja oy", new PdfTextSearchOptions { IgnoreCase = true })
            .Select(m => m.PageIndex + 1).Distinct().ToList();
        if (pages.Count > 0) Console.WriteLine($"{name}: page {string.Join(", ", pages)}");
    }
    catch (Exception e) when (e is InvalidDataException or PdfPasswordException or NotSupportedException)
    {
        Console.WriteLine($"{name}: not read, {e.Message}");
    }
}
```

## List the reviewers' comments

Use it to gather a review round into one list, with the text each comment is about.

<!-- snippet: files-comments -->
```csharp
PdfReader reader = PdfReader.Open(reviewed);
for (int page = 0; page < reader.PageCount; page++)
{
    foreach (PdfAnnotationInfo note in reader.GetAnnotations(page))
    {
        if (note.Kind is PdfAnnotationKind.Link or PdfAnnotationKind.Widget) continue;
        if (note.Contents is null) continue;
        string about = string.Join(" ", note.Boxes.Select(b => reader.ExtractText(page, b)));
        string marked = about.Length > 0 ? $" (about \"{about}\")" : "";
        Console.WriteLine($"Page {page + 1}, {note.Author}: {note.Contents}{marked}");
    }
}
```

## Find pages that are not A4

Use it before printing. It looks at the finished size of each page as a viewer turns it.

<!-- snippet: files-page-sizes -->
```csharp
PdfReader reader = PdfReader.Open(pdf);
for (int page = 0; page < reader.PageCount; page++)
{
    PdfPageBoxes boxes = reader.GetPageBoxes(page);
    double width = boxes.TrimBox.Width, height = boxes.TrimBox.Height;
    if (boxes.Rotation is 90 or 270) (width, height) = (height, width);
    bool a4 = Math.Abs(width - 595.28) < 3 && Math.Abs(height - 841.89) < 3;   // 1 mm either way
    if (!a4) Console.WriteLine($"Page {page + 1} is {width} x {height} points, not A4.");
}
```

## Merge files with a bookmark for each

Use it to hand over a bundle: a reader finds each document in the viewer's side panel.

<!-- snippet: files-merge-bookmarks -->
```csharp
var doc = new PdfDocument();
foreach (var (title, pdf) in files)
{
    IReadOnlyList<PdfPage> pages = doc.ImportPages(PdfReader.Open(pdf));
    doc.Outline.Add(title, pages[0]);
}
byte[] merged = doc.ToArray();
```

The pages come as they are. The files' own bookmarks, attachments and page labels do not.

## Split a file by its page labels

Use it to take a manual apart into its preface, body and appendices, when its pages are
numbered "i", "1" and "A-1".

<!-- snippet: files-split-labels -->
```csharp
PdfReader reader = PdfReader.Open(manual);
IReadOnlyList<string> labels = reader.GetPageLabels()
    ?? throw new InvalidOperationException("The pages have no labels to split by.");

// "A-1" and "A-2" are the part "A-"; "1" and "2" the part "";
// "i" and "ii", which end in no digit, are "front".
static string Part(string label) => label.Length > 0 && char.IsAsciiDigit(label[^1])
    ? label.TrimEnd("0123456789".ToCharArray())
    : "front";

var parts = new Dictionary<string, byte[]>();
foreach (var part in Enumerable.Range(0, reader.PageCount).GroupBy(page => Part(labels[page])))
    parts[part.Key] = PdfDocument.ExtractPages(manual, [.. part]).ToArray();
```

## Stamp COPY on every page

Use it for anything that must not pass for the original. The stamp is part of the page.

<!-- snippet: files-stamp -->
```csharp
PdfDocument doc = PdfDocument.Open(pdf);
PdfFont font = doc.AddFont(fontFile);
foreach (PdfPage page in doc.Pages)
{
    PdfCanvas c = page.Canvas;                     // draws on top of what the page has
    c.Save();
    c.SetOpacity(0.15);
    c.TextRotated(font, 120, page.Width / 2 - 130, page.Height / 2 + 130, 45, "COPY");
    c.Restore();
}
byte[] stamped = doc.ToArray();
```

A stamp breaks earlier signatures, because the file is written anew.

## Fill a form and make it final

Use it when your system fills a form and nobody should edit the values afterwards.

<!-- snippet: files-fill-flatten -->
```csharp
PdfDocument doc = PdfDocument.Open(form);
doc.Form.SetValue("seller.name", "Konepaja Oy");
doc.Form.SetValue("price", "12 500 €");
doc.Form.Flatten();     // the values become page content; empty signature fields stay
byte[] finished = doc.ToArray();
```

For a file that is signed already, use `PdfForm.Fill` in place of this; see [[Forms]].

## Replace an old password with strong encryption

Use it for files protected years ago with RC4, which protects nothing today.

<!-- snippet: files-reencrypt -->
```csharp
PdfDocument doc = PdfDocument.Open(old, oldPassword);
doc.Encryption = new PdfEncryption(userPassword: newPassword);   // AES-256; null: no password
byte[] renewed = doc.ToArray();
```

The old file is still as weak as it was: delete the copies you control.

## Make a file smaller

Use it for files that were saved many times, or written by a program that does not compress.

<!-- snippet: files-smaller -->
```csharp
PdfDocument doc = PdfDocument.Open(pdf);
doc.CompressObjects = true;     // packs the objects that describe the document (PDF 1.5)
byte[] smaller = doc.ToArray();
```

Saving an opened file writes only what its pages use. Objects that nothing refers to and the earlier versions
of an updated file stay behind, objects with the same bytes are written once, and streams that were stored
without compression are compressed. `CompressObjects` packs what is left. A file from a careful program
gets a tenth smaller, and one written without compression a third or more.

Pictures are not made smaller and the fonts of the file are not cut down: they stay as they are, so the pages
look exactly as before. The result is a new file, which the signatures of the old one do not cover.

## Put a signature field next to a label

Use it to prepare a document another program made, without measuring where its lines are.

<!-- snippet: files-label-field -->
```csharp
PdfReader reader = PdfReader.Open(pdf);
var whole = new PdfTextSearchOptions { WholeWords = true };
PdfTextMatch? label = reader.SearchText("Total", whole).FirstOrDefault();
if (label is null) throw new InvalidOperationException("The label is not in the document.");

PdfDocument doc = PdfDocument.Open(pdf);
PdfBox box = label.Boxes[^1];
doc.Pages[label.PageIndex].AddSignatureField("approval", box.Right + 10, box.Y - 14, 180, 40);
byte[] prepared = doc.ToArray();
```

Do this before the first signature: it writes a new file.

## Have two people sign one file

Use it for approvals in turn. For a contract with fields to fill and lock on the way, see
[[Encryption and Signing]].

<!-- snippet: files-two-parties -->
```csharp
// Make the places to sign while the file is still unsigned: this step writes a new file.
PdfDocument doc = PdfDocument.Open(pdf);
PdfPage last = doc.Pages[^1];
last.AddSignatureField("first", 60, last.Height - 120, 200, 50);
last.AddSignatureField("second", 320, last.Height - 120, 200, 50);
byte[] prepared = doc.ToArray();

// Each signature is appended, so the first stays valid when the second is made.
byte[] once = PdfSigner.Sign(prepared, firstCert,
    new PdfSignatureOptions { FieldName = "first", Reason = "Approved" });
byte[] twice = PdfSigner.Sign(once, secondCert,
    new PdfSignatureOptions { FieldName = "second", Reason = "Approved" });
```

## Verify and report the signatures

Use it to show a person, or a log, what holds in a signed file.

<!-- snippet: files-signature-report -->
```csharp
IReadOnlyList<PdfSignatureInfo> signatures = PdfSignatureVerifier.Verify(received, trustedRoots);
if (signatures.Count == 0) Console.WriteLine("The file is not signed.");
foreach (PdfSignatureInfo s in signatures)
{
    // The authority vouches for the name in the certificate; SignerName is only what the signer wrote.
    string who = s.Certificate?.GetNameInfo(X509NameType.SimpleName, forIssuer: false) ?? "unknown";
    string kind = s.IsDocumentTimestamp ? "timestamp by" : "signed by";
    Console.WriteLine($"{s.FieldName}: {kind} {who}, level {s.Level}");
    Console.WriteLine($"  intact {s.IsIntact}, trusted {s.ChainTrusted}, revocation {s.Revocation}");
    Console.WriteLine($"  later changes {s.LaterChanges}");
    Console.WriteLine(s.TimestampTime is { } proven
        ? $"  existed at {proven:u}"
        : $"  says it was signed at {s.ClaimedSigningTime:u}, unproven");
    foreach (string problem in s.LaterChangeProblems.Prepend(s.Problem ?? "").Where(p => p.Length > 0))
        Console.WriteLine($"  {problem}");
}
```

`trustedRoots` are the root certificates you accept. For what each answer proves, see
[[Security Model]].

## Make a signature last (B-LTA)

Use it for contracts that are kept for years: the file then carries everything needed to
validate it after the authorities' servers are gone.

<!-- snippet: files-archive -->
```csharp
// signed: a signature with a timestamp (B-T). First the certificates and revocation answers
// go in the file (B-LT), then a timestamp over all of it (B-LTA).
byte[] longTerm = await PdfSigner.AddValidationDataAsync(signed, revocation, issuers);
byte[] archived = await PdfSigner.AddDocumentTimestampAsync(longTerm, authority);

PadesLevel level = PdfSignatureVerifier.Verify(archived, issuers)
    .First(s => !s.IsDocumentTimestamp).Level;
```

`authority` is an `HttpTimestampClient`, `revocation` an `HttpRevocationClient`, and
`issuers` the intermediate and root certificates of the signer and of the timestamp
authority. Sign with a timestamp: a signature made without one stays at `BaselineB`
whatever is added later. Add a new document timestamp before the authority's certificate
expires.
