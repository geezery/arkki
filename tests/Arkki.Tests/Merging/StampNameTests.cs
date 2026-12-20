using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Stamping a file that Arkki itself wrote: the page already uses the names this document gives its fonts, images,
/// graphics states and page graphics, and the stamp's resources must not take the same names.
/// </summary>
internal static class StampNameTests
{
    public static void Run()
    {
        Clash();
        NoClash();
        WithFlattening();
    }

    private static readonly DateTimeOffset Date = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static PdfImage Flat(byte r, byte g, byte b) => PdfImage.Load(PngWriter.Write(8, 8, (_, _) => (r, g, b, 255), alpha: false));

    /// <summary>A page with a red image, a line of text, a half-transparent grey bar and a page graphic.</summary>
    private static byte[] Original()
    {
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        doc.Info.CreationDate = Date;
        PdfCanvas c = doc.AddPage(200, 200).Canvas;
        c.Image(Flat(255, 0, 0), 0, 0, 50, 50);
        c.Text(doc.AddFont(TestData.Regular), 12, 10, 80, "Original text");
        c.Save(); c.SetOpacity(0.5); c.SetFillColor(Color.Black); c.FillRect(0, 100, 50, 20); c.Restore();
        c.Graphic(PdfGraphic.Load(TestData.Pdf("arkki-2pages")), 150, 0, 50, 70);
        return doc.ToArray();
    }

    private static void Clash()
    {
        byte[] original = Original();
        PdfDocument doc = PdfDocument.Open(original);
        doc.Compression = System.IO.Compression.CompressionLevel.NoCompression;
        doc.Info.CreationDate = Date;
        PdfCanvas c = doc.Pages[0].Canvas;
        c.Image(Flat(0, 0, 255), 100, 0, 50, 50);
        c.Text(doc.AddFont(TestData.Bold), 12, 10, 150, "Stamped words");
        c.Save(); c.SetOpacity(0.25); c.SetFillColor(Color.Black); c.FillRect(100, 100, 50, 20); c.Restore();
        c.Graphic(PdfGraphic.Load(TestData.Pdf("libreoffice")), 150, 100, 50, 70);
        byte[] pdf = doc.ToArray();

        PdfReader reader = PdfReader.Open(pdf);
        var resources = (PdfDict)reader.Resolve(reader.Pages[0].Resources)!;
        foreach (var (kind, count) in new[] { ("Font", 2), ("XObject", 4), ("ExtGState", 2) })
        {
            var entries = ((PdfDict)reader.Resolve(resources.Get(kind))!).Entries;
            Equal($"{kind}: the page's own and the stamp's resources are all there", count, entries.Count);
            Equal($"{kind}: no name is used twice", count, entries.Select(e => e.Key).Distinct().Count());
            Equal($"{kind}: no two names share an object", count, entries.Select(e => e.Value is PdfRef r ? r.Number.ToString() : Encoding.Latin1.GetString(Serialize(e.Value))).Distinct().Count());
        }
        string all = Encoding.Latin1.GetString(pdf);
        Check("the page's own content keeps its names", all.Contains("/AkI1 Do") && all.Contains("/AkF1 12 Tf") && all.Contains("/AkG1 gs") && all.Contains("/AkX1 Do"));
        Check("the stamp is written with names free on the page", all.Contains("/AkI1_1 Do") && all.Contains("/AkF1_1 12 Tf") && all.Contains("/AkG1_1 gs") && all.Contains("/AkX1_1 Do"));
        string text = reader.ExtractText(0);
        Check("both texts read back, each through its own font", text.Contains("Original text") && text.Contains("Stamped words"), text);
        Check("saving again gives the same bytes", pdf.AsSpan().SequenceEqual(doc.ToArray()));

        External.QpdfClean("stamp on a file Arkki wrote", pdf);
        if (External.PopplerText(pdf) is { } seen)
            Check("a viewer reads the page's own text, the stamp's and both graphics'", seen.Contains("Original text") && seen.Contains("Stamped words") && seen.Contains("First page"), seen);
        if (External.Render(pdf) is { } px)
        {
            (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Width + x) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
            Check("the page's own image is still red", At(25, 25) is { R: > 200, G: < 60, B: < 60 }, At(25, 25).ToString());
            Check("the stamp's image is blue", At(125, 25) is { R: < 60, G: < 60, B: > 200 }, At(125, 25).ToString());
            Check("the page's own half-transparent bar is mid grey", At(25, 110).R is > 100 and < 160, At(25, 110).ToString());
            Check("the stamp's quarter-transparent bar is light grey", At(125, 110).R is > 170 and < 215, At(125, 110).ToString());
        }

        // Stamping the stamped file once more: the names of both earlier rounds are taken.
        PdfDocument again = PdfDocument.Open(pdf);
        again.Compression = System.IO.Compression.CompressionLevel.NoCompression;
        again.Pages[0].Canvas.Image(Flat(0, 255, 0), 50, 50, 20, 20);
        byte[] third = again.ToArray();
        var thirdReader = PdfReader.Open(third);
        var xobjects = ((PdfDict)thirdReader.Resolve(((PdfDict)thirdReader.Resolve(thirdReader.Pages[0].Resources)!).Get("XObject"))!).Entries;
        Check("a third round takes the next free name", xobjects.Count == 5 && xobjects.Select(e => e.Key).Distinct().Count() == 5 && Encoding.Latin1.GetString(third).Contains("/AkI1_2 Do"),
            string.Join(" ", xobjects.Select(e => e.Key)));
        External.QpdfClean("stamp on a stamped file Arkki wrote", third);

        // A resource the page does not clash with keeps its name: only a second image here, where the page has one.
        PdfDocument partly = PdfDocument.Open(original);
        partly.Compression = System.IO.Compression.CompressionLevel.NoCompression;
        partly.AddPage().Canvas.Image(Flat(1, 2, 3), 0, 0, 10, 10);         // AkI1, on a new page
        partly.Pages[0].Canvas.Image(Flat(4, 5, 6), 0, 0, 10, 10);          // AkI2, on the imported page
        string partlyText = Encoding.Latin1.GetString(partly.ToArray());
        Check("a name the page does not use is kept", partlyText.Contains("/AkI2 Do") && !partlyText.Contains("/AkI2_1"));
        Check("a clashing name is changed in the page's dictionary even when the stamp does not draw it", partlyText.Contains("/AkI1_1 ") && !partlyText.Contains("/AkI1_1 Do"));
        External.QpdfClean("stamp with one clashing name", Encoding.Latin1.GetBytes(partlyText));
    }

