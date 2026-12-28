using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

// The examples of the wiki's Cookbook for existing files.
internal static partial class Recipes
{
    private static void RunFileRecipes()
    {
        FilesInvoiceXml();
        FilesCheck();
        FilesLabelField();
        FilesComments();
        FilesBoxes();
        FilesSearch();
        FilesMerge();
        FilesSplit();
        FilesStamp();
        FilesFlatten();
        FilesEncrypt();
        FilesSmaller();
        FilesSizes();
    }

    private static void RunSignedFileRecipes(TestPki pki)
    {
        FilesTwoParties(pki);
        FilesReport(pki);
        FilesArchive(pki).GetAwaiter().GetResult();
    }

    /// <summary>An invoice with its XML inside, as a Factur-X file carries it.</summary>
    private static byte[] HybridFile()
    {
        PdfDocument doc = PdfDocument.Open(ReceivedInvoice());
        doc.Attach("factur-x.xml", "<Invoice/>"u8.ToArray(), "text/xml", "Factur-X invoice").Relationship = PdfAttachmentRelationship.Alternative;
        return doc.ToArray();
    }

    private static void FilesInvoiceXml()
    {
        byte[] received = HybridFile();
        #region files-invoice-xml
        PdfReader reader = PdfReader.Open(received);
        PdfAttachment? invoice = reader.GetAttachments()
            .FirstOrDefault(a => a.Name.ToLowerInvariant()
                is "factur-x.xml" or "zugferd-invoice.xml" or "xrechnung.xml");
        byte[]? xml = invoice?.Data;        // null: an ordinary PDF, without data for a program
        #endregion
        Equal("recipe files-invoice-xml", "<Invoice/>", Encoding.UTF8.GetString(xml!));
    }

    private static void FilesCheck()
    {
        byte[] received = HybridFile();
        var printed = new Printed();
        #region files-check
        PdfReader reader = PdfReader.Open(received, new PdfReaderOptions
        {
            MaxPages = 1000,
            MaxTotalDecodedBytes = 256L * 1024 * 1024,
        });
        PdfActiveContent report = reader.GetActiveContent();

        if (!report.IsComplete) Console.WriteLine("A part of the file cannot be read.");
        foreach (PdfActiveContentItem item in report.Items.Where(i => i.Kind != PdfActiveContentKind.Uri))
            Console.WriteLine(item);
        #endregion
        Equal("recipe files-check", "EmbeddedFile in attachments: factur-x.xml\n", printed.Text);
    }

    private static void FilesLabelField()
    {
        byte[] pdf = ReceivedInvoice();
        #region files-label-field
        PdfReader reader = PdfReader.Open(pdf);
        var whole = new PdfTextSearchOptions { WholeWords = true };
        PdfTextMatch? label = reader.SearchText("Total", whole).FirstOrDefault();
        if (label is null) throw new InvalidOperationException("The label is not in the document.");

        PdfDocument doc = PdfDocument.Open(pdf);
        PdfBox box = label.Boxes[^1];
        doc.Pages[label.PageIndex].AddSignatureField("approval", box.Right + 10, box.Y - 14, 180, 40);
        byte[] prepared = doc.ToArray();
        #endregion
        Check("recipe files-label-field", PdfReader.Open(prepared).GetFormFields().Single() is { Name: "approval", Kind: PdfFieldKind.Signature });
        PdfBox at = PdfReader.Open(prepared).GetAnnotations(0).Single().Bounds;
        Check("recipe files-label-field puts it beside the label", Math.Abs(at.X - box.Right - 10) < 0.01 && Math.Abs(at.Y - box.Y + 14) < 0.01, at.ToString());
    }

    private static void FilesComments()
    {
        byte[] reviewed = ReviewedContract();
        var printed = new Printed();
        #region files-comments
        PdfReader reader = PdfReader.Open(reviewed);
        for (int page = 0; page < reader.PageCount; page++)
        {
            foreach (PdfAnnotationInfo note in reader.GetAnnotations(page))
            {
                if (note.Kind is PdfAnnotationKind.Link or PdfAnnotationKind.Widget) continue;
                if (note.Contents is null) continue;
                string about = string.Join(" ", note.Boxes.Select(b => reader.ExtractText(page, b)));
                string marked = about.Length > 0 ? $" (about \"{about}\")" : "";
                Console.WriteLine($"Page {page + 1}, {note.Author}: {note.Contents}{marked}");
            }
        }
        #endregion
        Equal("recipe files-comments", "Page 1, Maija: Too high (about \"100 euros\")\nPage 1, Ville: It includes delivery\nPage 1, Maija: Fine then\n", printed.Text);
    }

