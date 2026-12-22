namespace Arkki.Pdf.Signing;

/// <summary>
/// Sends an RFC 3161 time-stamp request and returns the authority's response. Implement it to reach a
/// time-stamping authority your own way, or use <see cref="HttpTimestampClient"/>.
/// </summary>
public interface ITimestampClient
{
    /// <summary>Posts the DER-encoded TimeStampReq and returns the DER-encoded TimeStampResp.</summary>
    Task<byte[]> RequestAsync(byte[] timestampRequest, CancellationToken cancellationToken = default);
}
