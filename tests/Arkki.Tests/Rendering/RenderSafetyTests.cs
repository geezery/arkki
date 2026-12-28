using System.Diagnostics;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Drawing pages of damaged and hostile files: each ends in time, with a picture or one of the documented exceptions.</summary>
internal static class RenderSafetyTests
{
    public static void Run()
    {
        Traps();
        WorkAndMemory();
        Cancelled();
        LimitsOfTheReader();
        List<byte[]> seeds = [.. RenderSamples.All().Select(s => s.Pdf)];
        string pdfs = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Pdf");
        seeds.AddRange(((string[])["libreoffice.pdf", "ghostscript.pdf", "reportlab-form.pdf", "quartz-links.pdf"]).Select(f => File.ReadAllBytes(Path.Combine(pdfs, f))));
        FuzzTests.RunOn("render", seeds, pdf =>
        {
            PdfReader reader = PdfReader.Open(pdf);
            if (reader.PageCount > 0) reader.RenderPage(0, new PdfRenderOptions { Dpi = 36, MaxPixels = 1_000_000 });
        });
    }

    // A page that is refused for its work has used all of it, which takes a few seconds; one that ends has used less.
    private const double MostSeconds = 30;

    private static void Ends(string name, byte[] pdf, bool refused = false, double dpi = 72, string? saying = null)
    {
        var watch = Stopwatch.StartNew();
        string? outcome = null, said = null;
        try { PdfReader.Open(pdf).RenderPage(0, new PdfRenderOptions { Dpi = dpi }); }
        catch (InvalidDataException e) { said = e.Message; }
        catch (Exception e) { outcome = $"{e.GetType().Name}: {e.Message}"; }
        if (outcome is null && watch.Elapsed.TotalSeconds > MostSeconds) outcome = $"{watch.Elapsed.TotalSeconds:0} s";
        if (outcome is null && refused && said is null) outcome = "not refused";
        if (outcome is null && saying is not null && said?.Contains(saying, StringComparison.Ordinal) != true) outcome = said ?? "not refused";
        Check($"render trap: {name}", outcome is null, outcome);
    }

    private static void Traps()
    {
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 100 100]";
        Ends("a form that draws itself", RenderSamples.Page("/F Do", "/XObject << /F 6 0 R >>", "", HandMadePdf.Stream($"{Form} /Resources << /XObject << /F 6 0 R >> >>", "/F Do /F Do")));
        Ends("a pattern of itself", RenderSamples.Page("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 6 0 R >>", "",
            HandMadePdf.Stream("/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 5 5] /XStep 5 /YStep 5 /Resources << /Pattern << /P 6 0 R >> >>", "/Pattern cs /P scn 0 0 5 5 re f")));
        Ends("a mask of itself", RenderSamples.Page("/M gs 0 0 100 100 re f", "/ExtGState << /M 7 0 R >>", "",
            HandMadePdf.Stream($"{Form} /Resources << /ExtGState << /M 7 0 R >> >>", "/M gs 0 0 100 100 re f"), "<< /SMask << /S /Alpha /G 6 0 R >> >>"));
        Ends("a glyph that writes itself", RenderSamples.Page("BT /F 40 Tf (AAAA) Tj ET", "/Font << /F 6 0 R >>", "",
            "<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] /FontBBox [0 0 1 1] /FirstChar 65 /LastChar 65 /Widths [1000] /Encoding << /Differences [65 /a] >> /CharProcs << /a 7 0 R >> /Resources << /Font << /F 6 0 R >> >> >>",
            HandMadePdf.Stream("", "BT /F 500 Tf (AAAA) Tj ET")));

