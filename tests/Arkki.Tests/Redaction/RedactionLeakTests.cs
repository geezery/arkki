using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;
using static Arkki.Tests.RedactionTextTests;

namespace Arkki.Tests;

/// <summary>
/// Ways a removed thing could stay in the file though no page shows it: through what pages share, a pattern under the
/// area, a font made for the words, an annotation's appearance, an attached file, or an identifier made of the source.
/// </summary>
internal static class RedactionLeakTests
{
    private const string Line = "BT /F1 10 Tf 100 700 Td (" + Secret + ") Tj ET";

    public static void Run()
    {
        SharedResources();
        Patterns();
        Fonts();
        Appearances();
        AttachedToAnnotations();
        Layers();
        Identifier();
        Unreadable();
        GlyphsWithoutResources();
        Watermark();
        StateFonts();
        Names();
    }

    /// <summary>Everything the file holds: decoded streams, and every object as text.</summary>
    private static string Everything(byte[] pdf) => DecodedStreams(pdf) + Encoding.Latin1.GetString(pdf);

    private static PdfRedactionResult RedactLine(byte[] pdf) => PdfRedactor.Redact(pdf, plan => plan.Area(0, 95, 90, 70, 14));

    private static void SharedResources()
    {
        // Two pages with one resource dictionary, as many producers write them: page 2 names what page 1 painted and
        // does not paint it. The first page's image, and the form with the secret, must not come along through page 2.
        const string resources = "6 0 R";
        byte[] Pdf(string second, string extra = "") => Build(Catalog, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources {resources} /Contents 5 0 R >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources {resources} /Contents 7 0 R >>",
            Stream("", "/Fm1 Do q 70 0 0 14 95 696 cm /Im1 Do Q"),
            $"<< /Font << /F1 {Widths()} >> /XObject << /Fm1 8 0 R /Im1 9 0 R /Fm2 10 0 R >> {extra} >>",
            Stream("", second),
            Stream($"/Type /XObject /Subtype /Form /BBox [0 0 600 800] /Resources << /Font << /F1 {Widths()} >> >>", Line),
            Stream("/Type /XObject /Subtype /Image /Width 4 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray", "SCAN"),
            Stream($"/Type /XObject /Subtype /Form /BBox [0 0 600 800] /Resources {resources}", "BT /F1 10 Tf 100 500 Td (nested form) Tj ET"));

        string left = Everything(RedactLine(Pdf("BT /F1 10 Tf 100 600 Td (second page) Tj ET")).Pdf);
        Check("shared resources: a form page 2 names and does not paint is gone", !left.Contains(Secret));
        Check("shared resources: so is the image", !left.Contains("SCAN"));
        Check("shared resources: the second page keeps its text and font", left.Contains("second page") && AllText(RedactLine(Pdf("BT /F1 10 Tf 100 600 Td (second page) Tj ET")).Pdf).Contains("second page"));

        byte[] nested = RedactLine(Pdf("/Fm2 Do")).Pdf;
        Check("shared resources: nor through a form that names them", !Everything(nested).Contains(Secret) && !Everything(nested).Contains("SCAN"));
        Check("shared resources: the form still shows its text", AllText(nested).Contains("nested form"), AllText(nested));

        byte[] used = RedactLine(Pdf("/Fm1 Do")).Pdf;
        Check("shared resources: what page 2 paints itself stays there, as it was not marked there", PdfReader.Open(used).ExtractText(1).Contains(Secret));

        // An old form without resources uses the page's: it must find them on a redacted page too.
        byte[] old = Page("/Fm Do " + Line, "/XObject << /Fm 7 0 R >>", "", Stream("/Type /XObject /Subtype /Form /BBox [0 0 600 800]", "BT /F1 10 Tf 100 500 Td (old form) Tj ET"));
        Check("an old form without resources keeps its font", AllText(RedactLine(old).Pdf).Contains("old form"), AllText(RedactLine(old).Pdf));
        var fonts = PdfReader.Open(RedactLine(old).Pdf);
        Check("and the font is there to be found", DecodedStreams(RedactLine(old).Pdf).Contains("old form") && fonts.ExtractTextRuns(0).Any(r => r.Text.Contains("old form") && r.Width > 39));
    }

