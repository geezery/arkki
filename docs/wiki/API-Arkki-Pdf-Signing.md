# Arkki.Pdf.Signing

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Signing;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [HttpRevocationClient](#httprevocationclient-class) | class | Fetches OCSP responses and revocation lists over HTTP from the addresses a certificate carries (its authority information access and CRL distribution point extensions). |
| [HttpTimestampClient](#httptimestampclient-class) | class | An RFC 3161 time-stamping authority over HTTP (`application/timestamp-query`). |
| [IExternalSigner](#iexternalsigner-interface) | interface | A signing key that lives somewhere else: a smart card or hardware security module, a cloud key vault, a remote signing service. |
| [IRevocationClient](#irevocationclient-interface) | interface | Fetches what a certificate's issuer says about it: an OCSP response or a certificate revocation list. |
| [ITimestampClient](#itimestampclient-interface) | interface | Sends an RFC 3161 time-stamp request and returns the authority's response. |
| [PadesLevel](#padeslevel-enum) | enum | The PAdES baseline level a signature meets, as far as this verifier checks it. |
| [PdfCertificationLevel](#pdfcertificationlevel-enum) | enum | What a certification signature lets others do to the document afterwards without breaking it (DocMDP). |
| [PdfFieldLock](#pdffieldlock-class) | class | The form fields a signature locks: once it is made, changing one of them breaks what the signer agreed to, and `PdfForm.Fill` and other programs refuse to. |
| [PdfLaterChanges](#pdflaterchanges-enum) | enum | What was done to a file after a signature, judged against what its signatures allow: see [`PdfSignatureInfo.LaterChanges`](#laterchanges). |
| [PdfRevocationStatus](#pdfrevocationstatus-enum) | enum | What revocation information says about the certificates a signature relies on. |
| [PdfSignatureAppearance](#pdfsignatureappearance-class) | class | What a visible signature looks like on its page. |
| [PdfSignatureInfo](#pdfsignatureinfo-record) | record | What [`PdfSignatureVerifier`](#pdfsignatureverifier-static-class) found about one signature or document timestamp. |
| [PdfSignatureOptions](#pdfsignatureoptions-class) | class | What [`PdfSigner`](#pdfsigner-static-class) writes into a signature. |
| [PdfSignatureVerifier](#pdfsignatureverifier-static-class) | static class | Checks the signatures and document timestamps in a PDF: integrity of the signed bytes, the signature value, the PAdES attributes and level, the timestamp, revocation and, given trusted roots, the certificate chain. |
| [PdfSigner](#pdfsigner-static-class) | static class | Signs a PDF as a PAdES baseline signature: B-B, or B-T when [`PdfSignatureOptions.Timestamp`](#timestamp) is set. |
| [PdfVerificationOptions](#pdfverificationoptions-class) | class | What [`PdfSignatureVerifier.VerifyAsync`](#verifyasync) checks against. |

## HttpRevocationClient class

```csharp
public sealed class HttpRevocationClient : IRevocationClient
```

Fetches OCSP responses and revocation lists over HTTP from the addresses a certificate carries (its authority information access and CRL distribution point extensions). An address that fails gives null, so the caller can try the other kind.

The addresses are written by whoever made the certificate. An answer longer than 32 MB, or than the client's `HttpClient.MaxResponseContentBufferSize` when that is less, is treated as no answer, so an address that sends without end cannot fill memory. How long a call may take is the client's `HttpClient.Timeout`, or the cancellation token's.

[All types](#types) · Members: [`CrlUrls`](#crlurls), [`GetCrlAsync`](#getcrlasync), [`GetOcspResponseAsync`](#getocspresponseasync), [`OcspUrls`](#ocspurls)

### Constructors

```csharp
HttpRevocationClient(HttpClient http)
```

A client that asks through `http`.

- `http`: The client to send with; its lifetime, timeout and proxy stay the caller's.

### Methods

#### `CrlUrls`

```csharp
static IReadOnlyList<Uri> CrlUrls(X509Certificate2 certificate)
```

The HTTP and HTTPS addresses of the revocation lists a certificate names; unchecked, as for [`HttpRevocationClient.OcspUrls`](#ocspurls).

#### `GetCrlAsync`

```csharp
Task<byte[]?> GetCrlAsync(
    X509Certificate2 certificate,
    CancellationToken cancellationToken = default)
```

Fetches the revocation list from the addresses the certificate names, one after another, and returns the first that comes, in DER also when it is served as PEM text. Null when the certificate names none or none can be had.

- `certificate`: The certificate whose issuer's list is wanted.
- `cancellationToken`: Cancels the call.

**Throws** `OperationCanceledException`: The call was cancelled, or the client's timeout ran out.

#### `GetOcspResponseAsync`

```csharp
Task<byte[]?> GetOcspResponseAsync(
    X509Certificate2 certificate,
    X509Certificate2 issuer,
    CancellationToken cancellationToken = default)
```

Asks the responders the certificate names, one after another, and returns the first answer (DER). Null when it names none or none answers. The answer is not checked here: the signer and the verifier do that.

- `certificate`: The certificate to ask about.
- `issuer`: The certificate of the authority that issued it.
- `cancellationToken`: Cancels the call.

**Throws** `OperationCanceledException`: The call was cancelled, or the client's timeout ran out.

#### `OcspUrls`

```csharp
static IReadOnlyList<Uri> OcspUrls(X509Certificate2 certificate)
```

The HTTP and HTTPS addresses of the OCSP responders a certificate names. They are what the certificate says: check them before calling them from a server that can reach more than the internet.

## HttpTimestampClient class

```csharp
public sealed class HttpTimestampClient : ITimestampClient
```

An RFC 3161 time-stamping authority over HTTP (`application/timestamp-query`).

[All types](#types)

### Constructors

```csharp
HttpTimestampClient(HttpClient http, Uri url)
```

A client of the authority at `url`.

- `http`: The client to send with; its lifetime stays the caller's.
- `url`: The authority's address.

### Methods

#### `RequestAsync`

```csharp
Task<byte[]> RequestAsync(byte[] timestampRequest, CancellationToken cancellationToken = default)
```

Posts the request to the authority and returns its answer, both in DER. The signer checks the answer.

- `timestampRequest`: The TimeStampReq to send.
- `cancellationToken`: Cancels the call.

**Throws** `HttpRequestException`: The authority could not be reached, or answered with an error.

## IExternalSigner interface

```csharp
public interface IExternalSigner
```

A signing key that lives somewhere else: a smart card or hardware security module, a cloud key vault, a remote signing service. Arkki builds the signature and asks only for the one operation that needs the key.

[All types](#types)

### Properties

#### `Certificate`

```csharp
X509Certificate2 Certificate { get; }
```

The signer's certificate. Only its public part is used; it needs no private key.

### Methods

#### `SignHashAsync`

```csharp
Task<byte[]> SignHashAsync(
    byte[] hash,
    HashAlgorithmName hashAlgorithm,
    CancellationToken cancellationToken = default)
```

Signs a hash with the certificate's private key and returns the signature value.

For an RSA key: a PKCS #1 v1.5 signature (RSASSA-PKCS1-v1_5), as `RSA.SignHash` gives with `RSASignaturePadding.Pkcs1`. For an elliptic-curve key: an ECDSA signature either as the two numbers r and s side by side (IEEE P1363, what `ECDsa.SignHash` and most key vaults return) or as a DER sequence.

- `hash`: The hash to sign, already computed with `hashAlgorithm`.
- `hashAlgorithm`: SHA-256, SHA-384 or SHA-512, as [`PdfSignatureOptions.HashAlgorithm`](#hashalgorithm) says.
- `cancellationToken`: Cancels the call.

## IRevocationClient interface

```csharp
public interface IRevocationClient
```

Fetches what a certificate's issuer says about it: an OCSP response or a certificate revocation list. Implement it to reach them your own way (a cache, a proxy, files), or use [`HttpRevocationClient`](#httprevocationclient-class).

[All types](#types)

### Methods

#### `GetCrlAsync`

```csharp
Task<byte[]?> GetCrlAsync(
    X509Certificate2 certificate,
    CancellationToken cancellationToken = default)
```

The DER-encoded revocation list that covers `certificate`, or null when the certificate names none or it cannot be fetched.

#### `GetOcspResponseAsync`

```csharp
Task<byte[]?> GetOcspResponseAsync(
    X509Certificate2 certificate,
    X509Certificate2 issuer,
    CancellationToken cancellationToken = default)
```

The DER-encoded OCSP response about `certificate` from its issuer's responder, or null when there is no responder or it cannot be reached.

## ITimestampClient interface

```csharp
public interface ITimestampClient
```

Sends an RFC 3161 time-stamp request and returns the authority's response. Implement it to reach a time-stamping authority your own way, or use [`HttpTimestampClient`](#httptimestampclient-class).

[All types](#types)

### Methods

#### `RequestAsync`

```csharp
Task<byte[]> RequestAsync(byte[] timestampRequest, CancellationToken cancellationToken = default)
```

Posts the DER-encoded TimeStampReq and returns the DER-encoded TimeStampResp.

## PadesLevel enum

```csharp
public enum PadesLevel
```

The PAdES baseline level a signature meets, as far as this verifier checks it.

| Value | Meaning |
|---|---|
| `None` | Not a PAdES signature (for example adbe.pkcs7.detached), a document timestamp, or its signature value is broken. |
| `BaselineB` | ETSI.CAdES.detached with signing-certificate-v2 and no signing-time attribute. |
| `BaselineT` | B plus a valid signature timestamp. |
| `BaselineLT` | T plus validation data in the file: the chains of the signer and of the timestamp authority reach a root, and the file's own revocation lists and OCSP responses say every certificate on them was good. |
| `BaselineLTA` | LT plus a valid document timestamp added after the signature, which protects the validation data. |

[All types](#types)

## PdfCertificationLevel enum

```csharp
public enum PdfCertificationLevel
```

What a certification signature lets others do to the document afterwards without breaking it (DocMDP).

| Value | Meaning |
|---|---|
| `None` | Not a certification: an ordinary approval signature. |
| `NoChanges` | No changes at all. |
| `FormFilling` | Filling in form fields and signing. |
| `FormFillingAndAnnotations` | Filling in form fields, signing, and adding, changing and removing annotations (comments). |

[All types](#types)

## PdfFieldLock class

```csharp
public sealed class PdfFieldLock
```

The form fields a signature locks: once it is made, changing one of them breaks what the signer agreed to, and `PdfForm.Fill` and other programs refuse to. The rest can still be filled and signed. Set it in [`PdfSignatureOptions.FieldLock`](#fieldlock).

A field is given by its full name ("buyer.name"). The name of a group ("buyer") stands for every field in it.

[All types](#types)

### Properties

#### `All`

```csharp
static PdfFieldLock All { get; }
```

Locks every field, empty signature fields included. When others are to sign after this, use [`PdfFieldLock.AllExcept`](#allexcept) with their signature fields.

### Methods

#### `AllExcept`

```csharp
static PdfFieldLock AllExcept(params string[] fieldNames)
```

Locks every field but these.

**Throws** `ArgumentException`: No name is given, or one is empty.

#### `Only`

```csharp
static PdfFieldLock Only(params string[] fieldNames)
```

Locks these fields only.

**Throws** `ArgumentException`: No name is given, or one is empty.

## PdfLaterChanges enum

```csharp
public enum PdfLaterChanges
```

What was done to a file after a signature, judged against what its signatures allow: see [`PdfSignatureInfo.LaterChanges`](#laterchanges).

| Value | Meaning |
|---|---|
| `Unknown` | It could not be judged, so treat it as you would `PdfLaterChanges.NotPermitted`: the signature is not intact, or what follows it is not a plain update of the file that every reader reads the same way. |
| `None` | Nothing was added after the signature. |
| `Permitted` | There are changes, and each is of a kind the document's signatures allow: validation data and timestamps, fields filled in, further signatures, and where allowed, comments. |
| `NotPermitted` | Something was changed that may not be: a page, a locked field, an earlier signature or anything else. |

[All types](#types)

## PdfRevocationStatus enum

```csharp
public enum PdfRevocationStatus
```

What revocation information says about the certificates a signature relies on.

| Value | Meaning |
|---|---|
| `NotChecked` | There was nothing to check with: the file carries no revocation information and none was fetched. |
| `Good` | Every certificate below the root was good when the signature was made. |
| `Revoked` | A certificate had been revoked when the signature was made. |
| `Unknown` | For some certificate no answer was found, or the chain does not reach a root. |

[All types](#types)

## PdfSignatureAppearance class

```csharp
public sealed class PdfSignatureAppearance
```

What a visible signature looks like on its page. With nothing set it is a few lines of text: who signed, when, and the reason and location when the options give them. Add an image (a scanned signature, a logo, a stamp), your own text and font, a border, or draw the whole box yourself with [`PdfSignatureAppearance.Draw`](#draw).

The picture is only that: what proves the signature is its cryptographic value, which every viewer checks separately. A signature without an appearance is just as valid.

[All types](#types) · Members: [`Border`](#border), [`Draw`](#draw), [`Font`](#font), [`FontSize`](#fontsize), [`Height`](#height), [`Image`](#image), [`Text`](#text), [`Width`](#width), [`X`](#x), [`Y`](#y)

### Properties

#### `Border`

```csharp
bool Border { get; init; }
```

Draws a thin grey frame around the box.

#### `Draw`

```csharp
Action<PdfDocument, PdfCanvas>? Draw { get; init; }
```

Draws on the box with the canvas after the image and text: the canvas is [`PdfSignatureAppearance.Width`](#width) by [`PdfSignatureAppearance.Height`](#height) points with its origin at the box's top-left corner. Add the fonts and images you draw with to the document passed in. Set [`PdfSignatureAppearance.Text`](#text) to "" to draw everything yourself.

#### `Font`

```csharp
byte[]? Font { get; init; }
```

A TrueType or OpenType font file for the text, embedded in the signature. Null uses Helvetica, which every viewer has but which covers Western European characters only.

#### `FontSize`

```csharp
double FontSize { get; init; }
```

The text size in points; 0 picks the largest size up to 12 at which the text fits the box.

#### `Height`

```csharp
double Height { get; init; }
```

Height of the box in points.

#### `Image`

```csharp
byte[]? Image { get; init; }
```

A PNG or JPEG picture, scaled to fit: the left part of the box when there is text, the whole box when [`PdfSignatureAppearance.Text`](#text) is empty. A PNG's transparency is kept.

#### `Text`

```csharp
string? Text { get; init; }
```

The text in the box; lines are separated by '\n' and long lines wrap. Null writes the default description ("Digitally signed by …", the date, the reason and the location); an empty string writes no text.

#### `Width`

```csharp
double Width { get; init; }
```

Width of the box in points. Leave `PdfSignatureAppearance.Width` and [`PdfSignatureAppearance.Height`](#height) at 0 when signing an existing signature field: the field's own box is used.

#### `X`

```csharp
double X { get; init; }
```

Left edge of the box on the page, in points from the page's left edge. The box is placed on the page as it is stored: on a page that viewers show rotated, the box turns with the page.

#### `Y`

```csharp
double Y { get; init; }
```

Top edge of the box, in points from the page's top edge (the canvas's coordinates: y grows down).

## PdfSignatureInfo record

```csharp
public sealed record PdfSignatureInfo
```

What [`PdfSignatureVerifier`](#pdfsignatureverifier-static-class) found about one signature or document timestamp.

[All types](#types) · Members: [`Certificate`](#certificate-1), [`Certification`](#certification), [`ChainTrusted`](#chaintrusted), [`ClaimedSigningTime`](#claimedsigningtime), [`CoversWholeDocument`](#coverswholedocument), [`FieldName`](#fieldname), [`HasSigningCertificateV2`](#hassigningcertificatev2), [`HasSigningTimeAttribute`](#hassigningtimeattribute), [`HasTimestamp`](#hastimestamp), [`IsDocumentTimestamp`](#isdocumenttimestamp), [`IsIntact`](#isintact), [`IsVisible`](#isvisible), [`LaterChangeProblems`](#laterchangeproblems), [`LaterChanges`](#laterchanges), [`Level`](#level), [`Location`](#location), [`Problem`](#problem), [`Reason`](#reason), [`Revocation`](#revocation), [`SignerName`](#signername), [`SubFilter`](#subfilter), [`TimestampTime`](#timestamptime), [`TimestampValid`](#timestampvalid)

### Properties

#### `Certificate`

```csharp
X509Certificate2? Certificate { get; init; }
```

The signer's certificate as embedded in the signature; for a document timestamp, the authority's.

#### `Certification`

```csharp
PdfCertificationLevel Certification { get; init; }
```

For a certification signature, the changes it allows afterwards; [`PdfCertificationLevel.None`](#pdfcertificationlevel-enum) for an ordinary one.

#### `ChainTrusted`

```csharp
bool? ChainTrusted { get; init; }
```

The certificate chains to one of the trusted roots given; null when none were given.

#### `ClaimedSigningTime`

```csharp
DateTimeOffset? ClaimedSigningTime { get; init; }
```

The time the signer claims (/M); not proof of anything.

#### `CoversWholeDocument`

```csharp
bool CoversWholeDocument { get; init; }
```

The signature covers the whole file: nothing was appended after it (later signatures append, too).

#### `FieldName`

```csharp
required string FieldName { get; init; }
```

The signature field's full name.

#### `HasSigningCertificateV2`

```csharp
bool HasSigningCertificateV2 { get; init; }
```

The signed attributes hold signing-certificate-v2 naming the signer's certificate, as PAdES requires.

#### `HasSigningTimeAttribute`

```csharp
bool HasSigningTimeAttribute { get; init; }
```

The signed attributes hold a signing-time attribute, which PAdES baseline signatures must not have.

#### `HasTimestamp`

```csharp
bool HasTimestamp { get; init; }
```

The signature carries an RFC 3161 signature timestamp.

#### `IsDocumentTimestamp`

```csharp
bool IsDocumentTimestamp { get; init; }
```

True for a document timestamp: not anyone's signature, but an authority's proof of when the file existed.

#### `IsIntact`

```csharp
bool IsIntact { get; init; }
```

The signed bytes are unchanged and the signature value matches the embedded certificate.

#### `IsVisible`

```csharp
bool IsVisible { get; init; }
```

The signature has a box on a page; false for an invisible one.

#### `LaterChangeProblems`

```csharp
IReadOnlyList<string> LaterChangeProblems { get; init; }
```

In words, what about the later changes is not permitted or could not be judged: "The form field 'price' was filled in, but the signature 'Seller' locked it." Empty when nothing is.

#### `LaterChanges`

```csharp
PdfLaterChanges LaterChanges { get; init; }
```

What was done to the file after this signature: nothing, only what the document's signatures allow, something they do not, or something that cannot be judged. Everything that is not known to be allowed is not permitted.

Always allowed are validation data and invisible document timestamps. Filling in fields that no signature has locked, and signing, are allowed unless a certification allows no changes. Comments are allowed when the document is not certified, or its certification allows them. A certification by a later signature, and its locks, count for what follows it.

This is about the changes only: whether the signature itself holds is in [`PdfSignatureInfo.IsIntact`](#isintact). A permitted change can still be seen: a filled field shows its new value, and a new signature or comment may cover part of a page.

#### `Level`

```csharp
PadesLevel Level { get; init; }
```

The PAdES baseline level the signature meets.

#### `Location`

```csharp
string? Location { get; init; }
```

Where the signer says the document was signed (/Location).

#### `Problem`

```csharp
string? Problem { get; init; }
```

Why the signature is not intact, not trusted or revoked, when it is; also why its revocation could not be known when the file's document security store holds more than is read.

#### `Reason`

```csharp
string? Reason { get; init; }
```

The reason the signer gave (/Reason).

#### `Revocation`

```csharp
PdfRevocationStatus Revocation { get; init; }
```

Whether the signer's certificate and the ones above it were revoked, by the revocation information in the file and, when a client was given, fetched from the issuers.

#### `SignerName`

```csharp
string? SignerName { get; init; }
```

The signer's name as the signature dictionary states it (/Name).

#### `SubFilter`

```csharp
string? SubFilter { get; init; }
```

The /SubFilter: ETSI.CAdES.detached for PAdES, adbe.pkcs7.detached for older CMS signatures, ETSI.RFC3161 for a document timestamp.

#### `TimestampTime`

```csharp
DateTimeOffset? TimestampTime { get; init; }
```

The time a valid timestamp proves the signature (or, for a document timestamp, the file) existed at.

#### `TimestampValid`

```csharp
bool TimestampValid { get; init; }
```

The timestamp's own signature is valid and it covers this signature's value.

## PdfSignatureOptions class

```csharp
public sealed class PdfSignatureOptions
```

What [`PdfSigner`](#pdfsigner-static-class) writes into a signature. Every property has a working default.

[All types](#types) · Members: [`AllowBreakingPdfA`](#allowbreakingpdfa), [`Appearance`](#appearance), [`Certification`](#certification-1), [`ContactInfo`](#contactinfo), [`ExtraCertificates`](#extracertificates), [`FieldLock`](#fieldlock), [`FieldName`](#fieldname-1), [`HashAlgorithm`](#hashalgorithm), [`Location`](#location-1), [`PageIndex`](#pageindex), [`ReaderOptions`](#readeroptions), [`Reason`](#reason-1), [`ReservedSize`](#reservedsize), [`SignerName`](#signername-1), [`SigningTime`](#signingtime), [`Timestamp`](#timestamp)

### Properties

#### `AllowBreakingPdfA`

```csharp
bool AllowBreakingPdfA { get; init; }
```

Lets a PDF/A file be signed in a way that ends its conformance. False by default: such a signature is refused, and the message says what the standard does not allow, most often a visible signature's text in Helvetica, which is not embedded; [`PdfSignatureAppearance.Font`](#font) mends that. When it is allowed the file still says it is PDF/A, and is not. It means nothing for a file that is not PDF/A.

#### `Appearance`

```csharp
PdfSignatureAppearance? Appearance { get; init; }
```

Draws the signature on the page. Null leaves a new field invisible; an existing field that has a box gets the default appearance.

#### `Certification`

```csharp
PdfCertificationLevel Certification { get; init; }
```

Makes this a certification signature: the author's signature that also says which later changes keep the document valid. It must be the document's first signature.

#### `ContactInfo`

```csharp
string? ContactInfo { get; init; }
```

How to reach the signer.

#### `ExtraCertificates`

```csharp
X509Certificate2Collection? ExtraCertificates { get; init; }
```

Intermediate certificates to embed so a verifier can build the chain to the root.

#### `FieldLock`

```csharp
PdfFieldLock? FieldLock { get; init; }
```

The form fields nobody may change after this signature, for a document several people fill and sign in turn; null locks none. It works for any signature, a certification included. The fields must be in the document. A signature field that was made with a lock of its own takes no other.

#### `FieldName`

```csharp
string FieldName { get; init; }
```

The signature field's name. When the document has an empty signature field of this name (one made with `PdfPage.AddSignatureField` or by another program), that field is signed; otherwise a new field is added, and the name must be free. "Signature1" by default.

#### `HashAlgorithm`

```csharp
HashAlgorithmName HashAlgorithm { get; init; }
```

The digest algorithm: SHA-256 (default), SHA-384 or SHA-512.

#### `Location`

```csharp
string? Location { get; init; }
```

Where it was signed ("Helsinki").

#### `PageIndex`

```csharp
int PageIndex { get; init; }
```

The page a new signature field is placed on, 0-based. An existing field stays on its own page.

#### `ReaderOptions`

```csharp
PdfReaderOptions? ReaderOptions { get; init; }
```

How the file to sign is opened: limits stricter than the reader's own, for a file from a stranger. Null opens it with the built-in limits. A file over a limit is refused with `InvalidDataException`. A password does not help: an encrypted file cannot be signed, because what the signature adds would not be encrypted.

#### `Reason`

```csharp
string? Reason { get; init; }
```

Why the document is signed ("Approved"), shown by viewers.

#### `ReservedSize`

```csharp
int ReservedSize { get; init; }
```

Bytes reserved for the signature container; 0 picks a size from the certificates (and timestamp).

#### `SignerName`

```csharp
string? SignerName { get; init; }
```

The signer's name as written in the signature dictionary; null takes the certificate's common name.

#### `SigningTime`

```csharp
DateTimeOffset? SigningTime { get; init; }
```

The claimed signing time (the /M entry); null is now. A timestamp, when used, is the time that can be proved.

#### `Timestamp`

```csharp
ITimestampClient? Timestamp { get; init; }
```

When set, the signature is timestamped (PAdES B-T) by this RFC 3161 time-stamping authority.

## PdfSignatureVerifier static class

```csharp
public static class PdfSignatureVerifier
```

Checks the signatures and document timestamps in a PDF: integrity of the signed bytes, the signature value, the PAdES attributes and level, the timestamp, revocation and, given trusted roots, the certificate chain.

Revocation is checked with the lists and OCSP responses the file carries (its document security store); [`PdfSignatureVerifier.VerifyAsync`](#verifyasync) can fetch what is missing. Certificate policies and the freshness of revocation information are not judged.

[All types](#types)

### Methods

#### `Verify`

```csharp
static IReadOnlyList<PdfSignatureInfo> Verify(
    byte[] pdf,
    X509Certificate2Collection? trustedRoots = null)
```

Verifies with the file's own data only; nothing is fetched.

- `pdf`: The signed file.
- `trustedRoots`: Root certificates to build chains to; null skips the chain check.

**Returns:** One result for each signature and document timestamp; empty when the file has none.

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

#### `VerifyAsync`

```csharp
static Task<IReadOnlyList<PdfSignatureInfo>> VerifyAsync(
    byte[] pdf,
    PdfVerificationOptions options,
    CancellationToken cancellationToken = default)
```

Verifies, fetching revocation information the file lacks when [`PdfVerificationOptions.Revocation`](#revocation-1) is set. What it finds wrong with a signature is in the result, not an exception.

- `pdf`: The signed file.
- `options`: The trusted roots, more issuer certificates, where revocation information comes from, and how the file is opened.
- `cancellationToken`: Cancels the fetching.

**Returns:** One result for each signature and document timestamp; empty when the file has none.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit set in [`PdfVerificationOptions.ReaderOptions`](#readeroptions-1).

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

## PdfSigner static class

```csharp
public static class PdfSigner
```

Signs a PDF as a PAdES baseline signature: B-B, or B-T when [`PdfSignatureOptions.Timestamp`](#timestamp) is set. The key is a certificate's private key or an [`IExternalSigner`](#iexternalsigner-interface) (a smart card, an HSM, a signing service). The signature is invisible, or drawn on the page with [`PdfSignatureOptions.Appearance`](#appearance); it goes into a new field or into an empty signature field the document already has.

Every method appends an incremental update, so the original bytes, and any signature already in the file, stay intact. [`PdfSigner.AddValidationDataAsync`](#addvalidationdataasync) and [`PdfSigner.AddDocumentTimestampAsync`](#adddocumenttimestampasync) take a signed file on to B-LT and B-LTA.

Whether a viewer shows the signature as trusted depends on the certificate: one from a CA on the Adobe (AATL) or EU trusted lists shows green; a self-issued one is valid but untrusted.

[All types](#types) · Members: [`AddDocumentTimestampAsync`](#adddocumenttimestampasync), [`AddValidationDataAsync`](#addvalidationdataasync), [`Sign`](#sign), [`SignAsync`](#signasync)

### Methods

#### `AddDocumentTimestampAsync`

```csharp
static Task<byte[]> AddDocumentTimestampAsync(
    byte[] pdf,
    ITimestampClient timestamp,
    string? fieldName = null,
    CancellationToken cancellationToken = default)
```

Adds a document timestamp: an RFC 3161 timestamp over the whole file as it is now, signatures and validation data included. After [`PdfSigner.AddValidationDataAsync`](#addvalidationdataasync) this takes the file to PAdES B-LTA, and adding another before the timestamp authority's certificate expires keeps the file valid for as long as that is repeated.

- `pdf`: The file, usually signed and carrying its validation data.
- `timestamp`: The time-stamping authority.
- `fieldName`: The timestamp field's name; null picks the first free one of Timestamp1, Timestamp2, …
- `cancellationToken`: Cancels the call to the authority.

**Throws** `ArgumentException`: The field name is taken.

**Throws** `InvalidOperationException`: The authority's answer was refused, or an earlier signature allows no changes.

**Throws** `InvalidDataException`: The PDF is damaged beyond repair.

**Throws** `NotSupportedException`: The PDF is encrypted.

#### `AddValidationDataAsync`

```csharp
static Task<byte[]> AddValidationDataAsync(
    byte[] pdf,
    IRevocationClient revocation,
    X509Certificate2Collection? certificates = null,
    CancellationToken cancellationToken = default)
```

Takes a signed file to PAdES B-LT: fetches the revocation information of every certificate its signatures and timestamps rely on and stores it, with the certificates, in the file's document security store. The signatures can then be validated without the authorities' servers. Sign with a timestamp first (B-T), then call this.

- `pdf`: The signed file.
- `revocation`: Where OCSP responses and revocation lists come from.
- `certificates`: Issuer certificates the signatures do not embed: intermediates and roots. Every certificate's issuer must be among the embedded ones or these.
- `cancellationToken`: Cancels the fetching.

**Throws** `InvalidOperationException`: The file has no signature, an issuer certificate is missing, or neither an OCSP response nor a revocation list could be had for a certificate.

**Throws** `InvalidDataException`: The PDF is damaged beyond repair.

**Throws** `NotSupportedException`: The PDF is encrypted.

#### `Sign`

```csharp
static byte[] Sign(byte[] pdf, X509Certificate2 certificate, PdfSignatureOptions? options = null)
```

Signs without a timestamp. For a timestamped signature use [`PdfSigner.SignAsync(byte[], X509Certificate2, PdfSignatureOptions, CancellationToken)`](#signasync).

**Throws** `ArgumentException`: The certificate has no private key, the page does not exist or the field name is taken.

**Throws** `InvalidOperationException`: An earlier signature does not allow this one: it certified the document with no changes allowed, or locked the field. Or the file is PDF/A and would no longer be ([`PdfSignatureOptions.AllowBreakingPdfA`](#allowbreakingpdfa)). Or [`PdfSignatureOptions.Timestamp`](#timestamp) is set.

**Throws** `NotSupportedException`: The PDF is encrypted.

**Throws** `InvalidDataException`: The PDF is damaged beyond repair, or goes over a limit set in [`PdfSignatureOptions.ReaderOptions`](#readeroptions).

#### `SignAsync`

```csharp
static Task<byte[]> SignAsync(
    byte[] pdf,
    IExternalSigner signer,
    PdfSignatureOptions? options = null,
    CancellationToken cancellationToken = default)
```

Signs with a key held outside the process: Arkki prepares the signature and `signer` signs its hash. The signature is timestamped when [`PdfSignatureOptions.Timestamp`](#timestamp) is set.

**Throws** `ArgumentException`: The signer has no certificate, the page does not exist or the field name is taken.

**Throws** `InvalidOperationException`: The value the signer returned is not its certificate's signature of the hash, an earlier signature does not allow this one, or the timestamp authority's answer was refused.

**Throws** `NotSupportedException`: The PDF is encrypted.

**Throws** `InvalidDataException`: The PDF is damaged beyond repair, or goes over a limit set in [`PdfSignatureOptions.ReaderOptions`](#readeroptions).

```csharp
static Task<byte[]> SignAsync(
    byte[] pdf,
    X509Certificate2 certificate,
    PdfSignatureOptions? options = null,
    CancellationToken cancellationToken = default)
```

Signs, and timestamps the signature when [`PdfSignatureOptions.Timestamp`](#timestamp) is set.

- `pdf`: The file to sign; it may be signed already.
- `certificate`: The signer's certificate with its private key.
- `options`: The field, the look, the timestamp and the rest; null signs invisibly in a field named Signature1.
- `cancellationToken`: Cancels the call to the timestamp authority.

**Returns:** The signed file: the bytes given, with the signature appended.

**Throws** `ArgumentException`: The certificate has no private key, the page does not exist or the field name is taken.

**Throws** `InvalidOperationException`: An earlier signature does not allow this one (it certified the document with no changes allowed, or locked the field), or the timestamp authority's answer was refused.

**Throws** `NotSupportedException`: The PDF is encrypted.

**Throws** `InvalidDataException`: The PDF is damaged beyond repair, or goes over a limit set in [`PdfSignatureOptions.ReaderOptions`](#readeroptions).

## PdfVerificationOptions class

```csharp
public sealed class PdfVerificationOptions
```

What [`PdfSignatureVerifier.VerifyAsync`](#verifyasync) checks against.

[All types](#types) · Members: [`Certificates`](#certificates), [`ReaderOptions`](#readeroptions-1), [`Revocation`](#revocation-1), [`TrustedRoots`](#trustedroots)

### Properties

#### `Certificates`

```csharp
X509Certificate2Collection? Certificates { get; init; }
```

Issuer certificates the file does not embed: intermediates, for building chains and checking revocation.

#### `ReaderOptions`

```csharp
PdfReaderOptions? ReaderOptions { get; init; }
```

How the signed file is opened: its password, and limits stricter than the reader's own, for files from strangers. Null opens it with no password and the built-in limits, as [`PdfReader.Open(byte[], string)`](API-Arkki-Pdf-Reading#open) does. The limits hold for every earlier version of the file the verifier reads too. A file over a limit is not a result: [`PdfSignatureVerifier.VerifyAsync`](#verifyasync) refuses it with `InvalidDataException`.

#### `Revocation`

```csharp
IRevocationClient? Revocation { get; init; }
```

Fetches revocation information the file does not carry. Null checks with the file's own only, which is all a long-term (B-LT) signature needs.

#### `TrustedRoots`

```csharp
X509Certificate2Collection? TrustedRoots { get; init; }
```

Root certificates to build chains to; null skips the chain check. Include the time-stamping authority's root: when roots are given, a timestamp proves a time only if its authority chains to one of them too.
