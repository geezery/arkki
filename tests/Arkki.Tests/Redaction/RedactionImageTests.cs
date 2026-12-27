using System.IO.Compression;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;
using static Arkki.Tests.RedactionTextTests;

namespace Arkki.Tests;

/// <summary>Images are blanked where an area covers them, when their coding allows; otherwise removed whole.</summary>
internal static class RedactionImageTests
{
    private static readonly string Images = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images");

    public static void Run()
    {
        Samples();
        Jpegs();
        HostileJpegs();
        InlineAndWhole();
        OutsideTheAreas();
        OtherCodings();
    }

    /// <summary>A fax image and a JPEG inside another filter are blanked where the area is, not removed.</summary>
    private static void OtherCodings()
    {
        // 16 white rows of 16 pixels in Group 4: a one for each row, and the end of the block.
        const string fax = "<< /Type /XObject /Subtype /Image /Width 16 /Height 16 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode "
            + "/DecodeParms << /K -1 /Columns 16 >> /Length 5 >>\nstream\n\u00FF\u00FF\u0000\u0010\u0001\nendstream";
        PdfRedactionResult result = PdfRedactor.Redact(ImagePage(fax), plan => plan.Area(0, 100, 100, 50, 50));
        var (image, reader) = FirstImage(result.Pdf);
        byte[] samples = reader.Decode(image);
        Check("fax: blanked where the area covers it", result.Areas[0].ImagesBlanked == 1 && samples.Length == 32 && samples[0] == 0 && samples[1] == 0xFF && samples[14] == 0 && samples[16] == 0xFF && image.Get("DecodeParms") is null);
        PdfRedactionResult other = PdfRedactor.Redact(ImagePage(fax.Replace("/Columns 16", "/Columns 8")), plan => plan.Area(0, 100, 100, 50, 50));
        Equal("fax: rows of another width than the image's take it whole", 1, other.Areas[0].ImagesRemoved);

        string jpeg = Convert.ToHexString(File.ReadAllBytes(Path.Combine(Images, "redact-gray.jpg"))) + ">";
        PdfRedactionResult wrapped = PdfRedactor.Redact(ImagePage(Stream("/Type /XObject /Subtype /Image /Width 96 /Height 64 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter [/ASCIIHexDecode /DCTDecode]", jpeg)),
            plan => plan.Area(0, 100, 100, 50, 50));
        var (inner, again) = FirstImage(wrapped.Pdf);
        byte[] grey = again.Decode(inner);
        Check("a JPEG inside another filter: its blocks are blanked", wrapped.Areas[0].ImagesBlanked == 1 && grey[0] == 128 && grey[10 * 96 + 10] == 128);
    }