    private static void Patterns()
    {
        // A fill that goes all round the area has no edge in it, and its pattern's cells hold the words under it.
        string pattern = Stream($"/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 600 800] /XStep 600 /YStep 800 /Resources << /Font << /F1 {Widths()} >> >>", Line);
        byte[] pdf = Page("/Pattern cs /P1 scn 0 0 600 800 re f BT 0 g /F1 10 Tf 100 600 Td (stays) Tj ET", "/Pattern << /P1 7 0 R >>", "", pattern);
        string left = Everything(RedactLine(pdf).Pdf);
        Check("a pattern painted all round the area goes", !left.Contains(Secret));
        Check("and the text beside it stays", left.Contains("stays"));
        byte[] shaded = Page("/Pattern cs /P1 scn 0 0 600 800 re f " + Line, "/Pattern << /P1 << /Type /Pattern /PatternType 2 /Shading << /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 600 0] /Function << /FunctionType 2 /Domain [0 1] /N 1 >> >> >> >>");
        Check("a background that shades from one colour to another stays", Everything(RedactLine(shaded).Pdf).Contains("/ShadingType 2"));
        byte[] colour = RedactLine(Page("0.9 g 0 0 600 800 re f " + Line)).Pdf;
        Check("a plain fill all round the area stays whole", DecodedStreams(colour).Contains("0 0 600 800 re"));
    }

    private static void Unreadable()
    {
        // Page 2 is coded with a filter that Arkki does not read: what it holds, or uses of shared resources, is not known.
        byte[] Pdf(string second) => Build(Catalog, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources 6 0 R /Contents 5 0 R >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources {second} /Contents 7 0 R >>",
            Stream("", Line + " /Fm1 Do"), $"<< /Font << /F1 {Widths()} >> /XObject << /Fm1 8 0 R >> >>",
            Stream("/Filter /NoSuchDecode", "\u0080\u000b\u0060\u0050"), Stream("/Type /XObject /Subtype /Form /BBox [0 0 600 800]", "0 0 1 1 re f"));
        Throws<NotSupportedException>("a page that cannot be read could hold a marked text: refused", () => PdfRedactor.Redact(Pdf("<< >>"), plan => plan.Text(Secret)));
        Throws<NotSupportedException>("one that shares resources with a redacted page could use them: refused", () => RedactLine(Pdf("6 0 R")));
        Check("one that shares none is copied as it is", !Everything(RedactLine(Pdf($"<< /Font << /F1 {Widths()} >> >>")).Pdf).Contains(Secret));
    }

    private static void GlyphsWithoutResources()
    {
        // The glyphs of a Type 3 font may draw with the page's resources: an image only they name stays.
        byte[] pdf = Build(Catalog, Pages(3), $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 {Widths()} /T3 6 0 R >> /XObject << /Dot 5 0 R /Not 8 0 R >> >> /Contents 4 0 R >>",
            Stream("", Line + " BT /T3 10 Tf 100 500 Td (a) Tj ET"), Stream("/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray", "D"),
            "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] /FirstChar 97 /LastChar 97 /Widths [1000] /Encoding << /Differences [97 /a] >> /CharProcs << /a 7 0 R >> >>",
            Stream("", "1000 0 d0 1000 0 0 1000 0 0 cm /Dot Do"), Stream("/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray", "NOT USED"));
        string left = Everything(RedactLine(pdf).Pdf);
        Check("a Type 3 font that draws with the page's resources keeps them", left.Contains("/Dot ") && left.Contains("/Dot Do"));
        Check("and what nothing names goes", !left.Contains("NOT USED"));
    }

    private static void StateFonts()
    {
        // A graphics state can choose the font: F2 is known only to the state.
        static string Named(string name) => Widths().Replace("/Helvetica", "/" + name);
        byte[] Pdf(string content) => Build(Catalog, Pages(3),
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 {Named("FirstFace")} >> /ExtGState << /GS1 << /Font [5 0 R 10] >> >> >> /Contents 4 0 R >>",
            Stream("", content), Named("StateFace"));
        Check("(the fonts have the names looked for)", Named("FirstFace").Contains("/FirstFace"));
        string first = Everything(RedactLine(Pdf(Line + " /GS1 gs BT 100 600 Td (stays) Tj ET")).Pdf);
        Check("a font goes though later text has one from a graphics state", !first.Contains("FirstFace") && first.Contains("StateFace") && first.Contains("stays"));
        PdfRedactionResult state = RedactLine(Pdf($"/GS1 gs BT 100 700 Td ({Secret}) Tj ET BT /F1 10 Tf 100 600 Td (stays) Tj ET"));
        string second = Everything(state.Pdf);
        Check("a graphics state's font goes with its text", !second.Contains("StateFace") && second.Contains("FirstFace") && !second.Contains(Secret));
        byte[] both = Pdf($"/GS1 gs BT 100 700 Td ({Secret}) Tj 0 -100 Td (stays) Tj ET");
        Check("and stays with text that stays, in its place", Math.Abs(PdfReader.Open(PdfRedactor.Redact(both, p => p.Text(Secret)).Pdf).FindText(0, "stays")[0].X - PdfReader.Open(both).FindText(0, "stays")[0].X) < 0.01);
    }