        // Ten forms, each of which draws the next ten times: ten billion paintings.
        string[] deep = [.. Enumerable.Range(6, 11).Select(n => HandMadePdf.Stream($"{Form} /Resources << /XObject << /F {n + 1} 0 R >> >>", string.Concat(Enumerable.Repeat("/F Do ", 10))))];
        Ends("forms in forms in forms", RenderSamples.Page("/F Do", "/XObject << /F 6 0 R >>", "", deep));
        Ends("groups over the whole page, thousands of times", RenderSamples.Page(string.Concat(Enumerable.Repeat("/H gs /F Do ", 90_000)), "/XObject << /F 6 0 R >> /ExtGState << /H << /ca 0.5 >> >>", "",
            HandMadePdf.Stream($"{Form} /Group << /S /Transparency >>", "0 0 100 100 re f")), refused: false);
        Ends("a million strokes with long dashes", RenderSamples.Page("0.001 w [0.0001] 0 d " + string.Concat(Enumerable.Repeat("0 0 m 100 100 l S ", 100_000))));
        Ends("numbers without end", RenderSamples.Page("1e30 0 0 1e30 0 0 cm 1e30 w 0 0 m 1e30 1e30 l S 0 0 1e30 1e30 re f 1e-30 0 0 1e-30 0 0 cm BT /F 1e30 Tf (A) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>"));
        Ends("a pattern of very small steps", RenderSamples.Page("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 6 0 R >>", "",
            HandMadePdf.Stream("/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 100 100] /XStep 0.00001 /YStep 0.00001 /Resources << >>", "0 0 5 5 re f")));
        Ends("a picture that says it is huge", RenderSamples.Page("100 0 0 100 0 0 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Image /Width 1000000 /Height 1000000 /BitsPerComponent 8 /ColorSpace /DeviceRGB", "abc")));
        Ends("a table of samples that says it is huge", RenderSamples.Page("/S sh", "/Shading << /S << /ShadingType 1 /ColorSpace /DeviceRGB /Function 6 0 R >> >>", "",
            HandMadePdf.Stream("/FunctionType 0 /Domain [0 1 0 1] /Range [0 1 0 1 0 1] /Size [100000 100000] /BitsPerSample 8", "abc")));
        Ends("functions of functions of themselves", RenderSamples.Page("/S sh", "/Shading << /S << /ShadingType 2 /Coords [0 0 1 1] /ColorSpace /DeviceGray /Function 6 0 R >> >>", "",
            "<< /FunctionType 3 /Domain [0 1] /Bounds [0.5] /Encode [0 1 0 1] /Functions [6 0 R 6 0 R] >>"));
        Ends("a colour space of itself", RenderSamples.Page("/C cs 1 sc 0 0 9 9 re f", "/ColorSpace << /C 6 0 R >>", "", "[/Indexed 6 0 R 1 <0000>]"));
        Ends("a page of no size", HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 0 0] >>"), refused: true);
        Ends("a page as large as a city", HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 9999999 9999999] >>"), refused: true);
        Ends("a page without content", HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 10 10] >>"));
    }

    /// <summary>Pages of a few hundred bytes that ask for minutes of work or gigabytes of memory: each loop a file sets the length of is counted.</summary>
    private static void WorkAndMemory()
    {
        const string Work = "more work", Memory = "keeps more", Whole = "0 0 100 100";
        // Triangles without area: nothing is painted, and every one crosses every row of the page.
        string slivers = "0 0 m " + string.Concat(Enumerable.Range(0, 500).Select(i => $"{i % 100} 100 l {i % 100} 0 l ")) + "f ";
        string[] forms =
        [
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100]", slivers),
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Resources << /XObject << /A 6 0 R >> >>", string.Concat(Enumerable.Repeat("/A Do ", 100))),
        ];
        Ends("lines that paint nothing, by the million", RenderSamples.Page(string.Concat(Enumerable.Repeat("/B Do ", 500)), "/XObject << /B 7 0 R >>", "", forms), refused: true, dpi: 300, saying: Work);

        // A function of thousands of steps, asked for every pixel, and for a table of colours at every painting.
        string steps = "{ " + string.Concat(Enumerable.Repeat("0.5 add 0.5 sub ", 4000)) + "dup dup }";
        Ends("a function of thousands of steps for every pixel", RenderSamples.Page("/S sh /S sh /S sh /S sh /S sh", "/Shading << /S << /ShadingType 1 /ColorSpace /DeviceRGB /Function 6 0 R >> >>", "",
            HandMadePdf.Stream("/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1]", steps.Replace("dup dup", "dup", StringComparison.Ordinal))), refused: true, saying: Work);
        Ends("such a function for thousands of small shadings", RenderSamples.Page("0 0 1 1 re W n " + string.Concat(Enumerable.Repeat("/S sh ", 5000)),
            "/Shading << /S << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 1 0] /Function 6 0 R >> >>", "", HandMadePdf.Stream("/FunctionType 4 /Domain [0 1] /Range [0 1 0 1 0 1]", steps)), refused: true, saying: Work);
        Ends("a colour space of such a function, named a hundred thousand times", RenderSamples.Page(string.Concat(Enumerable.Repeat("/C cs ", 100_000)) + "0 scn 0 0 9 9 re f",
            "/ColorSpace << /C [/Indexed [/Separation /X /DeviceRGB 6 0 R] 255 7 0 R] >>", "", HandMadePdf.Stream("/FunctionType 4 /Domain [0 1] /Range [0 1 0 1 0 1]", steps), HandMadePdf.Stream("", new string('A', 256))));

        // What a page keeps at once: clips, masks and the layers of groups, each as large as the picture.
        string triangle = "q 0 0 m 100 0 l 50 100 l h W n ";
        Ends("clips kept by the hundred", RenderSamples.Page(string.Concat(Enumerable.Repeat(triangle, 250)) + $"{Whole} re f", "", ""), refused: true, dpi: 600, saying: Memory);
        Ends("masks kept by the hundred", RenderSamples.Page(string.Concat(Enumerable.Repeat("q /M gs ", 250)) + $"{Whole} re f", "/ExtGState << /M << /SMask << /S /Luminosity /G 6 0 R >> >> >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency /CS /DeviceGray >>", $"0.5 g {Whole} re f")), refused: true, dpi: 600, saying: Memory);
        string[] groups = [.. Enumerable.Range(0, 12).Select(i => HandMadePdf.Stream(
            $"/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency /I true >> /Resources << /XObject << /X {7 + i} 0 R >> /ExtGState << /A << /ca 0.9 >> >> >>",
            i < 11 ? "/A gs /X Do" : $"1 0 0 rg {Whole} re f"))];
        Ends("layers in layers, each of the whole page", RenderSamples.Page("/A gs /X Do", "/XObject << /X 6 0 R >> /ExtGState << /A << /ca 0.9 >> >>", "", groups), refused: true, dpi: 2400, saying: Memory);
        Ends("a few layers in layers are drawn", RenderSamples.Page("/A gs /X Do", "/XObject << /X 6 0 R >> /ExtGState << /A << /ca 0.9 >> >>", "", groups), dpi: 72);

        Ends("a path of millions of points", RenderSamples.Page("0 0 m " + string.Concat(Enumerable.Repeat("5 9 l 9 5 l ", 1_100_000)) + "f"), refused: true, saying: "more points");
        Ends("a wide line of round corners by the hundred thousand", RenderSamples.Page("1 j 60 w 0 0 m " + string.Concat(Enumerable.Repeat("50 90 l 90 50 l ", 60_000)) + "S"), refused: true, dpi: 300, saying: "corners");
    }

    private static void Cancelled()
    {
        PdfReader reader = PdfReader.Open(RenderSamples.Page(string.Concat(Enumerable.Repeat("0 0 m 50 100 l 100 0 l f ", 400_000))));
        using var already = new CancellationTokenSource();
        already.Cancel();
        Throws<OperationCanceledException>("render: a drawing cancelled before it began", () => reader.RenderPage(0, null, already.Token));
        using var soon = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        var watch = Stopwatch.StartNew();
        Throws<OperationCanceledException>("render: a drawing cancelled on its way", () => reader.RenderPage(0, new PdfRenderOptions { Dpi = 600 }, soon.Token));
        Check("render: a cancelled drawing ends soon", watch.Elapsed.TotalSeconds < 5, $"{watch.Elapsed.TotalSeconds:0.0} s");
        Check("render: the reader draws again after a cancelled drawing", reader.RenderPage(0, new PdfRenderOptions { Dpi = 9 }).Width == 13);
    }

    private static void LimitsOfTheReader()
    {
        byte[] pdf = RenderSamples.Page(string.Concat(Enumerable.Repeat("0 0 1 1 re f ", 1000)));
        PdfReader reader = PdfReader.Open(pdf, new PdfReaderOptions { MaxDecodedStreamBytes = 1000 });
        Throws<InvalidDataException>("render: a limit of the reader ends the drawing", () => reader.RenderPage(0));
        PdfReader text = PdfReader.Open(RenderSamples.Page("BT /F 10 Tf (Hello) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>"), new PdfReaderOptions { MaxCharactersPerPage = 4 });
        Throws<InvalidDataException>("render: more characters than allowed", () => text.RenderPage(0));
    }
}
