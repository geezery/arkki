using System.Security.Cryptography;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Pages as pictures: the colours at places that are known, sizes and options, the files written, and the report.</summary>
internal static class RenderTests
{
    public static void Run()
    {
        Samples();
        SizesAndTurns();
        Options();
        Files();
        Fonts();
        Report();
        SamePixelsEverywhere();
        AtTheSameTime();
        AgainstPoppler();
    }

    private static string At(PdfPageImage image, double x, double y)
    {
        ReadOnlySpan<byte> p = image.Pixels.Span.Slice(((int)y * image.Width + (int)x) * 4, 4);
        return $"{p[0]:X2}{p[1]:X2}{p[2]:X2}";
    }

    private static bool Near(string a, string b, int most) =>
        Enumerable.Range(0, 3).All(i => Math.Abs(Convert.ToInt32(a.Substring(2 * i, 2), 16) - Convert.ToInt32(b.Substring(2 * i, 2), 16)) <= most);

    private static void Samples()
    {
        foreach (RenderSamples.Sample s in RenderSamples.All())
        {
            PdfPageImage image = PdfReader.Open(s.Pdf).RenderPage(0, new PdfRenderOptions { Dpi = 144 });
            foreach (var (x, y, color) in s.Points)
            {
                string found = At(image, 2 * x, 2 * (100 - y));
                Check($"render: {s.Name} at {x}, {y}", Near(color, found, s.Near), $"expected {color} got {found}");
            }
            Check($"render: {s.Name} lacks nothing", image.IsComplete, string.Join("; ", image.Issues));
        }
    }

