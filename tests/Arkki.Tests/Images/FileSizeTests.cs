using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Samples.Finvoice;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Output stays small: images are stored in their cheapest lossless form, fonts are subset.</summary>
internal static class FileSizeTests
{
    /// <summary>
    /// The row filters of a picture are worked out by a loop for each filter. This is the plain way they were written
    /// first, one byte and one filter at a time: both must choose the same filter for every row and give the same bytes.
    /// </summary>
    private static void RowFilters()
    {
        var random = new Random(7);
        foreach (int bpp in (int[])[1, 3, 4])
            foreach (var (width, height) in ((int, int)[])[(1, 1), (2, 3), (37, 11), (64, 40)])
            {
                var samples = new byte[width * height * bpp];
                // Smooth in places and noisy in others, so that each filter wins some rows.
                for (int i = 0; i < samples.Length; i++) samples[i] = (byte)(i / (width * bpp) % 3 == 0 ? random.Next(256) : i / (width * bpp) % 3 == 1 ? i * 3 : 200);
                int stride = width * bpp;
                var expected = new byte[(stride + 1) * height];
                for (int y = 0; y < height; y++)
                {
                    long least = long.MaxValue;
                    for (int f = 0; f < 5; f++)
                    {
                        var row = new byte[stride];
                        long score = 0;
                        for (int x = 0; x < stride; x++)
                        {
                            int a = x >= bpp ? samples[y * stride + x - bpp] : 0, b = y > 0 ? samples[(y - 1) * stride + x] : 0, c = x >= bpp && y > 0 ? samples[(y - 1) * stride + x - bpp] : 0;
                            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                            int predictor = f switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) >> 1, _ => pa <= pb && pa <= pc ? a : pb <= pc ? b : c };
                            row[x] = (byte)(samples[y * stride + x] - predictor);
                            score += row[x] < 128 ? row[x] : 256 - row[x];
                        }
                        if (score >= least) continue;
                        least = score;
                        expected[y * (stride + 1)] = (byte)f;
                        row.CopyTo(expected, y * (stride + 1) + 1);
                    }
                }
                Check($"row filters: {width} by {height}, {bpp} to a pixel", ImageEncoder.PngPredict(samples, width, height, bpp).AsSpan().SequenceEqual(expected));
            }
    }

    /// <summary>What a file that was asked to be small does not write twice, and what stays as it always was.</summary>
    private static void SmallFiles()
    {
        byte[] Form(bool pack)
        {
            var doc = new PdfDocument { CompressObjects = pack, Info = { CreationDate = TestData.Date } };
            PdfPage page = doc.AddPage();
            for (int i = 0; i < 40; i++) page.AddRadioButton($"point{i / 4}", $"v{i % 4}", 40 + i % 4 * 20, 40 + i / 4 * 20, 12, selected: i % 4 == 0);
            for (int i = 0; i < 10; i++) page.AddCheckBox($"box{i}", 200, 40 + i * 20, 12, isChecked: i % 2 == 0);
            return doc.ToArray();
        }
        int Forms(byte[] pdf) => Count(pdf, "/Subtype /Form");
        byte[] plain = Form(pack: false), packed = Form(pack: true);
        // Fifty boxes of one size: on and off for a radio button, on and off for a check box.
        Check("small files: every box has its own pictures in a file as always", Forms(plain) >= 100, $"{Forms(plain)}");
        Check("small files: and shares them in a packed one", Forms(packed) <= 4, $"{Forms(packed)}");
        Check("small files: which is a fraction of the size", packed.Length * 4 < plain.Length, $"{packed.Length} of {plain.Length}");
        Arkki.Pdf.Reading.PdfReader read = Arkki.Pdf.Reading.PdfReader.Open(packed);
        Equal("small files: the fields are all there", (20, "v0"), (read.GetFormFields().Count, read.GetFormFields()[0].Value));
        byte[] filled = PdfForm.Fill(packed, f => { for (int i = 1; i < 10; i += 2) f.SetChecked($"box{i}", true); });
        Check("small files: a fill of five boxes adds one picture of each kind", Forms(filled.AsSpan(packed.Length).ToArray()) <= 2, $"{Forms(filled.AsSpan(packed.Length).ToArray())}");
        Equal("small files: and the boxes are ticked", 10, Arkki.Pdf.Reading.PdfReader.Open(filled).GetFormFields().Count(f => f.Name.StartsWith("box", StringComparison.Ordinal) && f.Value is not (null or "" or "Off")));

        // A redacted file is packed when the file it was made of was: without that its tags make it half as large again.
        byte[] Tagged(bool pack)
        {
            var doc = new PdfDocument { PdfUA1 = true, Language = "en", CompressObjects = pack, Info = { Title = "Rows", CreationDate = TestData.Date } };
            var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 9);
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(80))]);
            table.SetHeader(style with { Bold = true }, "Row", "Amount");
            for (int i = 0; i < 60; i++) table.AddRow(style, $"Row {i}", $"{i * 3},00");
            new FlowDocument { Content = table }.RenderTo(doc);
            return doc.ToArray();
        }
        byte[] fromPacked = PdfRedactor.Redact(Tagged(pack: true), plan => plan.Text("Row 7")).Pdf, fromPlain = PdfRedactor.Redact(Tagged(pack: false), plan => plan.Text("Row 7")).Pdf;
        Check("small files: a redacted file stays packed", Count(fromPacked, "/Type /ObjStm") > 0 && Count(fromPlain, "/Type /ObjStm") == 0);
        Check("small files: and is no larger than the file it was made of", fromPacked.Length <= Tagged(pack: true).Length + 200 && fromPacked.Length * 3 < fromPlain.Length * 2, $"{fromPacked.Length}, {Tagged(pack: true).Length}, {fromPlain.Length}");
        Check("small files: with the same words left", Arkki.Pdf.Reading.PdfReader.Open(fromPacked).ExtractText() == Arkki.Pdf.Reading.PdfReader.Open(fromPlain).ExtractText());
    }

    private static int Count(byte[] pdf, string what)
    {
        int count = 0;
        ReadOnlySpan<byte> rest = pdf, needle = Encoding.ASCII.GetBytes(what);
        for (int at; (at = rest.IndexOf(needle)) >= 0; rest = rest[(at + needle.Length)..]) count++;
        return count;
    }

    public static void Run()
    {
        RowFilters();
        SmallFiles();
        // A grey picture stored as RGB is written as one grey channel.
        byte[] greyPng = PngWriter.Write(300, 200, (x, y) => { byte v = (byte)((x * 7 + y * 13) % 256); return (v, v, v, 255); }, alpha: false);
        string grey = ImageDictionary(PdfImage.Load(greyPng));
        Check("grey RGB image is stored as DeviceGray", grey.Contains("/DeviceGray") && !grey.Contains("/DeviceRGB"), grey);

        // A picture with few colours is written with a palette.
        (byte, byte, byte, byte)[] colours = [(29, 53, 87, 255), (42, 157, 143, 255), (255, 255, 255, 255)];
        byte[] flatPng = PngWriter.Write(300, 200, (x, y) => colours[(x / 20 + y / 20) % 3], alpha: false);
        string flat = ImageDictionary(PdfImage.Load(flatPng));
        Check("image with few colours is indexed", flat.Contains("/Indexed"), flat);

        // A smooth photo-like gradient compresses better with PNG prediction.
        byte[] gradientPng = PngWriter.Write(400, 300, (x, y) => ((byte)x, (byte)y, (byte)((x + y) / 3), 255), alpha: false);
        PdfImage gradient = PdfImage.Load(gradientPng);
        Check("gradient uses PNG prediction", ImageDictionary(gradient).Contains("/Predictor 15"));
        Check("gradient compresses well", gradient.EncodedLength < 400 * 300 * 3 / 20, gradient.EncodedLength + " bytes");

        // Opaque alpha is dropped; real alpha becomes a soft mask.
        byte[] opaquePng = PngWriter.Write(50, 50, (x, y) => ((byte)x, 0, 0, 255), alpha: true);
        Check("fully opaque alpha adds no soft mask", !ImageDictionary(PdfImage.Load(opaquePng)).Contains("/SMask"));
        byte[] alphaPng = PngWriter.Write(50, 50, (x, y) => (200, 0, 0, (byte)(x * 5)), alpha: true);
        Check("alpha channel becomes a soft mask", ImageDictionary(PdfImage.Load(alphaPng)).Contains("/SMask"));

        // The soft mask blends: half-transparent red over a blue square renders purple, a transparent pixel shows the blue.
        byte[] halfPng = PngWriter.Write(20, 20, (x, y) => x < 10 ? ((byte)255, (byte)0, (byte)0, (byte)128) : ((byte)255, (byte)0, (byte)0, (byte)0), alpha: true);
        var blendDoc = new PdfDocument();
        var blendPage = blendDoc.AddPage(100, 100);
        blendPage.Canvas.SetFillColor(new Color(0, 0, 1));
        blendPage.Canvas.FillRect(0, 0, 100, 100);
        blendPage.Canvas.Image(PdfImage.Load(halfPng), 0, 0, 100, 100);
        var px = External.Render(blendDoc.ToArray());
        if (px is not null)
        {
            (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Value.Width + x) * 3; return (px.Value.Rgb[i], px.Value.Rgb[i + 1], px.Value.Rgb[i + 2]); }
            var half = At(25, 50); var clear = At(75, 50);
            Check("half-transparent PNG blends with what is under it", half.R is > 100 and < 160 && half.B is > 100 and < 160, half.ToString());
            Check("fully transparent PNG pixels show what is under them", clear.R < 20 && clear.B > 235, clear.ToString());
        }

        // Downscaling on load keeps the aspect ratio and shrinks the data.
        PdfImage big = PdfImage.Load(gradientPng);
        PdfImage small = PdfImage.Load(gradientPng, 100, 100);
        Equal("downscaled width", 100, small.Width);
        Equal("downscaled height", 75, small.Height);
        Check("downscaled image is smaller", small.EncodedLength * 4 < big.EncodedLength, $"{small.EncodedLength} vs {big.EncodedLength}");
        Equal("an image within the limits is not resized", 400, PdfImage.Load(gradientPng, 1000, 1000).Width);

        // An image used on several pages is embedded once.
        var reuse = new PdfDocument();
        for (int i = 0; i < 5; i++) reuse.AddPage().Canvas.Image(big, 0, 0, 100, 75);
        byte[] reused = reuse.ToArray();
        Check("image on five pages is embedded once", reused.Length < big.EncodedLength + 3000, $"{reused.Length} bytes, image {big.EncodedLength}");

        // A short text embeds only the glyphs it uses.
        var text = new PdfDocument();
        var family = new FontFamily(text.AddFont(TestData.Regular), text.AddFont(TestData.Bold));
        new FlowDocument { Content = new TextBlock("Hello, world", new TextStyle(family, 12)) }.RenderTo(text);
        byte[] hello = text.ToArray();
        Check("one line of text is a small file", hello.Length < 9_000, hello.Length + " bytes");

        // The three-page sample invoice with its logo stored at 300 dpi.
        var theme = new InvoiceTheme
        {
            RegularFont = TestData.Regular, BoldFont = TestData.Bold,
            Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath), 733, 213),
            CreationDate = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero),
        };
        byte[] invoice = FinvoiceRenderer.RenderToArray(TestData.LoadInvoice(), theme);
        Check("three-page invoice with logo and payment QR is under 75 kB", invoice.Length < 75_000, invoice.Length + " bytes");

        // A batch of one hundred invoices with the same logo stores the logo once.
        byte[] batch = PdfDocument.Merge(Enumerable.Repeat(invoice, 100)).ToArray();
        Check("100 merged invoices are not 100 times one invoice", batch.Length < invoice.Length * 4, $"{batch.Length} bytes for 100 x {invoice.Length}");
    }

    /// <summary>The dictionary of the image XObject in a one-page document showing the image.</summary>
    private static string ImageDictionary(PdfImage image)
    {
        var doc = new PdfDocument();
        doc.AddPage().Canvas.Image(image, 0, 0, 100, 100);
        string pdf = Encoding.Latin1.GetString(doc.ToArray());
        // The soft mask is written before its image, so the image is the last one.
        int at = pdf.LastIndexOf("/Subtype /Image", StringComparison.Ordinal);
        return at < 0 ? "" : pdf[at..pdf.IndexOf("stream", at, StringComparison.Ordinal)];
    }
}
