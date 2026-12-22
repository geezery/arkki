using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Signing;

namespace Arkki.Tests;

/// <summary>
/// A throwaway PKI made in the test: a root CA, a signer, an ECDSA signer, a time-stamping authority that answers
/// RFC 3161 requests in memory, and the root's revocation lists and OCSP responder. Nothing leaves the process.
/// </summary>
internal sealed class TestPki
{
    public X509Certificate2 Root { get; }
    public X509Certificate2 Signer { get; }
    public X509Certificate2 EcSigner { get; }
    public X509Certificate2 Tsa { get; }
    public X509Certificate2 Expired { get; }
    /// <summary>A signer whose certificate names where its revocation list and OCSP responder are.</summary>
    public X509Certificate2 Addressed { get; }

    public const string CrlUrl = "http://crl.arkki.test/root.crl";
    public const string OcspUrl = "http://ocsp.arkki.test/";

    private readonly RSA _rootKey = RSA.Create(2048);

    public TestPki()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var rootReq = new CertificateRequest("CN=Arkki Test Root CA, O=Arkki Tests", _rootKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        rootReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        rootReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        rootReq.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootReq.PublicKey, false));
        Root = rootReq.CreateSelfSigned(now.AddDays(-2), now.AddYears(5));

        Signer = Issue("CN=Testi Allekirjoittaja, O=Arkki Tests, C=FI", RSA.Create(2048), now.AddDays(-1), now.AddYears(1), 2,
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, null);
        EcSigner = Issue("CN=EC Signer, O=Arkki Tests", ECDsa.Create(ECCurve.NamedCurves.nistP256), now.AddDays(-1), now.AddYears(1), 3,
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, null);
        Tsa = Issue("CN=Arkki Test TSA, O=Arkki Tests", RSA.Create(2048), now.AddDays(-1), now.AddYears(1), 4,
            X509KeyUsageFlags.DigitalSignature, "1.3.6.1.5.5.7.3.8",
            CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([CrlUrl]),
            new X509AuthorityInformationAccessExtension([OcspUrl], null));
        Expired = Issue("CN=Expired Signer, O=Arkki Tests", RSA.Create(2048), now.AddDays(-2).AddHours(1), now.AddDays(-1), 5,
            X509KeyUsageFlags.DigitalSignature, null);
        Addressed = Issue("CN=Addressed Signer, O=Arkki Tests", RSA.Create(2048), now.AddDays(-1), now.AddYears(1), 6,
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, null,
            CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([CrlUrl]),
            new X509AuthorityInformationAccessExtension([OcspUrl], null));
    }

    private X509Certificate2 Issue(string subject, AsymmetricAlgorithm key, DateTimeOffset from, DateTimeOffset to, byte serial, X509KeyUsageFlags usage, string? eku,
        params X509Extension[] more)
    {
        CertificateRequest req = key switch
        {
            RSA rsa => new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            ECDsa ec => new CertificateRequest(subject, ec, HashAlgorithmName.SHA256),
            _ => throw new ArgumentException(null, nameof(key)),
        };
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(usage, true));
        req.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Root, true, false));
        if (eku is not null) req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(eku)], true));
        foreach (X509Extension e in more) req.CertificateExtensions.Add(e);
        X509Certificate2 cert = req.Create(Root.SubjectName, X509SignatureGenerator.CreateForRSA(_rootKey, RSASignaturePadding.Pkcs1), from, to, [serial, 1]);
        X509Certificate2 withKey = key switch { RSA rsa => cert.CopyWithPrivateKey(rsa), ECDsa ec => cert.CopyWithPrivateKey(ec), _ => cert };
        key.Dispose();
        return withKey;
    }

    public string RootPem => Root.ExportCertificatePem();

    // ---- revocation ----

    /// <summary>The root's revocation list; <paramref name="revoked"/> are on it, revoked at <paramref name="revokedAt"/>.</summary>
    public byte[] Crl(DateTimeOffset? revokedAt = null, params X509Certificate2[] revoked)
    {
        var builder = new CertificateRevocationListBuilder();
        foreach (X509Certificate2 c in revoked) builder.AddEntry(c, revokedAt ?? DateTimeOffset.UtcNow.AddHours(-1));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return builder.Build(Root, 1, now.AddDays(7), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddMinutes(-1));
    }

    /// <summary>The same list with one more extension, a critical one: a list that covers only some certificates says so in one.</summary>
    public byte[] PartialCrl(string oid, byte[] value)
    {
        AsnReader tbs = new AsnReader(new AsnReader(Crl(), AsnEncodingRules.DER).ReadSequence().ReadEncodedValue(), AsnEncodingRules.DER).ReadSequence();
        var extensions = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
        var w = new AsnWriter(AsnEncodingRules.DER);
        using (w.PushSequence())
        {
            while (tbs.HasData)
            {
                if (!tbs.PeekTag().HasSameClassAndValue(extensions)) { w.WriteEncodedValue(tbs.ReadEncodedValue().Span); continue; }
                AsnReader own = tbs.ReadSequence(extensions).ReadSequence();
                using (w.PushSequence(extensions))
                using (w.PushSequence())
                {
                    while (own.HasData) w.WriteEncodedValue(own.ReadEncodedValue().Span);
                    using (w.PushSequence())
                    {
                        w.WriteObjectIdentifier(oid);
                        w.WriteBoolean(true);
                        w.WriteOctetString(value);
                    }
                }
            }
        }
        return Signed(w.Encode());
    }

    /// <summary>The root's revocation list as issued at <paramref name="thisUpdate"/>, its entries revoked an hour before for <paramref name="reason"/>.</summary>
    public byte[] CrlAt(DateTimeOffset thisUpdate, X509RevocationReason? reason, params X509Certificate2[] revoked)
    {
        var builder = new CertificateRevocationListBuilder();
        foreach (X509Certificate2 c in revoked) builder.AddEntry(c, thisUpdate.AddHours(-1), reason);
        return builder.Build(Root, 1, thisUpdate.AddDays(7), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, thisUpdate);
    }

    /// <summary>A certificate the root lets answer OCSP requests for it, valid from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public X509Certificate2 Responder(DateTimeOffset from, DateTimeOffset to, byte serial) =>
        Issue("CN=Arkki Test OCSP Responder, O=Arkki Tests", RSA.Create(2048), from, to, serial, X509KeyUsageFlags.DigitalSignature, "1.3.6.1.5.5.7.3.9");

    /// <summary>What the root, or <paramref name="signer"/> with its key, signs, with its algorithm and signature, and the signer's certificate after them.</summary>
    private byte[] Signed(byte[] toBeSigned, X509Certificate2? signer = null)
    {
        using RSA? own = signer?.GetRSAPrivateKey();
        var w = new AsnWriter(AsnEncodingRules.DER);
        using (w.PushSequence())
        {
            w.WriteEncodedValue(toBeSigned);
            using (w.PushSequence()) { w.WriteObjectIdentifier("1.2.840.113549.1.1.11"); w.WriteNull(); }
            w.WriteBitString((own ?? _rootKey).SignData(toBeSigned, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            if (signer is not null)
                using (w.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
                using (w.PushSequence())
                    w.WriteEncodedValue(signer.RawData);
        }
        return w.Encode();
    }

    /// <summary>
    /// The root's OCSP responder answering one request: good, revoked when the certificate is in <paramref name="revoked"/>,
    /// or that it does not know the certificate.
    /// </summary>
    public byte[] Ocsp(byte[] request, DateTimeOffset? revokedAt = null, bool unknown = false, params X509Certificate2[] revoked)
    {
        // The request names the certificate by hashes of its issuer and its serial number.
        AsnReader id = new AsnReader(request, AsnEncodingRules.DER).ReadSequence().ReadSequence().ReadSequence().ReadSequence().ReadSequence();
        id.ReadSequence();
        byte[] nameHash = id.ReadOctetString(), keyHash = id.ReadOctetString();
        System.Numerics.BigInteger serial = id.ReadInteger();
        if (!nameHash.AsSpan().SequenceEqual(SHA1.HashData(Root.SubjectName.RawData)) || !keyHash.AsSpan().SequenceEqual(SHA1.HashData(Root.PublicKey.EncodedKeyValue.RawData)))
            throw new InvalidDataException("The OCSP request is not about a certificate of the test root.");
        bool isRevoked = revoked.Any(c => new System.Numerics.BigInteger(c.SerialNumberBytes.Span, isUnsigned: false, isBigEndian: true) == serial);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return OcspResponse(nameHash, keyHash, serial, unknown ? 2 : isRevoked ? 1 : 0, revokedAt ?? now.AddHours(-1), null, now, now.AddMinutes(-1), null);
    }

    /// <summary>
    /// An answer about one of the root's certificates made to order: its status (0 good, 1 revoked, 2 unknown), the reason
    /// of a revocation, when the answer was true and when it was signed, and by whom: the root, or a responder it delegated.
    /// </summary>
    public byte[] OcspAbout(X509Certificate2 certificate, int status = 0, X509RevocationReason? reason = null, DateTimeOffset? thisUpdate = null,
        DateTimeOffset? producedAt = null, X509Certificate2? responder = null)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return OcspResponse(SHA1.HashData(Root.SubjectName.RawData), SHA1.HashData(Root.PublicKey.EncodedKeyValue.RawData),
            new System.Numerics.BigInteger(certificate.SerialNumberBytes.Span, isUnsigned: false, isBigEndian: true), status,
            (thisUpdate ?? now).AddHours(-1), reason, producedAt ?? now, thisUpdate ?? now.AddMinutes(-1), responder);
    }

    private byte[] OcspResponse(byte[] nameHash, byte[] keyHash, System.Numerics.BigInteger serial, int status, DateTimeOffset revokedAt, X509RevocationReason? reason,
        DateTimeOffset producedAt, DateTimeOffset thisUpdate, X509Certificate2? responder)
    {
        var tbs = new AsnWriter(AsnEncodingRules.DER);
        using (tbs.PushSequence())
        {
            using (tbs.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 2, isConstructed: true))) tbs.WriteOctetString(keyHash); // responder by key
            tbs.WriteGeneralizedTime(producedAt, omitFractionalSeconds: true);
            using (tbs.PushSequence())
            using (tbs.PushSequence())
            {
                using (tbs.PushSequence())
                {
                    using (tbs.PushSequence()) { tbs.WriteObjectIdentifier("1.3.14.3.2.26"); tbs.WriteNull(); }
                    tbs.WriteOctetString(nameHash);
                    tbs.WriteOctetString(keyHash);
                    tbs.WriteInteger(serial);
                }
                if (status == 2) tbs.WriteNull(new Asn1Tag(TagClass.ContextSpecific, 2));
                else if (status == 1)
                    using (tbs.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1, isConstructed: true)))
                    {
                        tbs.WriteGeneralizedTime(revokedAt, omitFractionalSeconds: true);
                        if (reason is { } why)
                            using (tbs.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true))) tbs.WriteEnumeratedValue(why);
                    }
                else tbs.WriteNull(new Asn1Tag(TagClass.ContextSpecific, 0));
                tbs.WriteGeneralizedTime(thisUpdate, omitFractionalSeconds: true);
                using (tbs.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
                    tbs.WriteGeneralizedTime(thisUpdate.AddDays(7), omitFractionalSeconds: true);
            }
        }
        byte[] basic = Signed(tbs.Encode(), responder);
        var response = new AsnWriter(AsnEncodingRules.DER);
        using (response.PushSequence())
        {
            response.WriteEnumeratedValue(OcspStatus.Successful);
            using (response.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
            using (response.PushSequence())
            {
                response.WriteObjectIdentifier("1.3.6.1.5.5.7.48.1.1");
                response.WriteOctetString(basic);
            }
        }
        return response.Encode();
    }

    private enum OcspStatus { Successful = 0 }

    /// <summary>
    /// The root's revocation services in memory: OCSP, lists, both or neither, with <paramref name="revoked"/> revoked
    /// at <paramref name="revokedAt"/>.
    /// </summary>
    public MemoryRevocation Revocation(bool ocsp = false, bool crl = true, DateTimeOffset? revokedAt = null, params X509Certificate2[] revoked) =>
        new(this, ocsp, crl, revokedAt, revoked);

    internal sealed class MemoryRevocation(TestPki pki, bool ocsp, bool crl, DateTimeOffset? revokedAt, X509Certificate2[] revoked) : IRevocationClient
    {
        public int OcspCalls { get; private set; }
        public int CrlCalls { get; private set; }

        public Task<byte[]?> GetOcspResponseAsync(X509Certificate2 certificate, X509Certificate2 issuer, CancellationToken cancellationToken = default)
        {
            OcspCalls++;
            if (!ocsp) return Task.FromResult<byte[]?>(null);
            // Built the way HttpRevocationClient builds it, so the request encoding is exercised too.
            byte[] request = Arkki.Pdf.Signing.Internal.OcspResponse.BuildRequest(certificate, issuer);
            return Task.FromResult<byte[]?>(pki.Ocsp(request, revokedAt, revoked: revoked));
        }

        public Task<byte[]?> GetCrlAsync(X509Certificate2 certificate, CancellationToken cancellationToken = default)
        {
            CrlCalls++;
            return Task.FromResult(crl ? pki.Crl(revokedAt, revoked) : null);
        }
    }

    /// <summary>A key held "elsewhere": it signs hashes and gives out only the certificate's public part.</summary>
    public IExternalSigner External(X509Certificate2 certificate, bool derEcdsa = false, X509Certificate2? keyFrom = null) =>
        new MemorySigner(certificate, keyFrom ?? certificate, derEcdsa);

    private sealed class MemorySigner(X509Certificate2 certificate, X509Certificate2 key, bool derEcdsa) : IExternalSigner
    {
        public X509Certificate2 Certificate { get; } = X509CertificateLoader.LoadCertificate(certificate.RawData);

        public Task<byte[]> SignHashAsync(byte[] hash, HashAlgorithmName hashAlgorithm, CancellationToken cancellationToken = default)
        {
            using RSA? rsa = key.GetRSAPrivateKey();
            if (rsa is not null) return Task.FromResult(rsa.SignHash(hash, hashAlgorithm, RSASignaturePadding.Pkcs1));
            using ECDsa ec = key.GetECDsaPrivateKey()!;
            return Task.FromResult(ec.SignHash(hash, derEcdsa ? DSASignatureFormat.Rfc3279DerSequence : DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        }
    }

    /// <summary>
    /// An in-memory time-stamping authority. <paramref name="corrupt"/> makes it answer for another hash, and
    /// <paramref name="at"/> makes it lie about the time.
    /// </summary>
    public ITimestampClient TimestampAuthority(bool corrupt = false, DateTimeOffset? at = null) => new MemoryTsa(Tsa, corrupt, at);

    private sealed class MemoryTsa(X509Certificate2 tsa, bool corrupt, DateTimeOffset? at) : ITimestampClient
    {
        private long _serial = 1000;

        private static byte[] SerialBytes(long n) => [0x10, (byte)(n >> 16), (byte)(n >> 8), (byte)n];

        public Task<byte[]> RequestAsync(byte[] timestampRequest, CancellationToken cancellationToken = default)
        {
            if (!Rfc3161TimestampRequest.TryDecode(timestampRequest, out var request, out _)) throw new InvalidDataException("Not a timestamp request.");
            byte[] hash = request.GetMessageHash().ToArray();
            if (corrupt) hash[0] ^= 0xFF;
            var tstInfo = new Rfc3161TimestampTokenInfo(new Oid("1.2.3.4.5"), request.HashAlgorithmId, hash,
                SerialBytes(Interlocked.Increment(ref _serial)), at ?? DateTimeOffset.UtcNow,
                accuracyInMicroseconds: 1_000_000, isOrdering: false, nonce: request.GetNonce());
            var cms = new SignedCms(new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), tstInfo.Encode()));
            var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, tsa) { IncludeOption = X509IncludeOption.EndCertOnly };
            var w = new AsnWriter(AsnEncodingRules.DER);
            using (w.PushSequence()) using (w.PushSequence()) using (w.PushSequence()) w.WriteOctetString(SHA256.HashData(tsa.RawData));
            signer.SignedAttributes.Add(new AsnEncodedData("1.2.840.113549.1.9.16.2.47", w.Encode()));
            cms.ComputeSignature(signer, silent: true);
            var resp = new AsnWriter(AsnEncodingRules.DER);
            using (resp.PushSequence())
            {
                using (resp.PushSequence()) resp.WriteInteger(0); // granted
                resp.WriteEncodedValue(cms.Encode());
            }
            return Task.FromResult(resp.Encode());
        }
    }
}
