using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary><see cref="PdfDocument.CompressObjects"/>: the same document in object streams, and everything that is done to files works on it.</summary>
internal static class ObjectStreamTests
{
    public static void Run(bool validate = false)
    {
        Archival(validate);
        if (validate) return;
        SameDocument();
        ManyObjects();
        Tagging();
        Uncompressed();
        Encrypted();
        Forms();
        Signed();
        EditedAndMerged();
        Redacted();
        Damaged();
    }

    /// <summary>A heading, a link and a table of <paramref name="rows"/> rows.</summary>
    private static PdfDocument Sample(int rows, bool pack, Action<PdfDocument>? set = null)
    {
        var doc = new PdfDocument { CompressObjects = pack, Language = "fi", Info = { Title = "Objektivirrat (äö) \\", CreationDate = TestData.Date } };
        set?.Invoke(doc);
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]).SetHeader(body, "Tuote", "Summa");
        for (int i = 0; i < rows; i++) table.AddRow(body, $"Rivi {i}", $"{i},00");
        new FlowDocument
        {
            Content = new Column(
                new TextBlock("Lasku", body with { Size = 16 }) { HeadingLevel = 1 },
                new TextBlock([new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev/") }]),
                table),
        }.RenderTo(doc);
        return doc;
    }

    private static int Count(byte[] pdf, string token)
    {
        int n = 0;
        ReadOnlySpan<byte> rest = pdf, wanted = Encoding.ASCII.GetBytes(token);
        for (int at; (at = rest.IndexOf(wanted)) >= 0; rest = rest[(at + wanted.Length)..]) n++;
        return n;
    }

    private static void SameDocument()
    {
        Check("objects are written one by one by default", !new PdfDocument().CompressObjects);
        byte[] plain = Sample(60, pack: false).ToArray(), packed = Sample(60, pack: true).ToArray();
        Check("a document that does not ask has a cross-reference table", Count(plain, "/ObjStm") == 0 && Count(plain, "\nxref\n") == 1 && Count(plain, "trailer") == 1);
        Check("one that asks has object streams and a cross-reference stream", Count(packed, "/ObjStm") > 0 && Count(packed, "/Type /XRef") == 1
            && Count(packed, "\nxref\n") == 0 && Count(packed, "trailer") == 0);
        Check("the catalog stands by itself", Count(packed, "/Type /Catalog") == 1);
        Check("the pages do not", Count(packed, "/Type /Page ") == 0);
        Check("the same document gives the same bytes", packed.AsSpan().SequenceEqual(Sample(60, pack: true).ToArray()));

        PdfReader a = PdfReader.Open(plain), b = PdfReader.Open(packed);
        Equal("as many pages", a.PageCount, b.PageCount);
        Equal("the same text", a.ExtractText(), b.ExtractText());
        Equal("the same title", a.Info.Title, b.Info.Title);
        Equal("the same link", a.GetAnnotations(0).Single().Uri, b.GetAnnotations(0).Single().Uri);
        External.QpdfClean("object streams", packed);
        if (External.PopplerText(packed) is { } text) Equal("poppler reads the same text", External.PopplerText(plain), text);
        if (External.PyPdf(packed, "r = pypdf.PdfReader(sys.argv[1], strict=True)\nprint(len(r.pages), r.metadata.title)") is { } said)
            Equal("pypdf reads it, strictly", $"{a.PageCount} {a.Info.Title}", said.Trim());
    }

    /// <summary>More objects than one stream takes, up to just around its limit.</summary>
    private static void ManyObjects()
    {
        foreach (int pages in new[] { 1, 193, 194, 195, 196, 197, 198, 199, 200, 201, 450 })
        {
            var doc = new PdfDocument { CompressObjects = true, Info = { CreationDate = TestData.Date } };
            for (int i = 0; i < pages; i++) doc.AddPage(100 + i, 200);
            byte[] pdf = doc.ToArray();
            PdfReader r = PdfReader.Open(pdf);
            Check($"{pages} pages come back in their order", r.PageCount == pages
                && Enumerable.Range(0, pages).All(i => Math.Abs(r.GetPageBoxes(i).MediaBox.Width - 100 - i) < 0.01));
            if (pages is 1 or 197 or 450) External.QpdfClean($"object streams, {pages} pages", pdf);
        }
    }

    private static void Tagging()
    {
        byte[] plain = Sample(1000, pack: false, d => d.Tagged = true).ToArray(), packed = Sample(1000, pack: true, d => d.Tagged = true).ToArray();
        Check("a tagged document is less than a fifth of its size", packed.Length * 5 < plain.Length, $"{plain.Length} -> {packed.Length}");
        External.QpdfClean("object streams, tagged", packed);
        // A link is shown with its object number, which is another one here.
        static string Tags(string shown) => Regex.Replace(shown, @"Object \d+ 0", "Object");
        if (External.PdfInfo(packed, "-struct-text") is { } tags)
            Check("poppler reads the same tags", tags.Contains("Rivi 999") && Tags(tags) == Tags(External.PdfInfo(plain, "-struct-text")!));
    }

    private static void Uncompressed()
    {
        byte[] Save(bool pack) => Sample(5, pack, d => d.Compression = CompressionLevel.NoCompression).ToArray();
        Check("with no compression nothing is packed", Save(true).AsSpan().SequenceEqual(Save(false)));
    }

    private static void Encrypted()
    {
        byte[] pdf = Sample(30, pack: true, d => d.Encryption = new PdfEncryption("avaa", "omistaja")).ToArray();
        Throws<PdfPasswordException>("an encrypted file needs its password", () => PdfReader.Open(pdf));
        PdfReader r = PdfReader.Open(pdf, "avaa");
        Equal("its strings are encrypted once, with their stream", "Objektivirrat (äö) \\", r.Info.Title);
        Equal("and so is a link's address", "https://arkki.dev/", r.GetAnnotations(0).Single().Uri);
        Check("its text is read", r.ExtractText().Contains("Rivi 29"));
        Check("the language in the catalog is read", r.Catalog!.Get("Lang") is PdfString s && Encoding.ASCII.GetString(s.Bytes) == "fi");
        External.QpdfClean("object streams, encrypted", pdf, "avaa");
        if (External.PopplerText(pdf, "avaa") is { } text) Check("poppler reads it", text.Contains("Rivi 29"), text);
    }

    private static PdfDocument Form()
    {
        PdfDocument doc = Sample(3, pack: true);
        doc.Pages[0].AddTextField("nimi", 50, 500, 200, 18, "Maija");
        doc.Pages[0].AddCheckBox("ok", 50, 530, 12);
        doc.Pages[0].AddSignatureField("allekirjoitus", 50, 600, 200, 50);
        return doc;
    }

    private static void Forms()
    {
        byte[] pdf = Form().ToArray();
        byte[] filled = PdfForm.Fill(pdf, f => { f.SetValue("nimi", "Mäkelä (Oy)"); f.SetChecked("ok", true); });
        Check("a fill is appended", filled.AsSpan(0, pdf.Length).SequenceEqual(pdf));
        Equal("a field in an object stream is filled", "Mäkelä (Oy)", PdfReader.Open(filled).GetFormFields().Single(f => f.Name == "nimi").Value);
        External.QpdfClean("object streams, form filled", filled);

        PdfDocument flat = PdfDocument.Open(filled);
        flat.Form.Flatten();
        flat.CompressObjects = true;
        byte[] saved = flat.ToArray();
        Check("and flattened", PdfReader.Open(saved).ExtractText().Contains("Mäkelä (Oy)"));
        External.QpdfClean("object streams, form flattened", saved);
    }

    private static void Signed()
    {
        byte[] pdf = Form().ToArray();
        byte[] signed = PdfSigner.Sign(pdf, new TestPki().Signer, new PdfSignatureOptions { FieldName = "allekirjoitus", Certification = PdfCertificationLevel.FormFilling });
        byte[] filled = PdfForm.Fill(signed, f => f.SetValue("nimi", "Liisa"));
        PdfSignatureInfo one = PdfSignatureVerifier.Verify(signed).Single(), two = PdfSignatureVerifier.Verify(filled).Single();
        Check("a field in an object stream is signed", one is { IsIntact: true, CoversWholeDocument: true });
        Check("a fill after the signature is a permitted change", two is { IsIntact: true, LaterChanges: PdfLaterChanges.Permitted }, $"{two.LaterChanges}: {string.Join(" ", two.LaterChangeProblems)}");
        External.QpdfClean("object streams, signed and filled", filled);
        if (External.Run("pdfsig", signed, "-nocert", "{file}") is { } said) Check("pdfsig finds the signature valid", said.Output.Contains("Signature is Valid"), said.Output);
    }

    private static void EditedAndMerged()
    {
        byte[] packed = Sample(60, pack: true).ToArray(), plain = Sample(60, pack: false).ToArray();
        PdfDocument opened = PdfDocument.Open(packed);
        Check("an opened file does not bring the setting with it", !opened.CompressObjects);
        opened.Pages[0].Canvas.Line(10, 10, 50, 50);
        opened.CompressObjects = true;
        byte[] edited = opened.ToArray();
        Check("a stamped page is packed again", Count(edited, "/ObjStm") > 0 && PdfReader.Open(edited).ExtractText().Contains("Rivi 59"));
        External.QpdfClean("object streams, edited", edited);

        PdfDocument both = PdfDocument.Merge([packed, plain]);
        both.CompressObjects = true;
        byte[] merged = both.ToArray();
        Equal("a packed and a plain file merge", 2 * PdfReader.Open(plain).PageCount, PdfReader.Open(merged).PageCount);
        External.QpdfClean("object streams, merged", merged);
    }

    private static void Redacted()
    {
        byte[] pdf = Sample(20, pack: true).ToArray();
        byte[] redacted = PdfRedactor.Redact(pdf, plan => plan.Text("Rivi 7")).Pdf;
        string text = PdfReader.Open(redacted).ExtractText();
        Check("a packed file is redacted", !text.Contains("Rivi 7") && text.Contains("Rivi 8"));
    }

    /// <summary>A file whose cross-reference stream cannot be found is rebuilt by scanning, objects in streams included.</summary>
    private static void Damaged()
    {
        foreach (bool encrypted in new[] { false, true })
        {
            byte[] pdf = Sample(300, pack: true, d => { if (encrypted) d.Encryption = new PdfEncryption("pw"); }).ToArray();
            int at = pdf.AsSpan().LastIndexOf("startxref\n"u8) + 10;
            pdf[at] = pdf[at] == (byte)'1' ? (byte)'2' : (byte)'1';
            Check($"a damaged file is rebuilt{(encrypted ? ", encrypted too" : "")}", PdfReader.Open(pdf, encrypted ? "pw" : null).ExtractText().Contains("Rivi 299"));
        }
    }

    private static void Archival(bool validate)
    {
        foreach (var (name, flavour, profile, ua) in new[]
        {
            ("PDF/A-2b", "2b", PdfAProfile.A2b, false), ("PDF/A-3a", "3a", PdfAProfile.A3a, false), ("PDF/UA-1", "ua1", PdfAProfile.None, true),
        })
        {
            byte[] pdf = Sample(250, pack: true, d => { d.PdfA = profile; d.PdfUA1 = ua; }).ToArray();
            External.QpdfClean($"object streams, {name}", pdf);
            if (validate) PdfA3bTests.Validate($"object streams, {name}", pdf, flavour);
        }
    }
}
