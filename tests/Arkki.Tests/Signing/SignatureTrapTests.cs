using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Signed files made to deceive the verifier or to keep it busy, and files the signer must not spoil. An audit found
/// each of them before 1.2.2.
/// </summary>
internal static class SignatureTrapTests
{
    public static void Run()
    {
        var pki = new TestPki();
        var roots = new X509Certificate2Collection(pki.Root);
        byte[] plain = PdfSigner.Sign(SigningTests.SampleDocument(), pki.Signer);
        byte[] stamped = Wait(PdfSigner.SignAsync(SigningTests.SampleDocument(), pki.Signer, new PdfSignatureOptions { Timestamp = pki.TimestampAuthority() }));
        Wrapped(plain);
        CarriesItsOwnContent(pki, plain);
        UntrustedAuthority(pki, roots);
        LoopingFields();
        LongFieldNames();
        ManyWidgets(pki);
        LongLocks();
        ManySignatures(plain);
        NumberListedTwice(plain);
        StoreOverTheLimit(pki, roots, stamped);
        RevokedInOneOfTwo(pki, roots, stamped);
        PartialLists(pki, roots, stamped);
        TimestampBeforeTheData(pki, roots, stamped);
        UnknownToTheResponder(pki, roots, stamped);
        EncryptedFile(pki, roots);
        StoreKeepsItsEntries(pki, roots, stamped);
        Generations(pki);
        GroupName(pki);
        BoxNotANumber(pki);
        ApplicationLimits(pki, plain);
    }

    private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private static int Find(byte[] pdf, string what, int from = 0) => pdf.AsSpan(from).IndexOf(Encoding.ASCII.GetBytes(what)) is var i and >= 0 ? from + i : -1;

    private static string Fails(Action action)
    {
        try { action(); return "nothing thrown"; }
        catch (Exception e) { return e.GetType().Name; }
    }

