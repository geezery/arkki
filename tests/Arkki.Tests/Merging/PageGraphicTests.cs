using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>A page of an existing PDF as a graphic: on the canvas, in the flow and behind every page.</summary>
internal static class PageGraphicTests
{
    public static void Run()
    {
        DrawnAndShared();
        Placement();
        ContentStreams();
        OtherProducers();
        Encrypted();
        InTheFlow();
        Stamping();
        BadInput();
        Rendered();
    }

    /// <summary>A letterhead: a coloured band, a line of text and a logo image, written by Arkki.</summary>
    private static byte[] Letterhead(double width = 595, double height = 842, int rotation = 0)
    {
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        doc.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        PdfPage page = doc.AddPage(width, height);
        page.Rotation = rotation;
        page.Canvas.SetFillColor(new Color(0.1, 0.2, 0.6));
        page.Canvas.FillRect(0, 0, width, 40);
        page.Canvas.SetFillColor(Color.Black);
        page.Canvas.Text(doc.AddFont(TestData.Regular), 12, 20, 70, "Letterhead Oy");
        page.Canvas.Image(PdfImage.Load(File.ReadAllBytes(TestData.LogoPath), 100, 100), width - 120, 50, 100, 29);
        return doc.ToArray();
    }

    private static PdfDict? Form(PdfReader reader, int page, string name = "AkX1")
    {
        var resources = reader.Resolve(reader.Pages[page].Resources) as PdfDict;
        var xobjects = reader.Resolve(resources?.Get("XObject")) as PdfDict;
        return reader.Resolve(xobjects?.Get(name)) as PdfDict;
    }

    private static int Count(byte[] pdf, string text)
    {
        string s = Encoding.Latin1.GetString(pdf);
        int n = 0;
        for (int at = s.IndexOf(text, StringComparison.Ordinal); at >= 0; at = s.IndexOf(text, at + 1, StringComparison.Ordinal)) n++;
        return n;
    }

    private static void DrawnAndShared()
    {
        PdfGraphic head = PdfGraphic.Load(Letterhead());
        Equal("graphic width", 595.0, head.Width);
        Equal("graphic height", 842.0, head.Height);

        byte[] Render(int pages)
        {
            var doc = new PdfDocument();
            doc.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
            for (int i = 0; i < pages; i++) doc.AddPage().Canvas.Graphic(head, 0, 0, head.Width, head.Height);
            return doc.ToArray();
        }
        byte[] one = Render(1), five = Render(5);
        Equal("the form is written once for five pages", 1, Count(five, "/Subtype /Form"));
        Equal("its font is written once", 1, Count(five, "/FontFile2"));
        Check("four more pages cost only their page objects", five.Length - one.Length < 2000, $"{one.Length} and {five.Length} bytes");
        Equal("each page draws it", 5, PdfReader.Open(five).PageCount);
        External.QpdfClean("page graphic on five pages", five);
        if (External.PopplerText(five) is { } text) Check("a viewer reads the letterhead's text on a page that draws it", text.Contains("Letterhead Oy"), text);

        var reader = PdfReader.Open(five);
        PdfDict? form = Form(reader, 4);
        Check("the page's resources name the form", form is PdfStream && form.Get("Subtype") is PdfName { Encoded: "Form" });
        Equal("the form's box is the source page", "0 0 595 842", string.Join(" ", (form?.Get("BBox") as PdfArray)?.Items.Select(i => ((PdfNumber)i).Text) ?? []));
        var formResources = reader.Resolve(form?.Get("Resources")) as PdfDict;
        Check("the form has the source page's fonts and images", reader.Resolve(formResources?.Get("Font")) is PdfDict { Entries.Count: 1 } && reader.Resolve(formResources?.Get("XObject")) is PdfDict { Entries.Count: 1 });

        // One graphic, many documents, many threads: the same bytes every time.
        var results = new byte[12][];
        Parallel.For(0, results.Length, i => results[i] = Render(5));
        Check("documents built in parallel from one graphic are identical", results.All(r => r.AsSpan().SequenceEqual(five)));

        // Two graphics in one document get a form each.
        PdfGraphic second = PdfGraphic.Load(TestData.Pdf("arkki-2pages"), 1);
        var two = new PdfDocument();
        PdfCanvas c = two.AddPage().Canvas;
        c.Graphic(head, 0, 0, 100, 141);
        c.Graphic(second, 100, 0, 100, 141);
        c.Graphic(head, 200, 0, 100, 141);
        byte[] twoBytes = two.ToArray();
        Equal("two graphics, two forms", 2, Count(twoBytes, "/Subtype /Form"));
        string content = Encoding.ASCII.GetString(c.Content);
        Check("the canvas names them in order of first use", content.Contains("/AkX1 Do") && content.Contains("/AkX2 Do") && Count(c.Content.ToArray(), "/AkX1 Do") == 2, content);
        External.QpdfClean("two page graphics", twoBytes);

        // A document without a graphic is written as before: no XObject entry appears for one.
        var none = new PdfDocument();
        none.AddPage().Canvas.Line(0, 0, 1, 1);
        Equal("no graphic, no form", 0, Count(none.ToArray(), "AkX"));

        var archival = new PdfDocument { PdfA3b = true };
        archival.AddPage().Canvas.Graphic(head, 0, 0, 100, 100);
        Throws<InvalidOperationException>("PDF/A refuses a page graphic", () => archival.ToArray());
    }

