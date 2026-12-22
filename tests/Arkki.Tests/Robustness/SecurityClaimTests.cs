using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>What the wiki's Security Model and Reading pages promise and no other suite checks.</summary>
internal static class SecurityClaimTests
{
    public static void Run()
    {
        Merging();
        OnePageDamaged();
        CutOff();
        Encryption();
        RadioGroup();
        BlockedHosts();
    }

    private static void Merging()
    {
        byte[] loaded = Build(
            "<< /Type /Catalog /Pages 2 0 R /OpenAction 4 0 R /AA << /WC 4 0 R >> /Names << /JavaScript << /Names [(a) 4 0 R] >> /EmbeddedFiles << /Names [(f) 5 0 R] >> >> /Outlines 7 0 R >>",
            Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [<< /Subtype /Link /Rect [0 0 9 9] /A << /S /Launch /F (x.exe) >> >>] >>",
            "<< /S /JavaScript /JS (app.alert) >>", "<< /Type /Filespec /F (f) /EF << /F 6 0 R >> >>", Stream("/Type /EmbeddedFile", "x"),
            "<< /First 8 0 R /Last 8 0 R /Count 1 >>", "<< /Title (Go) /Parent 7 0 R /A 4 0 R >>");
        PdfActiveContent before = PdfReader.Open(loaded).GetActiveContent();
        PdfReader after = PdfReader.Open(PdfDocument.Merge([loaded]).ToArray());
        PdfActiveContent left = after.GetActiveContent();
        Check("merging leaves scripts, attachments and bookmarks of the document behind", before is { HasJavaScript: true, HasEmbeddedFiles: true }
            && left is { HasJavaScript: false, HasEmbeddedFiles: false, IsComplete: true } && after.GetBookmarks().Count == 0, string.Join("; ", left.Items));
        Check("but an annotation keeps its action, and is reported", left.HasLaunchActions);
    }

    private static void OnePageDamaged()
    {
        PdfReader r = PdfReader.Open(Build(Catalog, Pages(3, 4),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 5 0 R /Resources << /Font << /F 7 0 R >> >> >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 6 0 R /Resources << /Font << /F 7 0 R >> >> >>",
            Stream("/Filter /FlateDecode", "this is not deflated"), Stream("", "BT /F 12 Tf 50 700 Td (Second) Tj ET"),
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));
        Equal("a page that cannot be decoded has no text, and the next is read", ("", "Second"), (r.ExtractText(0).Trim(), r.ExtractText(1).Trim()));
        Equal("a search goes past it", 1, r.SearchText("Second").Single().PageIndex);
    }

    private static void CutOff()
    {
        byte[] whole = TestData.Pdf("uncompressed");
        PdfReader r = PdfReader.Open(whole[..^150]);
        Equal("a file without its end is mended", 2, r.PageCount);
        Throws<InvalidDataException>("a file without a catalog is refused", () => PdfReader.Open(Build("<< /Nothing true >>")));
    }

    private static void Encryption()
    {
        var doc = new PdfDocument { Encryption = new PdfEncryption("secret") };
        doc.Info.CreationDate = TestData.Date;
        doc.AddPage(123, 456);
        byte[] once = doc.ToArray();
        Check("page sizes can be seen without the password", Encoding.Latin1.GetString(once).Contains("123 456"));
        Check("two encryptions are never alike", !once.AsSpan().SequenceEqual(doc.ToArray()));
        doc.Encryption = new PdfEncryption("", "owner", PdfPermissions.None);
        Check("a file that forbids everything is still read", PdfReader.Open(doc.ToArray()) is { PageCount: 1, Permissions: PdfPermissions.None });
    }

    /// <summary>The difference to pyHanko the wiki tells: Arkki counts a radio group as filling a form.</summary>
    private static void RadioGroup()
    {
        var pki = new TestPki();
        var doc = new PdfDocument();
        PdfPage page = doc.AddPage();
        page.AddRadioButton("delivery", "courier", 50, 50, 12);
        page.AddRadioButton("delivery", "pickup", 50, 70, 12);
        byte[] certified = PdfSigner.Sign(doc.ToArray(), pki.Signer, new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling });
        PdfSignatureInfo s = PdfSignatureVerifier.Verify(PdfForm.Fill(certified, f => f.SetValue("delivery", "pickup"))).Single();
        Check("a radio group filled after a certification is permitted", s.IsIntact && s.LaterChanges == PdfLaterChanges.Permitted, string.Join(" ", s.LaterChangeProblems));
    }

    private sealed class Silent : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("blocked");
    }

    private static void BlockedHosts()
    {
        var pki = new TestPki();
        byte[] signed = PdfSigner.Sign(SigningTests.SampleDocument(), pki.Addressed);
        using var http = new HttpClient(new Silent());
        PdfSignatureInfo s = PdfSignatureVerifier.VerifyAsync(signed, new PdfVerificationOptions
        {
            TrustedRoots = new X509Certificate2Collection(pki.Root), Revocation = new HttpRevocationClient(http),
        }).GetAwaiter().GetResult().Single();
        Equal("an authority that cannot be reached leaves the revocation unchecked", PdfRevocationStatus.NotChecked, s.Revocation);
    }
}
