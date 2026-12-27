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

    private static void Ends(string name, byte[] pdf, bool refused = false)
    {
        var watch = Stopwatch.StartNew();
        string? outcome = null;
        bool threw = false;
        try { PdfReader.Open(pdf).RenderPage(0, new PdfRenderOptions { Dpi = 72 }); }
        catch (InvalidDataException) { threw = true; }
        catch (Exception e) { outcome = $"{e.GetType().Name}: {e.Message}"; }
        if (outcome is null && watch.Elapsed.TotalSeconds > 60) outcome = $"{watch.Elapsed.TotalSeconds:0} s";
        if (outcome is null && refused && !threw) outcome = "not refused";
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

    private static void LimitsOfTheReader()
    {
        byte[] pdf = RenderSamples.Page(string.Concat(Enumerable.Repeat("0 0 1 1 re f ", 1000)));
        PdfReader reader = PdfReader.Open(pdf, new PdfReaderOptions { MaxDecodedStreamBytes = 1000 });
        Throws<InvalidDataException>("render: a limit of the reader ends the drawing", () => reader.RenderPage(0));
        PdfReader text = PdfReader.Open(RenderSamples.Page("BT /F 10 Tf (Hello) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>"), new PdfReaderOptions { MaxCharactersPerPage = 4 });
        Throws<InvalidDataException>("render: more characters than allowed", () => text.RenderPage(0));
    }
}
