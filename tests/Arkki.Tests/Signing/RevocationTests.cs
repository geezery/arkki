using System.Security.Cryptography.X509Certificates;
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
}