    /// <summary>Runs what may never end on a thread of its own; the answer, or "still running" after twenty seconds.</summary>
    private static string Within(Func<string> action)
    {
        string answer = "still running";
        var thread = new Thread(() => { try { answer = action(); } catch (Exception e) { answer = e.GetType().Name; } }, 16 * 1024 * 1024) { IsBackground = true };
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(20));
        return answer;
    }

    private static byte[] Update(byte[] pdf, Action<IncrementalUpdate> change)
    {
        var update = new IncrementalUpdate(PdfReader.Open(pdf), pdf);
        change(update);
        return update.Write(out _);
    }

    /// <summary>
    /// The bytes that are not signed grown from the signature's value to hold a new catalog as well. The signed bytes are
    /// as they were, and the old startxref points into the new part.
    /// </summary>
    private static void Wrapped(byte[] signed)
    {
        PdfReader r = PdfReader.Open(signed);
        int sig = r.GetFormFields()[0].ObjectNumber;
        var signature = (PdfRef)((PdfDict)r.GetObject(sig)!).Get("V")!;
        int start = Find(signed, "/Contents <") + 10, end = Find(signed, ">", start) + 1;
        int startxref = (int)IncrementalUpdate.StartXref(signed), tail = signed.Length - end;
        int page = r.Pages[0].Ref.Number, content = ((PdfNumber)r.Trailer.Get("Size")!).IntValue;
        string hex = Encoding.ASCII.GetString(signed, start, end - start);
        // The old cross-reference is lost under the new one, so what else signing wrote is written again.
        long unsigned = ((PdfNumber)r.Trailer.Get("Prev")!).LongValue;
        var kept = r.Entries.Where(e => e.Value.Type == 1 && e.Value.Offset > unsigned && e.Key != page && e.Key != signature.Number).Select(e =>
        {
            var b = new ByteBuf(256);
            PdfSerializer.Write(b, r.GetObject(e.Key)!, IncrementalUpdate.MapRef);
            return (e.Key, Encoding.Latin1.GetString(b.Span));
        }).ToList();
        // The byte range takes the same room whatever its numbers are, so the second round has every offset right.
        string more = "";
        long gapEnd = 0;
        for (int round = 0; round < 2; round++)
        {
            (int Number, string Body)[] objects =
            [
                (page, $"<< /Type /Page /Parent {((PdfRef)r.Pages[0].Dict.Get("Parent")!).Number} 0 R /MediaBox [0 0 600 800] /Contents {content} 0 R >>"),
                (signature.Number, $"<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /ETSI.CAdES.detached /ByteRange {$"[0 {start} {gapEnd} {tail}]",-60} /Contents {hex} >>"),
                (content, HandMadePdf.Stream("", "0 0 500 500 re f")),
                .. kept,
            ];
            string Table(int from)
            {
                var b = new StringBuilder("xref\n");
                foreach (var (number, body) in objects)
                {
                    b.Append($"{number} 1\n{from:D10} 00000 n \n");
                    from += $"{number} 0 obj\n{body}\nendobj\n".Length;
                }
                return b.Append($"trailer\n<< /Size {content + 1} /Root {((PdfRef)r.Trailer.Get("Root")!).Number} 0 R /Prev {((PdfNumber)r.Trailer.Get("Prev")!).IntValue} >>\n").ToString();
            }
            // The old startxref, which is signed, finds the new cross-reference where the old one was.
            more = new string(' ', startxref - end) + Table(startxref + Table(0).Length) + string.Concat(objects.Select(o => $"{o.Number} 0 obj\n{o.Body}\nendobj\n")) + "<00>";
            gapEnd = end + more.Length;
        }
        byte[] file = [.. signed.AsSpan(0, end), .. Encoding.Latin1.GetBytes(more), .. signed.AsSpan(end)];
        Check("the wrapped file shows another page", PdfReader.Open(file).Pages[0].Dict.Get("Contents") is PdfRef c && c.Number == content);
        PdfSignatureInfo s = PdfSignatureVerifier.Verify(file).Single();
        Check("a signature whose unsigned gap holds more than its value is not intact", !s.IsIntact, $"{s.LaterChanges}, whole: {s.CoversWholeDocument}");
    }

    /// <summary>A container that carries the bytes it signs says nothing about the file around it.</summary>
    private static void CarriesItsOwnContent(TestPki pki, byte[] signed)
    {
        var cms = new SignedCms(new ContentInfo("something else"u8.ToArray()), detached: false);
        cms.ComputeSignature(new CmsSigner(pki.Signer) { IncludeOption = X509IncludeOption.EndCertOnly });
        string hex = Convert.ToHexString(cms.Encode());
        byte[] file = (byte[])signed.Clone();
        int start = Find(file, "/Contents <") + 11, end = Find(file, ">", start);
        Encoding.ASCII.GetBytes(hex.PadRight(end - start, '0')).CopyTo(file, start);
        Check("a container with content of its own is not this file's signature", !PdfSignatureVerifier.Verify(file).Single().IsIntact);
    }

    /// <summary>Anyone can make a time-stamping authority that says what they like: only a trusted one proves a time.</summary>
    private static void UntrustedAuthority(TestPki pki, X509Certificate2Collection roots)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        byte[] Signed(TestPki authority) => Wait(PdfSigner.SignAsync(SigningTests.SampleDocument(), pki.Signer,
            new PdfSignatureOptions { Timestamp = authority.TimestampAuthority(at: now.AddHours(-3)) }));
        PdfRevocationStatus Status(byte[] pdf, X509Certificate2Collection trusted) => Wait(PdfSignatureVerifier.VerifyAsync(pdf,
            new PdfVerificationOptions { TrustedRoots = trusted, Revocation = pki.Revocation(revokedAt: now.AddHours(-2), revoked: pki.Signer) })).Single().Revocation;
        Equal("revoked after a trusted authority's time: good", PdfRevocationStatus.Good, Status(Signed(pki), roots));
        Equal("revoked after a time an unknown authority gives: revoked", PdfRevocationStatus.Revoked, Status(Signed(new TestPki()), roots));
    }

    /// <summary>Two fields without numbers whose children are the list they are in: twice as many on each level.</summary>
    private static void LoopingFields()
    {
        byte[] file = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields 4 0 R >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", "[<< /Kids 4 0 R >> << /Kids 4 0 R >>]");
        Equal("fields that hold themselves end", "InvalidDataException", Within(() => { PdfSignatureVerifier.Verify(file); return "read"; }));
        Equal("the locks on fields that hold themselves end", "InvalidDataException", Within(() => { FormLocks.Read(PdfReader.Open(file)); return "read"; }));
    }

    /// <summary>A long name that a hundred thousand children take over.</summary>
    private static void LongFieldNames() => Equal("fields that share a long name end", "InvalidDataException", Within(() =>
    {
        PdfSignatureVerifier.Verify(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [5 0 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", "<< /Type /Sig >>",
            $"<< /FT /Sig /V 4 0 R /T ({new string('n', 1_000_000)}) /Kids [{string.Concat(Enumerable.Repeat("<< /T (a) >> ", 100_000))}] >>"));
        return "read";
    }));

    /// <summary>A signature field with twenty thousand widgets, all of which change as it is signed.</summary>
    private static void ManyWidgets(TestPki pki)
    {
        const int count = 20_000;
        const string widget = "<< /Type /Annot /Subtype /Widget /Parent 4 0 R /Rect [0 0 0 0]";
        byte[] file = PdfSigner.Sign(HandMadePdf.Build(["<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", $"<< /FT /Sig /T (s) /Kids [{string.Join(' ', Enumerable.Range(5, count).Select(i => $"{i} 0 R"))}] >>",
            .. Enumerable.Repeat(widget + " >>", count)]), pki.Signer);
        byte[] changed = Update(file, u =>
        {
            int signature = u.Reserve();
            u.Put(signature, "<< /Type /Sig /ByteRange [0 1 2 3] >>"u8);
            u.Put(4, 0, IncrementalUpdate.With((PdfDict)u.Reader.GetObject(4)!, "V", new PdfOutputRef(signature)));
            for (int i = 0; i < count; i++) u.Put(5 + i, Encoding.ASCII.GetBytes(widget + " /F 132 >>"));
        });
        Equal("a signature field with twenty thousand widgets", "Permitted", Within(() => PdfSignatureVerifier.Verify(changed).Single(s => s.IsIntact).LaterChanges.ToString()));
    }

    /// <summary>A lock that names a hundred thousand fields, asked about many.</summary>
    private static void LongLocks()
    {
        string names = string.Join(' ', Enumerable.Range(0, 100_000).Select(i => $"(group{i})"));
        FormLocks locks = FormLocks.Read(PdfReader.Open(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
            $"<< /FT /Sig /T (s) /V << /Reference [<< /TransformMethod /FieldMDP /TransformParams << /Action /Include /Fields [{names}] >> >>] >> >>")));
        Equal("a lock of a hundred thousand names", "20000", Within(() => Enumerable.Range(0, 40_000).Count(i => locks.For($"group{99_999 - i}.{(i % 2 == 0 ? "a.b" : "c")}") is not null
            && locks.For($"other{i}") is null && i % 2 == 0).ToString()));
        Equal("a name of a million dots", "True", Within(() => (locks.For(new string('.', 1_000_000)) is null).ToString()));
        Check("a name that only begins alike is not locked", locks.For("group1x") is null && locks.For("group1") is not null && locks.For("group1.x") is not null);

        // One name more is refused rather than cut: the field left out would be one a fill could change.
        Equal("a lock of more than a hundred thousand names is refused", "InvalidDataException", Fails(() => FormLocks.Read(PdfReader.Open(HandMadePdf.Build(
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >> >>", HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
            $"<< /FT /Sig /T (s) /V << /Reference [<< /TransformMethod /FieldMDP /TransformParams << /Action /Include /Fields [{names} (last)] >> >>] >> >>")))));
    }

    /// <summary>One signature named by thousands of fields: each would be hashed and checked again.</summary>
    private static void ManySignatures(byte[] signed)
    {
        PdfReader r = PdfReader.Open(signed);
        int v = ((PdfRef)((PdfDict)r.GetObject(r.GetFormFields()[0].ObjectNumber)!).Get("V")!).Number;
        byte[] file = Update(signed, u =>
        {
            int list = u.Reserve();
            u.Put(list, Encoding.ASCII.GetBytes("[" + string.Concat(Enumerable.Range(0, 2000).Select(i => $"<< /FT /Sig /T (s{i}) /V {v} 0 R >> ")) + "]"));
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "AcroForm", new PdfDict([new("Fields", new PdfOutputRef(list))])));
        });
        var all = PdfSignatureVerifier.Verify(file);
        Check("no more than five hundred signatures are checked", all.Count == 2000 && all.Count(s => s.IsIntact) == 500 && all[^1].Problem?.Contains("more signatures") == true,
            $"{all.Count(s => s.IsIntact)} of {all.Count}");
    }

    /// <summary>An update that lists an object twice: readers differ on which of the two counts.</summary>
    private static void NumberListedTwice(byte[] signed)
    {
        PdfReader r = PdfReader.Open(signed);
        int page = r.Pages[0].Ref.Number;
        string body = Encoding.Latin1.GetString(Update(signed, u => u.Put(page, 0, r.Pages[0].Dict)).AsSpan(signed.Length));
        string dictionary = body[(body.IndexOf("obj\n", StringComparison.Ordinal) + 4)..body.IndexOf("\nendobj", StringComparison.Ordinal)];
        string one = $"{page} 0 obj\n{dictionary}\nendobj\n";
        string more = $"/Size {((PdfNumber)r.Trailer.Get("Size")!).IntValue} /Root {((PdfRef)r.Trailer.Get("Root")!).Number} 0 R /Prev {IncrementalUpdate.StartXref(signed)} "
            + string.Concat(r.Trailer.Entries.Where(e => e.Key is "Info" or "ID").Select(e =>
            {
                var b = new ByteBuf(64);
                PdfSerializer.Write(b, e.Value, IncrementalUpdate.MapRef);
                return $"/{e.Key} {Encoding.Latin1.GetString(b.Span)} ";
            }));
        // The second entry is an older version of the page, one from before the signature, or none at all.
        string entry = $"{signed.Length:D10} 00000 n \n";
        string table = $"xref\n{page} 1\n{entry}{page} 1\n0000000000 00001 f \ntrailer\n<< {more} >>\n";
        string rows = Encoding.Latin1.GetString(Convert.FromHexString($"01{signed.Length:X8}00" + $"01{signed.Length + one.Length:X8}00" + "000000000000"));
        string stream = $"{page + 1000} 0 obj\n<< /Type /XRef /Index [{page} 1 {page + 1000} 1 {page} 1] /W [1 4 1] {more} /Length {rows.Length} >>\nstream\n{rows}\nendstream\nendobj\n";
        foreach (string section in new[] { table, stream })
        {
            byte[] file = [.. signed, .. Encoding.Latin1.GetBytes($"{one}{section}startxref\n{signed.Length + one.Length}\n%%EOF\n")];
            PdfSignatureInfo s = PdfSignatureVerifier.Verify(file).Single();
            Check("an update that lists an object twice is not judged", s.LaterChanges == PdfLaterChanges.Unknown && s.LaterChangeProblems.Any(p => p.Contains("twice")), $"{s.LaterChanges}: {string.Join(" ", s.LaterChangeProblems)}");
        }
    }

    private static byte[] WithStore(byte[] signed, string more = "", params byte[][] lists) => Update(signed, u =>
    {
        var refs = new List<PdfValue>();
        foreach (byte[] list in lists)
        {
            int id = u.Reserve();
            u.PutStream(id, "", list);
            refs.Add(new PdfOutputRef(id));
        }
        int store = u.Reserve();
        u.Put(store, Encoding.ASCII.GetBytes($"<< /Type /DSS /CRLs [{string.Join(' ', refs.Select(r => $"{((PdfOutputRef)r).Id} 0 R"))}] {more} >>"));
        u.SetCatalog(IncrementalUpdate.With(u.Catalog, "DSS", new PdfOutputRef(store)));
    });

    /// <summary>A store whose streams pass a limit the reader must keep: the refusal reaches the caller.</summary>
    private static void StoreOverTheLimit(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        byte[] lt = Wait(PdfSigner.AddValidationDataAsync(stamped, pki.Revocation(), roots));
        PdfReader reader = PdfReader.Open(lt, new PdfReaderOptions { MaxTotalDecodedBytes = 1 });
        Equal("a limit passed in the store is told", "InvalidDataException", Fails(() => Arkki.Pdf.Signing.Internal.Dss.Read(reader)));
        // One list named two thousand times is one list.
        byte[] many = WithStore(stamped, "", [.. Enumerable.Repeat(pki.Crl(), 1)]);
        Equal("a list named again is read once", 1, Arkki.Pdf.Signing.Internal.Dss.Read(PdfReader.Open(Update(many, u =>
        {
            var store = (PdfDict)u.Reader.Resolve(u.Catalog.Get("DSS"))!;
            PdfValue list = ((PdfArray)store.Get("CRLs")!).Items[0];
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "DSS", IncrementalUpdate.With(store, "CRLs", new PdfArray([.. Enumerable.Repeat(list, 2000)]))));
        }))).ToRevocationData().Crls.Count);

        // The signer's list after two thousand names of something else: what is left out is said, not only missed.
        byte[] two = WithStore(stamped, "", "not a list"u8.ToArray(), pki.Crl());
        byte[] cut = Update(two, u =>
        {
            var store = (PdfDict)u.Reader.Resolve(u.Catalog.Get("DSS"))!;
            var lists = ((PdfArray)store.Get("CRLs")!).Items;
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "DSS", IncrementalUpdate.With(store, "CRLs", new PdfArray([.. Enumerable.Repeat(lists[0], 2000), lists[1]]))));
        });
        PdfSignatureInfo told = PdfSignatureVerifier.Verify(cut, roots).Single();
        Check("a store over the limit is told in the result", told.Revocation != PdfRevocationStatus.Good && told.Problem == Arkki.Pdf.Signing.Internal.Dss.CutProblem, told.Problem);
        PdfSignatureInfo whole = PdfSignatureVerifier.Verify(two, roots).Single();
        Check("a store within the limit tells nothing", whole.Revocation == PdfRevocationStatus.Good && whole.Problem is null, whole.Problem);
    }

    /// <summary>An old list, from before the certificate was revoked, beside the one that tells of it.</summary>
    private static void RevokedInOneOfTwo(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        byte[] old = pki.Crl(), now = pki.Crl(DateTimeOffset.UtcNow.AddHours(-2), pki.Signer);
        Equal("the list that tells of a revocation, first", PdfRevocationStatus.Revoked, PdfSignatureVerifier.Verify(WithStore(stamped, "", now, old), roots).Single().Revocation);
        Equal("the list that tells of a revocation, second", PdfRevocationStatus.Revoked, PdfSignatureVerifier.Verify(WithStore(stamped, "", old, now), roots).Single().Revocation);
    }

    /// <summary>A list that says it covers other certificates than the signer's does not make the signer's good.</summary>
    private static void PartialLists(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        static byte[] Scope(Action<AsnWriter> write)
        {
            var w = new AsnWriter(AsnEncodingRules.DER);
            using (w.PushSequence()) write(w);
            return w.Encode();
        }
        static Asn1Tag Tag(int n, bool constructed = false) => new(TagClass.ContextSpecific, n, constructed);
        static byte[] Point(string url) => Scope(w =>
        {
            using (w.PushSequence(Tag(0, true))) using (w.PushSequence(Tag(0, true))) w.WriteCharacterString(UniversalTagNumber.IA5String, url, Tag(6));
        });
        const string scope = "2.5.29.28";
        byte[] addressed = Wait(PdfSigner.SignAsync(SigningTests.SampleDocument(), pki.Addressed, new PdfSignatureOptions { Timestamp = pki.TimestampAuthority() }));
        PdfRevocationStatus With(byte[] signed, string oid, byte[] value) => PdfSignatureVerifier.Verify(WithStore(signed, "", pki.PartialCrl(oid, value)), roots).Single().Revocation;
        Equal("a list of users' certificates", PdfRevocationStatus.Good, With(stamped, scope, Scope(w => w.WriteBoolean(true, Tag(1)))));
        Equal("a list of authorities' certificates only", PdfRevocationStatus.Unknown, With(stamped, scope, Scope(w => w.WriteBoolean(true, Tag(2)))));
        Equal("a list for some reasons only", PdfRevocationStatus.NotChecked, With(stamped, scope, Scope(w => w.WriteNamedBitList(X509KeyUsageFlags.CrlSign, Tag(3)))));
        Equal("a list of other authorities' certificates", PdfRevocationStatus.NotChecked, With(stamped, scope, Scope(w => w.WriteBoolean(true, Tag(4)))));
        Equal("a list of changes to another", PdfRevocationStatus.NotChecked, With(stamped, "2.5.29.27", [2, 1, 1]));
        Equal("the list the certificate names", PdfRevocationStatus.Good, With(addressed, scope, Point(TestPki.CrlUrl)));
        Equal("a part the certificate does not name", PdfRevocationStatus.Unknown, With(addressed, scope, Point("http://crl.arkki.test/other.crl")));
        Equal("partial list is no answer to the signer", "InvalidOperationException", Fails(() => Wait(PdfSigner.AddValidationDataAsync(stamped,
            new Fixed(null, pki.PartialCrl(scope, Scope(w => w.WriteBoolean(true, Tag(2))))), roots))));
    }

    /// <summary>Answers with the same bytes whatever is asked.</summary>
    private sealed class Fixed(Func<X509Certificate2, X509Certificate2, byte[]>? ocsp, byte[]? crl) : IRevocationClient
    {
        public Task<byte[]?> GetOcspResponseAsync(X509Certificate2 certificate, X509Certificate2 issuer, CancellationToken cancellationToken = default) =>
            Task.FromResult(ocsp?.Invoke(certificate, issuer));
        public Task<byte[]?> GetCrlAsync(X509Certificate2 certificate, CancellationToken cancellationToken = default) => Task.FromResult(crl);
    }

    /// <summary>Validation data that came after the document timestamp is not protected by it.</summary>
    private static void TimestampBeforeTheData(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        byte[] archived = Wait(PdfSigner.AddDocumentTimestampAsync(stamped, pki.TimestampAuthority()));
        byte[] late = Wait(PdfSigner.AddValidationDataAsync(archived, pki.Revocation(), roots));
        Equal("validation data after the document timestamp: B-LT", PadesLevel.BaselineLT, PdfSignatureVerifier.Verify(late, roots)[0].Level);
        byte[] renewed = Wait(PdfSigner.AddDocumentTimestampAsync(late, pki.TimestampAuthority()));
        Equal("a document timestamp over the data: B-LTA", PadesLevel.BaselineLTA, PdfSignatureVerifier.Verify(renewed, roots)[0].Level);
        byte[] more = Wait(PdfSigner.AddValidationDataAsync(renewed, pki.Revocation(), roots));
        Equal("data added again after it: still B-LTA", PadesLevel.BaselineLTA, PdfSignatureVerifier.Verify(more, roots)[0].Level);
    }

    /// <summary>A responder that answers "I do not know this certificate" has not answered: the list is asked for.</summary>
    private static void UnknownToTheResponder(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        var client = new Fixed((c, i) => pki.Ocsp(Arkki.Pdf.Signing.Internal.OcspResponse.BuildRequest(c, i), unknown: true), pki.Crl());
        Equal("a responder that does not know: the list is taken", PadesLevel.BaselineLT,
            PdfSignatureVerifier.Verify(Wait(PdfSigner.AddValidationDataAsync(stamped, client, roots)), roots).Single().Level);
    }

    /// <summary>Validation data written plain into an encrypted file would be read as rubbish.</summary>
    private static void EncryptedFile(TestPki pki, X509Certificate2Collection roots)
    {
        foreach (string open in new[] { "", "pw" })
        {
            var doc = new PdfDocument { Encryption = new PdfEncryption(open, "owner") };
            doc.AddPage().AddSignatureField("s", 10, 10, 100, 40);
            byte[] file = doc.ToArray();
            string which = open.Length == 0 ? "opens without a password" : "has a password";
            Equal($"validation data for an encrypted file that {which} is refused", "NotSupportedException", Fails(() => Wait(PdfSigner.AddValidationDataAsync(file, pki.Revocation(), roots))));
            Equal($"a document timestamp for an encrypted file that {which} is refused", "NotSupportedException", Fails(() => Wait(PdfSigner.AddDocumentTimestampAsync(file, pki.TimestampAuthority()))));
        }
    }

    /// <summary>What another program put into the store, such as the data listed by signature, stays when it grows.</summary>
    private static void StoreKeepsItsEntries(TestPki pki, X509Certificate2Collection roots, byte[] stamped)
    {
        byte[] lt = Wait(PdfSigner.AddValidationDataAsync(WithStore(stamped, "/VRI << /ABCD << /TU (D:20261221) >> >>"), pki.Revocation(), roots));
        PdfReader r = PdfReader.Open(lt);
        Check("the store's /VRI is kept", ((PdfDict)r.Resolve(r.Catalog!.Get("DSS"))!).Get("VRI") is PdfDict { Entries.Count: 1 });
    }

    /// <summary>The application's own limits and password reach the file the verifier and the signer open, and every version of it.</summary>
    private static void ApplicationLimits(TestPki pki, byte[] plain)
    {
        var tight = new PdfReaderOptions { MaxObjects = 3 };
        Check("by default the signed file verifies", PdfSignatureVerifier.Verify(plain).Single().IsIntact);
        Equal("verifying within the application's limits", "InvalidDataException",
            Fails(() => Wait(PdfSignatureVerifier.VerifyAsync(plain, new PdfVerificationOptions { ReaderOptions = tight }))));
        Equal("signing within the application's limits", "InvalidDataException",
            Fails(() => PdfSigner.Sign(SigningTests.SampleDocument(), pki.Signer, new PdfSignatureOptions { ReaderOptions = tight })));
        Check("signing with options that set nothing", PdfSignatureVerifier.Verify(PdfSigner.Sign(SigningTests.SampleDocument(), pki.Signer,
            new PdfSignatureOptions { ReaderOptions = new PdfReaderOptions() })).Single().IsIntact);

        // A page nested deeper than the application allows, signed, and then replaced: only the signed version has it.
        byte[] deep = PdfSigner.Sign(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Extra [[[[[[1]]]]]] >>"), pki.Signer);
        byte[] flattened = Update(deep, u => u.Put(3, 0, new PdfDict([.. ((PdfDict)u.Reader.GetObject(3)!).Entries.Where(e => e.Key != "Extra")])));
        var shallow = new PdfVerificationOptions { ReaderOptions = new PdfReaderOptions { MaxNestingDepth = 4 } };
        Equal("without limits the change is judged", PdfLaterChanges.NotPermitted, PdfSignatureVerifier.Verify(flattened).Single().LaterChanges);
        Check("the file as it is now is within the limit", PdfReader.Open(flattened, shallow.ReaderOptions!).PageCount == 1);
        Equal("the versions before a change keep the application's limits", "InvalidDataException", Fails(() => Wait(PdfSignatureVerifier.VerifyAsync(flattened, shallow))));

        var doc = new PdfDocument { Encryption = new PdfEncryption("pw", "owner") };
        doc.AddPage().AddSignatureField("s", 10, 10, 100, 40);
        byte[] locked = doc.ToArray();
        var withPassword = new PdfReaderOptions { Password = "pw" };
        Equal("verifying an encrypted file without its password", "PdfPasswordException", Fails(() => PdfSignatureVerifier.Verify(locked)));
        Equal("verifying an encrypted file with its password", 0, Wait(PdfSignatureVerifier.VerifyAsync(locked, new PdfVerificationOptions { ReaderOptions = withPassword })).Count);
        Equal("signing an encrypted file with its password is still refused", "NotSupportedException",
            Fails(() => PdfSigner.Sign(locked, pki.Signer, new PdfSignatureOptions { FieldName = "s", ReaderOptions = withPassword })));
    }

    /// <summary>A field whose object has a generation of its own is replaced under the same one, or nothing refers to it any more.</summary>
    private static void Generations(TestPki pki)
    {
        byte[] file = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 2 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 2 R] >>", "<< /Type /Annot /Subtype /Widget /FT /Sig /T (s) /Rect [0 0 0 0] /P 3 0 R >>");
        string text = Encoding.Latin1.GetString(file).Replace("4 0 obj", "4 2 obj");
        int entry = text.IndexOf($"{text.IndexOf("4 2 obj", StringComparison.Ordinal):D10} 00000 n", StringComparison.Ordinal);
        file = Encoding.Latin1.GetBytes(text.Remove(entry + 11, 5).Insert(entry + 11, "00002"));
        byte[] signed = PdfSigner.Sign(file, pki.Signer, new PdfSignatureOptions { FieldName = "s" });
        Check("a field of generation 2 stays one", Find(signed, "\n4 2 obj", file.Length - 1) > 0 && Find(signed, "\n4 0 obj", file.Length - 1) < 0);
        Equal("the signature of a field of generation 2", PdfLaterChanges.None, PdfSignatureVerifier.Verify(signed).Single().LaterChanges);
    }

    /// <summary>A new field may not take the name of a group: two fields would have one name.</summary>
    private static void GroupName(TestPki pki) => Equal("a signature named as a group of fields is refused", "ArgumentException",
        Fails(() => PdfSigner.Sign(FieldLockTests.Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "buyer" })));

    private static void BoxNotANumber(TestPki pki)
    {
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity })
            foreach (PdfSignatureAppearance look in new PdfSignatureAppearance[] { new() { X = bad, Width = 100, Height = 40 }, new() { Y = bad, Width = 100, Height = 40 },
                new() { Width = bad, Height = 40 }, new() { Width = 100, Height = bad }, new() { Width = 100, Height = 40, FontSize = bad } })
                Equal("a box that is no number is refused", "ArgumentException", Fails(() => PdfSigner.Sign(SigningTests.SampleDocument(), pki.Signer, new PdfSignatureOptions { Appearance = look })));
    }
}