    private static byte[] Serialize(PdfValue value)
    {
        var b = new Arkki.Pdf.Internal.ByteBuf(64);
        Arkki.Pdf.Internal.PdfSerializer.Write(b, value, r => r.Number + " 0 R");
        return b.Span.ToArray();
    }

    /// <summary>A file from another producer has no such names, and its stamp is written exactly as it always was.</summary>
    private static void NoClash()
    {
        foreach (string name in new[] { "libreoffice", "ghostscript", "quartz-links", "reportlab-form" })
        {
            PdfDocument doc = PdfDocument.Open(TestData.Pdf(name));
            doc.Compression = System.IO.Compression.CompressionLevel.NoCompression;
            doc.Info.CreationDate = Date;
            PdfCanvas c = doc.Pages[0].Canvas;
            c.Image(Flat(0, 0, 255), 100, 0, 50, 50);
            c.Text(doc.AddFont(TestData.Bold), 12, 10, 150, "Stamped words");
            c.Save(); c.SetOpacity(0.25); c.FillRect(100, 100, 50, 20); c.Restore();
            c.Graphic(PdfGraphic.Load(TestData.Pdf("arkki-2pages")), 150, 100, 50, 70);
            Check($"{name}: no name clashes, so nothing is renamed",
                StampNames.Clashes(doc.Pages[0].Source!, doc.Pages[0].SourcePage!, ("Font", ["AkF1"]), ("XObject", ["AkI1", "AkX1"]), ("ExtGState", ["AkG1"])) is null);
            string all = Encoding.Latin1.GetString(doc.ToArray());
            Check($"{name}: the stamp keeps the document's names", all.Contains("/AkI1 Do") && all.Contains("/AkF1 12 Tf") && all.Contains("/AkG1 gs") && all.Contains("/AkX1 Do") && !all.Contains("_1 "));
        }

        // Where the guarantee is made: no clash gives no map, and then neither the content nor the names are touched.
        PdfReader plain = PdfReader.Open(TestData.Pdf("libreoffice"));
        Check("no clash: no names of the document's at all", StampNames.Clashes(plain, plain.Pages[0], ("Font", []), ("XObject", []), ("ExtGState", [])) is null);
        PdfReader ours = PdfReader.Open(Original());
        Check("no clash: an Arkki-made page and names it does not use",
            StampNames.Clashes(ours, ours.Pages[0], ("Font", ["AkF2"]), ("XObject", ["AkI2", "AkX2"]), ("ExtGState", ["AkG2"])) is null);
        var clash = StampNames.Clashes(ours, ours.Pages[0], ("Font", ["AkF1", "AkF2"]), ("XObject", ["AkI1", "AkI2", "AkX1"]), ("ExtGState", ["AkG1"]));
        Equal("a clash: only the clashing names get new ones", "AkF1=AkF1_1 AkG1=AkG1_1 AkI1=AkI1_1 AkX1=AkX1_1",
            string.Join(" ", clash!.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"{e.Key}={e.Value}")));

