using System.Diagnostics;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>What the writer got wrong, or slow, before an audit for 1.2.2 found it.</summary>
internal static class WriterTrapTests
{
    private static readonly DateTimeOffset Date = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    public static void Run()
    {
        OpenMetadata();
        PdfDocCharacters();
        SmallSize();
        JunkBeforeHeader();
        ManyAttachments();
        ManyGroups();
        MetadataCharacters();
        PageNotANumber();
        BarcodeArguments();
        MergedForms();
        LongChain();
    }

    private static string Fails(Action action)
    {
        try { action(); return "nothing thrown"; }
        catch (Exception e) { return e.GetType().Name; }
    }

    /// <summary>Metadata that is to stay readable without the password is written unencrypted.</summary>
    private static void OpenMetadata()
    {
        byte[] Save(bool encrypt, PdfDocument? doc = null)
        {
            doc ??= new PdfDocument();
            if (doc.Pages.Count == 0) doc.AddPage();
            doc.Info.CreationDate = Date;
            doc.Encryption = new PdfEncryption("pw") { EncryptMetadata = encrypt };
            if (doc.XmpSchemas.Count == 0) doc.AddXmpSchema("http://example.com/ns/", "ex").Set("Number", "Order-no-4711");
            return doc.ToArray();
        }
        static string Metadata(byte[] pdf)
        {
            PdfReader r = PdfReader.Open(pdf, "pw");
            return Encoding.UTF8.GetString(r.Decode((PdfStream)r.Resolve(r.Catalog!.Get("Metadata"))!));
        }
        byte[] open = Save(encrypt: false), closed = Save(encrypt: true);
        Check("metadata left open is written as it is", open.AsSpan().IndexOf("Order-no-4711"u8) > 0 && Metadata(open).Contains("Order-no-4711"));
        Check("metadata is encrypted otherwise", closed.AsSpan().IndexOf("Order-no-4711"u8) < 0 && Metadata(closed).Contains("Order-no-4711"));
        External.QpdfClean("encrypted, metadata left open", open, "pw");

        // A page's own metadata, copied from an opened file.
        byte[] page = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Metadata 4 0 R /Contents 5 0 R >>", HandMadePdf.Stream("/Type /Metadata /Subtype /XML", "<page>mine</page>"),
            HandMadePdf.Stream("/Note (/Type /Metadata)", "0 0 1 1 re f"));
        byte[] copied = Save(encrypt: false, PdfDocument.Open(page));
        PdfReader read = PdfReader.Open(copied, "pw");
        Equal("a page's metadata left open", "<page>mine</page>", Encoding.ASCII.GetString(read.Decode((PdfStream)read.Resolve(read.Pages[0].Dict.Get("Metadata"))!)));
        Check("what only mentions metadata is encrypted", copied.AsSpan().IndexOf("0 0 1 1 re f"u8) < 0);
    }

    /// <summary>Text strings in PDFDocEncoding have the euro, dashes and quotes where Latin-1 has control characters.</summary>
    private static void PdfDocCharacters()
    {
        Equal("PDFDocEncoding", "\u2022\u2020\u2026\u2014\u2013\u2039\u2212\u2019\u201A\u2122\uFB01\u0141\u0152\u0160\u017D\u0131\u017E\u20ACé",
            PdfSerializer.DecodeText([0x80, 0x81, 0x83, 0x84, 0x85, 0x88, 0x8A, 0x90, 0x91, 0x92, 0x93, 0x95, 0x96, 0x97, 0x99, 0x9A, 0x9E, 0xA0, 0xE9]));
        Equal("PDFDocEncoding accents", "\u02D8\u02C7\u02C6\u02D9\u02DD\u02DB\u02DA\u02DC\t\n", PdfSerializer.DecodeText([0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 9, 10]));
        PdfReader r = PdfReader.Open(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /Outlines << /First 4 0 R >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", "<< /Title (Offer \\205 10 \\240) /Dest [3 0 R /Fit] >>"));
        Equal("a bookmark's title with a dash and a euro", "Offer \u2013 10 \u20AC", r.GetBookmarks()[0].Title);
    }

    private static byte[] Filled(byte[] pdf) => PdfForm.Fill(pdf, f => f.SetValue("name", "Maija"));

    private static byte[] FormFile() => HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DA (/Helv 0 Tf 0 g) >> >>", HandMadePdf.Pages(3),
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 0 R] /Contents 5 0 R >>", "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /Rect [10 10 200 30] /P 3 0 R >>",
        HandMadePdf.Stream("", "BT (the page's text) Tj ET"));

    /// <summary>A trailer whose /Size is too small: new objects must not take the numbers of old ones.</summary>
    private static void SmallSize()
    {
        string text = Encoding.Latin1.GetString(FormFile());
        int size = text.IndexOf("/Size 6", StringComparison.Ordinal);
        Check("the form file has six numbers", size > 0);
        byte[] small = Encoding.Latin1.GetBytes(text.Replace("/Size 6", "/Size 5"));
        PdfReader r = PdfReader.Open(Filled(small));
        Check("filling a file with too small a /Size keeps its objects", r.GetObject(5) is PdfStream s && Encoding.ASCII.GetString(r.Decode(s)).Contains("the page's text"));
        Equal("and fills the field", "Maija", r.GetFormFields()[0].Value);
        Equal("a /Size without room for more is refused", "InvalidDataException", Fails(() => Filled(Encoding.Latin1.GetBytes(text.Replace("/Size 6", "/Size 2147483647")))));
    }

    /// <summary>Bytes before the header, which mail programs leave: the update's cross-reference counts them as the file's own does.</summary>
    private static void JunkBeforeHeader()
    {
        byte[] junk = "X-Mail: 1\r\n"u8.ToArray(), plain = FormFile();
        foreach (bool counted in new[] { false, true })
        {
            byte[] file = [.. junk, .. plain];
            if (counted)
            {
                string text = Encoding.Latin1.GetString(plain);
                for (int i = 1; i <= 5; i++)
                {
                    int at = text.IndexOf($"\n{i} 0 obj", StringComparison.Ordinal) + 1;
                    text = text.Replace($"{at:D10} 00000 n", $"{at + junk.Length:D10} 00000 n");
                }
                int xref = text.LastIndexOf("\nxref", StringComparison.Ordinal) + 1;
                text = text.Replace($"startxref\n{xref}", $"startxref\n{xref + junk.Length}");
                file = [.. junk, .. Encoding.Latin1.GetBytes(text)];
            }
            string which = counted ? "counted" : "not counted";
            byte[] filled = Filled(file);
            PdfReader r = PdfReader.Open(filled);
            Equal($"bytes before the header, {which}: filled", "Maija", r.GetFormFields()[0].Value);
            Check($"bytes before the header, {which}: the page is there", r.PageCount == 1 && r.GetObject(5) is PdfStream);
        }
    }

    private static void ManyAttachments()
    {
        const int count = 40_000;
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        doc.Info.CreationDate = Date;
        doc.AddPage();
        for (int i = 0; i < count; i++) doc.Attach($"attachment number {i:D8}", []);
        doc.Attach("attachment number 00000007", []);
        var clock = Stopwatch.StartNew();
        byte[] pdf = doc.ToArray();
        Check("forty thousand attachments are written in seconds", clock.Elapsed.TotalSeconds < 2, clock.Elapsed.ToString());
        Check("a repeated name is numbered", pdf.AsSpan().IndexOf(Encoding.ASCII.GetBytes(Convert.ToHexString(Encoding.ASCII.GetBytes($"00000007 ({count + 1})")))) > 0);
        Equal("and none is lost", count + 1, PdfReader.Open(pdf).GetAttachments().Count);

        var clash = new PdfDocument();
        clash.Info.CreationDate = Date;
        clash.AddPage();
        foreach (string name in new[] { "a", "a (3)", "a" }) clash.Attach(name, []);
        string names = Encoding.Latin1.GetString(clash.ToArray());
        // Each name is in its file specification too; only the numbered one is a key alone.
        Check("a number that is taken is not given again", names.Contains($"<{Convert.ToHexString("a (4)"u8)}>") && names.Split($"<{Convert.ToHexString("a (3)"u8)}>").Length == 3);
    }

    private static void ManyGroups()
    {
        const int count = 40_000;
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        doc.Info.CreationDate = Date;
        PdfPage page = doc.AddPage();
        for (int i = 0; i < count; i++) page.AddSignatureField($"a row of the form {i:D6}.amount", 0, 0, 10, 10);
        var clock = Stopwatch.StartNew();
        doc.ToArray();
        Check("forty thousand groups of fields are written in seconds", clock.Elapsed.TotalSeconds < 2, clock.Elapsed.ToString());
    }

    /// <summary>A title may hold what XML cannot: files end their titles with a zero byte.</summary>
    private static void MetadataCharacters()
    {
        var doc = new PdfDocument { PdfA3b = true };
        doc.AddPage();
        doc.Info.CreationDate = Date;
        doc.Info.Title = "Ti\u0001tle\0";
        doc.Info.Author = "A\uD800B";
        doc.Info.Subject = "\U0001F600";
        Equal("a title with control characters", "nothing thrown", Fails(() => doc.ToArray()));
        string xmp = Encoding.UTF8.GetString(PdfAWriter.Metadata(doc.Info, Date, PdfAProfile.A3b, false, [])!);
        Check("the metadata has the rest of the title", xmp.Contains(">Title<") && xmp.Contains(">AB<") && xmp.Contains("\U0001F600"));
    }

    private static void PageNotANumber()
    {
        var doc = new PdfDocument();
        Equal("a page of no size (NaN)", "ArgumentOutOfRangeException", Fails(() => doc.AddPage(double.NaN, 100)));
        PdfPage page = doc.AddPage();
        Equal("a link at no place (NaN)", "ArgumentOutOfRangeException", Fails(() => page.AddLink(double.NaN, 0, 10, 10, page)));
        Equal("a field of no size (infinite)", "ArgumentOutOfRangeException", Fails(() => page.AddSignatureField("s", 0, 0, double.PositiveInfinity, 10)));
        Equal("a page of no height (NaN)", "ArgumentOutOfRangeException", Fails(() => doc.AddPage(100, double.NaN)));
    }

    private static void BarcodeArguments()
    {
        foreach (IBarcodeSymbology s in new IBarcodeSymbology[] { new Code128(), new Ean13(), new Itf14(), new QrCode(), new DataMatrix(), new Pdf417() })
            Equal($"{s.GetType().Name}: null", "ArgumentNullException", Fails(() => s.Encode(null!)));
        PdfCanvas canvas = new PdfDocument().AddPage().Canvas;
        BarcodeMatrix matrix = new Code128().Encode("A");
        Equal("a barcode at no place", "ArgumentOutOfRangeException", Fails(() => canvas.Barcode(matrix, double.NaN, 0, 100, 10)));
        Equal("a barcode of no size", "ArgumentOutOfRangeException", Fails(() => canvas.Barcode(matrix, 0, 0, double.PositiveInfinity, 10)));
        Equal("no barcode", "ArgumentNullException", Fails(() => canvas.Barcode(null!, 0, 0, 1, 10)));
        Equal("bars at no place", "ArgumentOutOfRangeException", Fails(() => canvas.Bars([1, 1, 1], 0, double.NaN, 1, 10)));
        Equal("bars of no width", "ArgumentOutOfRangeException", Fails(() => canvas.Bars([1, 1, 1], 0, 0, double.NaN, 10)));
    }

    /// <summary>Two forms in one document: the fonts of both are there for their fields.</summary>
    private static void MergedForms()
    {
        static byte[] Form(string font, string baseFont, string field) => HandMadePdf.Build($"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DR << /Font << /{font} 5 0 R >> >> >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 0 R] >>", $"<< /Type /Annot /Subtype /Widget /FT /Tx /T ({field}) /DA (/{font} 10 Tf 0 g) /Rect [10 10 200 30] /P 3 0 R >>",
            $"<< /Type /Font /Subtype /Type1 /BaseFont /{baseFont} >>");
        static (PdfReader Reader, PdfDict Fonts) Merged(params byte[][] files)
        {
            PdfDocument doc = PdfDocument.Merge(files);
            doc.Info.CreationDate = Date;
            PdfReader r = PdfReader.Open(doc.ToArray());
            return (r, (PdfDict)r.Resolve(((PdfDict)r.Resolve(r.AcroForm!.Get("DR"))!).Get("Font"))!);
        }
        static string BaseFont(PdfReader r, PdfDict fonts, string name) => r.Resolve(fonts.Get(name)) is PdfDict f && f.Get("BaseFont") is PdfName n ? n.Encoded : "none";
        static string Appearance(PdfReader r, string field) =>
            System.Text.Encoding.Latin1.GetString(((PdfString)r.Resolve(((PdfDict)r.GetObject(r.GetFormFields().Single(f => f.Name == field).ObjectNumber)!).Get("DA"))!).Bytes);

        var (two, twoFonts) = Merged(Form("F1", "Courier", "a"), Form("F2", "Times-Roman", "b"));
        Check("the fonts of both forms are kept", twoFonts.Get("F1") is not null && twoFonts.Get("F2") is not null);

        // One name for two fonts: the later form's font is renamed, and so is the font its field types in.
        var (clash, clashFonts) = Merged(Form("F1", "Courier", "a"), Form("F1", "Times-Roman", "b"));
        Equal("one name, two fonts: the first form keeps its font", "Courier", BaseFont(clash, clashFonts, "F1"));
        Equal("one name, two fonts: the second form's font gets a name of its own", "Times-Roman", BaseFont(clash, clashFonts, "F12"));
        Equal("one name, two fonts: the first field types in its font", "/F1 10 Tf 0 g", Appearance(clash, "a"));
        Equal("one name, two fonts: the second field types in its font", "/F12 10 Tf 0 g", Appearance(clash, "b"));

        // One name for the same font, as in a batch of one form: nothing is renamed.
        var (same, sameFonts) = Merged(Form("F1", "Courier", "a"), Form("F1", "Courier", "b"));
        Check("one name, one font: kept once", sameFonts.Get("F1") is not null && sameFonts.Get("F12") is null);
        Equal("one name, one font: the field is unchanged", "/F1 10 Tf 0 g", Appearance(same, "b"));
    }

    /// <summary>
    /// An update copies a chain of objects that each refer to the next, however long: it once followed them by calling
    /// itself and refused a chain deeper than 256.
    /// </summary>
    private static void LongChain()
    {
        const int length = 2000;
        var objects = new List<string> { HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>" };
        for (int i = 0; i < length; i++) objects.Add(i + 1 < length ? $"<< /Next {i + 5} 0 R >>" : "<< /Last true >>");
        PdfReader source = PdfReader.Open(HandMadePdf.Build([.. objects]));
        byte[] target = TestData.Pdf("arkki-2pages");
        var update = new IncrementalUpdate(PdfReader.Open(target), target);
        int holder = update.Reserve();
        string outcome = Fails(() => update.Put(holder, 0, update.Import(source, new PdfDict([new("Chain", new PdfRef(4, 0))]), [])));
        Equal("a chain of 2000 objects is copied", "nothing thrown", outcome);
        if (outcome != "nothing thrown") return;

        PdfReader back = PdfReader.Open(update.Write(out _));
        PdfDict? link = back.Resolve((back.GetObject(holder) as PdfDict)?.Get("Chain")) as PdfDict;
        int count = 0;
        for (; link?.Get("Next") is { } next; count++) link = back.Resolve(next) as PdfDict;
        Check("every link is in the update, and the last one ends it", count == length - 1 && link?.Get("Last") is PdfBool { Value: true }, $"{count} links");
    }
}
