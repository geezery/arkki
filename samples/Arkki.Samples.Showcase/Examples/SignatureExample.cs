using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Samples.Showcase.ReadingExample;

namespace Arkki.Samples.Showcase;

/// <summary>A signature that can still be checked when its certificate has long expired, and what a signed file tells when it is checked.</summary>
public static class SignatureExample
{
    /// <summary>The services over the network: the timestamp authority's address comes from the one you use.</summary>
    public static Task<byte[]> SignForYearsAsync(byte[] pdf, X509Certificate2 certificate, X509Certificate2Collection issuers, HttpClient http, Uri timestampAuthority, CancellationToken ct = default) =>
        SignForYearsAsync(pdf, certificate, issuers, new HttpTimestampClient(http, timestampAuthority), new HttpRevocationClient(http), ct);

    /// <summary>
    /// PAdES B-LTA in three steps: a signature with a timestamp, the proof that the certificates were valid, and a
    /// timestamp over all of it. The last step is repeated every few years for as long as the file is kept.
    /// </summary>
    public static async Task<byte[]> SignForYearsAsync(byte[] pdf, X509Certificate2 certificate, X509Certificate2Collection issuers, ITimestampClient timestamps, IRevocationClient revocation, CancellationToken ct = default)
    {
        byte[] signed = await PdfSigner.SignAsync(pdf, certificate, new PdfSignatureOptions
        {
            Timestamp = timestamps, ExtraCertificates = issuers, FieldLock = PdfFieldLock.Only("total", "account"),
            // Room for the signature, its certificates and the timestamp; the default suits most, a long chain needs more.
            ReservedSize = 24_000, PageIndex = 0,
            // A PDF/A file stays one: a signature that would end that is refused.
            AllowBreakingPdfA = false, ReaderOptions = new PdfReaderOptions { MaxPages = 2_000 },
        }, ct).ConfigureAwait(false);
        byte[] proven = await PdfSigner.AddValidationDataAsync(signed, revocation, issuers, ct).ConfigureAwait(false);
        return await PdfSigner.AddDocumentTimestampAsync(proven, timestamps, cancellationToken: ct).ConfigureAwait(false);
    }

    /// <summary>Checks with what the file itself holds, or also asks the certificate's issuer now.</summary>
    public static async Task<string> CheckAsync(byte[] pdf, X509Certificate2Collection trusted, IRevocationClient? askNow = null, CancellationToken ct = default) => Report(askNow is null
        ? PdfSignatureVerifier.Verify(pdf, trusted)
        : await PdfSignatureVerifier.VerifyAsync(pdf, new PdfVerificationOptions { TrustedRoots = trusted, Certificates = trusted, Revocation = askNow, ReaderOptions = new PdfReaderOptions { MaxPages = 2_000 } }, ct).ConfigureAwait(false));

    /// <summary>Where a certificate says its own validity is told.</summary>
    public static string Sources(X509Certificate2 certificate) =>
        $"lists: {string.Join(", ", HttpRevocationClient.CrlUrls(certificate))}; responders: {string.Join(", ", HttpRevocationClient.OcspUrls(certificate))}\n";

    private static string Report(IReadOnlyList<PdfSignatureInfo> signatures)
    {
        var o = new StringBuilder();
        foreach (PdfSignatureInfo s in signatures)
        {
            // The two questions apart: has anything changed, and who signed?
            string verdict = !s.IsIntact ? $"BROKEN: {s.Problem}" : s.ChainTrusted == true ? "intact, signer known" : "intact, signer not known";
            Line(o, $"{s.FieldName}{(s.IsDocumentTimestamp ? " (timestamp of the document)" : "")}: {verdict}");
            Line(o, $"  {s.SignerName ?? s.Certificate?.Subject}, {s.Reason}, {s.Location}, {(s.IsVisible ? "shown on a page" : "not shown")}, {s.Level}, {s.SubFilter}");
            Line(o, $"  claims {(s.HasSigningTimeAttribute || s.ClaimedSigningTime is not null ? $"{s.ClaimedSigningTime:u}" : "no time")}; {(s.HasTimestamp ? $"timestamp {(s.TimestampValid ? "valid" : "not valid")}, {s.TimestampTime:u}" : "no timestamp")}; certificate bound {s.HasSigningCertificateV2}; revocation {s.Revocation}");
            Line(o, $"  allows {s.Certification}; {(s.CoversWholeDocument ? "covers all of the file" : $"changes after it: {s.LaterChanges}")}{string.Concat(s.LaterChangeProblems.Select(p => "; " + p))}");
        }
        return o.ToString();
    }
}
