using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing.Internal;
using Arkki.Pdf.Signing.Internal.Changes;

namespace Arkki.Pdf.Signing;

/// <summary>
/// Checks the signatures and document timestamps in a PDF: integrity of the signed bytes, the signature value, the
/// PAdES attributes and level, the timestamp, revocation and, given trusted roots, the certificate chain.
/// <para>Revocation is checked with the lists and OCSP responses the file carries (its document security store);
/// <see cref="VerifyAsync"/> can fetch what is missing. Certificate policies and the freshness of revocation
/// information are not judged.</para>
/// </summary>
public static class PdfSignatureVerifier
{
    /// <summary>More signatures than a document has. Each is hashed over most of the file, so thousands of them would take hours.</summary>
    private const int MaxSignatures = 500;

    /// <summary>Verifies with the file's own data only; nothing is fetched.</summary>
    /// <param name="pdf">The signed file.</param>
    /// <param name="trustedRoots">Root certificates to build chains to; null skips the chain check.</param>
    /// <returns>One result for each signature and document timestamp; empty when the file has none.</returns>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is damaged beyond repair.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    public static IReadOnlyList<PdfSignatureInfo> Verify(byte[] pdf, X509Certificate2Collection? trustedRoots = null) =>
        // Without a revocation client nothing is awaited: the task is already complete.
        VerifyAsync(pdf, new PdfVerificationOptions { TrustedRoots = trustedRoots }).GetAwaiter().GetResult();

    /// <summary>
    /// Verifies, fetching revocation information the file lacks when <see cref="PdfVerificationOptions.Revocation"/> is
    /// set. What it finds wrong with a signature is in the result, not an exception.
    /// </summary>
    /// <param name="pdf">The signed file.</param>
    /// <param name="options">
    /// The trusted roots, more issuer certificates, where revocation information comes from, and how the file is opened.
    /// </param>
    /// <param name="cancellationToken">Cancels the fetching.</param>
    /// <returns>One result for each signature and document timestamp; empty when the file has none.</returns>
    /// <exception cref="InvalidDataException">
    /// The data is not a PDF file, is damaged beyond repair, or goes over a limit set in <see cref="PdfVerificationOptions.ReaderOptions"/>.
    /// </exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    public static async Task<IReadOnlyList<PdfSignatureInfo>> VerifyAsync(byte[] pdf, PdfVerificationOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(options);
        var reader = PdfReader.Open(pdf, options.ReaderOptions ?? PdfReaderOptions.Default);
        Dss dss = Dss.Read(reader);
        var checkedSignatures = new List<Checked>();
        var dictionaries = new List<PdfDict>();
        foreach (var (name, field, sig) in SignatureFields.Find(reader))
        {
            checkedSignatures.Add(checkedSignatures.Count < MaxSignatures
                ? await CheckAsync(reader, pdf, name, field, sig, dss, options, cancellationToken).ConfigureAwait(false)
                : new Checked(new PdfSignatureInfo { FieldName = name, Problem = $"The file has more signatures than the {MaxSignatures} that are checked." }, 0));
            dictionaries.Add(sig);
        }
        JudgeLaterChanges(reader, pdf, checkedSignatures, dictionaries);