    private static void FilesBoxes()
    {
        byte[] batch = PdfDocument.Merge([ReceivedInvoice(), ReceivedInvoice()]).ToArray();
        var printed = new Printed();
        #region files-box-every-page
        var numberBox = new PdfBox(X: 135, Y: 45, Width: 120, Height: 22);     // points from the top-left corner

        PdfReader reader = PdfReader.Open(batch);
        for (int page = 0; page < reader.PageCount; page++)
        {
            string number = reader.ExtractText(page, numberBox).Trim();
            Console.WriteLine($"page {page + 1}: {number}");
        }
        #endregion
        string text = printed.Text;
        Check("recipe files-box-every-page", text.StartsWith("page 1: 12345\n") && text.Contains("\npage 3: 12345\n"), text);
    }

    private static void FilesSearch()
    {
        var archive = new Dictionary<string, byte[]> { ["a.pdf"] = ReceivedInvoice(), ["b.pdf"] = Manual(), ["c.pdf"] = [1, 2, 3] };
        var printed = new Printed();
        #region files-search-many
        foreach (var (name, pdf) in archive)
        {
            try
            {
                var pages = PdfReader.Open(pdf)
                    .SearchText("konepaja oy", new PdfTextSearchOptions { IgnoreCase = true })
                    .Select(m => m.PageIndex + 1).Distinct().ToList();
                if (pages.Count > 0) Console.WriteLine($"{name}: page {string.Join(", ", pages)}");
            }
            catch (Exception e) when (e is InvalidDataException or PdfPasswordException or NotSupportedException)
            {
                Console.WriteLine($"{name}: not read, {e.Message}");
            }
        }
        #endregion
        string text = printed.Text;
        Check("recipe files-search-many", text.StartsWith("a.pdf: page 1\nc.pdf: not read, "), text);
    }

    private static void FilesMerge()
    {
        var files = new Dictionary<string, byte[]> { ["Invoice"] = ReceivedInvoice(), ["Manual"] = Manual() };
        #region files-merge-bookmarks
        var doc = new PdfDocument();
        foreach (var (title, pdf) in files)
        {
            IReadOnlyList<PdfPage> pages = doc.ImportPages(PdfReader.Open(pdf));
            doc.Outline.Add(title, pages[0]);
        }
        byte[] merged = doc.ToArray();
        #endregion
        Equal("recipe files-merge-bookmarks", "Invoice@0,Manual@2", string.Join(",", PdfReader.Open(merged).GetBookmarks().Select(b => $"{b.Title}@{b.PageIndex}")));
        Equal("recipe files-merge-bookmarks keeps every page", 8, PdfReader.Open(merged).PageCount);
    }

    private static void FilesSplit()
    {
        byte[] manual = Manual();                    // labelled i, ii, 1, 2, A-1, A-2
        #region files-split-labels
        PdfReader reader = PdfReader.Open(manual);
        IReadOnlyList<string> labels = reader.GetPageLabels()
            ?? throw new InvalidOperationException("The pages have no labels to split by.");

        // "A-1" and "A-2" are the part "A-"; "1" and "2" the part "";
        // "i" and "ii", which end in no digit, are "front".
        static string Part(string label) => label.Length > 0 && char.IsAsciiDigit(label[^1])
            ? label.TrimEnd("0123456789".ToCharArray())
            : "front";

        var parts = new Dictionary<string, byte[]>();
        foreach (var part in Enumerable.Range(0, reader.PageCount).GroupBy(page => Part(labels[page])))
            parts[part.Key] = PdfDocument.ExtractPages(manual, [.. part]).ToArray();
        #endregion
        Equal("recipe files-split-labels", "front:2,:2,A-:2", string.Join(",", parts.Select(p => $"{p.Key}:{PdfReader.Open(p.Value).PageCount}")));
    }