    private static void Names()
    {
        // A careless producer writes a text as a name.
        byte[] subject = Annotated($"<< /Type /Annot /Subtype /Square /Rect [400 100 450 150] /Subj /{Secret} /Contents (A square) >>", "null");
        PdfRedactionResult gone = PdfRedactor.Redact(subject, plan => plan.Text(Secret));
        Check("an annotation that holds the text as a name goes", !Everything(gone.Pdf).Contains(Secret) && gone.AnnotationsWithText == 1, gone.AnnotationsWithText.ToString());
        byte[] state = Annotated($"<< /Type /Annot /Subtype /Widget /FT /Btn /T (choice) /Rect [400 100 450 150] /AS /Off /AP << /N << /{Secret} 8 0 R >> >> >>", Stream("/Type /XObject /Subtype /Form /BBox [0 0 9 9]", "0 0 1 1 re f"));
        Check("so does one with a state of that name", !Everything(PdfRedactor.Redact(state, plan => plan.Text(Secret)).Pdf).Contains(Secret));
    }

    private static void Watermark()
    {
        // Slanted letters stand in smaller places than the upright boxes around them: those that miss the area stay, and
        // the check of the new file must not take them for something left in it.
        string content = Line;
        for (int x = 0; x < 200; x += 3) content += $" BT /F1 40 Tf 0.7071 0.7071 -0.7071 0.7071 {x} 640 Tm (DRAFT) Tj ET";
        PdfRedactionResult result = RedactLine(Page(content));
        int left = PdfReader.Open(result.Pdf).ExtractTextRuns(0).Sum(r => r.Text.Count(c => !char.IsWhiteSpace(c)));
        Check("a slanted watermark loses only the letters that reach the area", left > 100 && left < 67 * 5, left.ToString());
    }

    private static void Fonts()
    {
        // The words were the only ones in their font: a subset made for them tells their letters.
        string own = Widths().Replace("/Helvetica", "/ABCDEF+Secret");
        byte[] pdf = Build(Catalog, Pages(3), $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 {Widths()} /F2 5 0 R >> >> /Contents 4 0 R >>",
            Stream("", "BT /F2 10 Tf 100 700 Td (" + Secret + ") Tj /F1 10 Tf (after) Tj ET BT /F1 10 Tf 100 600 Td (stays) Tj ET"), own);
        string left = Everything(RedactLine(pdf).Pdf);
        Check("a font only the removed words used goes with them", !left.Contains("ABCDEF+Secret"), left.Length > 3000 ? "" : left);
        double At(byte[] file) => PdfReader.Open(file).FindText(0, "after")[0].X;
        byte[] cut = PdfRedactor.Redact(pdf, plan => plan.Text(Secret)).Pdf;
        Check("and the text after them keeps its place", Math.Abs(At(cut) - At(pdf)) < 0.01, $"{At(pdf)} -> {At(cut)}");
        Check("the page's other font stays", AllText(RedactLine(pdf).Pdf).Contains("stays"));
    }

