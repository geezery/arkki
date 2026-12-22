using System.Net;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Signing;
using Arkki.Pdf.Signing.Internal;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>What revocation lists and OCSP answers are believed: who may answer, and which answer wins.</summary>
internal static class RevocationTests
{
    public static void Run()
    {
        var pki = new TestPki();
        DelegatedResponders(pki);
        LiftedHolds(pki);
        LongDownloads(pki);
    }

    /// <summary>The status of the test signer that the lists and answers give, now, with no time proven.</summary>
    private static CertificateStatus Status(TestPki pki, byte[][] ocsps, params byte[][] crls)
    {
        var data = new RevocationData();
        foreach (byte[] ocsp in ocsps) data.AddOcsp(ocsp);
        foreach (byte[] crl in crls) data.AddCrl(crl);
        return data.Check(pki.Signer, pki.Root, DateTimeOffset.UtcNow, timeProven: false).Status;
    }

    /// <summary>A responder the issuer delegated answers only while its own certificate is valid.</summary>
    private static void DelegatedResponders(TestPki pki)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        X509Certificate2 valid = pki.Responder(now.AddDays(-1), now.AddYears(1), 20);
        X509Certificate2 expired = pki.Responder(now.AddDays(-2).AddHours(1), now.AddDays(-1), 21);
        X509Certificate2 early = pki.Responder(now.AddDays(1), now.AddDays(2), 22);
        Equal("a delegated responder's answer", CertificateStatus.Good, Status(pki, [pki.OcspAbout(pki.Signer, responder: valid)]));
        Equal("an expired responder's answer is not believed", CertificateStatus.Unknown, Status(pki, [pki.OcspAbout(pki.Signer, responder: expired)]));
        Equal("a responder's answer from before it was valid is not believed", CertificateStatus.Unknown, Status(pki, [pki.OcspAbout(pki.Signer, responder: early)]));
        DateTimeOffset then = now.AddDays(-1.5);
        Equal("an answer made while the responder was valid holds after it expires", CertificateStatus.Good,
            Status(pki, [pki.OcspAbout(pki.Signer, thisUpdate: then, producedAt: then, responder: expired)]));
        Equal("a revocation told by an expired responder is not believed either", CertificateStatus.Unknown,
            Status(pki, [pki.OcspAbout(pki.Signer, status: 1, responder: expired)]));
    }

    /// <summary>A hold can be lifted, so a newer answer that says good wins over it; a revocation for any other reason stays.</summary>
    private static void LiftedHolds(TestPki pki)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow, before = now.AddDays(-1);
        byte[] oldHold = pki.CrlAt(before, X509RevocationReason.CertificateHold, pki.Signer);
        byte[] newHold = pki.CrlAt(now.AddMinutes(-1), X509RevocationReason.CertificateHold, pki.Signer);
        byte[] oldCompromise = pki.CrlAt(before, X509RevocationReason.KeyCompromise, pki.Signer);
        byte[] newEmpty = pki.CrlAt(now.AddMinutes(-1), null), oldEmpty = pki.CrlAt(before, null);
        byte[] newGood = pki.OcspAbout(pki.Signer), oldGood = pki.OcspAbout(pki.Signer, thisUpdate: before, producedAt: before);
        byte[][] none = [];

        Equal("a hold on an old list, good in a newer answer", CertificateStatus.Good, Status(pki, [newGood], oldHold));
        Equal("a hold on an old list, not on a newer list", CertificateStatus.Good, Status(pki, none, oldHold, newEmpty));
        Equal("a hold on an old list, not on a newer list, either order", CertificateStatus.Good, Status(pki, none, newEmpty, oldHold));
        Equal("a hold on the newest list stays", CertificateStatus.Revoked, Status(pki, [oldGood], newHold, oldEmpty));
        Equal("a hold on the only list stays", CertificateStatus.Revoked, Status(pki, none, oldHold));
        Equal("a compromised key stays revoked whatever is newer", CertificateStatus.Revoked, Status(pki, [newGood], oldCompromise, newEmpty));
        Equal("a revocation with no reason stays revoked whatever is newer", CertificateStatus.Revoked, Status(pki, [newGood], pki.CrlAt(before, null, pki.Signer)));
        Equal("a hold told by the responder, lifted on a newer list", CertificateStatus.Good,
            Status(pki, [pki.OcspAbout(pki.Signer, status: 1, reason: X509RevocationReason.CertificateHold, thisUpdate: before, producedAt: before)], newEmpty));
        Equal("a hold told by the responder, newer than the list", CertificateStatus.Revoked,
            Status(pki, [pki.OcspAbout(pki.Signer, status: 1, reason: X509RevocationReason.CertificateHold)], oldEmpty));
    }

    /// <summary>An address that sends more than any answer has gives no answer, whether it says how much it sends or not.</summary>
    private static void LongDownloads(TestPki pki)
    {
        const long over = HttpRevocationClient.MaxResponseBytes + 1L;
        using (var http = new HttpClient(new Sending(over, sayLength: false)))
        {
            var client = new HttpRevocationClient(http);
            Equal("a list longer than the limit, of no stated length", null, Wait(client.GetCrlAsync(pki.Addressed))?.Length);
            Equal("an OCSP answer longer than the limit, of no stated length", null, Wait(client.GetOcspResponseAsync(pki.Addressed, pki.Root))?.Length);
        }
        using (var http = new HttpClient(new Sending(over, sayLength: true)))
            Equal("a list that says it is longer than the limit is not read", null, Wait(new HttpRevocationClient(http).GetCrlAsync(pki.Addressed))?.Length);
        using (var http = new HttpClient(new Sending(HttpRevocationClient.MaxResponseBytes, sayLength: false)))
            Equal("a list as long as the limit", HttpRevocationClient.MaxResponseBytes, Wait(new HttpRevocationClient(http).GetCrlAsync(pki.Addressed))?.Length);
        // The answer is read as it comes, which the client's own limit does not see by itself: it is kept all the same.
        using (var http = new HttpClient(new Sending(2000, sayLength: false)) { MaxResponseContentBufferSize = 1000 })
            Equal("a list longer than the client takes in", null, Wait(new HttpRevocationClient(http).GetCrlAsync(pki.Addressed))?.Length);
    }

    private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    /// <summary>Answers every request with this many zero bytes, saying how many or not; a stated length is not checked here.</summary>
    private sealed class Sending(long length, bool sayLength) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpContent content = sayLength ? new ByteArrayContent([0x30]) : new StreamContent(new Zeros(length));
            if (sayLength) content.Headers.ContentLength = length;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }

    /// <summary>A stream of zero bytes of a length, made as it is read.</summary>
    private sealed class Zeros(long length) : Stream
    {
        private long _left = length;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = (int)Math.Min(count, _left);
            Array.Clear(buffer, offset, n);
            _left -= n;
            return n;
        }
    }
}