    private static void FilesStamp()
    {
        byte[] pdf = ReceivedInvoice(), fontFile = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Bold.ttf"));
        #region files-stamp
        PdfDocument doc = PdfDocument.Open(pdf);
        PdfFont font = doc.AddFont(fontFile);
        foreach (PdfPage page in doc.Pages)
        {
            PdfCanvas c = page.Canvas;                     // draws on top of what the page has
            c.Save();
            c.SetOpacity(0.15);
            c.TextRotated(font, 120, page.Width / 2 - 130, page.Height / 2 + 130, 45, "COPY");
            c.Restore();
        }
        byte[] stamped = doc.ToArray();
        #endregion
        PdfReader r = PdfReader.Open(stamped);
        Check("recipe files-stamp", Enumerable.Range(0, 2).All(i => r.ExtractText(i).Contains("COPY") && r.ExtractText(i).Contains("12345")));
    }

    private static void FilesFlatten()
    {
        byte[] form = ContractForm();
        #region files-fill-flatten
        PdfDocument doc = PdfDocument.Open(form);
        doc.Form.SetValue("seller.name", "Konepaja Oy");
        doc.Form.SetValue("price", "12 500 €");
        doc.Form.Flatten();     // the values become page content; empty signature fields stay
        byte[] finished = doc.ToArray();
        #endregion
        PdfReader r = PdfReader.Open(finished);
        Check("recipe files-fill-flatten", r.ExtractText(0).Contains("Konepaja Oy") && r.GetFormFields().All(f => f.Kind == PdfFieldKind.Signature));
    }

    private static void FilesEncrypt()
    {
        byte[] old = TestData.Pdf("encrypted-rc4-40");
        const string oldPassword = "owner", newPassword = "correct horse battery staple";
        #region files-reencrypt
        PdfDocument doc = PdfDocument.Open(old, oldPassword);
        doc.Encryption = new PdfEncryption(userPassword: newPassword);   // AES-256; null: no password
        byte[] renewed = doc.ToArray();
        #endregion
        Check("recipe files-reencrypt", PdfReader.Open(renewed, newPassword) is { IsEncrypted: true, PageCount: > 0 });
        Throws<PdfPasswordException>("recipe files-reencrypt: the old password opens nothing", () => PdfReader.Open(renewed, oldPassword));
    }

    private static void FilesSmaller()
    {
        byte[] pdf = TestData.Pdf("uncompressed");
        #region files-smaller
        PdfDocument doc = PdfDocument.Open(pdf);
        doc.CompressObjects = true;     // packs the objects that describe the document (PDF 1.5)
        byte[] smaller = doc.ToArray();
        #endregion
        Check("recipe files-smaller", smaller.Length < pdf.Length * 3 / 4 && PdfReader.Open(smaller).ExtractText() == PdfReader.Open(pdf).ExtractText(), $"{pdf.Length} -> {smaller.Length}");
        External.QpdfClean("recipe files-smaller", smaller);
    }

    private static void FilesSizes()
    {
        byte[] pdf = Manual();
        var printed = new Printed();
        #region files-page-sizes
        PdfReader reader = PdfReader.Open(pdf);
        for (int page = 0; page < reader.PageCount; page++)
        {
            PdfPageBoxes boxes = reader.GetPageBoxes(page);
            double width = boxes.TrimBox.Width, height = boxes.TrimBox.Height;
            if (boxes.Rotation is 90 or 270) (width, height) = (height, width);
            bool a4 = Math.Abs(width - 595.28) < 3 && Math.Abs(height - 841.89) < 3;   // 1 mm either way
            if (!a4) Console.WriteLine($"Page {page + 1} is {width} x {height} points, not A4.");
        }
        #endregion
        Check("recipe files-page-sizes", printed.Text.StartsWith("Page 1 is 600 x 800 points, not A4.\n"));
    }

