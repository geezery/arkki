using System.Security.Cryptography.X509Certificates;

namespace Arkki.Pdf.Signing;

/// <summary>What <see cref="PdfSignatureVerifier"/> found about one signature or document timestamp.</summary>
public sealed record PdfSignatureInfo
{
    /// <summary>The signature field's full name.</summary>
    public required string FieldName { get; init; }
    /// <summary>The /SubFilter: ETSI.CAdES.detached for PAdES, adbe.pkcs7.detached for older CMS signatures, ETSI.RFC3161 for a document timestamp.</summary>
    public string? SubFilter { get; init; }
    /// <summary>True for a document timestamp: not anyone's signature, but an authority's proof of when the file existed.</summary>
    public bool IsDocumentTimestamp { get; init; }
    /// <summary>The signer's certificate as embedded in the signature; for a document timestamp, the authority's.</summary>
    public X509Certificate2? Certificate { get; init; }
    /// <summary>The signer's name as the signature dictionary states it (/Name).</summary>
    public string? SignerName { get; init; }
    /// <summary>The reason the signer gave (/Reason).</summary>
    public string? Reason { get; init; }
    /// <summary>Where the signer says the document was signed (/Location).</summary>
    public string? Location { get; init; }
    /// <summary>The time the signer claims (/M); not proof of anything.</summary>
    public DateTimeOffset? ClaimedSigningTime { get; init; }
    /// <summary>The time a valid timestamp proves the signature (or, for a document timestamp, the file) existed at.</summary>
    public DateTimeOffset? TimestampTime { get; init; }
    /// <summary>The signed bytes are unchanged and the signature value matches the embedded certificate.</summary>
    public bool IsIntact { get; init; }
    /// <summary>The signature covers the whole file: nothing was appended after it (later signatures append, too).</summary>
    public bool CoversWholeDocument { get; init; }
    /// <summary>The signature has a box on a page; false for an invisible one.</summary>
    public bool IsVisible { get; init; }
    /// <summary>For a certification signature, the changes it allows afterwards; <see cref="PdfCertificationLevel.None"/> for an ordinary one.</summary>
    public PdfCertificationLevel Certification { get; init; }
    /// <summary>The signed attributes hold signing-certificate-v2 naming the signer's certificate, as PAdES requires.</summary>
    public bool HasSigningCertificateV2 { get; init; }
    /// <summary>The signed attributes hold a signing-time attribute, which PAdES baseline signatures must not have.</summary>
    public bool HasSigningTimeAttribute { get; init; }
    /// <summary>The signature carries an RFC 3161 signature timestamp.</summary>
    public bool HasTimestamp { get; init; }
    /// <summary>The timestamp's own signature is valid and it covers this signature's value.</summary>
    public bool TimestampValid { get; init; }
    /// <summary>The certificate chains to one of the trusted roots given; null when none were given.</summary>
    public bool? ChainTrusted { get; init; }
    /// <summary>
    /// Whether the signer's certificate and the ones above it were revoked, by the revocation information in the file
    /// and, when a client was given, fetched from the issuers.
    /// </summary>
    public PdfRevocationStatus Revocation { get; init; }
    /// <summary>The PAdES baseline level the signature meets.</summary>
    public PadesLevel Level { get; init; }
    /// <summary>
    /// What was done to the file after this signature: nothing, only what the document's signatures allow, something they
    /// do not, or something that cannot be judged. Everything that is not known to be allowed is not permitted.
    /// <para>Always allowed are validation data and invisible document timestamps. Filling in fields that no signature has
    /// locked, and signing, are allowed unless a certification allows no changes. Comments are allowed when the document
    /// is not certified, or its certification allows them. A certification by a later signature, and its locks, count for
    /// what follows it.</para>
    /// <para>This is about the changes only: whether the signature itself holds is in <see cref="IsIntact"/>. A permitted
    /// change can still be seen: a filled field shows its new value, and a new signature or comment may cover part of a page.</para>
    /// </summary>
    public PdfLaterChanges LaterChanges { get; init; }
    /// <summary>
    /// In words, what about the later changes is not permitted or could not be judged: "The form field 'price' was filled
    /// in, but the signature 'Seller' locked it." Empty when nothing is.
    /// </summary>
    public IReadOnlyList<string> LaterChangeProblems { get; init; } = [];
    /// <summary>
    /// Why the signature is not intact, not trusted or revoked, when it is; also why its revocation could not be known
    /// when the file's document security store holds more than is read.
    /// </summary>
    public string? Problem { get; init; }
}
