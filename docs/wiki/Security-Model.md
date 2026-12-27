# Security model

What Arkki trusts, what it does not, its limits, and what a signature does and
does not prove. How to report a problem is in
[SECURITY.md](https://github.com/geezery/arkki/blob/main/SECURITY.md).

<!-- contents -->
**On this page:** [What is not trusted](#what-is-not-trusted) ·
[What the library never does](#what-the-library-never-does) ·
[Limits](#limits) ·
[Process files from the internet](#process-files-from-the-internet) ·
[Encryption](#encryption) ·
[What a signature proves](#what-a-signature-proves) ·
[What redaction removes](#what-redaction-removes) ·
[How this is tested](#how-this-is-tested)

## What is not trusted

| Input | Treated as | Ends in |
|---|---|---|
| A PDF file, signed or not | Hostile | `InvalidDataException`, `PdfPasswordException` or `NotSupportedException` |
| A font file | Hostile | `InvalidDataException` or `NotSupportedException` |
| A PNG or JPEG picture | Hostile | `InvalidDataException` or `NotSupportedException` |
| A JSON template and its data | Hostile | `InvalidDataException`, which names the place in the template |
| Certificates, revocation lists, OCSP responses and timestamps in a PDF | Hostile | A verdict in `PdfSignatureInfo` |
| What your code passes: numbers, names, options | A mistake, if wrong | `ArgumentException` and its kin, at once |
| The callbacks and clients you give (`Draw`, `IExternalSigner`, `IRevocationClient`) | Yours | Their exceptions reach you |

Text that comes out of a file is still the file's: titles, authors, addresses, names of
attachments. Escape it before you put it in a web page, and never use an attachment's name as a
path.

## What the library never does

- **No files.** `Arkki.Pdf` works on the bytes and streams you hand it. It does not look
  for fonts on the machine.
- **No network.** Only two classes call out, both in `Arkki.Pdf.Signing`, both only when
  you make one and hand it your own `HttpClient`: `HttpTimestampClient` and
  `HttpRevocationClient`. Verifying with `Verify` fetches nothing.
- **E-invoices** are read without document type definitions, so an entity cannot expand or
  open anything, and links in them are not followed. Reading and checking an invoice does not
  tell who sent it: compare the account number with one you know. See [[E-Invoices]].
- **No scripts.** JavaScript, launch actions and form calculations in a file are never
  run. `GetActiveContent` reports them.
- **No native code**, no `unsafe` code and no calls into the system's libraries by the
  library's own code. .NET's cryptography uses the operating system's.
- **No hidden clock in documents.** The one time a saved document takes from the clock is
  its creation date, when you leave `Info.CreationDate` unset. A signature takes its
  claimed time so when `SigningTime` is unset.
- **No settings from the machine.** Language and region do not change the output.
- **No logging and no telemetry.**

Set the creation date and the same input gives the same bytes everywhere. There are two
exceptions, because their security needs chance: an encrypted file, and a signature with an
elliptic-curve key or a timestamp.

## Limits

They are far above any real document. Those marked "can be tightened" are properties of
`PdfReaderOptions`; see [[Reading]] for values that suit a web service.

### PDF files

| What | Limit | Over it | Where |
|---|---|---|---|
| One stream, decoded | 256 MB, can be tightened | Refused | `Reading/ReaderLimits.cs` |
| All streams, decoded | None, can be set | Refused | `Reading/PdfReaderOptions.cs` |
| Pages | None, can be set | Refused | `Reading/PdfReaderOptions.cs` |
| Objects in a cross-reference | 10 000 000, can be tightened | Refused | `Reading/ReaderLimits.cs` |
| Arrays and dictionaries inside one another | 256, can be tightened | Refused | `Reading/ReaderLimits.cs` |
| Characters on a page | 4 000 000, can be tightened | Refused | `Reading/ReaderLimits.cs` |
| Depth of the page tree | 64 | Left out | `Reading/ReaderLimits.cs` |
| Name and number trees: entries, depth | 1 000 000, 32 | Left out | `Reading/ReaderLimits.cs` |
| Bookmarks: count, depth | 200 000, 64 | Left out | `Reading/ReaderLimits.cs` |
| Annotations on a page | 100 000 | Left out | `Reading/ReaderLimits.cs` |
| Form fields: depth, options of one field | 32, 100 000 | Left out | `Reading/ReaderLimits.cs` |
| Drawings inside drawings, when text is read: depth, count | 12, 100 000 on a page | Left out | `Reading/ReaderLimits.cs` |
| Saved graphics states on a page | 256 | Not saved | `Reading/ReaderLimits.cs` |
| A page as a picture: pixels | 50 000 000, can be set to 400 000 000 | Refused | `Rendering/PdfRenderOptions.cs` |
| A page as a picture: work | 400 million steps and 400 for each pixel; real pages take some thirty for each pixel | Refused | `Rendering/RenderBudget.cs` |
| A page as a picture: clips, masks and layers kept at once | 32 MB and 32 bytes for each pixel | Refused | `Rendering/RenderBudget.cs` |
| A page as a picture: one path, one stroked line | 2 000 000 points, 8 000 000 points of its outline | Refused | `Rendering/PageRenderer.Paths.cs`, `Rendering/Raster/Stroker.cs` |
| A page as a picture: forms inside forms, forms painted | 12, 100 000 | Left out and reported | `Reading/ReaderLimits.cs` |
| Active content: findings, steps, one script | 100 000, 1 000 000, 16 MB | `IsComplete` is false | `Reading/ActiveContentReader.cs` |
| Redaction: operands before one operator | 4 096 | Refused | `Redaction/ContentTokenizer.cs` |
| Redaction: a JPEG blanked in part | 67 108 864 coefficients | The image is removed whole | `Redaction/JpegBlanker.cs` |
| Field names in one signature's lock | 100 000 | Refused (`InvalidDataException`) | `Forms/FormLocks.cs` |

### Fonts, pictures and templates

| What | Limit | Over it | Where |
|---|---|---|---|
| Work in one layout table of a font (kerning, ligatures) | 4 000 000 entries | Refused | `Fonts/TableReader.cs` |
| Pixels a PNG claims | What its data can hold: about 1 100 bytes of pixels for each byte of data | Refused before memory is taken | `Images/PdfImage.Png.cs` |
| A page's side | 14 400 points (5.08 m) | Refused | `Document/PdfPage.cs` |
| A template's JSON | 4 MiB | Refused | `Layout/Templates/DocumentTemplate.cs` |
| Elements inside one another in a template | 64 | Refused | `Layout/Templates/TemplateScope.cs` |
| Elements, rows and repeated items in one document | 250 000 | Refused | `Layout/Templates/TemplateScope.cs` |
| Characters after the placeholders are filled | 16 000 000 | Refused | `Layout/Templates/TemplateScope.cs` |
| A length in a template | 100 000 points | Refused | `Layout/Templates/TemplateNode.cs` |

A small PNG can still ask for a thousand times its size in memory. Limit the size of
pictures you take from strangers.

### Signatures

| What | Limit | Over it | Where |
|---|---|---|---|
| Signatures checked in one file | 500 | Listed with `IsIntact` false | `PdfSignatureVerifier.cs` |
| Bytes of a file's versions: read to judge updates, opened to find each signature | 64 MB, 1 GB | `LaterChanges` is `Unknown` | `Internal/Changes/LaterChanges.cs` |
| Updates after the first signature | 500 | `LaterChanges` is `Unknown` | `Internal/Changes/RevisionChain.cs` |
| Updates times objects | 5 000 000 | `Unknown` | `Internal/Changes/RevisionChain.cs` |
| Steps in judging one update | 3 000 000 | `Unknown` | `Internal/Changes/UpdateJudge.cs` |
| Certificates, lists and responses, of each kind, in the file | 2 000 | Left out, and said in `Problem` | `Internal/SignatureStore.cs` |
| One answer downloaded by `HttpRevocationClient` | 32 MB, or the client's `MaxResponseContentBufferSize` when lower | No answer | `HttpRevocationClient.cs` |

## Process files from the internet

1. Limit the size of the upload before you read it.
2. Open it with limits, and check it for active content.
3. Catch the three exceptions around everything you do with the file, not only `Open`.
   `PdfRedactor.Redact` can also end in `InvalidOperationException`, when its own check of
   the new file fails.
4. Run it where a mistake is cheap: with a limit on memory and time for the process or
   the container. Reading cannot be cancelled halfway, so a time limit has to come from
   outside.
5. Do not serve the file back from the address of your own application without
   `Content-Disposition: attachment`.

<!-- snippet: security-upload -->
```csharp
// The answer is the text, or the reason for turning the file away.
static (string? Text, string? Refused) ReadUpload(Stream upload)
{
    // Never read an upload to its end before you know its size: 20 MB is plenty for a document.
    const int MaxFile = 20 * 1024 * 1024;
    var file = new MemoryStream();
    var buffer = new byte[81920];
    for (int n; (n = upload.Read(buffer)) > 0;)
    {
        if (file.Length + n > MaxFile) return (null, "The file is too large.");
        file.Write(buffer, 0, n);
    }
    file.Position = 0;
    try
    {
        PdfReader reader = PdfReader.Open(file, new PdfReaderOptions
        {
            MaxPages = 500,
            MaxObjects = 200_000,
            MaxDecodedStreamBytes = 32 * 1024 * 1024,
            MaxTotalDecodedBytes = 256L * 1024 * 1024,
            MaxNestingDepth = 64,
            MaxCharactersPerPage = 200_000,
        });
        PdfActiveContent active = reader.GetActiveContent();
        if (!active.IsComplete || active.HasJavaScript
            || active.HasLaunchActions || active.HasEmbeddedFiles)
            return (null, "The file holds more than pages.");
        return (reader.ExtractText(), null);
    }
    catch (PdfPasswordException) { return (null, "The file needs a password."); }
    catch (InvalidDataException) { return (null, "The file is damaged or too heavy."); }
    catch (NotSupportedException) { return (null, "The file uses something that is not read here."); }
}
```

To keep nothing of the file but its pages, import them into a new document with
`PdfDocument.Merge([bytes])`: bookmarks, attachments and document scripts are left
behind. Annotations and form fields come along with their pages, and so do the actions in
them: run `GetActiveContent` on the result.

### Verify signatures from strangers

A certificate names the addresses to ask about revocation, and whoever made the file chose
the certificate. A server that follows them can be made to call addresses inside its own
network. Let it reach the authorities you know and nothing else:

<!-- snippet: security-http-handler -->
```csharp
/// <summary>Lets requests through to the named hosts only, whatever a certificate says.</summary>
sealed class OnlyHosts(params string[] hosts)
    : DelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = false })
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken) =>
        hosts.Contains(request.RequestUri!.Host, StringComparer.OrdinalIgnoreCase)
            ? base.SendAsync(request, cancellationToken)
            : throw new HttpRequestException($"{request.RequestUri.Host} is not an allowed host.");
}
```

<!-- snippet: security-http -->
```csharp
var http = new HttpClient(new OnlyHosts("ocsp.example-ca.com", "crl.example-ca.com"))
{
    Timeout = TimeSpan.FromSeconds(10),
    MaxResponseContentBufferSize = 10 * 1024 * 1024,         // the largest answer it takes in
};
var revocation = new HttpRevocationClient(http);
```

A host that is not on the list counts as one that does not answer. `Revocation` is then
`NotChecked` when nothing was learned about any certificate, and `Unknown` when something was
learned about some: neither is `Good`. A timeout ends the call with `OperationCanceledException`.

## Encryption

| Scheme | Arkki writes | Arkki reads | Strength |
|---|---|---|---|
| AES-256, revision 6 (PDF 2.0) | Yes, the only one | Yes | As good as the password |
| AES-256, revision 5 (an Adobe extension) | No | Yes | Its password check is fast, so passwords can be guessed quickly |
| AES-128 | No | Yes | The key is made with MD5; guessing passwords is fast |
| RC4, 128 bits | No | Yes | RC4 is broken by design: do not rely on it |
| RC4, 40 bits | No | Yes | None: every key can be tried |

RC4 is read because old files exist. To bring one up to date, open it and save it with a
new `PdfEncryption`; [[Cookbook Existing Files]] has the recipe.

- **A password is all there is.** Whoever has the file can guess offline for as long as
  they like. Use a long random one, and send it another way than the file.
- **Permissions are a request.** A file that opens without a password but forbids
  printing or copying can be read by any program, Arkki included; only polite viewers obey.
- **Encryption does not show changes.** PDF encryption hides the content but does not
  protect it from being altered. That is what a signature is for.
- **Some things stay visible** without the password: the number and sizes of the pages, and
  how the file is built.

## What a signature proves

`PdfSignatureVerifier` answers separate questions. A signature is worth trusting when all
the answers are good:

| Question | Answer | Without it |
|---|---|---|
| Are the signed bytes unchanged? | `IsIntact` | Nothing else means anything |
| Is what I see what was signed? | `LaterChanges` is `None` or `Permitted` | Pages may have been swapped after signing |
| Who signed? | `ChainTrusted` is true for the roots *you* gave, and `Certificate` is whom you expect | Anyone can make a certificate in any name |
| Had the certificate been revoked? | `Revocation` is `Good` | A stolen key may have signed |
| When? | `TimestampValid`, `TimestampTime` | `ClaimedSigningTime` is only what the signer's computer said |
| Are all the signatures there? | You look for each by its `FieldName` | One that was taken out of the form is not listed |

What verification does **not** prove:

- **That the signer read or understood the document**, or was allowed to sign it.
- **That a box on the page is a signature.** Anyone can draw one. The page's picture and
  the signature are separate things.
- **That the document looks the same everywhere.** A signed file can hold scripts, or
  fonts it does not embed: check a file for active content before you sign it.
- **That permitted changes are harmless.** A comment or a new signature's picture may
  cover text.
- **That `SignerName`, `Reason` or `Location` are true.** They are what the signer wrote.
- **How fresh the revocation information is**, or what policy the certificate was issued
  under. Arkki does not judge these.
- **Legal validity.** Whether a signature is, say, a qualified one under eIDAS depends on
  the certificate and the device, which the file's bytes alone do not settle.

The rules for later changes, and how they differ from other verifiers', are in
[[Encryption and Signing]].

## What redaction removes

`PdfRedactor.Redact` makes one promise and checks it before it returns: no glyph, image sample or path
segment that lay in a marked area is in the page's content, the document items that could repeat removed
words are absent unless kept, and nothing of an earlier revision is in the file.

| It does | It does not |
|---|---|
| Interpret each redacted page as ISO 32000-2 defines it, and write it back from what it understood | Guess: a stream it cannot follow exactly ends the call with an exception and no file |
| Remove invisible text too: OCR layers, clipped text, hidden layers, text of size zero | Find words drawn as pictures or outlines; `plan.Text` finds text |
| Remove whole what it cannot place: text without exact widths when its line can reach an area, images it cannot blank in part | Hide the length of what was removed: the gap and the box show it |
| Rewrite a form or image shared with other pages in a copy for the redacted page | Remove the same words from other pages, or from a page you did not mark |
| Drop metadata, information, bookmarks, named destinations, page labels, attachments, signatures, document actions, an XFA form; of the tags, the elements whose content went and every text of those that lost some | Redact inside attachments you keep |
| Keep for each page and form only the resources its content names, and drop a font whose text all went | Take the removed letters out of a font that other text still uses: the font holds their shapes, not their places |
| Refuse a `plan.Text` when a page is coded so that it cannot be read | Find text whose font does not say which letters its glyphs are; text extraction does not find it either |
| Read the new file back: interpret each page again, extract its text, search every marked text again | Say anything about what the rest of the page gives away by context |

A text to redact is found only when its characters can be read. Where a font does not say what they are, mark the
place by its area; `PdfReader.GetReadReport` tells whether a file has such text ([[Reading]]).

Redaction is never an incremental update: an update keeps the old bytes, so the redacted file is always
written new, and a signature can only be checked before redaction.

## How this is tested

- Every run of the tests mutates every sample file, fonts, pictures and templates in
  thousands of ways, and checks that each ends in a result or a documented exception.
- Traps made by hand: decompression bombs, reference cycles, huge counts, deep nesting,
  pages that ask for endless drawing, objects used in two roles, and files prepared before signing so that an innocent change
  afterwards would show something else.
- What Arkki writes is checked in CI with qpdf, poppler, pypdf, pyHanko and
  veraPDF, and its barcodes are read back with zxing-cpp.
- Redaction is tested against content streams made to mislead (unbalanced state, operators inside
  strings, forms that paint themselves, mutated streams by the thousand) and hostile JPEGs; each ends in a
  refusal or a file in which neither Arkki, poppler nor pypdf finds the marked text.
