using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of the wiki's Encryption and Signing page, and of the Security Model page where they concern signatures.
internal static partial class Recipes
{
    static partial void RunSigningRecipes()
    {
        var pki = new TestPki();
        SigningLock(pki);
        SigningContract(pki);
        SigningRefused(pki);
        SecurityUpload();
        SecurityHttp(pki);
        RunSignedFileRecipes(pki);
    }

    /// <summary>A contract form: a price and a name on the seller's side, a name on the buyer's, and a place for each to sign.</summary>
    private static byte[] ContractForm()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        PdfPage page = doc.AddPage();
        page.AddTextField("seller.name", 72, 72, 200, 18);
        page.AddTextField("price", 72, 100, 200, 18);
        page.AddTextField("buyer.name", 72, 130, 200, 18);
        page.AddSignatureField("seller.signature", 72, 200, 200, 50);
        page.AddSignatureField("buyer.signature", 72, 300, 200, 50);
        return doc.ToArray();
    }

    private static void SigningLock(TestPki pki)
    {
        byte[] pdf = ContractForm();
        X509Certificate2 sellerCert = pki.Signer;
        #region signing-lock
        byte[] sold = PdfSigner.Sign(pdf, sellerCert, new PdfSignatureOptions
        {
            FieldName = "seller.signature",
            FieldLock = PdfFieldLock.Only("seller.name", "price"),       // nobody may change these any more
        });
        #endregion
        Throws<InvalidOperationException>("recipe signing-lock locks the price", () => PdfForm.Fill(sold, f => f.SetValue("price", "1")));
        Check("recipe signing-lock leaves the buyer's name open", PdfForm.Fill(sold, f => f.SetValue("buyer.name", "x")).Length > sold.Length);
    }

    private static void SigningContract(TestPki pki)
    {
        byte[] form = ContractForm();
        X509Certificate2 sellerCert = pki.Signer, buyerCert = pki.EcSigner;
        var trustedRoots = new X509Certificate2Collection(pki.Root);

        #region signing-contract-seller
        // The seller fills its part, certifies the document and locks what it filled in.
        byte[] offer = PdfForm.Fill(form, f =>
        {
            f.SetValue("seller.name", "Konepaja Oy");
            f.SetValue("price", "12 500 €");
        });
        byte[] sold = PdfSigner.Sign(offer, sellerCert, new PdfSignatureOptions
        {
            FieldName = "seller.signature",
            Certification = PdfCertificationLevel.FormFilling,   // later: filling and signing only
            FieldLock = PdfFieldLock.Only("seller.name", "price"),
        });
        #endregion

        #region signing-contract-buyer
        // The buyer checks what came, fills its own part, signs last and locks everything.
        PdfSignatureInfo seller = PdfSignatureVerifier.Verify(sold, trustedRoots).Single();
        if (!seller.IsIntact || seller.ChainTrusted != true || !seller.CoversWholeDocument)
            throw new InvalidOperationException("This is not the offer the seller signed.");

        byte[] answered = PdfForm.Fill(sold, f => f.SetValue("buyer.name", "Maija Meikäläinen"));
        byte[] bought = PdfSigner.Sign(answered, buyerCert, new PdfSignatureOptions
        {
            FieldName = "buyer.signature",
            FieldLock = PdfFieldLock.All,
        });
        #endregion

        byte[] received = bought;
        #region signing-contract-receiver
        // The receiver knows who must have signed, and accepts nothing less.
        IReadOnlyList<PdfSignatureInfo> found = PdfSignatureVerifier.Verify(received, trustedRoots);
        bool accepted = true;
        foreach (string field in (string[])["seller.signature", "buyer.signature"])
        {
            PdfSignatureInfo? s = found.SingleOrDefault(s => s.FieldName == field);
            accepted &= s is { IsIntact: true, ChainTrusted: true }
                && s.Revocation != PdfRevocationStatus.Revoked
                && s.LaterChanges is PdfLaterChanges.None or PdfLaterChanges.Permitted;
        }
        #endregion
        Check("recipe signing-contract: the honest contract is accepted", accepted && found.Count == 2,
            string.Join("; ", found.Select(s => $"{s.FieldName} {s.Problem} {string.Join(" ", s.LaterChangeProblems)}")));
        Check("recipe signing-contract: each step appends", received.AsSpan().StartsWith(sold) && sold.AsSpan().StartsWith(offer));

        // Someone changes the locked price with a program that does not care.
        PdfReader reader = PdfReader.Open(bought);
        int price = reader.GetFormFields().Single(f => f.Name == "price").ObjectNumber;
        var update = new Pdf.Internal.IncrementalUpdate(reader, bought);
        update.Put(price, 0, Pdf.Internal.IncrementalUpdate.With((PdfDict)reader.GetObject(price)!, "V", new PdfString("1"u8.ToArray(), false)));
        received = update.Write(out _);
        var printed = new Printed();
        #region signing-later-changes
        foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(received, trustedRoots))
        {
            Console.WriteLine($"{s.FieldName}: intact {s.IsIntact}, later changes {s.LaterChanges}");
            foreach (string problem in s.LaterChangeProblems)
                Console.WriteLine("  " + problem);
        }
        // seller.signature: intact True, later changes NotPermitted
        //   The form field 'price' was filled in, but the signature 'seller.signature' locked it.
        #endregion
        string text = printed.Text;
        Check("recipe signing-later-changes", text.StartsWith("seller.signature: intact True, later changes NotPermitted\n  The form field 'price' was filled in, but the signature 'seller.signature' locked it.\n")
            && text.Contains("buyer.signature: intact True, later changes NotPermitted"), text);
    }

    private static void SigningRefused(TestPki pki)
    {
        X509Certificate2 cert = pki.EcSigner;
        byte[] pdf = PdfSigner.Sign(ContractForm(), pki.Signer, new PdfSignatureOptions { FieldName = "seller.signature", FieldLock = PdfFieldLock.All });
        var printed = new Printed();
        #region signing-refused
        try
        {
            byte[] signed = PdfSigner.Sign(pdf, cert, new PdfSignatureOptions { FieldName = "buyer.signature" });
            Console.WriteLine($"Signed: {signed.Length} bytes");
        }
        catch (InvalidOperationException e)
        {
            // An earlier signature locked the field, or allows no changes at all.
            Console.WriteLine(e.Message);
        }
        #endregion
        string text = printed.Text;
        Check("recipe signing-refused", text.Contains("'buyer.signature' cannot be signed") && text.Contains("locked it"), text);
    }

    private static void SecurityUpload()
    {
        #region security-upload
        // The answer is the text, or the reason for turning the file away.
        static (string? Text, string? Refused) ReadUpload(Stream upload)
        {
            // Never read an upload to its end before you know its size: 20 MB is plenty for a document.
            const int MaxFile = 20 * 1024 * 1024;
            var file = new MemoryStream();
            var buffer = new byte[81920];
            for (int n; (n = upload.Read(buffer)) > 0;)
            {
                if (file.Length + n > MaxFile) return (null, "The file is too large.");
                file.Write(buffer, 0, n);
            }
            file.Position = 0;
            try
            {
                PdfReader reader = PdfReader.Open(file, new PdfReaderOptions
                {
                    MaxPages = 500,
                    MaxObjects = 200_000,
                    MaxDecodedStreamBytes = 32 * 1024 * 1024,
                    MaxTotalDecodedBytes = 256L * 1024 * 1024,
                    MaxNestingDepth = 64,
                    MaxCharactersPerPage = 200_000,
                });
                PdfActiveContent active = reader.GetActiveContent();
                if (!active.IsComplete || active.HasJavaScript
                    || active.HasLaunchActions || active.HasEmbeddedFiles)
                    return (null, "The file holds more than pages.");
                return (reader.ExtractText(), null);
            }
            catch (PdfPasswordException) { return (null, "The file needs a password."); }
            catch (InvalidDataException) { return (null, "The file is damaged or too heavy."); }
            catch (NotSupportedException) { return (null, "The file uses something that is not read here."); }
        }
        #endregion
        Check("recipe security-upload reads an ordinary file", ReadUpload(new MemoryStream(ReceivedInvoice())).Text!.Contains("378,00"));
        Equal("recipe security-upload refuses an attachment", "The file holds more than pages.", ReadUpload(new MemoryStream(HybridFile())).Refused);
        Equal("recipe security-upload refuses a locked file", "The file needs a password.", ReadUpload(new MemoryStream(TestData.Pdf("encrypted"))).Refused);
        Equal("recipe security-upload refuses what is no PDF", "The file is damaged or too heavy.", ReadUpload(new MemoryStream(new byte[1000])).Refused);
        Equal("recipe security-upload refuses a large file", "The file is too large.", ReadUpload(new MemoryStream(new byte[20 * 1024 * 1024 + 1])).Refused);
    }

    #region security-http-handler
    /// <summary>Lets requests through to the named hosts only, whatever a certificate says.</summary>
    sealed class OnlyHosts(params string[] hosts)
        : DelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            hosts.Contains(request.RequestUri!.Host, StringComparer.OrdinalIgnoreCase)
                ? base.SendAsync(request, cancellationToken)
                : throw new HttpRequestException($"{request.RequestUri.Host} is not an allowed host.");
    }
    #endregion

    private static void SecurityHttp(TestPki pki)
    {
        #region security-http
        var http = new HttpClient(new OnlyHosts("ocsp.example-ca.com", "crl.example-ca.com"))
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 10 * 1024 * 1024,         // the largest answer it takes in
        };
        var revocation = new HttpRevocationClient(http);
        #endregion
        using (http)
        {
            // The test certificate names hosts that are not on the list: nothing is called, and there is no answer.
            Check("the test certificate names an address", HttpRevocationClient.CrlUrls(pki.Addressed).Count > 0 && HttpRevocationClient.OcspUrls(pki.Addressed).Count > 0);
            Check("recipe security-http calls no other host", revocation.GetCrlAsync(pki.Addressed).GetAwaiter().GetResult() is null
                && revocation.GetOcspResponseAsync(pki.Addressed, pki.Root).GetAwaiter().GetResult() is null);
        }
    }
}
