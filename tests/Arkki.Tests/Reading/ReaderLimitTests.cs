using System.IO.Compression;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Opening with limits of the application's own: each is kept, named when it is passed, and never raised.</summary>
internal static class ReaderLimitTests
{
    public static void Run()
    {
        Arguments();
        Limits();
        Overloads();
        DamagedStreams();
        FuzzTests.RunOn("limits: mutated files", [TestData.Pdf("objstm"), TestData.Pdf("libreoffice"), TestData.Pdf("form-pypdf")], data =>
        {
            var reader = PdfReader.Open(data, new PdfReaderOptions { MaxDecodedStreamBytes = 20_000, MaxTotalDecodedBytes = 60_000, MaxObjects = 200, MaxPages = 3, MaxNestingDepth = 6, MaxCharactersPerPage = 500 });
            for (int i = 0; i < reader.PageCount; i++) { reader.ExtractText(i); reader.ExtractTextRuns(i); }
        });
    }

    private static void Arguments()
    {
        var plain = new PdfReaderOptions();
        Equal("the default stream limit is 256 MB", 256 * 1024 * 1024, plain.MaxDecodedStreamBytes);
        Equal("the default nesting limit", 256, plain.MaxNestingDepth);
        Equal("the default text limit", 4_000_000, plain.MaxCharactersPerPage);
        Check("the other limits are open by default", plain.MaxTotalDecodedBytes == long.MaxValue && plain.MaxObjects == int.MaxValue && plain.MaxPages == int.MaxValue);
        Throws<ArgumentOutOfRangeException>("the stream limit cannot be raised", () => _ = new PdfReaderOptions { MaxDecodedStreamBytes = 256 * 1024 * 1024 + 1 });
        Throws<ArgumentOutOfRangeException>("the nesting limit cannot be raised", () => _ = new PdfReaderOptions { MaxNestingDepth = 257 });
        Throws<ArgumentOutOfRangeException>("the text limit cannot be raised", () => _ = new PdfReaderOptions { MaxCharactersPerPage = 4_000_001 });
        Throws<ArgumentOutOfRangeException>("a limit of nothing is refused", () => _ = new PdfReaderOptions { MaxPages = 0 });
        Throws<ArgumentOutOfRangeException>("a negative limit is refused", () => _ = new PdfReaderOptions { MaxTotalDecodedBytes = -1 });
        Throws<ArgumentOutOfRangeException>("a negative object limit is refused", () => _ = new PdfReaderOptions { MaxObjects = -5 });
        try { _ = new PdfReaderOptions { MaxNestingDepth = 1000 }; }
        catch (ArgumentOutOfRangeException e) { Check("the refusal names the limit and its maximum", e.Message.Contains("MaxNestingDepth") && e.Message.Contains("256"), e.Message); }
        Throws<ArgumentNullException>("null data", () => PdfReader.Open((byte[])null!, plain));
        Throws<ArgumentNullException>("null options", () => PdfReader.Open([], (PdfReaderOptions)null!));
        Throws<ArgumentNullException>("null stream", () => PdfDocument.Open((Stream)null!));
    }

    private static string Text(int characters) => "BT /F1 10 Tf 10 20 Td (" + new string('x', characters) + ") Tj ET";