    private static void FilesTwoParties(TestPki pki)
    {
        byte[] pdf = ReceivedInvoice();
        X509Certificate2 firstCert = pki.Signer, secondCert = pki.EcSigner;
        #region files-two-parties
        // Make the places to sign while the file is still unsigned: this step writes a new file.
        PdfDocument doc = PdfDocument.Open(pdf);
        PdfPage last = doc.Pages[^1];
        last.AddSignatureField("first", 60, last.Height - 120, 200, 50);
        last.AddSignatureField("second", 320, last.Height - 120, 200, 50);
        byte[] prepared = doc.ToArray();

        // Each signature is appended, so the first stays valid when the second is made.
        byte[] once = PdfSigner.Sign(prepared, firstCert,
            new PdfSignatureOptions { FieldName = "first", Reason = "Approved" });
        byte[] twice = PdfSigner.Sign(once, secondCert,
            new PdfSignatureOptions { FieldName = "second", Reason = "Approved" });
        #endregion
        var found = PdfSignatureVerifier.Verify(twice);
        Check("recipe files-two-parties", found.Count == 2 && found.All(s => s.IsIntact && s.IsVisible) && found.Single(s => s.FieldName == "first").LaterChanges == PdfLaterChanges.Permitted);
    }

    private static void FilesReport(TestPki pki)
    {
        byte[] received = PdfSigner.Sign(ReceivedInvoice(), pki.Signer, new PdfSignatureOptions { FieldName = "Approval", SignerName = "Maija", SigningTime = FieldLockTests.Time });
        var trustedRoots = new X509Certificate2Collection(pki.Root);
        var printed = new Printed();
        #region files-signature-report
        IReadOnlyList<PdfSignatureInfo> signatures = PdfSignatureVerifier.Verify(received, trustedRoots);
        if (signatures.Count == 0) Console.WriteLine("The file is not signed.");
        foreach (PdfSignatureInfo s in signatures)
        {
            // The authority vouches for the name in the certificate; SignerName is only what the signer wrote.
            string who = s.Certificate?.GetNameInfo(X509NameType.SimpleName, forIssuer: false) ?? "unknown";
            string kind = s.IsDocumentTimestamp ? "timestamp by" : "signed by";
            Console.WriteLine($"{s.FieldName}: {kind} {who}, level {s.Level}");
            Console.WriteLine($"  intact {s.IsIntact}, trusted {s.ChainTrusted}, revocation {s.Revocation}");
            Console.WriteLine($"  later changes {s.LaterChanges}");
            Console.WriteLine(s.TimestampTime is { } proven
                ? $"  existed at {proven:u}"
                : $"  says it was signed at {s.ClaimedSigningTime:u}, unproven");
            foreach (string problem in s.LaterChangeProblems.Prepend(s.Problem ?? "").Where(p => p.Length > 0))
                Console.WriteLine($"  {problem}");
        }
        #endregion
        string text = printed.Text;
        Check("recipe files-signature-report", text.StartsWith("Approval: signed by ") && text.Contains("intact True, trusted True, revocation NotChecked\n  later changes None\n") && text.Contains($"{FieldLockTests.Time:u}, unproven"), text);
    }

    private static async Task FilesArchive(TestPki pki)
    {
        ITimestampClient authority = pki.TimestampAuthority();
        byte[] signed = await PdfSigner.SignAsync(ReceivedInvoice(), pki.Signer, new PdfSignatureOptions { Timestamp = authority });
        IRevocationClient revocation = pki.Revocation();
        var issuers = new X509Certificate2Collection(pki.Root);
        #region files-archive
        // signed: a signature with a timestamp (B-T). First the certificates and revocation answers
        // go in the file (B-LT), then a timestamp over all of it (B-LTA).
        byte[] longTerm = await PdfSigner.AddValidationDataAsync(signed, revocation, issuers);
        byte[] archived = await PdfSigner.AddDocumentTimestampAsync(longTerm, authority);

        PadesLevel level = PdfSignatureVerifier.Verify(archived, issuers)
            .First(s => !s.IsDocumentTimestamp).Level;
        #endregion
        Equal("recipe files-archive", PadesLevel.BaselineLTA, level);
        byte[] untimed = PdfSigner.Sign(ReceivedInvoice(), pki.Signer);
        untimed = await PdfSigner.AddDocumentTimestampAsync(await PdfSigner.AddValidationDataAsync(untimed, revocation, issuers), authority);
        Equal("a signature without a timestamp of its own stays at B-B, as the cookbook says", PadesLevel.BaselineB,
            PdfSignatureVerifier.Verify(untimed, issuers).First(s => !s.IsDocumentTimestamp).Level);
    }
}
