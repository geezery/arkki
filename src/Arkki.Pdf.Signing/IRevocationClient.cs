using System.Security.Cryptography.X509Certificates;

namespace Arkki.Pdf.Signing;

/// <summary>
/// Fetches what a certificate's issuer says about it: an OCSP response or a certificate revocation list. Implement it
/// to reach them your own way (a cache, a proxy, files), or use <see cref="HttpRevocationClient"/>.
/// </summary>
public interface IRevocationClient
{
    /// <summary>
    /// The DER-encoded OCSP response about <paramref name="certificate"/> from its issuer's responder, or null when
    /// there is no responder or it cannot be reached.
    /// </summary>
    Task<byte[]?> GetOcspResponseAsync(X509Certificate2 certificate, X509Certificate2 issuer, CancellationToken cancellationToken = default);

    /// <summary>
    /// The DER-encoded revocation list that covers <paramref name="certificate"/>, or null when the certificate names
    /// none or it cannot be fetched.
    /// </summary>
    Task<byte[]?> GetCrlAsync(X509Certificate2 certificate, CancellationToken cancellationToken = default);
}