    /// <summary>A file of pages that share a compressed content stream of this text.</summary>
    private static byte[] Pages(int pages, string content)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(Encoding.Latin1.GetBytes(content));
        return HandMadePdf.Build([HandMadePdf.Catalog, HandMadePdf.Pages([.. Enumerable.Range(4, pages)]),
            HandMadePdf.Stream("/Filter /FlateDecode", Encoding.Latin1.GetString(ms.ToArray())),
            .. Enumerable.Range(0, pages).Select(_ => "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 3 0 R >>")]);
    }

    private static void Refused(string name, string option, Action action)
    {
        try { action(); Check(name, false, "no exception"); }
        catch (InvalidDataException e) { Check(name, e.Message.Contains("PdfReaderOptions." + option), e.Message); }
    }

    private static void Limits()
    {
        string content = Text(1000);
        byte[] pdf = Pages(3, content);

        Refused("a page too many", "MaxPages", () => PdfReader.Open(pdf, new PdfReaderOptions { MaxPages = 2 }));
        Equal("just as many pages as allowed", 3, PdfReader.Open(pdf, new PdfReaderOptions { MaxPages = 3 }).PageCount);
        Refused("an object too many", "MaxObjects", () => PdfReader.Open(pdf, new PdfReaderOptions { MaxObjects = 6 }));
        Equal("just as many objects as allowed", 3, PdfReader.Open(pdf, new PdfReaderOptions { MaxObjects = 7 }).PageCount);
        // The same when the cross-reference has to be rebuilt.
        byte[] broken = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(pdf).Replace("startxref", "startxxxx"));
        Refused("a page too many in a damaged file", "MaxPages", () => PdfReader.Open(broken, new PdfReaderOptions { MaxPages = 2 }));
        Refused("an object too many in a damaged file", "MaxObjects", () => PdfReader.Open(broken, new PdfReaderOptions { MaxObjects = 5 }));

        var small = PdfReader.Open(pdf, new PdfReaderOptions { MaxDecodedStreamBytes = content.Length - 1 });
        Refused("a stream too large, when text is read", "MaxDecodedStreamBytes", () => small.ExtractText(0));
        Refused("a stream too large, when runs are read", "MaxDecodedStreamBytes", () => small.ExtractTextRuns(0));
        Equal("a stream of just the allowed size", 1000, PdfReader.Open(pdf, new PdfReaderOptions { MaxDecodedStreamBytes = content.Length }).ExtractText(0).Length);

        var budget = PdfReader.Open(pdf, new PdfReaderOptions { MaxTotalDecodedBytes = content.Length * 2 + 10 });
        budget.ExtractText(0);
        budget.ExtractText(1);
        Refused("the third page goes over the total", "MaxTotalDecodedBytes", () => budget.ExtractText(2));

        var text = PdfReader.Open(pdf, new PdfReaderOptions { MaxCharactersPerPage = 999 });
        Refused("too much text", "MaxCharactersPerPage", () => text.ExtractText(0));
        Refused("too much text in runs", "MaxCharactersPerPage", () => text.ExtractTextRuns(0));
        Equal("just as much text as allowed", 1000, PdfReader.Open(pdf, new PdfReaderOptions { MaxCharactersPerPage = 1000 }).ExtractText(0).Length);

        byte[] nested = HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /X [[[[[[1]]]]]] >>");
        Refused("nested too deep", "MaxNestingDepth", () => PdfReader.Open(nested, new PdfReaderOptions { MaxNestingDepth = 5 }));
        Equal("nested as deep as allowed", 1, PdfReader.Open(nested, new PdfReaderOptions { MaxNestingDepth = 7 }).PageCount);

        // A stream stored plain counts like a compressed one, and so does an attachment.
        var doc = new PdfDocument { Compression = CompressionLevel.NoCompression };
        doc.AddPage();
        doc.Attach("a.bin", new byte[5000]);
        PdfAttachment attachment = PdfReader.Open(doc.ToArray(), new PdfReaderOptions { MaxDecodedStreamBytes = 4999 }).GetAttachments()[0];
        Refused("an attachment too large", "MaxDecodedStreamBytes", () => _ = attachment.Data);

        // Every file that opens without options opens the same with options that set nothing, and twice alike.
        foreach (string name in new[] { "objstm", "libreoffice", "quartz-links", "broken-xref", "incremental" })
        {
            string plain = PdfReader.Open(TestData.Pdf(name)).ExtractText();
            Equal($"{name}: default options change nothing", plain, PdfReader.Open(TestData.Pdf(name), new PdfReaderOptions()).ExtractText());
        }
        Check("the same file is refused the same way twice", Message(pdf) == Message(pdf) && Message(pdf).Length > 0);
        static string Message(byte[] pdf)
        {
            try { PdfReader.Open(pdf, new PdfReaderOptions { MaxPages = 1 }); return ""; }
            catch (InvalidDataException e) { return e.Message; }
        }
    }

    private static void Overloads()
    {
        byte[] pdf = TestData.Pdf("arkki-2pages");
        // A literal null still means "no password": these lines compiled against 1.1.0.
        Equal("a null password still compiles", 2, PdfReader.Open(pdf, null).PageCount);
        Equal("a null password still compiles for a document", 2, PdfDocument.Open(pdf, null).Pages.Count);
        using var stream = new MemoryStream(pdf);
        Equal("a document from a stream", 2, PdfDocument.Open(stream).Pages.Count);
        Check("the stream is read to its end and stays open", stream.CanRead && stream.Position == stream.Length);
        stream.Position = 0;
        Refused("a document from a stream, with limits", "MaxPages", () => PdfDocument.Open(stream, new PdfReaderOptions { MaxPages = 1 }));
        Refused("a document from bytes, with limits", "MaxPages", () => PdfDocument.Open(pdf, new PdfReaderOptions { MaxPages = 1 }));

        var locked = new PdfDocument { Encryption = new PdfEncryption("open") };
        locked.AddPage();
        byte[] encrypted = locked.ToArray();
        Equal("the password in the options opens the file", 1, PdfReader.Open(new MemoryStream(encrypted), new PdfReaderOptions { Password = "open" }).PageCount);
        Equal("and the document", 1, PdfDocument.Open(encrypted, new PdfReaderOptions { Password = "open" }).Pages.Count);
        Throws<PdfPasswordException>("a wrong password in the options", () => PdfDocument.Open(encrypted, new PdfReaderOptions { Password = "no" }));

        // What a limit refuses while the document is opened is not left out quietly.
        var many = new PdfDocument { Compression = CompressionLevel.NoCompression };
        many.AddPage();
        many.Outline.Add(new string('t', 300), many.Pages[0]);
        Check("a document within its limits keeps its bookmarks", PdfDocument.Open(many.ToArray(), new PdfReaderOptions { MaxPages = 1 }).Outline.Items.Count == 1);
    }

    /// <summary>Decoding parameters no image has: rows of no length, of negative length, and larger than memory.</summary>
    private static void DamagedStreams()
    {
        foreach (string parameters in new[] { "/Predictor 2 /Columns 0", "/Predictor 2 /Columns -1", "/Predictor 12 /Columns -2", "/Predictor 12 /Columns 2000000000 /Colors 4", "/Predictor 12 /Colors 0", "/Predictor 2 /Columns 2147483647", "/Predictor 15 /BitsPerComponent -8" })
        {
            byte[] pdf = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [(a) << /F (a) /EF << /F 4 0 R >> >>] >> >> >>", HandMadePdf.Pages(3),
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", HandMadePdf.Stream($"/Filter /FlateDecode /DecodeParms << {parameters} >>", Encoding.Latin1.GetString(Deflated(new byte[100]))));
            var task = Task.Run(() =>
            {
                try { return PdfReader.Open(pdf).GetAttachments()[0].Data.Length <= 100; }
                catch (InvalidDataException) { return true; }
            });
            Check($"decoding with {parameters} ends", task.Wait(TimeSpan.FromSeconds(10)) && task.Result);
        }
        // An object stream that claims two billion objects.
        byte[] claims = HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R >>", HandMadePdf.Stream("/Type /ObjStm /N 2000000000 /First 4", "9 0 1"));
        byte[] noXref = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(claims).Replace("startxref", "startxxxx"));
        Equal("an object stream claiming two billion objects is passed over", 1, PdfReader.Open(noXref).PageCount);
    }

    private static byte[] Deflated(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true)) z.Write(data);
        return ms.ToArray();
    }
}
