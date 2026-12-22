namespace Arkki.Pdf.Signing;

/// <summary>The PAdES baseline level a signature meets, as far as this verifier checks it.</summary>
public enum PadesLevel
{
    /// <summary>Not a PAdES signature (for example adbe.pkcs7.detached), a document timestamp, or its signature value is broken.</summary>
    None,
    /// <summary>ETSI.CAdES.detached with signing-certificate-v2 and no signing-time attribute.</summary>
    BaselineB,
    /// <summary>B plus a valid signature timestamp.</summary>
    BaselineT,
    /// <summary>
    /// T plus validation data in the file: the chains of the signer and of the timestamp authority reach a root, and
    /// the file's own revocation lists and OCSP responses say every certificate on them was good.
    /// </summary>
    BaselineLT,
    /// <summary>LT plus a valid document timestamp added after the signature, which protects the validation data.</summary>
    BaselineLTA,
}