    private static void SizesAndTurns()
    {
        // Red in the lower left corner of a page of 200 by 100 points, of which all but an edge of 10 shows.
        static byte[] Turned(int turn) => HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 100] /CropBox [10 10 190 90] /Rotate {turn} /Contents 4 0 R /Resources << >> >>",
            HandMadePdf.Stream("", "1 0 0 rg 0 0 50 50 re f"));
        foreach (var (turn, x, y) in new[] { (0, 5, 75), (90, 5, 5), (180, 175, 5), (270, 75, 175), (-90, 75, 175), (450, 5, 5) })
        {
            PdfPageImage image = PdfReader.Open(Turned(turn)).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
            bool sideways = turn % 180 != 0;
            Equal($"render: size of a page turned {turn}", sideways ? (80, 180) : (180, 80), (image.Width, image.Height));
            Equal($"render: the corner of a page turned {turn}", "FF0000", At(image, x, y));
            Equal($"render: the other corner of a page turned {turn}", "FFFFFF", At(image, image.Width - 1 - x, image.Height - 1 - y));
        }
        PdfReader reader = PdfReader.Open(Turned(0));
        PdfPageImage usual = reader.RenderPage(0);
        Equal("render: 96 pixels to the inch unless asked", (240, 107, 96.0), (usual.Width, usual.Height, usual.Dpi));
        PdfPageImage small = reader.RenderPage(0, new PdfRenderOptions { Width = 90 });
        Equal("render: a width of one's own", (90, 40, 36.0), (small.Width, small.Height, small.Dpi));
        PdfPageImage part = reader.RenderPage(0, new PdfRenderOptions { Dpi = 144, Area = new PdfBox(30, 30, 20, 30) });
        Equal("render: a part of the page", (40, 60), (part.Width, part.Height));
        Equal("render: the part's own corner", ("FFFFFF", "FF0000", "FFFFFF"), (At(part, 5, 5), At(part, 5, 55), At(part, 35, 55)));
        PdfPageImage over = reader.RenderPage(0, new PdfRenderOptions { Dpi = 72, Area = new PdfBox(-50, 40, 100, 100) });
        Equal("render: an area over the edge is cut", (50, 40), (over.Width, over.Height));
    }

    private static void Options()
    {
        byte[] pdf = RenderSamples.Page("1 0 0 rg 0 0 50 100 re f /Half gs 0 0 1 rg 50 0 25 100 re f", "/ExtGState << /Half << /ca 0.5 >> >>", "/Annots [6 0 R]",
            "<< /Type /Annot /Subtype /Square /Rect [80 0 100 100] /AP << /N 7 0 R >> >>", HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 1 1]", "0 1 0 rg 0 0 1 1 re f"));
        PdfReader reader = PdfReader.Open(pdf);
        PdfPageImage clear = reader.RenderPage(0, new PdfRenderOptions { Dpi = 72, Background = null });
        Check("render: without a background nothing is transparent but the paper", clear.Pixels.Span.Slice(77 * 4, 4).SequenceEqual(new byte[] { 0, 0, 0, 0 }) && clear.Pixels.Span[3] == 255);
        Check("render: half opacity keeps its whole colour", clear.Pixels.Span.Slice(60 * 4, 4).SequenceEqual(new byte[] { 0, 0, 255, 128 }), Convert.ToHexString(clear.Pixels.Span.Slice(60 * 4, 4)));
        Equal("render: a background of one's own", "C0C0C0", At(reader.RenderPage(0, new PdfRenderOptions { Dpi = 72, Background = Color.FromHex("#C0C0C0") }), 77, 50));
        Equal("render: annotations", ("00FF00", "FFFFFF"),
            (At(reader.RenderPage(0, new PdfRenderOptions { Dpi = 72 }), 90, 50), At(reader.RenderPage(0, new PdfRenderOptions { Dpi = 72, Annotations = false }), 90, 50)));

        Throws<ArgumentOutOfRangeException>("render: a page below zero", () => reader.RenderPage(-1));
        Throws<ArgumentOutOfRangeException>("render: a page that is not there", () => reader.RenderPage(1));
        Throws<ArgumentOutOfRangeException>("render: no resolution", () => _ = new PdfRenderOptions { Dpi = 0 });
        Throws<ArgumentOutOfRangeException>("render: a resolution that is no number", () => _ = new PdfRenderOptions { Dpi = double.NaN });
        Throws<ArgumentOutOfRangeException>("render: a width of nothing", () => _ = new PdfRenderOptions { Width = 0 });
        Throws<ArgumentOutOfRangeException>("render: too high a limit", () => _ = new PdfRenderOptions { MaxPixels = int.MaxValue });
        Throws<ArgumentException>("render: an area outside the page", () => reader.RenderPage(0, new PdfRenderOptions { Area = new PdfBox(200, 0, 10, 10) }));
        Throws<ArgumentException>("render: an area without a size", () => reader.RenderPage(0, new PdfRenderOptions { Area = new PdfBox(0, 0, 0, 10) }));
        Throws<InvalidDataException>("render: more pixels than allowed", () => reader.RenderPage(0, new PdfRenderOptions { Dpi = 4800, MaxPixels = 1_000_000 }));
    }

    private static void Files()
    {
        PdfPageImage page = PdfReader.Open(File.ReadAllBytes(Path.Combine(TestData.Root, "docs", "showcase", "invoice-norway.pdf"))).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
        byte[] png = page.ToPng();
        Check("render: a page's PNG gives the same pixels", Drawn(PdfImage.Load(png), page.Width, page.Height).Pixels.Span.SequenceEqual(page.Pixels.Span));
        Equal("render: the PNG knows its size on paper", 2835, png[41] << 24 | png[42] << 16 | png[43] << 8 | png[44]);

        foreach (var (quality, most) in new[] { (100, 1.5), (90, 3.0), (30, 8.0) })
        {
            byte[] jpeg = page.ToJpeg(quality);
            PdfPageImage read = Drawn(PdfImage.Load(jpeg), page.Width, page.Height);
            double off = 0;
            for (int i = 0; i < page.Pixels.Length; i++) off += Math.Abs(page.Pixels.Span[i] - read.Pixels.Span[i]);
            off /= page.Pixels.Length;
            Check($"render: a JPEG of quality {quality} looks as the page does", off <= most, FormattableString.Invariant($"{off:0.00}"));
        }
        Check("render: a JPEG of lower quality is smaller", page.ToJpeg(30).Length < page.ToJpeg(90).Length && page.ToJpeg().Length == page.ToJpeg(90).Length);
        Throws<ArgumentOutOfRangeException>("render: no JPEG quality", () => page.ToJpeg(0));
        Throws<ArgumentOutOfRangeException>("render: too much JPEG quality", () => page.ToJpeg(101));

        PdfPageImage clear = PdfReader.Open(RenderSamples.Page("/Half gs 1 0 0 rg 0 0 50 100 re f", "/ExtGState << /Half << /ca 0.5 >> >>")).RenderPage(0, new PdfRenderOptions { Dpi = 72, Background = null });
        PdfPageImage back = Drawn(PdfImage.Load(clear.ToPng()), 100, 100);
        Equal("render: a transparent PNG", ("FF7F7F", "FFFFFF"), (At(back, 25, 50), At(back, 75, 50)));
        PdfPageImage onWhite = Drawn(PdfImage.Load(clear.ToJpeg(100)), 100, 100);
        Check("render: a JPEG lays transparent parts on white", Near("FF7F7F", At(onWhite, 25, 50), 3) && Near("FFFFFF", At(onWhite, 75, 50), 3), At(onWhite, 25, 50));
    }

    /// <summary>A picture put on a page of its own size and drawn again, a pixel for a pixel.</summary>
    private static PdfPageImage Drawn(PdfImage image, int width, int height)
    {
        var doc = new PdfDocument();
        doc.AddPage(width, height).Canvas.Image(image, 0, 0, width, height);
        return PdfReader.Open(doc.ToArray()).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
    }

    private static int Dark(PdfPageImage image)
    {
        int count = 0;
        for (int i = 0; i < image.Pixels.Length; i += 4) if (image.Pixels.Span[i] < 128) count++;
        return count;
    }

    private static void Fonts()
    {
        // The same words in a TrueType font, a CFF font and one of numbered glyphs, each in the file as a part.
        string fonts = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Fonts");
        foreach (var (file, text) in new[] { (Path.Combine(TestData.Root, "samples", "fonts", "IBMPlexSans-Regular.ttf"), "Hämeenlinna"), (Path.Combine(fonts, "SourceSans3-Regular.otf"), "Hämeenlinna"), (Path.Combine(fonts, "ArkkiTestCid-Regular.otf"), "AB") })
        {
            if (!File.Exists(file)) { Check($"render: {Path.GetFileName(file)} is there", false); continue; }
            var doc = new PdfDocument();
            doc.AddPage(300, 60).Canvas.Text(doc.AddFont(TrueTypeFont.Load(File.ReadAllBytes(file))), 40, 10, 45, text);
            PdfPageImage image = PdfReader.Open(doc.ToArray()).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
            Check($"render: letters of {Path.GetFileName(file)}", Dark(image) > 100 && image.Issues.Count == 0, $"{Dark(image)} {string.Join("; ", image.Issues)}");
        }

        byte[] named = RenderSamples.Page("BT /F 40 Tf 5 40 Td (Hill) Tj ET", "/Font << /F << /Type /Font /Subtype /TrueType /BaseFont /ABCDEF+Unheard-Bold /Encoding /WinAnsiEncoding >> >>");
        var asked = new List<string>();
        byte[] spectral = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "Spectral-Regular.ttf"));
        PdfPageImage own = PdfReader.Open(named).RenderPage(0), given = PdfReader.Open(named).RenderPage(0, new PdfRenderOptions { FindFont = n => { asked.Add(n); return spectral; } });
        Equal("render: a font the file only names is asked for once, without the letters of a subset", "Unheard-Bold", string.Join(",", asked));
        Check("render: the font that is given is used", !own.Pixels.Span.SequenceEqual(given.Pixels.Span) && Dark(given) > 100);
        Check("render: a font that cannot be read is not used", PdfReader.Open(named).RenderPage(0, new PdfRenderOptions { FindFont = _ => [1, 2, 3] }).Pixels.Span.SequenceEqual(own.Pixels.Span));
        Check("render: letters that stand in are told", own.IsComplete && own.Issues is [{ Kind: PdfRenderIssueKind.FontReplaced, Count: 4, FontName: "Unheard-Bold", Detail: null }], string.Join("; ", own.Issues));

        // A font in the file that does not have the letter, or whose codes go by a map that is not known: told, not drawn as another.
        string plex = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "IBMPlexSans-Regular.ttf")));
        byte[] Composite(string encoding, string map) => RenderSamples.Page("BT /F 40 Tf 5 40 Td <00240005> Tj ET", "/Font << /F 6 0 R >>", "",
            $"<< /Type /Font /Subtype /Type0 /BaseFont /Plex /Encoding /{encoding} /DescendantFonts [7 0 R] >>",
            $"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Plex /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor 8 0 R /DW 600 {map} >>",
            "<< /Type /FontDescriptor /FontName /Plex /Flags 4 /FontFile2 9 0 R >>", HandMadePdf.Stream("", plex), HandMadePdf.Stream("", new string('\0', 73) + "\u0024")); // glyph 36 for code 36, none for the others
        PdfPageImage whole = PdfReader.Open(Composite("Identity-H", "")).RenderPage(0), lacking = PdfReader.Open(Composite("Identity-H", "/CIDToGIDMap 10 0 R")).RenderPage(0);
        PdfPageImage unknown = PdfReader.Open(Composite("90ms-RKSJ-H", "")).RenderPage(0);
        Check("render: the glyphs of a font by their numbers", whole.Issues.Count == 0 && Dark(whole) > 100, string.Join("; ", whole.Issues));
        Check("render: a letter that the font has no glyph for is told", lacking.Issues is [{ Kind: PdfRenderIssueKind.CharacterNotDrawn, Count: 1, FontName: "Plex" }] && !lacking.IsComplete, string.Join("; ", lacking.Issues));
        Check("render: letters by a map of codes that is not known are told and not drawn", unknown.Issues is [{ Kind: PdfRenderIssueKind.CharacterNotDrawn, FontName: "Plex" }] && Dark(unknown) == 0, $"{Dark(unknown)} {string.Join("; ", unknown.Issues)}");

        // Letters of the standard's fonts take the places they have in every viewer.
        PdfPageImage helvetica = PdfReader.Open(RenderSamples.Page("BT /F 50 Tf 0 40 Td (iiiiI) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>")).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
        Equal("render: Helvetica's letters are as wide as they are", ("000000", "FFFFFF"), (At(helvetica, 51, 45), At(helvetica, 58, 45)));
    }

    private static void Report()
    {
        string image = "/Type /XObject /Subtype /Image /Width 10 /Height 10 /BitsPerComponent 8 /ColorSpace /DeviceRGB";
        PdfPageImage page = PdfReader.Open(RenderSamples.Page("/I Do /I Do /S sh 0 0 1 rg 0 0 50 100 re f BT /F 10 Tf (\u0001\u0002) Tj ET",
            "/XObject << /I 6 0 R >> /Shading << /S << /ShadingType 9 /ColorSpace /DeviceRGB >> >> /Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Odd /Encoding << /Differences [1 /nothing.one /nothing.two] >> >> >>",
            "/Annots [7 0 R 8 0 R]", HandMadePdf.Stream($"{image} /Filter /JPXDecode", "abc"),
            "<< /Type /Annot /Subtype /Highlight /Rect [0 0 10 10] >>", "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] >>")).RenderPage(0);
        string found = string.Join("\n", page.Issues);
        Check("render: the report", !page.IsComplete
            && page.Issues.Single(i => i.Kind == PdfRenderIssueKind.ImageNotDrawn) is { Count: 2, FontName: null } picture && picture.Detail!.Contains("JPXDecode", StringComparison.Ordinal)
            && page.Issues.Count(i => i.Kind == PdfRenderIssueKind.ContentNotDrawn) == 2
            && page.Issues.Single(i => i.Kind == PdfRenderIssueKind.CharacterNotDrawn) is { Count: 2, FontName: "Odd" }, found);
        Check("render: what can be drawn is", At(page, 30, 60) == "0000FF");
        Check("render: findings in words", found.Contains("2 picture(s) not drawn: ", StringComparison.Ordinal) && found.Contains("2 character(s) not drawn in font Odd", StringComparison.Ordinal)
            && found.Contains("part(s) of the page not drawn: An annotation of kind Highlight", StringComparison.Ordinal), found);
        // What is left out to keep a broken page from drawing without end is told of too.
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 100 100]";
        string Told(byte[] pdf) => string.Join("\n", PdfReader.Open(pdf).RenderPage(0).Issues.Select(i => $"{i.Kind}: {i.Detail ?? i.FontName}"));
        Check("render: a form that draws itself is told", Told(RenderSamples.Page("/F Do", "/XObject << /F 6 0 R >>", "", HandMadePdf.Stream($"{Form} /Resources << /XObject << /F 6 0 R >> >>", "0 0 9 9 re f /F Do")))
            .StartsWith("ContentNotDrawn: A form that draws itself", StringComparison.Ordinal));
        Check("render: a drawing the resources lack is told", Told(RenderSamples.Page("/Gone Do /Gone sh")) is var lacking && lacking.Contains("picture or form", StringComparison.Ordinal) && lacking.Contains("shading", StringComparison.Ordinal), lacking);
        Equal("render: a layer that does not show tells of nothing", "", Told(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /OCProperties << /OCGs [6 0 R] /D << /OFF [6 0 R] >> >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources 5 0 R >>", HandMadePdf.Stream("", "/OC /L BDC /Gone Do EMC"), "<< /Properties << /L 6 0 R >> >>", "<< /Type /OCG /Name (Off) >>")));
        Check("render: a mask that cannot be read is told", Told(RenderSamples.Page("/M gs 0 0 9 9 re f", "/ExtGState << /M << /SMask << /S /Alpha /G 99 0 R >> >> >>")).StartsWith("Simplified: A soft mask", StringComparison.Ordinal));
        Check("render: a pattern painted with itself is told", Told(RenderSamples.Page("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 6 0 R >>", "",
            HandMadePdf.Stream("/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 5 5] /XStep 5 /YStep 5 /Resources << /Pattern << /P 6 0 R >> >>", "/Pattern cs /P scn 0 0 5 5 re f")))
            .Contains("ContentNotDrawn: A pattern", StringComparison.Ordinal));
        // A fax that lost its end: the rows that are missing are left empty, where zeros would be a black bar, and it is told.
        PdfPageImage cutFax = PdfReader.Open(RenderSamples.Page("100 0 0 100 0 0 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Image /Width 8 /Height 4 /BitsPerComponent 1 /ColorSpace /DeviceGray", "\u00FF"))).RenderPage(0);
        Check("render: rows that a picture's data lacks are left empty and told of", At(cutFax, 50, 10) == "FFFFFF" && cutFax.Issues is [{ Kind: PdfRenderIssueKind.ImageNotDrawn }] && !cutFax.IsComplete, $"{At(cutFax, 50, 10)} {string.Join("; ", cutFax.Issues)}");
        Check("render: a knockout group is told", PdfReader.Open(RenderSamples.Page("/G Do", "/XObject << /G 6 0 R >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency /K true >>", "0 0 9 9 re f"))).RenderPage(0).Issues is [{ Kind: PdfRenderIssueKind.Simplified, Count: 1 }]);
    }

    /// <summary>The pixels of whole documents, by their hash: no system's fonts, arithmetic or order of work may show in them.</summary>
    private static void SamePixelsEverywhere()
    {
        foreach (var (name, expected) in new[] { ("annual-report", "d478c7e97a3e99cf054c812cb1e0ed9c0e773b277740c65b9804fa2fa0ade1e8"), ("catalogue", "cb3395048f06b3079d1f00aa930b56ae04bc910d4b1901bd400c397598fe8e8e"), ("quotation-arabic", "fcf7cae6d2642f8fb7621aa57923bc6437da0051bf613c7a16c2906e844e2dd7") })
        {
            PdfReader reader = PdfReader.Open(File.ReadAllBytes(Path.Combine(TestData.Root, "docs", "showcase", name + ".pdf")));
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            for (int i = 0; i < reader.PageCount; i++) hash.AppendData(reader.RenderPage(i, new PdfRenderOptions { Dpi = 72 }).Pixels.Span);
            Equal($"render: the pixels of {name} are the same everywhere", expected, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
    }

    /// <summary>Pages drawn at the same time share the letters that stand in for missing fonts.</summary>
    private static void AtTheSameTime()
    {
        string text = string.Concat(Enumerable.Range(33, 90).Where(c => c is not ('(' or ')' or '\\')).Select(c => (char)c));
        byte[] pdf = RenderSamples.Page($"BT 7 TL 1 90 Td /F 5 Tf ({text}) Tj T* /G 5 Tf ({text}) Tj ET",
            "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Times-Roman >> /G << /Type /Font /Subtype /Type1 /BaseFont /Courier >> >>");
        var pictures = new byte[32][];
        Parallel.For(0, pictures.Length, i => pictures[i] = PdfReader.Open(pdf).RenderPage(0).Pixels.ToArray());
        Check("render: pages drawn at the same time are the same", pictures.All(p => p.AsSpan().SequenceEqual(pictures[0])));
    }

    /// <summary>Pages of the showcase as poppler draws them, where it is installed.</summary>
    private static void AgainstPoppler()
    {
        foreach (string name in (string[])["invoice-norway", "catalogue", "certificate", "timetable"])
        {
            byte[] pdf = File.ReadAllBytes(Path.Combine(TestData.Root, "docs", "showcase", name + ".pdf"));
            if (External.Render(pdf, 72) is not { } other) return;
            PdfPageImage own = PdfReader.Open(pdf).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
            // Squares of eight pixels, by their mean, so that the smoothing of edges does not count.
            int off = 0, squares = 0;
            for (int y = 0; y + 8 <= Math.Min(own.Height, other.Height); y += 8)
                for (int x = 0; x + 8 <= Math.Min(own.Width, other.Width); x += 8)
                {
                    int difference = 0;
                    for (int k = 0; k < 64; k++)
                        difference += own.Pixels.Span[((y + k / 8) * own.Width + x + k % 8) * 4 + 1] - other.Rgb[((y + k / 8) * other.Width + x + k % 8) * 3 + 1];
                    squares++;
                    if (Math.Abs(difference) > 64 * 40) off++;
                }
            Check($"render: {name} as poppler draws it", Math.Abs(own.Width - other.Width) <= 1 && off <= squares / 50, $"{off} of {squares} squares differ");
        }
    }
}