        // The rewriting itself changes nothing but the names it is given: canvas content with text, kerned text,
        // an image, a graphic and an opacity comes back the same bytes when none of its names is in the map.
        var sample = new PdfDocument();
        PdfCanvas canvas = sample.AddPage().Canvas;
        PdfFont font = sample.AddFont(TestData.Regular);
        canvas.Text(font, 12, 10, 20, "AV/Ta (x) <y> \\ /AkI9");
        canvas.TextRotated(font, 9.5, 10, 40, 30, "Rotated");
        canvas.Image(Flat(1, 2, 3), 0, 0, 10, 10);
        canvas.Save(); canvas.SetOpacity(0.5); canvas.SetDash(3, 2); canvas.FillRoundedRect(0, 0, 10, 10, 2); canvas.Restore();
        canvas.Graphic(PdfGraphic.Load(TestData.Pdf("arkki-2pages")), 0, 0, 10, 10);
        byte[] content = canvas.Content.ToArray();
        var other = new Dictionary<string, string> { ["AkF7"] = "AkF7_1", ["AkI10"] = "AkI10_1", ["Ak"] = "no", ["Do"] = "no", ["Tf"] = "no" };
        Check("content without a mapped name comes back byte for byte", StampNames.Apply(content, other).AsSpan().SequenceEqual(content));
        Check("content comes back byte for byte from an empty map", StampNames.Apply(content, []).AsSpan().SequenceEqual(content));
        var own = new OwnResources(" /AkF1 5 0 R /AkF12 6 0 R", " /AkI1 7 0 R /AkX1 8 0 R", " /AkG1 << /ca 0.5 /CA 0.5 >>");
        Equal("resource entries without a mapped name come back unchanged", own, StampNames.Apply(own, other));
        Equal("a mapped name changes, and a longer name that starts the same does not",
            new OwnResources(" /AkF1_1 5 0 R /AkF12 6 0 R", " /AkI1 7 0 R /AkX1_1 8 0 R", " /AkG1 << /ca 0.5 /CA 0.5 >>"),
            StampNames.Apply(own, new Dictionary<string, string> { ["AkF1"] = "AkF1_1", ["AkX1"] = "AkX1_1" }));
        Equal("in content too", "q /AkI1_1 Do Q /AkI12 Do /AkF1 9 Tf <002F> Tj\n",
            Encoding.ASCII.GetString(StampNames.Apply("q /AkI1 Do Q /AkI12 Do /AkF1 9 Tf <002F> Tj\n"u8, new Dictionary<string, string> { ["AkI1"] = "AkI1_1" })));
    }

    /// <summary>A stamp with a clashing name and flattened form fields on one page: the page's image, the stamp's and the fields all show.</summary>
    private static void WithFlattening()
    {
        var first = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        PdfPage page = first.AddPage(200, 200);
        page.Canvas.Image(Flat(255, 0, 0), 0, 0, 50, 50);
        page.AddTextField("name", 10, 150, 120, 18, "Maija Meikalainen");
        page.AddCheckBox("agree", 150, 150, 14, isChecked: true);

        PdfDocument doc = PdfDocument.Open(first.ToArray());
        doc.Compression = System.IO.Compression.CompressionLevel.NoCompression;
        doc.Pages[0].Canvas.Image(Flat(0, 0, 255), 100, 0, 50, 50);
        doc.Form.Flatten();
        byte[] pdf = doc.ToArray();

        PdfReader reader = PdfReader.Open(pdf);
        Equal("flattened: no fields are left", 0, reader.GetFormFields().Count);
        var xobjects = ((PdfDict)reader.Resolve(((PdfDict)reader.Resolve(reader.Pages[0].Resources)!).Get("XObject"))!).Entries;
        string names = string.Join(" ", xobjects.Select(e => e.Key).Order(StringComparer.Ordinal));
        Equal("stamped and flattened: the page's image, the stamp's and the two fields, each under its own name", "AkI1 AkI1_1 AkW1 AkW2", names);
        Equal("stamped and flattened: each name has its own object", 4, xobjects.Select(e => ((PdfRef)e.Value).Number).Distinct().Count());
        string all = Encoding.Latin1.GetString(pdf);
        int own = all.IndexOf("/AkI1 Do", StringComparison.Ordinal), stamp = all.IndexOf("/AkI1_1 Do", StringComparison.Ordinal), field = all.IndexOf("/AkW1 Do", StringComparison.Ordinal);
        Check("the page's image, the stamp and both fields are painted", own >= 0 && stamp >= 0 && field >= 0 && all.Contains("/AkW2 Do"), $"{own} {stamp} {field}");

        External.QpdfClean("stamp with a clashing name on a flattened form", pdf);
        if (External.PopplerText(pdf) is { } text) Check("a viewer reads the flattened field's text", text.Contains("Maija Meikalainen"), text);
        if (External.Render(pdf) is { } px)
        {
            (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Width + x) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
            Check("flattened: the page's own image is still red", At(25, 25) is { R: > 200, G: < 60, B: < 60 }, At(25, 25).ToString());
            Check("flattened: the stamp's image is blue", At(125, 25) is { R: < 60, G: < 60, B: > 200 }, At(125, 25).ToString());
        }
    }
}