        // B-LTA: a valid document timestamp made after the signature protects it and the validation data that was there by then.
        var dataBefore = new Dictionary<long, RevocationData>();
        RevocationData DataBefore(long end) => dataBefore.TryGetValue(end, out RevocationData? known) ? known : dataBefore[end] = dss.ToRevocationData(end);
        var result = new List<PdfSignatureInfo>(checkedSignatures.Count);
        foreach (var (info, end, isGood) in checkedSignatures)
        {
            bool archived = info.Level == PadesLevel.BaselineLT
                && checkedSignatures.Any(t => t.Info.IsDocumentTimestamp && t.Info.IsIntact && t.End > end && isGood!(DataBefore(t.End)));
            result.Add(archived ? info with { Level = PadesLevel.BaselineLTA } : info);
        }
        return result;
    }

    /// <summary>A signature, where what it covers ends, and whether given revocation information says its certificates were good.</summary>
    private readonly record struct Checked(PdfSignatureInfo Info, long End, Func<RevocationData, bool>? IsGood = null);

    /// <summary>What followed each signature that holds. One that does not says nothing about any version of the file.</summary>
    private static void JudgeLaterChanges(PdfReader reader, byte[] pdf, List<Checked> signatures, List<PdfDict> dictionaries)
    {
        var changes = new LaterChanges(reader, pdf);
        for (int i = 0; i < signatures.Count; i++)
        {
            var (info, end, _) = signatures[i];
            var (verdict, problems) = info.IsIntact ? changes.After(info.FieldName, dictionaries[i], end)
                : (PdfLaterChanges.Unknown, ["The signature is not intact, so what it was made for is not known."]);
            signatures[i] = signatures[i] with { Info = info with { LaterChanges = verdict, LaterChangeProblems = problems } };
        }
    }

    private static async Task<Checked> CheckAsync(PdfReader reader, byte[] pdf, string name, PdfDict field, PdfDict sig,
        Dss dss, PdfVerificationOptions options, CancellationToken ct)
    {
        string? Text(string key) => reader.Resolve(sig.Get(key)) is PdfString s ? PdfSerializer.DecodeText(s.Bytes) : null;
        bool docTimestamp = SignatureFields.IsDocumentTimestamp(reader, sig);
        var info = new PdfSignatureInfo
        {
            FieldName = name,
            SubFilter = (reader.Resolve(sig.Get("SubFilter")) as PdfName)?.Encoded,
            IsDocumentTimestamp = docTimestamp,
            SignerName = Text("Name"),
            Reason = Text("Reason"),
            Location = Text("Location"),
            ClaimedSigningTime = PdfReader.ParseDate(Text("M")),
            IsVisible = IsVisible(reader, field),
            Certification = Certification(reader, sig),
        };
        Checked Fail(string problem, long end = 0) => new(info with { Problem = problem }, end);

        if (reader.Resolve(sig.Get("ByteRange")) is not PdfArray { Items.Count: 4 } br || br.Items.Any(v => v is not PdfNumber))
            return Fail("The signature has no valid /ByteRange.");
        long[] range = br.Items.Select(v => ((PdfNumber)v).LongValue).ToArray();
        if (range[0] != 0 || range.Any(v => v < 0) || range[1] >= range[2] || range[2] > pdf.Length || range[3] > pdf.Length - range[2])
            return Fail("The /ByteRange lies outside the file.");
        if (pdf[range[1]] != '<' || pdf[range[2] - 1] != '>')
            return Fail("The /ByteRange gap is not exactly the /Contents string.");
        long end = range[2] + range[3];
        if (reader.Resolve(sig.Get("Contents")) is not PdfString contents) return Fail("The signature has no /Contents.", end);
        // The only bytes no signature covers: whatever else stood there could be anything, other pages included.
        if (!IsHexOf(pdf.AsSpan((int)range[1], (int)(range[2] - range[1])), contents.Bytes))
            return Fail("The /ByteRange leaves out more than the /Contents string.", end);
        info = info with { CoversWholeDocument = end == pdf.Length };
        if (!docTimestamp && info.SubFilter is not ("ETSI.CAdES.detached" or "adbe.pkcs7.detached"))
            return Fail($"Sub-filter '{info.SubFilter}' is not supported.", end);

        var signed = new byte[range[1] + range[3]];
        pdf.AsSpan(0, (int)range[1]).CopyTo(signed);
        pdf.AsSpan((int)range[2], (int)range[3]).CopyTo(signed.AsSpan((int)range[1]));

        var pool = new List<X509Certificate2>(dss.Certificates);
        if (options.Certificates is not null) pool.AddRange(options.Certificates);
        if (options.TrustedRoots is not null) pool.AddRange(options.TrustedRoots);
        X509Certificate2? cert;
        X509Certificate2? authority = null; // the timestamp's signer
        try
        {
            byte[] der = contents.Bytes;
            der = der[..Ess.EncodedLength(der)];
            if (docTimestamp)
            {
                if (!Rfc3161TimestampToken.TryDecode(der, out var token, out _) || !token.VerifySignatureForData(signed, out cert))
                    return Fail("The document timestamp does not match the file.", end);
                pool.AddRange(token.AsSignedCms().Certificates);
                info = info with { Certificate = cert, IsIntact = true, HasTimestamp = true, TimestampValid = true, TimestampTime = token.TokenInfo.Timestamp };
            }
            else
            {
                var cms = new SignedCms(new ContentInfo(signed), detached: true);
                cms.Decode(der);
                SignerInfo signer = cms.SignerInfos[0];
                cert = signer.Certificate;
                info = info with { Certificate = cert };
                cms.CheckSignature(verifySignatureOnly: true);
                info = info with { IsIntact = true };
                pool.AddRange(cms.Certificates);

                foreach (CryptographicAttributeObject a in signer.SignedAttributes)
                {
                    if (a.Oid.Value == Ess.SigningTimeOid) info = info with { HasSigningTimeAttribute = true };
                    if (a.Oid.Value == Ess.SigningCertificateV2Oid && cert is not null && a.Values.Count == 1 && Ess.Matches(a.Values[0].RawData, cert))
                        info = info with { HasSigningCertificateV2 = true };
                }
                foreach (CryptographicAttributeObject a in signer.UnsignedAttributes)
                {
                    if (a.Oid.Value != Ess.TimestampTokenOid || a.Values.Count == 0) continue;
                    info = info with { HasTimestamp = true };
                    if (Rfc3161TimestampToken.TryDecode(a.Values[0].RawData, out var token, out _)
                        && token.VerifySignatureForSignerInfo(signer, out authority))
                    {
                        info = info with { TimestampValid = true, TimestampTime = token.TokenInfo.Timestamp };
                        pool.AddRange(token.AsSignedCms().Certificates);
                    }
                }
            }
        }
        catch (Exception e) when (e is CryptographicException or System.Formats.Asn1.AsnContentException or InvalidOperationException or ArgumentOutOfRangeException)
        {
            return Fail("The signature does not match the signed bytes: " + e.Message, end);
        }

        // Anyone can make an authority that gives any time: with roots to check against, only a trusted one's time is proof.
        bool proven = info.TimestampTime is { } stampedAt && (docTimestamp ? cert : authority) is { } stamper
            && (options.TrustedRoots is null || IsTrusted(stamper, options.TrustedRoots, pool, stampedAt, out _));
        DateTimeOffset at = (proven || docTimestamp ? info.TimestampTime : null) ?? info.ClaimedSigningTime ?? DateTimeOffset.UtcNow;
        if (options.TrustedRoots is not null && cert is not null)
        {
            bool trusted = IsTrusted(cert, options.TrustedRoots, pool, at, out string reason);
            info = info with { ChainTrusted = trusted };
            if (!trusted) info = info with { Problem = "The certificate does not chain to a trusted root: " + reason };
        }

        // Revocation: first with what the file carries, which is what makes a signature long-term; then with what can be fetched.
        PdfRevocationStatus embedded = PdfRevocationStatus.NotChecked;
        Func<RevocationData, bool>? isGood = null;
        if (cert is not null)
        {
            RevocationData data = dss.ToRevocationData();
            var paths = new List<List<X509Certificate2>> { CertificatePath.Build(cert, pool) };
            // The timestamp is part of the proof: its authority's chain has to hold too.
            if (authority is not null) paths.Add(CertificatePath.Build(authority, pool));

            (PdfRevocationStatus status, string? problem) = Revocation(paths, data, at, proven);
            embedded = status;
            isGood = known => Revocation(paths, known, at, proven).Status == PdfRevocationStatus.Good;
            if (options.Revocation is not null && status is PdfRevocationStatus.NotChecked or PdfRevocationStatus.Unknown)
            {
                foreach (var path in paths) await FetchAsync(options.Revocation, path, data, ct).ConfigureAwait(false);
                (status, problem) = Revocation(paths, data, at, proven);
            }
            info = info with { Revocation = status };
            if (status == PdfRevocationStatus.Revoked) info = info with { Problem = problem };
        }
        // What the store held past its limit was not read: without a word a result would be unknown or untrusted for no reason.
        if (dss.IsCut && info.Revocation != PdfRevocationStatus.Revoked && (info.Revocation != PdfRevocationStatus.Good || info.ChainTrusted == false))
            info = info with { Problem = info.Problem is null ? Dss.CutProblem : $"{info.Problem.TrimEnd('.')}. {Dss.CutProblem}" };

        if (docTimestamp) return new Checked(info, end);
        bool baseline = info.SubFilter == "ETSI.CAdES.detached" && info.HasSigningCertificateV2 && !info.HasSigningTimeAttribute;
        PadesLevel level = !baseline ? PadesLevel.None
            : !info.TimestampValid ? PadesLevel.BaselineB
            : embedded != PdfRevocationStatus.Good ? PadesLevel.BaselineT
            : PadesLevel.BaselineLT;
        return new Checked(info with { Level = level }, end, isGood);
    }

    /// <summary>True when the bytes are one hex string, brackets included, that holds this value and nothing else.</summary>
    private static bool IsHexOf(ReadOnlySpan<byte> text, ReadOnlySpan<byte> value)
    {
        int digits = 0;
        foreach (byte b in text[1..^1])
        {
            if (PdfParser.IsWhite(b)) continue;
            if (!char.IsAsciiHexDigit((char)b) || digits / 2 >= value.Length) return false;
            int digit = digits % 2 == 0 ? value[digits / 2] >> 4 : value[digits / 2] & 15;
            if ("0123456789abcdef"[digit] != (b | 0x20)) return false;
            digits++;
        }
        return (digits + 1) / 2 == value.Length;
    }

    /// <summary>Whether a certificate chains to one of the roots at a moment, and why not. Revocation is checked apart, with the file's own data.</summary>
    private static bool IsTrusted(X509Certificate2 certificate, X509Certificate2Collection roots, List<X509Certificate2> pool, DateTimeOffset at, out string reason)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.AddRange(roots);
        foreach (X509Certificate2 extra in pool) chain.ChainPolicy.ExtraStore.Add(extra);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.VerificationTime = at.UtcDateTime;
        // A damaged certificate in the file can make the platform's chain builder throw instead of answering.
        try
        {
            bool trusted = chain.Build(certificate);
            reason = string.Join("; ", chain.ChainStatus.Select(s => s.StatusInformation.Trim()));
            return trusted;
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException)
        {
            reason = e.Message;
            return false;
        }
    }

    /// <summary>The status of every certificate on the paths below their roots, as one answer.</summary>
    private static (PdfRevocationStatus Status, string? Problem) Revocation(List<List<X509Certificate2>> paths, RevocationData data, DateTimeOffset at, bool proven)
    {
        if (data.IsEmpty) return (PdfRevocationStatus.NotChecked, null);
        bool unknown = false;
        foreach (List<X509Certificate2> path in paths)
        {
            unknown |= !CertificatePath.IsComplete(path);
            for (int i = 0; i + 1 < path.Count; i++)
            {
                if (path[i].Extensions["1.3.6.1.5.5.7.48.1.5"] is not null) continue; // id-pkix-ocsp-nocheck
                var (status, revokedAt) = data.Check(path[i], path[i + 1], at, proven);
                if (status == CertificateStatus.Revoked)
                    return (PdfRevocationStatus.Revoked, string.Create(CultureInfo.InvariantCulture,
                        $"The certificate '{path[i].Subject}' was revoked on {revokedAt:yyyy-MM-dd HH:mm:ss} UTC."));
                unknown |= status == CertificateStatus.Unknown;
            }
        }
        return (unknown ? PdfRevocationStatus.Unknown : PdfRevocationStatus.Good, null);
    }

    private static async Task FetchAsync(IRevocationClient client, List<X509Certificate2> path, RevocationData data, CancellationToken ct)
    {
        for (int i = 0; i + 1 < path.Count; i++)
        {
            if (data.Check(path[i], path[i + 1], DateTimeOffset.UtcNow, timeProven: false).Status != CertificateStatus.Unknown) continue;
            if (await client.GetOcspResponseAsync(path[i], path[i + 1], ct).ConfigureAwait(false) is { } ocsp) data.AddOcsp(ocsp);
            if (data.Check(path[i], path[i + 1], DateTimeOffset.UtcNow, timeProven: false).Status != CertificateStatus.Unknown) continue;
            if (await client.GetCrlAsync(path[i], ct).ConfigureAwait(false) is { } crl) data.AddCrl(crl);
        }
    }

    /// <summary>True when the field's widget has a box with an area.</summary>
    private static bool IsVisible(PdfReader reader, PdfDict field)
    {
        PdfDict widget = field;
        if (field.Get("Rect") is null && reader.Resolve(field.Get("Kids")) is PdfArray { Items.Count: > 0 } kids && reader.Resolve(kids.Items[0]) is PdfDict kid)
            widget = kid;
        return reader.ReadRect(widget.Get("Rect")) is { } r && Math.Abs(r[2] - r[0]) > 0 && Math.Abs(r[3] - r[1]) > 0;
    }

    /// <summary>The DocMDP permission of a certification signature (/Reference … /TransformParams /P).</summary>
    private static PdfCertificationLevel Certification(PdfReader reader, PdfDict sig)
    {
        if (reader.Resolve(sig.Get("Reference")) is not PdfArray references) return PdfCertificationLevel.None;
        foreach (PdfValue item in references.Items.Take(8))
        {
            if (reader.Resolve(item) is not PdfDict reference || reader.Resolve(reference.Get("TransformMethod")) is not PdfName { Encoded: "DocMDP" }) continue;
            int p = reader.Resolve(reference.Get("TransformParams")) is PdfDict parameters && reader.Resolve(parameters.Get("P")) is PdfNumber n ? n.IntValue : 2;
            return p is >= 1 and <= 3 ? (PdfCertificationLevel)p : PdfCertificationLevel.FormFilling;
        }
        return PdfCertificationLevel.None;
    }
}
