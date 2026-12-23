using System.Net.Http.Headers;

namespace Arkki.Pdf.Signing;

/// <summary>An RFC 3161 time-stamping authority over HTTP (<c>application/timestamp-query</c>).</summary>
public sealed class HttpTimestampClient : ITimestampClient
{
    private readonly HttpClient _http;
    private readonly Uri _url;

    /// <summary>A client of the authority at <paramref name="url"/>.</summary>
    /// <param name="http">The client to send with; its lifetime stays the caller's.</param>
    /// <param name="url">The authority's address.</param>
    public HttpTimestampClient(HttpClient http, Uri url)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(url);
        _http = http;
        _url = url;
    }

    /// <summary>Posts the request to the authority and returns its answer, both in DER. The signer checks the answer.</summary>
    /// <param name="timestampRequest">The TimeStampReq to send.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="HttpRequestException">The authority could not be reached, or answered with an error.</exception>
    public async Task<byte[]> RequestAsync(byte[] timestampRequest, CancellationToken cancellationToken = default)
    {
        using var content = new ByteArrayContent(timestampRequest);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/timestamp-query");
        using HttpResponseMessage response = await _http.PostAsync(_url, content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }
}
