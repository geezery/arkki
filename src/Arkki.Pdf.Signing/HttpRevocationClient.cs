using System.Formats.Asn1;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Signing.Internal;

namespace Arkki.Pdf.Signing;

/// <summary>
/// Fetches OCSP responses and revocation lists over HTTP from the addresses a certificate carries (its authority
/// information access and CRL distribution point extensions). An address that fails gives null, so the caller can try
/// the other kind.
/// <para>The addresses are written by whoever made the certificate. An answer longer than 32 MB, or than the client's
/// <see cref="HttpClient.MaxResponseContentBufferSize"/> when that is less, is treated as no answer, so an address
/// that sends without end cannot fill memory. How long a call may take is the client's
/// <see cref="HttpClient.Timeout"/>, or the cancellation token's.</para>
/// </summary>
public sealed class HttpRevocationClient : IRevocationClient
{
    /// <summary>The most bytes one answer may have, unless the client allows fewer. A large authority's revocation list has some megabytes.</summary>
    internal const int MaxResponseBytes = 32 * 1024 * 1024;

    private readonly HttpClient _http;

    /// <summary>A client that asks through <paramref name="http"/>.</summary>
    /// <param name="http">The client to send with; its lifetime, timeout and proxy stay the caller's.</param>
    public HttpRevocationClient(HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(http);
        _http = http;
    }

    /// <summary>
    /// Asks the responders the certificate names, one after another, and returns the first answer (DER). Null when it
    /// names none or none answers. The answer is not checked here: the signer and the verifier do that.
    /// </summary>
    /// <param name="certificate">The certificate to ask about.</param>
    /// <param name="issuer">The certificate of the authority that issued it.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="OperationCanceledException">The call was cancelled, or the client's timeout ran out.</exception>
    public async Task<byte[]?> GetOcspResponseAsync(X509Certificate2 certificate, X509Certificate2 issuer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(issuer);
        byte[] request = OcspResponse.BuildRequest(certificate, issuer);
        foreach (Uri url in OcspUrls(certificate))
        {
            try
            {
                using var content = new ByteArrayContent(request);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/ocsp-request");
                using var message = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
                using HttpResponseMessage response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode && await ReadAsync(response, cancellationToken).ConfigureAwait(false) is { } body) return body;
            }
            catch (Exception e) when (e is HttpRequestException or IOException) { }
        }
        return null;
    }

    /// <summary>
    /// Fetches the revocation list from the addresses the certificate names, one after another, and returns the first
    /// that comes, in DER also when it is served as PEM text. Null when the certificate names none or none can be had.
    /// </summary>
    /// <param name="certificate">The certificate whose issuer's list is wanted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="OperationCanceledException">The call was cancelled, or the client's timeout ran out.</exception>
    public async Task<byte[]?> GetCrlAsync(X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        foreach (Uri url in CrlUrls(certificate))
        {
            try
            {
                using HttpResponseMessage response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode && await ReadAsync(response, cancellationToken).ConfigureAwait(false) is { } body) return FromPem(body);
            }
            catch (Exception e) when (e is HttpRequestException or IOException) { }
        }
        return null;
    }

    /// <summary>
    /// The body of an answer; null when it is longer than <see cref="MaxResponseBytes"/>, which no real answer is, or
    /// than the client takes in. The body is read as it comes, so the client's own limit is kept here.
    /// </summary>
    private async Task<byte[]?> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        long most = Math.Min(MaxResponseBytes, _http.MaxResponseContentBufferSize);
        if (response.Content.Headers.ContentLength > most) return null;
        using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var body = new MemoryStream();
        byte[] chunk = new byte[81920];
        for (int n; (n = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0;)
        {
            if (body.Length + n > most) return null;
            body.Write(chunk, 0, n);
        }
        return body.ToArray();
    }

    /// <summary>The HTTP and HTTPS addresses of the OCSP responders a certificate names. They are what the certificate says: check them before calling them from a server that can reach more than the internet.</summary>
    public static IReadOnlyList<Uri> OcspUrls(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        var urls = new List<Uri>();
        foreach (X509AuthorityInformationAccessExtension aia in certificate.Extensions.OfType<X509AuthorityInformationAccessExtension>())
            foreach (string text in aia.EnumerateOcspUris()) AddHttp(urls, text);
        return urls;
    }

    /// <summary>The HTTP and HTTPS addresses of the revocation lists a certificate names; unchecked, as for <see cref="OcspUrls"/>.</summary>
    public static IReadOnlyList<Uri> CrlUrls(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        var urls = new List<Uri>();
        foreach (string text in CrlAddresses(certificate)) AddHttp(urls, text);
        return urls;
    }

    /// <summary>The addresses of the revocation lists a certificate names, as it writes them.</summary>
    internal static List<string> CrlAddresses(X509Certificate2 certificate)
    {
        var found = new List<string>();
        X509Extension? extension = certificate.Extensions["2.5.29.31"]; // cRLDistributionPoints
        if (extension is null) return found;
        try
        {
            // SEQUENCE OF DistributionPoint { [0] { [0] fullName: GeneralNames { [6] URI … } } … }
            var first = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
            AsnReader points = new AsnReader(extension.RawData, AsnEncodingRules.BER).ReadSequence();
            while (points.HasData)
            {
                AsnReader point = points.ReadSequence();
                if (!point.HasData || !point.PeekTag().HasSameClassAndValue(first)) continue;
                AsnReader name = point.ReadSequence(first);
                if (!name.HasData || !name.PeekTag().HasSameClassAndValue(first)) continue;
                found.AddRange(Addresses(name.ReadSequence(first)));
            }
        }
        catch (AsnContentException) { }
        return found;
    }

    /// <summary>The addresses among the names of a distribution point.</summary>
    internal static List<string> Addresses(AsnReader names)
    {
        var uri = new Asn1Tag(TagClass.ContextSpecific, 6);
        var found = new List<string>();
        while (names.HasData)
        {
            if (names.PeekTag().HasSameClassAndValue(uri)) found.Add(names.ReadCharacterString(UniversalTagNumber.IA5String, uri));
            else names.ReadEncodedValue();
        }
        return found;
    }

    private static void AddHttp(List<Uri> urls, string text)
    {
        if (Uri.TryCreate(text, UriKind.Absolute, out Uri? url) && url.Scheme is "http" or "https" && !urls.Contains(url)) urls.Add(url);
    }

    /// <summary>Some authorities serve the list as PEM text; the DER inside is what a PDF stores.</summary>
    private static byte[] FromPem(byte[] body)
    {
        if (body.Length == 0 || body[0] == 0x30) return body;
        string text = System.Text.Encoding.ASCII.GetString(body);
        int begin = text.IndexOf("-----BEGIN X509 CRL-----", StringComparison.Ordinal), end = text.IndexOf("-----END X509 CRL-----", StringComparison.Ordinal);
        if (begin < 0 || end < begin) return body;
        try { return Convert.FromBase64String(text[(begin + 24)..end]); }
        catch (FormatException) { return body; }
    }
}
