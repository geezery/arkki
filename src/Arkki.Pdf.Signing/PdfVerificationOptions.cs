using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing;

/// <summary>What <see cref="PdfSignatureVerifier.VerifyAsync"/> checks against.</summary>
public sealed class PdfVerificationOptions
{
    /// <summary>
    /// Root certificates to build chains to; null skips the chain check. Include the time-stamping authority's root: when
    /// roots are given, a timestamp proves a time only if its authority chains to one of them too.
    /// </summary>
    public X509Certificate2Collection? TrustedRoots { get; init; }

    /// <summary>
    /// Fetches revocation information the file does not carry. Null checks with the file's own only, which is all a
    /// long-term (B-LT) signature needs.
    /// </summary>
    public IRevocationClient? Revocation { get; init; }

    /// <summary>Issuer certificates the file does not embed: intermediates, for building chains and checking revocation.</summary>
    public X509Certificate2Collection? Certificates { get; init; }

    /// <summary>
    /// How the signed file is opened: its password, and limits stricter than the reader's own, for files from
    /// strangers. Null opens it with no password and the built-in limits, as <see cref="PdfReader.Open(byte[], string?)"/>
    /// does. The limits hold for every earlier version of the file the verifier reads too. A file over a limit is not a
    /// result: <see cref="PdfSignatureVerifier.VerifyAsync"/> refuses it with <see cref="InvalidDataException"/>.
    /// </summary>
    public PdfReaderOptions? ReaderOptions { get; init; }
}