    private static string Object(int number, string body) => $"{number} 0 obj\n{body}\nendobj\n";

    /// <summary>A file by hand: the objects in order, numbered from 1, the first being the catalog.</summary>
    private static byte[] Pdf(params string[] objects)
    {
        var b = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Length; i++) { offsets.Add(b.Length); b.Append(Object(i + 1, objects[i])); }
        int xref = b.Length;
        b.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (int o in offsets) b.Append($"{o:D10} 00000 n \n");
        b.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(b.ToString());
    }

    private static string Stream(string data, string entries = "") => $"<< /Length {data.Length}{entries} >>\nstream\n{data}\nendstream";

    /// <summary>A 200 × 100 page showing only its middle through a crop box, with a red square in the visible part's bottom-left corner.</summary>
    private static byte[] Cropped(int rotate, string crop = "/CropBox [50 20 150 80]") => Pdf(
        "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 100] {crop} /Rotate {rotate} /Contents 4 0 R /Resources << >> >>",
        Stream("1 0 0 rg 50 20 20 20 re f 0 0 1 rg 0 0 50 100 re f"));

    private static void Placement()
    {
        // Where the visible box's corners must land in a rectangle at (10, 20) of the size shown, per rotation:
        // the page corner that a viewer shows top-left, then the one it shows bottom-right.
        (int Rotate, (double, double) TopLeft, (double, double) BottomRight)[] cases =
        [
            (0, (50, 80), (150, 20)), (90, (50, 20), (150, 80)), (180, (150, 20), (50, 80)), (270, (150, 80), (50, 20)),
        ];
        foreach (var (rotate, topLeft, bottomRight) in cases)
        {
            PdfGraphic g = PdfGraphic.Load(Cropped(rotate));
            bool side = rotate is 90 or 270;
            Equal($"rotation {rotate}: width as shown", side ? 60.0 : 100.0, g.Width);
            Equal($"rotation {rotate}: height as shown", side ? 100.0 : 60.0, g.Height);
            var (a, b, c, d, e, f) = g.Placement(10, 20, g.Width * 2, g.Height * 2);
            (double, double) Map((double X, double Y) p) => (Math.Round(a * p.X + c * p.Y + e, 6), Math.Round(b * p.X + d * p.Y + f, 6));
            Equal($"rotation {rotate}: the corner shown top-left lands top-left", (10.0, 20.0), Map(topLeft));
            Equal($"rotation {rotate}: the corner shown bottom-right lands bottom-right", (10 + g.Width * 2, 20 + g.Height * 2), Map(bottomRight));
        }

        var doc = new PdfDocument();
        PdfCanvas canvas = doc.AddPage(300, 300).Canvas;
        canvas.Graphic(PdfGraphic.Load(Cropped(0)), 10, 20, 200, 120);
        Check("the canvas writes the placement", Encoding.ASCII.GetString(canvas.Content).Contains("q 2 0 0 -2 -90 180 cm /AkX1 Do Q"), Encoding.ASCII.GetString(canvas.Content));
        Check("the form clips to the crop box", Encoding.Latin1.GetString(doc.ToArray()).Contains("/BBox [50 20 150 80]"));

        Equal("a crop box larger than the page is cut to the page", 200.0, PdfGraphic.Load(Cropped(0, "/CropBox [-50 -50 500 500]")).Width);
        Equal("a crop box written corner-reversed is read the same", 100.0, PdfGraphic.Load(Cropped(0, "/CropBox [150 80 50 20]")).Width);
        Equal("without a crop box the media box counts", 200.0, PdfGraphic.Load(Cropped(0, "")).Width);
        Throws<InvalidDataException>("a page of no size", () => PdfGraphic.Load(Pdf(
            "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Page /Parent 2 0 R /MediaBox [5 5 5 5] >>")));
        Throws<InvalidDataException>("a page of an absurd size", () => PdfGraphic.Load(Pdf(
            "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 99999999999 10] >>")));
    }

    private static void ContentStreams()
    {
        static string Flate(string text)
        {
            using var ms = new MemoryStream();
            using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true)) z.Write(Encoding.Latin1.GetBytes(text));
            return Encoding.Latin1.GetString(ms.ToArray());
        }
        const string catalog = "<< /Type /Catalog /Pages 2 0 R >>", pages = "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>";

        byte[] Draw(byte[] source)
        {
            var doc = new PdfDocument();
            doc.AddPage(100, 100).Canvas.Graphic(PdfGraphic.Load(source), 0, 0, 100, 100);
            return doc.ToArray();
        }
        string FormContent(byte[] output)
        {
            var reader = PdfReader.Open(output);
            return Encoding.Latin1.GetString(StreamDecoder.Decode((PdfStream)Form(reader, 0)!, reader.Resolve));
        }

        // Several content streams, packed differently, become the form's one stream; a break keeps their operators apart.
        byte[] several = Pdf(catalog, pages, "<< /Type /Page /Parent 2 0 R /Contents [4 0 R 5 0 R 6 0 R] >>",
            Stream("q 1 0 0 rg"), Stream(Flate("10 10 30 30 re f"), " /Filter /FlateDecode"), Stream("Q"));
        byte[] drawn = Draw(several);
        Equal("content streams are joined in order", "q 1 0 0 rg\n10 10 30 30 re f\nQ\n", FormContent(drawn));
        External.QpdfClean("graphic of several content streams", drawn);

        // One stream is taken as stored, with its filter.
        string packed = Flate("0 0 1 rg 0 0 50 50 re f " + new string(' ', 200));
        byte[] single = Draw(Pdf(catalog, pages, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", Stream(packed, " /Filter /FlateDecode")));
        Check("a single packed stream is copied as it is", Encoding.Latin1.GetString(single).Contains(packed));

        // One stream stored plain is packed once, when the graphic is loaded.
        string plain = "0 0 1 rg 0 0 50 50 re f " + new string(' ', 400);
        byte[] plainDrawn = Draw(Pdf(catalog, pages, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", Stream(plain)));
        Check("a plain stream is compressed", !Encoding.Latin1.GetString(plainDrawn).Contains(plain) && FormContent(plainDrawn) == plain);

        // A page without content is an empty picture, not an error.
        byte[] empty = Draw(Pdf(catalog, pages, "<< /Type /Page /Parent 2 0 R >>"));
        Equal("a page without content gives an empty form", "", FormContent(empty));
        External.QpdfClean("graphic of an empty page", empty);

        Throws<NotSupportedException>("several streams in a filter Arkki does not decode", () => PdfGraphic.Load(
            Pdf(catalog, pages, "<< /Type /Page /Parent 2 0 R /Contents [4 0 R 5 0 R] >>", Stream("q"), Stream("Q~>", " /Filter /ASCII85Decode"))));

        // Resources that reference each other in a ring, and a reference back to the page, do not loop or pull pages in.
        byte[] ring = Draw(Pdf(catalog, pages,
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /ExtGState << /G 5 0 R >> /Properties << /P 3 0 R /T 2 0 R >> >> >>",
            Stream("/G gs"), "<< /Type /ExtGState /CA 1 /Other 6 0 R >>", "<< /Back 5 0 R /Self 6 0 R /Page 3 0 R >>"));
        Equal("a ring of objects is copied once, and the page is not", 1, PdfReader.Open(ring).PageCount);
        Check("references to pages become null", Encoding.Latin1.GetString(ring).Contains("/P null /T null"));
        External.QpdfClean("graphic with a ring of resources", ring);

        // A long chain of objects is walked without a deep stack.
        var chain = new List<string> { catalog, pages, "<< /Type /Page /Parent 2 0 R /Resources << /Properties << /C 4 0 R >> >> >>" };
        for (int i = 4; i < 30_000; i++) chain.Add($"<< /Next {i + 1} 0 R >>");
        chain.Add("<< /End true >>");
        PdfGraphic longChain = PdfGraphic.Load(Pdf([.. chain]));
        Equal("a chain of 30 000 objects loads", 100.0, longChain.Width);
    }

    private static void OtherProducers()
    {
        foreach (string name in new[] { "arkki-2pages", "objstm", "uncompressed", "ghostscript", "libreoffice", "incremental", "broken-xref", "broken-objstm", "link", "quartz-links", "reportlab-form" })
        {
            byte[] source = TestData.Pdf(name);
            PdfGraphic g = PdfGraphic.Load(source);
            var (w, h) = PdfReader.Open(source).GetPageSize(0);
            Check($"{name}: the graphic has the page's size", Math.Abs(g.Width - w) < 0.01 && Math.Abs(g.Height - h) < 0.01, $"{g.Width} x {g.Height}");
            var doc = new PdfDocument();
            doc.AddPage(g.Width, g.Height).Canvas.Graphic(g, 0, 0, g.Width, g.Height);
            byte[] pdf = doc.ToArray();
            Check($"{name}: no annotations or other pages come along", PdfReader.Open(pdf).PageCount == 1 && Count(pdf, "/Annots") == 0 && Count(pdf, "/Type /Page") == 2);
            External.QpdfClean($"graphic of {name}", pdf);
            if (name == "arkki-2pages" && External.PopplerText(pdf) is { } text) Check("the graphic shows the first page's text", text.Contains("First page") && !text.Contains("Second page"), text);
        }
        Throws<ArgumentOutOfRangeException>("a page index past the end", () => PdfGraphic.Load(TestData.Pdf("arkki-2pages"), 2));
    }

    private static void Encrypted()
    {
        byte[] secret = TestData.Pdf("encrypted");
        Throws<PdfPasswordException>("an encrypted file needs its password", () => PdfGraphic.Load(secret));
        Throws<PdfPasswordException>("a wrong password", () => PdfGraphic.Load(secret, 0, "wrong"));
        PdfGraphic g = PdfGraphic.Load(secret, 1, "user");

        var plain = new PdfDocument();
        plain.AddPage().Canvas.Graphic(g, 0, 0, g.Width, g.Height);
        byte[] open = plain.ToArray();
        Check("the graphic of an encrypted file is written readable", !PdfReader.Open(open).IsEncrypted && Form(PdfReader.Open(open), 0) is PdfStream);
        External.QpdfClean("graphic of an encrypted file", open);
        if (External.PopplerText(open) is { } text) Check("a viewer reads the decrypted page", text.Contains("Second page"), text);

        // And into a document that is itself encrypted: the form's streams and strings are encrypted with the rest.
        var locked = new PdfDocument { Encryption = new PdfEncryption("uusi") };
        locked.AddPage().Canvas.Graphic(PdfGraphic.Load(Letterhead()), 0, 0, 595, 842);
        byte[] lockedBytes = locked.ToArray();
        PdfReader reader = PdfReader.Open(lockedBytes, "uusi");
        Check("a graphic in an encrypted document reads back", Form(reader, 0) is PdfStream form && Encoding.Latin1.GetString(StreamDecoder.Decode(form, reader.Resolve)).Contains("Tj"));
        External.QpdfClean("graphic in an encrypted document", lockedBytes, "uusi");
    }

    private static void InTheFlow()
    {
        PdfGraphic wide = PdfGraphic.Load(Letterhead(200, 50));
        var doc = new PdfDocument();
        PdfCanvas canvas = doc.AddPage(300, 300).Canvas;
        Fragment f = new ImageBox(wide, 100, 100, HAlign.Right).Layout(250, 300).Fragment!;
        Equal("a graphic in the flow keeps its proportions", 25.0, f.Height);
        f.Draw(canvas, 10, 10);
        Check("it is drawn at its place, aligned", Encoding.ASCII.GetString(canvas.Content).Contains("q 0.5 0 0 -0.5 160 35 cm /AkX1 Do Q"), Encoding.ASCII.GetString(canvas.Content));
        Equal("a graphic taller than the room left waits for the next page", LayoutStatus.None, new ImageBox(wide, 100, 100).Layout(250, 10).Status);
        Throws<ArgumentNullException>("ImageBox refuses a null graphic", () => new ImageBox((PdfGraphic)null!, 10, 10));
        Throws<ArgumentNullException>("ImageBox refuses a null image", () => new ImageBox((PdfImage)null!, 10, 10));

        // A letterhead behind every page of a letter: the background is drawn first, once per page.
        PdfGraphic head = PdfGraphic.Load(Letterhead());
        var letter = new PdfDocument();
        var style = new TextStyle(new FontFamily(letter.AddFont(TestData.Regular), letter.AddFont(TestData.Bold)), 11);
        var seen = new List<(int, int)>();
        var flow = new FlowDocument
        {
            Margins = Margins.Mm(40, 20, 20, 20),
            PageBackground = (c, page) => { seen.Add((page.PageNumber, page.PageCount)); c.Graphic(head, 0, 0, PageSize.A4.Width, PageSize.A4.Height); },
            Header = _ => new TextBlock("Header", style),
            PageOverlay = (c, _) => c.Line(0, 0, 10, 10),
            Content = new Column(Enumerable.Range(0, 120).Select(i => (Element)new TextBlock("Paragraph " + i, style)).ToArray()),
        };
        flow.RenderTo(letter);
        byte[] pdf = letter.ToArray();
        Check("the letter runs over several pages", letter.Pages.Count >= 3);
        Check("the background is called for each page with its number and the count",
            seen.SequenceEqual(Enumerable.Range(1, letter.Pages.Count).Select(i => (i, letter.Pages.Count))), string.Join(" ", seen));
        foreach (PdfPage page in letter.Pages)
        {
            string content = Encoding.ASCII.GetString(page.Canvas.Content);
            int background = content.IndexOf("/AkX1 Do", StringComparison.Ordinal), text = content.IndexOf("BT", StringComparison.Ordinal), overlay = content.IndexOf("0 0 m 10 10 l S", StringComparison.Ordinal);
            if (!(background >= 0 && background < text && text < overlay)) { Check("the background comes before the header and content, the overlay after", false, content[..Math.Min(200, content.Length)]); break; }
        }
        Equal("the letterhead is stored once for the whole letter", 1, Count(pdf, "/Subtype /Form"));
        External.QpdfClean("letter on a letterhead", pdf);

        // Without a background a flow document is written exactly as before.
        byte[] Plain(Action<PdfCanvas, PageContext>? background)
        {
            var d = new PdfDocument();
            d.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
            var s = new TextStyle(new FontFamily(d.AddFont(TestData.Regular), d.AddFont(TestData.Bold)), 11);
            new FlowDocument { Content = new TextBlock("Same", s), PageBackground = background }.RenderTo(d);
            return d.ToArray();
        }
        Check("a background that draws nothing changes nothing", Plain(null).AsSpan().SequenceEqual(Plain((_, _) => { })));
    }

    private static void Stamping()
    {
        // A graphic on top of an imported page: the page's own resources and the graphic's are merged.
        PdfGraphic stamp = PdfGraphic.Load(Letterhead(200, 50));
        PdfDocument doc = PdfDocument.Open(TestData.Pdf("libreoffice"));
        doc.Pages[0].Canvas.Graphic(stamp, 20, 20, 200, 50);
        byte[] pdf = doc.ToArray();
        PdfReader reader = PdfReader.Open(pdf);
        Check("an imported page can draw a graphic", Form(reader, 0) is PdfStream && reader.ExtractText(0).Length > 0);
        External.QpdfClean("graphic stamped on an imported page", pdf);

        // A graphic made of a page that itself draws a graphic: forms nest.
        var inner = new PdfDocument();
        inner.AddPage(200, 50).Canvas.Graphic(stamp, 0, 0, 200, 50);
        PdfGraphic nested = PdfGraphic.Load(inner.ToArray());
        var outer = new PdfDocument();
        outer.AddPage().Canvas.Graphic(nested, 0, 0, 200, 50);
        byte[] outerBytes = outer.ToArray();
        Equal("a graphic of a page with a graphic holds both forms", 2, Count(outerBytes, "/Subtype /Form"));
        External.QpdfClean("nested page graphics", outerBytes);
    }

    private static void BadInput()
    {
        Throws<ArgumentNullException>("null data", () => PdfGraphic.Load(null!));
        Throws<ArgumentOutOfRangeException>("negative page index", () => PdfGraphic.Load(Letterhead(), -1));
        Throws<InvalidDataException>("not a PDF", () => PdfGraphic.Load(Encoding.ASCII.GetBytes("this is not a PDF file")));
        Throws<InvalidDataException>("an empty file", () => PdfGraphic.Load([]));
        Throws<InvalidDataException>("a file without pages", () => PdfGraphic.Load(Pdf("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [] /Count 0 >>")));

        PdfGraphic g = PdfGraphic.Load(Letterhead());
        PdfCanvas c = new PdfDocument().AddPage().Canvas;
        Throws<ArgumentNullException>("the canvas refuses a null graphic", () => c.Graphic(null!, 0, 0, 1, 1));
        Throws<ArgumentOutOfRangeException>("the canvas refuses NaN", () => c.Graphic(g, double.NaN, 0, 1, 1));
        Throws<ArgumentOutOfRangeException>("the canvas refuses an infinite size", () => c.Graphic(g, 0, 0, double.PositiveInfinity, 1));
        Check("refused calls drew nothing", c.IsEmpty);
    }

    /// <summary>A viewer's opinion on rotation and cropping: the red square of the visible part lands where the page shows it.</summary>
    private static void Rendered()
    {
        // Shown at 100 x 60 (or 60 x 100 turned), the square is 20 x 20 in one corner of the visible part.
        (int Rotate, int X, int Y)[] cases = [(0, 10, 50), (90, 10, 10), (180, 90, 10), (270, 50, 90)];
        foreach (var (rotate, x, y) in cases)
        {
            PdfGraphic g = PdfGraphic.Load(Cropped(rotate));
            var doc = new PdfDocument();
            doc.AddPage(120, 120).Canvas.Graphic(g, 0, 0, g.Width, g.Height);
            byte[] pdf = doc.ToArray();
            if (External.Render(pdf) is not { } px) return;
            (byte R, byte G, byte B) At(int ax, int ay) { int i = (ay * px.Width + ax) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
            Check($"rotation {rotate}: the red square is where a viewer shows it", At(x, y) is { R: > 200, G: < 60, B: < 60 }, At(x, y).ToString());
            int blue = 0;
            for (int i = 0; i < px.Rgb.Length; i += 3) if (px.Rgb[i] < 60 && px.Rgb[i + 2] > 200) blue++;
            Equal($"rotation {rotate}: what lies outside the crop box is not drawn", 0, blue);
        }
    }
}