    private static byte[] Flate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        return ms.ToArray();
    }

    /// <summary>A page that paints image object 5 into x 100–200, y 600–700 of its default space.</summary>
    private static byte[] ImagePage(string imageObject, params string[] more) =>
        Build([Catalog, Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /XObject << /Im1 5 0 R >> >> /Contents 4 0 R >>",
            Stream("", "q 100 0 0 100 100 600 cm /Im1 Do Q"), imageObject, .. more]);

    private static string Latin1(byte[] b) => System.Text.Encoding.Latin1.GetString(b);

    /// <summary>The first image a page paints in the redacted file: its dictionary and its data as stored.</summary>
    private static (PdfStream Image, PdfReader Reader) FirstImage(byte[] pdf)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var xobjects = (PdfDict)reader.Resolve(((PdfDict)reader.Resolve(reader.Pages[0].Resources)!).Get("XObject"))!;
        return ((PdfStream)reader.Resolve(xobjects.Entries[0].Value)!, reader);
    }

    private static void Samples()
    {
        // A 10 × 10 grey image with a soft mask, every sample 200: the area covers its top left quarter.
        byte[] pixels = Enumerable.Repeat((byte)200, 100).ToArray();
        byte[] data = Flate(pixels);
        string image = $"<< /Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /SMask 6 0 R /Length {data.Length} >>\nstream\n{Latin1(data)}\nendstream";
        string mask = $"<< /Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /Length {data.Length} >>\nstream\n{Latin1(data)}\nendstream";
        byte[] source = ImagePage(image, mask);
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, 100, 100, 50, 50));
        Equal("samples: blanked, not removed", 1, result.Areas[0].ImagesBlanked);
        var (blanked, reader) = FirstImage(result.Pdf);
        byte[] samples = reader.Decode(blanked);
        bool inside = true, outside = true;
        for (int row = 0; row < 10; row++)
            for (int col = 0; col < 10; col++)
            {
                bool covered = row < 5 && col < 5;
                if (covered) inside &= samples[row * 10 + col] == 0;
                else outside &= samples[row * 10 + col] == 200;
            }
        Check("samples: zero where the area covers them", inside);
        Check("samples: unchanged elsewhere", outside);
        byte[] maskSamples = reader.Decode((PdfStream)reader.Resolve(blanked.Get("SMask"))!);
        Check("samples: the soft mask is blanked in the same place", maskSamples[0] == 0 && maskSamples[4 * 10 + 4] == 0 && maskSamples[5 * 10 + 5] == 200);

        // A 1-bit image: bits are cleared one by one, the area rounded outwards to whole samples.
        byte[] bits = Flate(Enumerable.Repeat((byte)0xFF, 2 * 10).ToArray());
        string mono = $"<< /Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /FlateDecode /Length {bits.Length} >>\nstream\n{Latin1(bits)}\nendstream";
        PdfRedactionResult monoResult = PdfRedactor.Redact(ImagePage(mono), plan => plan.Area(0, 125, 100, 12, 10));
        var (monoImage, monoReader) = FirstImage(monoResult.Pdf);
        byte[] monoSamples = monoReader.Decode(monoImage);
        // Columns 2 to 3 (x 125–137 covers 2.5 to 3.7), row 0.
        Check("1-bit: the covered bits are cleared, rounded outwards", monoSamples[0] == 0b1100_1111 && monoSamples[1] == 0xFF && monoSamples[2] == 0xFF,
            Convert.ToString(monoSamples[0], 2));
    }

    /// <summary>A page that paints a JPEG of 96 × 64 pixels one point a pixel at the canvas's (100, 100).</summary>
    private static byte[] JpegPage(byte[] jpeg)
    {
        var doc = new PdfDocument();
        PdfPage page = doc.AddPage();
        page.Canvas.Image(PdfImage.Load(jpeg), 100, 100, 96, 64);
        return doc.ToArray();
    }

    private static void Jpegs()
    {
        foreach (string name in new[] { "redact-420.jpg", "redact-444-restart.jpg", "redact-420-restart.jpg", "redact-gray.jpg" })
        {
            byte[] jpeg = File.ReadAllBytes(Path.Combine(Images, name));
            PdfRedactionResult result = PdfRedactor.Redact(JpegPage(jpeg), plan => plan.Area(0, 130, 120, 20, 10));
            Equal($"{name}: blanked in the touched blocks", 1, result.Areas[0].ImagesBlanked);
            var (image, _) = FirstImage(result.Pdf);
            byte[] blanked = image.Data.ToArray();
            Check($"{name}: still a JPEG", blanked.Length > 4 && blanked[0] == 0xFF && blanked[1] == 0xD8 && blanked[^2] == 0xFF && blanked[^1] == 0xD9);
            Check($"{name}: no application data or comment", !HasMarker(blanked, 0xE0) && !HasMarker(blanked, 0xE1) && !HasMarker(blanked, 0xFE));
            // Pillow decodes both: outside the touched blocks (and a chroma block's reach) every pixel is the same,
            // and inside the area nothing of the word is left.
            string script = "from PIL import Image\nimport sys\na = Image.open(sys.argv[1]).convert('RGB'); b = Image.open(sys.argv[2]).convert('RGB')\n"
                + "out = sum(1 for y in range(64) for x in range(96) if not (14 <= x < 66 and 4 <= y < 46) and a.getpixel((x, y)) != b.getpixel((x, y)))\n"
                + "flat = len(set(a.getpixel((x, y)) for y in range(20, 30) for x in range(32, 48)))\nprint(out, flat)";
            var r = External.Run("python3", blanked, "-c", script, "{file}", Path.Combine(Images, name));
            if (r is { Exit: 0 } ok)
            {
                string[] parts = ok.StandardOutput.Trim().Split(' ');
                Check($"{name}: pixels outside the touched blocks keep their values", parts[0] == "0", ok.StandardOutput);
                Check($"{name}: the touched blocks are flat", parts[1] == "1", ok.StandardOutput);
            }
            else if (r is { } failed && !failed.Output.Contains("No module named")) Check($"{name}: Pillow decodes the blanked JPEG", false, failed.Output);
        }

        // An EXIF segment goes: it can hold a thumbnail of the picture as it was.
        byte[] exif = File.ReadAllBytes(Path.Combine(Images, "orientation-1.jpg"));
        var doc = new PdfDocument();
        doc.AddPage().Canvas.Image(PdfImage.Load(exif), 100, 100, 32, 16);
        PdfRedactionResult exifResult = PdfRedactor.Redact(doc.ToArray(), plan => plan.Area(0, 100, 100, 8, 8));
        Check("exif: the segment is gone", !HasMarker(FirstImage(exifResult.Pdf).Image.Data.ToArray(), 0xE1));

        byte[] progressive = File.ReadAllBytes(Path.Combine(Images, "redact-progressive.jpg"));
        PdfRedactionResult whole = PdfRedactor.Redact(JpegPage(progressive), plan => plan.Area(0, 130, 120, 20, 10));
        Equal("progressive: removed whole", 1, whole.Areas[0].ImagesRemoved);
    }

    /// <summary>True when the JPEG has a segment with this marker before its first scan.</summary>
    private static bool HasMarker(byte[] jpeg, int marker)
    {
        int p = 2;
        while (p + 3 < jpeg.Length && jpeg[p] == 0xFF)
        {
            if (jpeg[p + 1] == marker) return true;
            if (jpeg[p + 1] == 0xDA) return false;
            p += 2 + (jpeg[p + 2] << 8 | jpeg[p + 3]);
        }
        return false;
    }

    private static void HostileJpegs()
    {
        byte[] good = File.ReadAllBytes(Path.Combine(Images, "redact-420-restart.jpg"));
        int sos = IndexOf(good, [0xFF, 0xDA]);
        int dht = IndexOf(good, [0xFF, 0xC4]);
        int rst0 = IndexOf(good, [0xFF, 0xD0]), rst1 = IndexOf(good, [0xFF, 0xD1]);

        byte[] cut = good[..(sos + 40)];
        byte[] table = (byte[])good.Clone();
        for (int i = 0; i < 16; i++) table[dht + 5 + i] = 0; // a table with no codes
        byte[] order = (byte[])good.Clone();
        order[rst0 + 1] = 0xD1;
        order[rst1 + 1] = 0xD0;
        foreach (var (name, jpeg) in new[] { ("a scan cut short", cut), ("a broken Huffman table", table), ("restart markers out of order", order) })
        {
            PdfRedactionResult r = PdfRedactor.Redact(JpegPage(jpeg), plan => plan.Area(0, 130, 120, 20, 10));
            Equal($"hostile JPEG, {name}: removed whole", 1, r.Areas[0].ImagesRemoved);
        }
    }

    private static int IndexOf(byte[] data, byte[] what) => data.AsSpan().IndexOf(what);

    private static void InlineAndWhole()
    {
        // Inline images are removed whole when an area reaches them, and kept when none does.
        string content = "q 50 0 0 50 100 600 cm BI /W 2 /H 2 /CS /G /BPC 8 ID \u00c8\u00c8\u00c8\u00c8 EI Q\nq 50 0 0 50 400 600 cm BI /W 2 /H 2 /CS /G /BPC 8 ID \u00c8\u00c8\u00c8\u00c8 EI Q";
        byte[] source = Page(content);
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, 110, 160, 10, 10));
        Equal("inline: removed whole", 1, result.Areas[0].ImagesRemoved);
        Check("inline: the one outside stays", DecodedStreams(result.Pdf).Contains("BI"));

        // An image the area covers wholly is removed, not blanked.
        byte[] data = Flate(Enumerable.Repeat((byte)200, 100).ToArray());
        string image = $"<< /Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /Length {data.Length} >>\nstream\n{Latin1(data)}\nendstream";
        PdfRedactionResult covered = PdfRedactor.Redact(ImagePage(image), plan => plan.Area(0, 90, 90, 120, 120));
        Equal("whole: an image the area covers is removed", 1, covered.Areas[0].ImagesRemoved);

        // An image in a coding Arkki cannot blank in part (here CCITT fax) is removed whole.
        string fax = "<< /Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /Length 4 >>\nstream\n\u0000\u0000\u0000\u0000\nendstream";
        PdfRedactionResult faxResult = PdfRedactor.Redact(ImagePage(fax), plan => plan.Area(0, 100, 100, 20, 20));
        Equal("fax: removed whole", 1, faxResult.Areas[0].ImagesRemoved);
    }

    /// <summary>Poppler renders the page before and after: apart from the areas, nothing changes.</summary>
    private static void OutsideTheAreas()
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage(300, 200);
        page.Canvas.Text(font, 12, 20, 40, "Name " + Secret + " end");
        page.Canvas.SetLineWidth(2);
        page.Canvas.Line(20, 80, 280, 80);
        page.Canvas.FillRect(20, 120, 120, 40);
        page.Canvas.Image(PdfImage.Load(File.ReadAllBytes(Path.Combine(Images, "redact-420.jpg"))), 180, 110, 96, 64);
        byte[] source = doc.ToArray();
        PdfBox match = PdfReader.Open(source).SearchText(Secret)[0].Boxes[0];
        var areas = new[] { match, new PdfBox(100, 70, 40, 20), new PdfBox(120, 130, 40, 20), new PdfBox(200, 130, 20, 10) };
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => { foreach (PdfBox a in areas) plan.Area(0, a); });
        if (External.Render(source) is not { } before || External.Render(result.Pdf) is not { } after) return;
        var differing = new List<(int X, int Y)>();
        for (int y = 0; y < before.Height; y++)
            for (int x = 0; x < before.Width; x++)
            {
                // Two pixels around each area, and the image's touched blocks with a chroma block's reach.
                if (areas.Any(a => x >= a.X - 2 && x <= a.Right + 2 && y >= a.Y - 2 && y <= a.Bottom + 2)) continue;
                if (x >= 180 + 14 && x < 180 + 66 && y >= 110 + 4 && y < 110 + 46) continue;
                // Poppler fits the edges of a lone filled rectangle to whole pixels, but not those of a path in pieces, which
                // the rectangle is once cut: its rim may move by a pixel.
                bool rim = x is >= 19 and <= 141 && y is >= 119 and <= 161 && (x is <= 21 or >= 139 || y is <= 121 or >= 159);
                if (rim) continue;
                int i = (y * before.Width + x) * 3;
                if (before.Rgb[i] != after.Rgb[i] || before.Rgb[i + 1] != after.Rgb[i + 1] || before.Rgb[i + 2] != after.Rgb[i + 2]) differing.Add((x, y));
            }
        Check("outside the areas: poppler draws the same pixels", differing.Count == 0, $"{differing.Count} differ: {string.Join(" ", differing.Take(20))}");
    }
}