    private static void Appearances()
    {
        string appearance = Stream($"/Type /XObject /Subtype /Form /BBox [0 0 100 20] /Resources << /Font << /F1 {Widths()} >> >>", $"BT /F1 10 Tf 2 5 Td ({Secret}) Tj ET");
        byte[] stamp = Annotated("<< /Type /Annot /Subtype /Stamp /Rect [300 300 400 320] /AP << /N 8 0 R >> >>", appearance);
        PdfRedactionResult result = PdfRedactor.Redact(stamp, plan => plan.Text(Secret));
        Check("an annotation that shows a marked text goes, wherever it is written", !Everything(result.Pdf).Contains(Secret));
        Equal("and is counted", 1, result.AnnotationsWithText);

        foreach (string where in (string[])[$"/V ({Secret})", $"/MK << /CA ({Secret}) >>", $"/A << /S /JavaScript /JS (x = '{Secret}') >>", $"/A << /S /GoTo /D ({Secret}) >>", $"/AA << /E << /S /URI /URI (https://example.com/{Secret}) >> >>"])
        {
            byte[] widget = Annotated("<< /Type /Annot /Subtype /Widget /FT /Tx /Rect [300 300 400 320] " + where + " >>", "null");
            Check("a text in an annotation goes: " + where[..5], !Everything(PdfRedactor.Redact(widget, plan => plan.Text(Secret)).Pdf).Contains(Secret));
        }
    }

    /// <summary>One page with an annotation (object 7) that may use object 8.</summary>
    private static byte[] Annotated(string annotation, string other, string file = "null") => Build(Catalog, Pages(3),
        $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 {Widths()} >> >> /Contents 4 0 R /Annots [7 0 R] >>",
        Stream("", "BT /F1 10 Tf 100 600 Td (plain) Tj ET"), "null", "null", annotation, other, file);

    private static void AttachedToAnnotations()
    {
        byte[] pdf = Annotated("<< /Type /Annot /Subtype /FileAttachment /Rect [300 300 320 320] /Contents (invoice) /FS 8 0 R >>",
            "<< /Type /Filespec /F (a.txt) /EF << /F 9 0 R >> >>", Stream("/Type /EmbeddedFile", "ATTACHED BYTES"));
        PdfRedactionResult gone = PdfRedactor.Redact(pdf, plan => plan.Area(0, 95, 90, 70, 14));
        Check("a file attached to an annotation goes with the attachments", !Everything(gone.Pdf).Contains("ATTACHED BYTES") && gone.RemovedFromDocument.Contains("Attachments"), string.Join(", ", gone.RemovedFromDocument));
        byte[] kept = PdfRedactor.Redact(pdf, plan => { plan.Area(0, 95, 90, 70, 14); plan.KeepAttachments = true; }).Pdf;
        Check("and stays when the plan keeps them", Everything(kept).Contains("ATTACHED BYTES"));

        byte[] image = Page("q 50 0 0 50 300 300 cm /Im1 Do Q " + Line, "/XObject << /Im1 7 0 R >>", "",
            Stream("/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray /Metadata 8 0 R /AF [9 0 R]", "x"),
            Stream("/Type /Metadata /Subtype /XML", "IMAGE METADATA"), "<< /Type /Filespec /F (b.txt) /EF << /F 10 0 R >> >>", Stream("/Type /EmbeddedFile", "ASSOCIATED BYTES"));
        string left = Everything(RedactLine(image).Pdf);
        Check("an image's own metadata and associated file go", !left.Contains("IMAGE METADATA") && !left.Contains("ASSOCIATED BYTES"));
        Check("and the image stays", left.Contains("/Im1 Do"));
    }

    private static void Layers()
    {
        byte[] pdf = Build("<< /Type /Catalog /Pages 2 0 R /OCProperties << /OCGs [7 0 R] /D << /Order [(" + Secret + ") 7 0 R] >> >> >>", Pages(3),
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 {Widths()} >> /Properties << /L 7 0 R >> >> /Contents 4 0 R >>",
            Stream("", "/OC /L BDC BT /F1 10 Tf 100 600 Td (layered) Tj ET EMC " + Line), "null", "null", $"<< /Type /OCG /Name (Person {Secret}) >>");
        string left = Everything(PdfRedactor.Redact(pdf, plan => plan.Text(Secret)).Pdf);
        Check("a layer's name that holds a marked text is replaced", !left.Contains(Secret));
        Check("and the layer stays", left.Contains("/OCG") && left.Contains("layered"));
    }

    private static void Identifier()
    {
        // Two files that differ only in what is removed give the same bytes: nothing of it is left, not even in the identifier.
        byte[] a = Page(Line + " BT /F1 10 Tf 100 600 Td (stays) Tj ET"), b = Page(Line.Replace("123456-789A", "654321-987B") + " BT /F1 10 Tf 100 600 Td (stays) Tj ET");
        Check("files that differ only in the removed words are the same after it", RedactLine(a).Pdf.AsSpan().SequenceEqual(RedactLine(b).Pdf));
    }
}
