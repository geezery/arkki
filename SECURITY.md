# Security

Arkki reads files that come from anywhere and writes files that people sign and trust, so here is
exactly what it does, what it does not do, and how to check both. The limits with their values, a recipe for
files from the internet, and what a signature proves are on the wiki's
[Security Model](https://github.com/geezery/arkki/wiki/Security-Model) page.

## The short version

- **Managed code only.** No native binaries, no `unsafe` code, no P/Invoke. A hostile PDF cannot reach
  memory it should not: the worst it gets is an exception.
- **No files, no network, no processes.** The library works on the bytes and streams you hand it.
  `Arkki.Pdf` never opens a file, a socket or a process by itself, and it never looks for system fonts.
  The only network calls in the project are in `Arkki.Pdf.Signing`, and only when you ask for them:
  `HttpTimestampClient` posts a timestamp request to the authority *you* give it, and `HttpRevocationClient`
  asks the OCSP responders and revocation list addresses named in the certificates being checked. Both use the
  `HttpClient` *you* give them, so timeouts, proxies and which hosts may be reached stay yours to decide.
- **No dependencies in the core.** `Arkki.Pdf` references nothing but .NET. `Arkki.Pdf.Signing` adds
  Microsoft's `System.Security.Cryptography.Pkcs` and nothing else, and `Arkki.Pdf.Invoicing` only `Arkki.Pdf`.
- **No telemetry.** Nothing is collected, logged or sent.

## Reading untrusted files

A file that cannot be read ends in one of three exceptions and nothing else: `InvalidDataException`
(damaged), `PdfPasswordException` (wrong password) or `NotSupportedException` (a feature Arkki does not
read). The reader is built for files made to hurt: objects nested too deeply are refused, reference
cycles are followed once, counts and lengths larger than the file can hold are refused, and a stream
that decodes past 256 MB (a decompression bomb) is refused.

`PdfReaderOptions` sets stricter limits for a service that reads files from strangers: the bytes one stream and
all streams together may decode to, and the number of objects, pages, nesting levels and characters of a page. They
can only be tightened, and a file over one is refused with `InvalidDataException`.

`PdfGraphic.FromSvg` treats an SVG file the same way. It never opens another file or address, whatever the file
links to; entities, nesting, style rules and everything drawn have limits, so a few lines that ask for endless copies
are refused; and scripts are refused, not run.

`PdfReader.RenderPage` counts its work and its memory. Every loop whose length the file sets counts its turns: paths
and the rows they cross, pixels, glyphs, the steps of functions, colour spaces and fonts read. A picture larger than
`PdfRenderOptions.MaxPixels`, a page that asks for more work than any real one, and a page that keeps more clips, masks
and layers at once than 32 MB and 32 bytes for each pixel are refused with `InvalidDataException`. A hostile page is
stopped in seconds; a `CancellationToken` stops it when you say. Scripts are never run, links and files a page names are
never opened, and fonts come from the file, from the library or from your `FindFont`, never from the machine.

`InvoiceXml.Read` (`Arkki.Pdf.Invoicing`) refuses a message with a document type definition, so entities cannot expand
or reach a file or an address, and limits its depth and size. A link in an invoice is never opened. That an invoice
reads and passes `Check` says nothing about who sent it: compare the account number with one you already know.

The test suite mutates every sample file thousands of times on each run and adds hand-made traps
(`tests/Arkki.Tests/Robustness`). If you serve many users, still run PDF parsing with the memory and
time limits you would give any parser of untrusted input.

## Encryption

Arkki writes AES-256 (PDF 2.0, security handler revision 6) and nothing weaker. It *reads* the older
schemes too (RC4 40/128-bit and AES-128) because old files exist, but those are weak by today's
standards: do not count on them to protect a file. A user password protects a PDF only as well as the
password is strong, and permissions (print, copy) are a request to the viewer, not a lock.

## Signatures

`PdfSignatureVerifier` reports whether the signed bytes are intact, whether the signature covers the
whole file, its PAdES level, its timestamp and whether the certificate chains to the roots you pass.
It checks revocation with the OCSP responses and revocation lists the file carries, and `VerifyAsync`
fetches what is missing when you give it a client. A list or response counts only when the certificate's
issuer (or a responder the issuer delegated, while the responder's certificate was valid) signed it. A certificate
on hold counts as revoked unless a newer list or response says it is good; one revoked for any other reason stays
revoked whatever is newer. What the verifier does **not** judge: how fresh
revocation information is, and certificate policies. A certificate revoked after a time that a valid timestamp proves is reported
as good, because the signature was made while it was; without a timestamp the claimed time proves nothing,
so a later revocation counts. When you pass roots, a timestamp proves a time only if its authority chains to one
of them, so pass the time-stamping authority's root too.

A signature stays intact when a file is added to, so also read `LaterChanges`. It compares every update after a
signature with the version before it and permits only what the certification and the locks in the file allow; what no
rule explains is `NotPermitted`, and an update that programs may read in different ways is `Unknown`, never permitted.
A permitted change can still be seen: a new signature's picture or a comment may cover text. A signature taken out of
the form is not listed, so check that the signatures you expect are there.

On a server that verifies files from strangers, give `PdfVerificationOptions.ReaderOptions` the same limits as the
reader's own `PdfReaderOptions`: the verifier opens the file, and every earlier version of it, with them.

`GetActiveContent` reports scripts, launches, links and embedded files in a file. It is not a virus scanner, and an
empty report does not make a file safe to open in a vulnerable viewer.

`PdfForm.Fill` appends to a signed file and leaves the signed bytes alone. It refuses what the file's signature
dictionaries forbid (a certification with no changes allowed, locked fields), but it does not verify those
signatures: run the verifier when you need to know that they hold.

A visible signature's picture is only a picture: anyone can draw one. Trust what the verifier (or a
viewer's signature panel) says, never the box on the page.

Addresses in a certificate are data from whoever made the file. `HttpRevocationClient` follows only
`http` and `https` addresses and takes no answer longer than 32 MB, but on a server that verifies files from strangers, give it an `HttpClient`
that cannot reach your internal network. Keep signing keys out of source control; the tests make their own
throw-away certificates.

## Redaction

`PdfRedactor.Redact` removes what lies in marked areas from the file itself, not only from view. After it returns:

- **No glyph, image sample or path segment that lay in a marked area is in the page's content**, in the content of
  any form the page paints, or in a soft mask. Text no one sees counts: an OCR layer, clipped text, text in a
  hidden layer, text of size zero. Text whose place Arkki cannot know exactly (a font without exact widths, a Type 3
  font, vertical writing) is removed whole when its line can reach an area. An image is blanked where an area
  covers it when it is stored as samples, in a lossless coding (Flate, LZW, RunLength, CCITT fax) or as a sequential Huffman JPEG, its masks with it; any other image the
  area touches is removed whole, as every inline image is. A path is cut at the area's edge. An annotation whose
  box touches an area is removed, and a form field goes with its value.
- **The document-level items that could repeat removed words are absent**: XMP metadata, document information,
  bookmarks, named destinations, attachments, signatures and document actions, unless the plan
  keeps the information, the bookmarks or the attachments by name. A kept entry or bookmark that holds a marked text
  is still left out; kept attachments are not redacted.
- **The tags of a tagged file stay for what stays.** An element whose content was all removed is left out. One that lost
  some, or lies under an area, loses its alternative text, replacement text, expansion, title and table summary, and so
  does every element around it. Entries Arkki does not know, ids and the file's own type and class names are not copied,
  and a text that holds a marked one is left out anywhere: in the tags, and in the properties that marked content has
  in the content of any page or form, such as the description of a figure written there. Content that reaches a page
  through a form counts as the page's own. A description of a picture that no area touches is kept as
  it is: when it tells what was removed elsewhere, mark that text.
- **Nothing removed comes along through something else.** A page or form keeps only the resources its own content names,
  so a picture taken from one page does not stay in the file because another page shares its list of resources. A font
  whose text all went goes too, as does a tiling pattern painted over an area, and the file's identifier is made of what is left, not of
  the source.
- **Nothing of an earlier revision is in the file.** The new file is written from scratch with only the objects its
  pages reference; redaction is never an incremental update, which would keep the old bytes.

Before the call returns, the new file is opened and checked: each redacted page is interpreted again and its text
extracted again, and nothing may lie in an area; every text given to `plan.Text` is searched for again on every page
and in the properties of marked content, the tags, the annotations, fields, bookmarks and information the file still has. A content stream that cannot be read
to its end or followed exactly, or a limit that is reached, ends the call with an exception and no file.

It does **not** claim that the same words are gone elsewhere (the caller marks them, and `plan.Text` finds text, not
pictures of text or text drawn as outlines), that the length of the removed text is hidden (the gap and the box show
it), or anything about what the rest of the page gives away by context. A font that other text still uses keeps the
glyphs of the removed letters among its own, without saying where they stood; and `plan.Text` cannot find text whose font does not say which letters
its glyphs are, which text extraction does not find either.

## Check it yourself

**No file, network or native access in the core.** Search the source; nothing turns up:

```sh
grep -rnE "File\.|Directory\.|HttpClient|Socket|Process\.|DllImport|LibraryImport|unsafe" src/Arkki.Pdf
```

**The package is the code.** Every release is built by GitHub Actions from the tagged source, and each
package comes with a build-provenance attestation and a SHA-256 checksum:

```sh
gh attestation verify Arkki.Pdf.<version>.nupkg --repo geezery/arkki
sha256sum -c Arkki.Pdf.<version>.nupkg.sha256
```

The packages carry Source Link, so a debugger steps into the exact source of the release.

## Supported versions

Only the latest release gets fixes.

## Reporting a vulnerability

If you find a file that hangs the reader, makes it use unbounded memory or fail with an exception other
than the three above, or a flaw in encryption, signing or verification, please report it privately
through [GitHub's private vulnerability reporting](https://github.com/geezery/arkki/security/advisories/new)
and not in a public issue. Attach the smallest file that shows it. You'll get an answer within a few
days, and credit in the release notes if you'd like it.
