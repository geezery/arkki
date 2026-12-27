using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>SVG files as graphics: what is drawn, what is refused, and that no file can hang or crash it.</summary>
internal static class SvgTests
{
    private static readonly SvgOptions Fonts = new SvgOptions().AddFont("Sans", TestData.Regular, TestData.Bold);

    public static void Run()
    {
        Sizes();
        Shapes();
        Paths();
        Styles();
        Colours();
        Painting();
        Clipping();
        Texts();
        Copies();
        Refused();
        PictureAfterAFadedShape();
        AsBrowsersDraw();
        Damaged();
        Traps();
        Documents();
        Mutated();
        Painted();
    }

    private static string Svg(string content, string attributes = "width=\"100\" height=\"100\"") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" {attributes}>{content}</svg>";

    private static PdfGraphic Graphic(string content, SvgOptions? options = null) => PdfGraphic.FromSvg(Svg(content), options ?? Fonts);

    private static byte[] Document(PdfGraphic g)
    {
        // With a date of its own: two documents made on either side of a second are otherwise not the same bytes.
        var doc = new PdfDocument { Compression = CompressionLevel.NoCompression, Info = { CreationDate = TestData.Date } };
        doc.AddPage(200, 200).Canvas.Graphic(g, 0, 0, g.Width, g.Height);
        return doc.ToArray();
    }

    /// <summary>Everything written for a drawing: its dictionaries, and its streams decoded, with line ends as spaces.</summary>
    private static string Written(string content, SvgOptions? options = null)
    {
        byte[] pdf = Document(Graphic(content, options));
        PdfReader reader = PdfReader.Open(pdf);
        var all = new StringBuilder(Encoding.Latin1.GetString(pdf));
        foreach (int id in Enumerable.Range(1, 200))
            if (reader.Resolve(new PdfRef(id, 0)) is PdfStream s && s.Get("Type") is PdfName { Encoded: "XObject" or "Pattern" }) all.Append(Encoding.Latin1.GetString(reader.Decode(s)));
        return all.Replace("\r", "").Replace('\n', ' ').ToString();
    }

    private static void Has(string name, string content, params string[] expected)
    {
        string written = Written(content);
        foreach (string e in expected) Check($"svg: {name}: {e}", written.Contains(e, StringComparison.Ordinal), written.Length < 6000 ? written : "(long)");
    }

    private static void Sizes()
    {
        static (double, double) Of(string attributes) => PdfGraphic.FromSvg(Svg("", attributes)) is var g ? (g.Width, g.Height) : default;
        Equal("svg: a pixel is 3/4 of a point", (75.0, 37.5), Of("width=\"100\" height=\"50px\""));
        Equal("svg: a size in millimetres", (595.2756, 841.8898), Of("width=\"210mm\" height=\"297mm\""));
        Equal("svg: the size of the view box", (18.0, 9.0), Of("viewBox=\"0 0 24 12\""));
        Equal("svg: a width, and the shape of the view box", (75.0, 37.5), Of("width=\"100\" viewBox=\"0 0 24 12\""));
        Equal("svg: a height, and the shape of the view box", (75.0, 37.5), Of("height=\"50\" viewBox=\"0 0 24 12\""));
        Equal("svg: a size in percent is the view box's", (18.0, 9.0), Of("width=\"100%\" height=\"100%\" viewBox=\"0 0 24 12\""));
        Equal("svg: without any size, as a browser", (225.0, 112.5), Of(""));
        Throws<InvalidDataException>("svg: no size at all", () => Of("width=\"0\" height=\"10\""));
        Throws<InvalidDataException>("svg: a view box of nothing", () => Of("viewBox=\"0 0 0 10\""));
        byte[] text = Encoding.UTF8.GetBytes(Svg("<rect width=\"9\" height=\"9\"/>"));
        using var packed = new MemoryStream();
        using (var z = new GZipStream(packed, CompressionMode.Compress, true)) z.Write(text);
        Check("svg: a compressed file is the same", Document(PdfGraphic.FromSvg(packed.ToArray())).AsSpan().SequenceEqual(Document(PdfGraphic.FromSvg(text))));
        string latin = "<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?>" + Svg("<text y=\"20\">ä</text>");
        Check("svg: a file in Latin-1", PdfReader.Open(Document(PdfGraphic.FromSvg(Encoding.Latin1.GetBytes(latin), Fonts))).ExtractText().Contains('ä'));
        Throws<NotSupportedException>("svg: another coding", () => PdfGraphic.FromSvg(Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"koi8-r\"?><svg/>")));
        Throws<ArgumentNullException>("svg: no text", () => PdfGraphic.FromSvg((string)null!));
        Throws<ArgumentNullException>("svg: no bytes", () => PdfGraphic.FromSvg((byte[])null!));
        Throws<ArgumentException>("svg: a font without a family", () => new SvgOptions().AddFont(" ", TestData.Regular));
    }

    private static void Shapes()
    {
        Has("the page is upside down for it", "", "0.75 0 0 -0.75 0 75 cm");
        Has("a rectangle", "<rect x=\"1\" y=\"2\" width=\"30\" height=\"40\"/>", "0 0 0 rg 1 2 m 31 2 l 31 42 l 1 42 l h f");
        Has("rounded corners", "<rect width=\"30\" height=\"40\" rx=\"50\"/>", "15 0 m 15 0 l 23.284271 0 30");
        Has("a circle", "<circle cx=\"10\" cy=\"10\" r=\"5\"/>", "15 10 m 15 12.761424 12.761424 15 10 15 c");
        Has("a line is stroked only", "<line x2=\"9\" y2=\"9\" stroke=\"red\"/>", "1 0 0 RG 1 w 0 J 0 j 4 M [] 0 d 0 0 m 9 9 l S");
        Has("a polygon", "<polygon points=\"0,0 10-10,5.5.5\" fill-rule=\"evenodd\"/>", "0 0 m 10 -10 l 5.5 0.5 l h f*");
        Has("fill and stroke together", "<rect width=\"9\" height=\"9\" fill=\"blue\" stroke=\"lime\" stroke-width=\"2\" stroke-dasharray=\"3\" stroke-dashoffset=\"-1\"/>", "0 0 1 rg", "0 1 0 RG 2 w", "[3 3] 5 d", "l h B");
        Has("the stroke first", "<rect width=\"9\" height=\"9\" fill=\"blue\" stroke=\"lime\" paint-order=\"stroke\"/>", "l h S 0 0 1 rg", "l h f");
        foreach (string nothing in (string[])["<rect width=\"9\"/>", "<circle r=\"0\"/>", "<g display=\"none\"><rect width=\"9\" height=\"9\"/></g>", "<path d=\"\"/>", "<rect width=\"9\" height=\"9\" visibility=\"hidden\"/>", "<rect width=\"9\" height=\"9\" fill=\"none\"/>", "<rect width=\"9\" height=\"9\" transform=\"scale(0)\"/>"])
            Check($"svg: nothing is drawn by {nothing}", !Written(nothing).Contains(" rg ", StringComparison.Ordinal));
        Has("transformations in order", "<g transform=\"translate(10,20) scale(2)\"><rect transform=\"rotate(90)\" width=\"9\" height=\"9\"/></g>", "2 0 0 2 10 20 cm", "0 1 -1 0 0 0 cm");
        Has("transformations of CSS", "<g style=\"transform: translate(1in, 10px) rotate(.25turn)\"><rect width=\"9\" height=\"9\"/></g>", "0 1 -1 0 96 10 cm");
        Has("units", "<rect x=\"1cm\" y=\"10%\" width=\"1em\" height=\"12pt\" font-size=\"20\"/>", "37.795276 10 m 57.795276 10 l 57.795276 26 l");
    }

    private static void Paths()
    {
        Has("relative and repeated commands", "<path d=\"m1 1 2 0 0 2zM10,10h5v5H10z\"/>", "1 1 m 3 1 l 3 3 l h 10 10 m 15 10 l 15 15 l 10 15 l h f");
        Has("a smooth curve", "<path d=\"M0 0C1 2 3 4 5 5S8 8 9 9\"/>", "1 2 3 4 5 5 c 7 6 8 8 9 9 c");
        Has("a quadratic curve", "<path d=\"M0 0Q3 3 6 0t6 0\"/>", "2 2 4 2 6 0 c 8 -2 10 -2 12 0 c");
        Has("an arc with its flags run together", "<path d=\"M0 0a5 5 0 0110 0\"/>", "m 0 -2.761424 2.238576 -5 5 -5 c 7.761424 -5 10 -2.761424 10 0 c f");
        Has("an arc too small for its ends", "<path d=\"M0 0A1 1 0 0 1 10 0\"/>", "5 -5 c", "10 0 c");
        Has("numbers without spaces", "<path d=\"M.5.5L-1-1e1\"/>", "0.5 0.5 m -1 -10 l");
        foreach (string bad in (string[])["10 10", "L1 1", "M1", "M1 1X", "M0 0a1 1 0 2 0 1 1", "M0 0 L 1 #"])
            Throws<InvalidDataException>($"svg: the path '{bad}'", () => Graphic($"<path d=\"{bad}\"/>"));
    }

    private static void Styles()
    {
        const string rect = "<rect class=\"a b\" id=\"r\" width=\"9\" height=\"9\" fill=\"#111\"/>";
        void Fill(string name, string css, string content, string rg) => Has(name, $"<style>{css}</style>{content}", rg + " rg");
        Fill("a style before an attribute", "rect{fill:red}", rect, "1 0 0");
        Fill("a class before a type", ".a{fill:lime} rect{fill:red}", rect, "0 1 0");
        Fill("an id before a class", "#r{fill:blue} .a.b{fill:red}", rect, "0 0 1");
        Fill("the later of two", ".a{fill:red} .b{fill:lime}", rect, "0 1 0");
        Fill("important before all", "rect{fill:lime !important} #r{fill:red}", rect, "0 1 0");
        Fill("inside another", "g .a{fill:lime}", $"<g><g>{rect}</g></g>", "0 1 0");
        Fill("directly inside another", "svg > .a{fill:lime} g>g>.a{fill:red}", $"<g><g>{rect}</g></g>", "1 0 0");
        Fill("the way up is searched in full", ".p > g .a{fill:lime}", $"<g class=\"p\"><g><g><g>{rect}</g></g></g></g>", "0 1 0");
        Fill("comments and lists", "/* rect{fill:red} */ circle, .a { fill : lime ; }", rect, "0 1 0");
        Fill("states, media and faces do not count", "rect:hover{fill:red} @media print{rect{fill:red}} @font-face{font-family:x;src:url(x.woff)}", rect, "0.0667 0.0667 0.0667");
        Has("the style attribute", "<style>#r{fill:red}</style>" + rect.Replace("/>", " style=\"fill:lime\"/>"), "0 1 0 rg");
        Has("what is inherited", "<g fill=\"lime\"><g>" + rect.Replace(" fill=\"#111\"", "") + "</g></g>", "0 1 0 rg");
        Has("currentColor of the file", "<g color=\"lime\"><rect width=\"9\" height=\"9\" fill=\"currentColor\"/></g>", "0 1 0 rg");
        Check("svg: currentColor of the options", Written("<rect width=\"9\" height=\"9\" fill=\"currentColor\"/>", new SvgOptions { CurrentColor = new Color(0, 0, 1) }).Contains("0 0 1 rg", StringComparison.Ordinal));
        Has("entities of the file", "<rect width=\"9\" height=\"9\" fill=\"&#x72;ed\"/>", "1 0 0 rg");
        Check("svg: a document type with entities", Encoding.Latin1.GetString(Document(PdfGraphic.FromSvg("<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\" [<!ENTITY ns \"http://www.w3.org/2000/svg\">]><svg xmlns=\"&ns;\" width=\"8\" height=\"8\"/>"))).Contains("/BBox [0 0 6 6]", StringComparison.Ordinal));
    }

    private static void Colours()
    {
        foreach (var (css, rg) in ((string, string)[])[("#0f0", "0 1 0"), ("#00ff00", "0 1 0"), ("RGB(0,255,0)", "0 1 0"), ("rgb(0% 100% 0%)", "0 1 0"), ("hsl(120, 100%, 50%)", "0 1 0"), ("hsl(240deg 100% 50%)", "0 0 1"), ("rebeccapurple", "0.4 0.2 0.6"), ("#336699ff", "0.2 0.4 0.6")])
            Has($"the colour {css}", $"<rect width=\"9\" height=\"9\" fill=\"{css}\"/>", rg + " rg");
        foreach (string css in (string[])["#0f08", "rgba(0,255,0,.5333)", "rgb(0 255 0 / 53.33%)", "hsla(120,100%,50%,0.5333)"])
            Has($"the colour {css}", $"<rect width=\"9\" height=\"9\" fill=\"{css}\"/>", "0 1 0 rg", "/ca 0.5333 /CA 1");
        foreach (string css in (string[])["bluish", "#12", "lab(1 2 3)", "rgb(1,2)"])
            Throws<NotSupportedException>($"svg: the colour {css}", () => Graphic($"<rect width=\"9\" height=\"9\" fill=\"{css}\"/>"));
    }

    private static void Painting()
    {
        const string stops = "<stop offset=\"0\" stop-color=\"red\"/><stop offset=\"50%\" stop-color=\"lime\"/><stop offset=\"1\" stop-color=\"blue\"/>";
        Has("a linear gradient over the box", $"<linearGradient id=\"g\">{stops}</linearGradient><rect x=\"10\" width=\"40\" height=\"20\" fill=\"url(#g)\"/>",
            "/ShadingType 2 /Coords [0 0 1 0] /Extend [true true] /ColorSpace /DeviceRGB", "/Bounds [0.5]", "/C0 [1 0 0] /C1 [0 1 0]", "/Matrix [30 0 0 -15 7.5 75]", "/Pattern cs");
        Has("a gradient that continues another", $"<linearGradient id=\"a\" x2=\"0\" y2=\"1\">{stops}</linearGradient><linearGradient id=\"g\" xlink:href=\"#a\" gradientUnits=\"userSpaceOnUse\" y1=\"5\" /><rect width=\"40\" height=\"20\" fill=\"url(#g)\"/>", "/Coords [0 5 0 1]");
        Has("a radial gradient", $"<radialGradient id=\"g\" fx=\"0.25\">{stops}</radialGradient><rect width=\"40\" height=\"20\" stroke=\"url(#g)\"/>", "/ShadingType 3 /Coords [0.25 0.5 0 0.5 0.5 0.5]", "/Pattern CS");
        Has("a gradient that fades", "<linearGradient id=\"g\"><stop/><stop offset=\"1\" stop-opacity=\"0\"/></linearGradient><rect width=\"40\" height=\"20\" fill=\"url(#g)\"/>", "/S /Luminosity", "/ColorSpace /DeviceGray");
        Has("a gradient that repeats", "<linearGradient id=\"g\" x2=\".25\" spreadMethod=\"repeat\"><stop stop-color=\"red\"/><stop offset=\"1\"/></linearGradient><rect width=\"40\" height=\"20\" fill=\"url(#g)\"/>", "/Bounds [0.25 0.5 0.75]", "/Coords [0 0 1 0]");
        Has("a gradient of one colour", "<linearGradient id=\"g\"><stop stop-color=\"lime\"/></linearGradient><rect width=\"40\" height=\"20\" fill=\"url(#g)\"/>", "0 1 0 rg");
        Has("a paint that is not there has a second", "<rect width=\"40\" height=\"20\" fill=\"url(#none) lime\"/>", "0 1 0 rg");
        Check("svg: a paint that is not there draws nothing", !Written("<rect width=\"40\" height=\"20\" fill=\"url(#none)\"/>").Contains(" rg ", StringComparison.Ordinal));
        Has("a pattern", "<pattern id=\"p\" width=\"10\" height=\"5\" patternUnits=\"userSpaceOnUse\"><rect width=\"3\" height=\"3\" fill=\"lime\"/></pattern><rect width=\"40\" height=\"20\" fill=\"url(#p)\"/>", "/PatternType 1", "/XStep 10 /YStep 5", "0 1 0 rg");
        Has("the opacity of one shape", "<rect width=\"9\" height=\"9\" opacity=\".5\" fill-opacity=\".5\"/>", "/ca 0.25");
        Has("the opacity of a group", "<g opacity=\".5\"><rect width=\"9\" height=\"9\"/><rect width=\"5\" height=\"5\"/></g>", "/Group << /S /Transparency >>", "/ca 0.5 /CA 0.5");
        Check("svg: nothing transparent, no group", !Written("<g opacity=\"1\"><rect width=\"9\" height=\"9\"/></g>").Contains("/Group", StringComparison.Ordinal));
    }

    private static void Clipping()
    {
        const string rect = "<rect width=\"40\" height=\"20\" clip-path=\"url(#c)\"/>";
        Has("one shape clips as it is", "<clipPath id=\"c\"><circle r=\"5\" clip-rule=\"evenodd\"/></clipPath>" + rect, "h W* n");
        Has("a clip in parts of the box", "<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\".5\" height=\"1\"/></clipPath>" + rect, "0 0 m 20 0 l 20 20 l 0 20 l h W n");
        Has("several shapes clip together", "<clipPath id=\"c\"><circle r=\"5\"/><rect width=\"9\" height=\"9\"/></clipPath>" + rect, "/SMask << /Type /Mask /S /Alpha /G ");
        Has("a clip of nothing hides", "<clipPath id=\"c\"/>" + rect, "0 0 m 0 0 l 0 0 l 0 0 l h W n");
        Has("a mask", "<mask id=\"c\"><circle r=\"5\" fill=\"white\"/></mask>" + rect.Replace("clip-path", "mask"), "/S /Luminosity", "/S /Transparency /CS /DeviceRGB");
        Has("a view inside", "<svg x=\"5\" y=\"6\" width=\"20\" height=\"10\" viewBox=\"0 0 10 10\"><rect width=\"9\" height=\"9\"/></svg>", "1 0 0 1 5 6 cm", "W n", "1 0 0 1 5 0 cm");
    }

    private static void Texts()
    {
        PdfReader Read(string content) => PdfReader.Open(Document(Graphic(content)));
        Check("svg: text can be read", Read("<text x=\"10\" y=\"20\" font-size=\"16\">Hei <tspan font-weight=\"bold\">maailma</tspan> äö</text>").ExtractText().Contains("Hei maailma äö", StringComparison.Ordinal));
        PdfTextRun One(string attributes, string text = "Hamburg") => Read($"<text {attributes}>{text}</text>").ExtractTextRuns(0)[0];
        double wide = TestData.Regular.UnitsPerEm > 0 ? One("x=\"50\" y=\"20\"").Width : 0;
        void Near(string name, double expected, double actual) => Check($"svg: {name}", Math.Abs(expected - actual) < 0.05, $"{expected} against {actual}");
        Near("text starts at its x", 37.5, One("x=\"50\" y=\"20\"").X);
        Near("text in the middle", 37.5 - wide / 2, One("x=\"50\" y=\"20\" text-anchor=\"middle\"").X);
        Near("text at the end", 37.5 - wide, One("x=\"50\" y=\"20\" text-anchor=\"end\"").X);
        Near("letters apart", wide + 6 * 1.5, One("x=\"50\" y=\"20\" letter-spacing=\"2\"").Width);
        Near("a length to fill", 60, One("x=\"5\" y=\"20\" textLength=\"80\"").Width);
        Near("spaces run together", One("x=\"5\"", "a b").Width, One("x=\"5\"", "\n  a \n b  ").Width);
        Check("svg: spaces kept", One("x=\"5\" style=\"white-space:pre\"", "a     b").Width > One("x=\"5\"", "a b").Width + 5);
        Equal("svg: a place for each letter", 3, Read("<text x=\"5 40 80\" y=\"20\">abc</text>").ExtractTextRuns(0).Count);
        Has("outlined text", "<text y=\"20\" fill=\"none\" stroke=\"red\">a</text>", "1 Tr", "1 0 0 RG");
        Has("a line under text", "<text y=\"20\" text-decoration=\"underline\" fill=\"lime\">a</text>", "l h f", "0 1 0 rg");
        Throws<ArgumentException>("svg: text without a font", () => PdfGraphic.FromSvg(Svg("<text>a</text>")));
        Throws<ArgumentException>("svg: a character no font has", () => Graphic("<text>漢</text>"));
        Throws<NotSupportedException>("svg: text from right to left", () => Graphic("<text>שלום</text>"));
        var two = new SvgOptions().AddFont("First", TestData.Regular).AddFont("Second", TestData.Bold);
        Check("svg: the family asked for", Written("<text y=\"20\" font-family=\"'None', SECOND\">a</text>", two).Contains("Bold", StringComparison.Ordinal));
        Check("svg: another family is the first given", !Written("<text y=\"20\" font-family=\"None\">a</text>", two).Contains("Bold", StringComparison.Ordinal));
        Check("svg: the short form of a font", Written("<text y=\"20\" style=\"font: italic 700 20px/1.2 Sans, serif\">a</text>").Contains("20 Tf", StringComparison.Ordinal));
    }

    private static void Copies()
    {
        Has("a copy", "<defs><rect id=\"r\" width=\"9\" height=\"9\"/></defs><use href=\"#r\" x=\"3\" y=\"4\" fill=\"lime\"/>", "1 0 0 1 3 4 cm", "0 1 0 rg");
        Has("a symbol in its box", "<symbol id=\"s\" viewBox=\"0 0 10 10\"><rect width=\"9\" height=\"9\"/></symbol><use xlink:href=\"#s\" width=\"20\" height=\"20\"/>", "2 0 0 2 0 0 cm");
        Has("a marker at each corner", "<marker id=\"m\" orient=\"auto\"><rect width=\"1\" height=\"1\" fill=\"lime\"/></marker><path d=\"M0 0H10V10\" marker-start=\"url(#m)\" marker-end=\"url(#m)\" stroke=\"red\"/>", "0 1 -1 0 10 10 cm", "0 1 0 rg");
        string png = Convert.ToBase64String(File.ReadAllBytes(TestData.LogoPath));
        Has("a picture inside the file", $"<image href=\"data:image/png;base64,{png}\" width=\"50\" height=\"50\"/>", "/Subtype /Image", "/Xx1 Do");
        Has("the first of a switch", "<switch><foreignObject/><g><rect width=\"9\" height=\"9\" fill=\"lime\"/></g><rect width=\"8\" height=\"8\" fill=\"red\"/></switch>", "0 1 0 rg");
        Has("notes of drawing programs", "<metadata><x xmlns=\"urn:x\"/></metadata><y xmlns=\"urn:y\" width=\"1\"/><title>t</title><rect width=\"9\" height=\"9\" fill=\"lime\"/>", "0 1 0 rg");
    }

    private static void Refused()
    {
        const string rect = "<rect width=\"9\" height=\"9\"";
        foreach (var (what, content) in ((string, string)[])[
            ("a script", "<script>1</script>"), ("an animation", rect + "><animate/></rect>"), ("an animation", "<style>@keyframes x{from{x:1}}</style>"), ("a filter", $"<filter id=\"f\"/>{rect} filter=\"url(#f)\"/>"),
            ("a filter", rect + " style=\"filter:blur(2px)\"/>"), ("the blend mode", rect + " style=\"mix-blend-mode:multiply\"/>"), ("foreignObject", "<foreignObject/>"), ("<textPath>", "<text><textPath>a</textPath></text>"),
            ("a link to another file", "<image href=\"photo.png\"/>"), ("a link to another file", "<use href=\"other.svg#a\"/>"), ("a link to another file", rect + " fill=\"url(other.svg#a)\"/>"), ("@import", "<style>@import url(x.css);</style>"),
            ("the element <blob>", "<blob/>"), ("a computed length", rect + " x=\"calc(1px + 2px)\"/>"), ("the writing mode", "<text writing-mode=\"tb\">a</text>"), ("a picture that is not PNG or JPEG", "<image href=\"data:image/svg+xml;base64,AAAA\"/>"), ("a script", "<g onload=\"x()\"/>")])
        {
            string message = "";
            try { Graphic("\n" + content); } catch (NotSupportedException e) { message = e.Message; }
            Check($"svg: refused with its place: {what}", message.Contains(what, StringComparison.Ordinal) && message.Contains("line 2", StringComparison.Ordinal), message);
        }
    }

    /// <summary>The colour of a point of a drawing of 100 by 100, drawn as a page: what a viewer would show there.</summary>
    private static string Seen(string content, int x, int y)
    {
        var doc = new PdfDocument();
        doc.AddPage(100, 100).Canvas.Graphic(Graphic(content), 0, 0, 100, 100);
        ReadOnlySpan<byte> pixels = Arkki.Pdf.Reading.PdfReader.Open(doc.ToArray()).RenderPage(0, new Arkki.Pdf.Reading.PdfRenderOptions { Dpi = 72 }).Pixels.Span;
        return Convert.ToHexString(pixels.Slice((y * 100 + x) * 4, 3));
    }

    /// <summary>Patterns, clip rules and gradients as browsers draw them, each looked at in the picture of the page.</summary>
    private static void AsBrowsersDraw()
    {
        // What a pattern holds is placed from the corner of its tile, wherever the tile starts.
        string moved = "<pattern id=\"p\" x=\"5\" y=\"5\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"5\" height=\"5\"/></pattern><rect width=\"60\" height=\"60\" fill=\"url(#p)\"/>";
        Equal("svg: a pattern whose tile starts off the corner", ("000000", "FFFFFF", "000000", "FFFFFF"), (Seen(moved, 7, 7), Seen(moved, 12, 12), Seen(moved, 17, 27), Seen(moved, 2, 2)));
        string inBox = "<pattern id=\"p\" width=\".25\" height=\".25\"><circle cx=\"5\" cy=\"5\" r=\"4\"/></pattern><rect x=\"20\" y=\"20\" width=\"40\" height=\"40\" fill=\"url(#p)\"/>";
        Equal("svg: a pattern by the box of a shape that is not at the corner", ("000000", "000000", "FFFFFF"), (Seen(inBox, 25, 25), Seen(inBox, 35, 45), Seen(inBox, 30, 30)));
        string parts = "<pattern id=\"p\" width=\".5\" height=\".5\" patternContentUnits=\"objectBoundingBox\"><rect width=\".25\" height=\".25\"/></pattern><rect x=\"20\" y=\"20\" width=\"40\" height=\"40\" fill=\"url(#p)\"/>";
        Equal("svg: a pattern whose content is in parts of the box", ("000000", "FFFFFF", "000000"), (Seen(parts, 25, 25), Seen(parts, 35, 35), Seen(parts, 45, 45)));

        // The rule of a clip path of several shapes is the clip path's, not that of what it clips or of how the shape is filled.
        const string Frame = "<path d=\"M0 0h100v100H0zM25 25h50v50H25z\"/><rect width=\"1\" height=\"1\"/>";
        string ring = $"<clipPath id=\"c\" clip-rule=\"evenodd\">{Frame}</clipPath><rect width=\"100\" height=\"100\" fill=\"red\" clip-path=\"url(#c)\"/>";
        Equal("svg: a clip path of several shapes with a rule of its own", ("FF0000", "FFFFFF"), (Seen(ring, 10, 10), Seen(ring, 50, 50)));
        string whole = $"<clipPath id=\"c\">{Frame.Replace("<path ", "<path fill-rule=\"evenodd\" ")}</clipPath><g clip-rule=\"evenodd\"><rect width=\"100\" height=\"100\" fill=\"red\" clip-path=\"url(#c)\"/></g>";
        Equal("svg: neither the fill rule of the shape nor the rule around what is clipped counts", "FF0000", Seen(whole, 50, 50));
        string one = "<clipPath id=\"c\"><path d=\"M0 0h100v100H0zM25 25h50v50H25z\"/></clipPath><g clip-rule=\"evenodd\"><rect width=\"100\" height=\"100\" fill=\"red\" clip-path=\"url(#c)\"/></g>";
        Equal("svg: the same for a clip path of one shape", "FF0000", Seen(one, 50, 50));

        // Style rules that would be left out without a word are refused; those that can never count on paper are passed over.
        const string Box = "<rect width=\"100\" height=\"100\"/>";
        Equal("svg: rules for every screen count", ("FF0000", "FF0000"), (Seen("<style>@media screen{rect{fill:red}}</style>" + Box, 50, 50), Seen("<style>@media all{rect{fill:red}}</style>" + Box, 50, 50)));
        Equal("svg: rules for paper, and for a pointer over the shape, do not", ("000000", "000000"), (Seen("<style>@media print{rect{fill:red}}</style>" + Box, 50, 50), Seen("<style>rect:hover{fill:red}</style>" + Box, 50, 50)));
        foreach (string sheet in (string[])["@media (min-width: 600px){rect{fill:red}}", "@supports (display:grid){rect{fill:red}}", "rect:first-child{fill:red}", "rect[width]{fill:red}", "g + rect{fill:red}", "rect:not(.a){fill:red}"])
            Throws<NotSupportedException>($"svg: refused, not left out: {sheet}", () => Graphic($"<style>{sheet}</style>{Box}"));
        Throws<NotSupportedException>("svg: a style sheet in another file", () => PdfGraphic.FromSvg("<?xml-stylesheet href=\"x.css\" type=\"text/css\"?>" + Svg(Box)));

        // A gradient that repeats holds its last colour to the end of each round, and starts the next with its first.
        string rounds = "<linearGradient id=\"g\" x2=\".25\" spreadMethod=\"repeat\"><stop offset=\".25\" stop-color=\"red\"/><stop offset=\".75\" stop-color=\"blue\"/></linearGradient><rect width=\"100\" height=\"20\" fill=\"url(#g)\"/>";
        Equal("svg: a repeating gradient between its rounds", ("0000FF", "FF0000", "FF0000"), (Seen(rounds, 23, 10), Seen(rounds, 27, 10), Seen(rounds, 3, 10)));
        ColoursAsBrowsers();
        NotInSilence();
    }

    private static void ColoursAsBrowsers()
    {
        // currentColor is the colour of the element that is painted, not of the one where the word was written.
        const string Box = "<rect width=\"100\" height=\"100\"";
        Equal("svg: currentColor from around, with the colour of the shape", ("FF0000", "FF0000"),
            (Seen($"<g fill=\"currentColor\" color=\"blue\">{Box} color=\"red\"/></g>", 50, 50), Seen($"<g stroke=\"currentColor\" stroke-width=\"40\" fill=\"none\" color=\"blue\">{Box} color=\"red\"/></g>", 5, 50)));
        Equal("svg: and where it is written, as before", "0000FF", Seen($"<g color=\"red\">{Box} color=\"blue\" fill=\"currentColor\"/></g>", 50, 50));
        string stops = $"<linearGradient id=\"g\" color=\"red\"><stop offset=\"0\" stop-color=\"currentColor\"/><stop offset=\"1\" stop-color=\"currentColor\"/></linearGradient>{Box} fill=\"url(#g)\"/>";
        Equal("svg: currentColor of a stop is the gradient's colour", "FF0000", Seen(stops, 50, 50));

        // A mask lets through by the lightness of its colours, which SVG counts with weights of its own: red is 21 % light.
        string mask = $"<mask id=\"m\">{Box} fill=\"red\"/></mask>{Box} mask=\"url(#m)\"/>";
        int seen = Convert.ToInt32(Seen(mask, 50, 50)[..2], 16);
        Check("svg: a mask of a colour, by the weights of SVG", Math.Abs(seen - 201) <= 2, $"{seen}");
        string faded = $"<linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"red\"/><stop offset=\"1\" stop-color=\"red\"/></linearGradient><mask id=\"m\">{Box} fill=\"url(#g)\"/></mask>{Box} mask=\"url(#m)\"/>";
        seen = Convert.ToInt32(Seen(faded, 50, 50)[..2], 16);
        Check("svg: the same for a gradient in a mask", Math.Abs(seen - 201) <= 2, $"{seen}");

        // Two stops at the end: the last one is the colour after the gradient; two at the start: the first one before it.
        string after = "<linearGradient id=\"g\" x2=\".5\"><stop offset=\"0\" stop-color=\"red\"/><stop offset=\"1\" stop-color=\"blue\"/><stop offset=\"1\" stop-color=\"lime\"/></linearGradient><rect width=\"100\" height=\"20\" fill=\"url(#g)\"/>";
        Equal("svg: two stops at the end of a gradient", "00FF00", Seen(after, 75, 10));
        string before = "<linearGradient id=\"g\" x1=\".5\"><stop offset=\"0\" stop-color=\"red\"/><stop offset=\"0\" stop-color=\"blue\"/><stop offset=\"1\" stop-color=\"blue\"/></linearGradient><rect width=\"100\" height=\"20\" fill=\"url(#g)\"/>";
        Equal("svg: two stops at its start", ("FF0000", "0000FF"), (Seen(before, 25, 10), Seen(before, 75, 10)));

        // The colour behind the whole drawing, as drawing programs write it on the root element.
        var doc = new PdfDocument();
        doc.AddPage(100, 100).Canvas.Graphic(PdfGraphic.FromSvg(Svg("<rect width=\"10\" height=\"10\"/>", "width=\"100\" height=\"100\" style=\"background-color: rgb(255, 0, 0)\"")), 0, 0, 100, 100);
        Equal("svg: the background of the root element", "FF0000", Convert.ToHexString(Arkki.Pdf.Reading.PdfReader.Open(doc.ToArray()).RenderPage(0, new Arkki.Pdf.Reading.PdfRenderOptions { Dpi = 72 }).Pixels.Span.Slice((50 * 100 + 50) * 4, 3)));
    }

    private static void NotInSilence()
    {
        const string Line = "<path d=\"M0 50h100\" stroke=\"black\" stroke-width=\"10\"";
        foreach (var (what, content) in ((string, string)[])[
            ("dashes by a length the file gives", Line + " pathLength=\"10\" stroke-dasharray=\"1\"/>"), ("small capitals", "<text y=\"20\" font-variant=\"small-caps\">a</text>"),
            ("words with their first letters made capitals", "<text y=\"20\" style=\"text-transform:capitalize\">a</text>"), ("a line over text", "<text y=\"20\" text-decoration=\"overline\">a</text>"),
            ("text from right to left", "<text y=\"20\" direction=\"rtl\">a</text>"), ("an opacity taken from around", "<g opacity=\".5\"><rect width=\"9\" height=\"9\" opacity=\"inherit\"/></g>"),
            ("a picture as the background", "<g/>|background: url(x.png)")])
        {
            string[] parts = content.Split('|');
            Throws<NotSupportedException>($"svg: refused, not left out: {what}", () => PdfGraphic.FromSvg(Svg(parts[0], "width=\"100\" height=\"100\"" + (parts.Length > 1 ? $" style=\"{parts[1]}\"" : "")), Fonts));
        }
        // A length the file gives changes nothing in a line without dashes, and capitals are made of the letters.
        Check("svg: a path length without dashes is drawn", Seen(Line + " pathLength=\"10\"/>", 50, 50) == "000000");
        string shout = PdfReader.Open(Document(Graphic("<text y=\"20\" style=\"text-transform:uppercase\">Äiti</text><text y=\"40\" style=\"text-transform:lowercase\">ÄITI</text>"))).ExtractText();
        Check("svg: text made capitals and small letters", shout.Contains("ÄITI") && shout.Contains("äiti"), shout);

        // Many raised parts in one text: each is back on the line after it, and the work does not grow with their square.
        var raised = new System.Text.StringBuilder("<text y=\"20\">");
        for (int i = 0; i < 3000; i++) raised.Append("<tspan baseline-shift=\"super\">a</tspan>");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Graphic(raised + "</text>");
        Check("svg: three thousand raised parts take no time", watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms");
    }

    /// <summary>A picture after a shape that is partly seen through: the picture itself is not.</summary>
    private static void PictureAfterAFadedShape()
    {
        string red = Convert.ToBase64String(Arkki.Pdf.Rendering.PngWriter.Write([255, 0, 0, 255], 1, 1, 72));
        PdfGraphic graphic = PdfGraphic.FromSvg(Svg($"<rect width=\"50\" height=\"100\" fill=\"#00f\" fill-opacity=\".3\"/><image href=\"data:image/png;base64,{red}\" x=\"50\" width=\"50\" height=\"100\" preserveAspectRatio=\"none\"/>"));
        var doc = new PdfDocument();
        doc.AddPage(100, 100).Canvas.Graphic(graphic, 0, 0, 100, 100);
        ReadOnlySpan<byte> pixels = Arkki.Pdf.Reading.PdfReader.Open(doc.ToArray()).RenderPage(0, new Arkki.Pdf.Reading.PdfRenderOptions { Dpi = 72 }).Pixels.Span;
        int at = (50 * 100 + 75) * 4;
        Check("svg: a picture after a faded shape is not faded", pixels[at] == 255 && pixels[at + 1] == 0 && pixels[at + 2] == 0, $"{pixels[at]} {pixels[at + 1]} {pixels[at + 2]}");
    }

    private static void Damaged()
    {
        foreach (string text in (string[])["", "plain text", "<svg", "<html/>", "<svg xmlns=\"http://www.w3.org/2000/svg\"><g></svg>", "<svg xmlns=\"urn:other\"/>", Svg("<rect width=\"wide\"/>"), Svg("<g transform=\"rotate(\"/>"), Svg("<polygon points=\"1 a\"/>"),
            Svg("", "viewBox=\"0 0 1\""), Svg("<image href=\"data:image/png;base64,!!\" width=\"1\" height=\"1\"/>")])
            Throws<InvalidDataException>($"svg: damaged: {(text.Length > 60 ? text[^60..] : text)}", () => PdfGraphic.FromSvg(text));
        Throws<InvalidDataException>("svg: a damaged compressed file", () => PdfGraphic.FromSvg([0x1F, 0x8B, 8, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 9, 9, 9]));
    }

    /// <summary>Small files that ask for endless work, or for a file or an address outside.</summary>
    private static void Traps()
    {
        void Ends(string name, string text)
        {
            var clock = Stopwatch.StartNew();
            Throws<InvalidDataException>($"svg: {name}", () => PdfGraphic.FromSvg(text, Fonts));
            Check($"svg: {name}, soon", clock.Elapsed < TimeSpan.FromSeconds(30), clock.Elapsed.ToString());
        }
        Ends("what draws itself", Svg("<g id=\"a\"><use href=\"#a\"/></g>"));
        Ends("two that draw one another", Svg("<g id=\"a\"><use href=\"#b\"/></g><g id=\"b\"><use href=\"#a\"/></g>"));
        Ends("a pattern painted with itself", Svg("<pattern id=\"p\" width=\"1\" height=\"1\"><rect width=\"9\" height=\"9\" fill=\"url(#p)\"/></pattern><rect width=\"9\" height=\"9\" fill=\"url(#p)\"/>"));
        Ends("a mask masked by itself", Svg("<mask id=\"m\"><rect width=\"9\" height=\"9\" fill=\"#fff\" mask=\"url(#m)\"/></mask><rect width=\"9\" height=\"9\" mask=\"url(#m)\"/>"));
        Ends("a clip clipped by itself", Svg("<clipPath id=\"m\" clip-path=\"url(#m)\"><rect width=\"9\" height=\"9\"/></clipPath><rect width=\"9\" height=\"9\" clip-path=\"url(#m)\"/>"));
        Ends("copies of copies", Svg("<rect id=\"a0\" width=\"9\" height=\"9\"/>" + string.Concat(Enumerable.Range(1, 40).Select(i => $"<g id=\"a{i}\"><use href=\"#a{i - 1}\"/><use href=\"#a{i - 1}\"/></g>")) + "<use href=\"#a40\"/>"));
        Ends("boxes of copies of copies", Svg("<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"1\" height=\"1\"/></clipPath><defs><rect id=\"a0\" width=\"9\" height=\"9\"/>" + string.Concat(Enumerable.Range(1, 40).Select(i => $"<g id=\"a{i}\"><use href=\"#a{i - 1}\"/><use href=\"#a{i - 1}\"/></g>")) + "</defs><use href=\"#a40\" clip-path=\"url(#c)\"/>"));
        Ends("elements nested too deep", "<svg xmlns=\"http://www.w3.org/2000/svg\">" + string.Concat(Enumerable.Repeat("<g>", 5000)) + string.Concat(Enumerable.Repeat("</g>", 5000)) + "</svg>");
        Ends("entities of entities", "<!DOCTYPE svg [<!ENTITY a0 \"aaaaaaaaaa\">" + string.Concat(Enumerable.Range(1, 12).Select(i => $"<!ENTITY a{i} \"{string.Concat(Enumerable.Repeat($"&a{i - 1};", 10))}\">")) + "]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&a12;</text></svg>");
        Ends("an entity of another file", "<!DOCTYPE svg [<!ENTITY f SYSTEM \"file:///C:/Windows/win.ini\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"9\" height=\"9\"><desc id=\"&f;\"/></svg>");
        Ends("clip paths that clip one another, by the thousand", Svg("<rect width=\"9\" height=\"9\" clip-path=\"url(#c0)\"/>" + string.Concat(Enumerable.Range(0, 20_000).Select(i => $"<clipPath id=\"c{i}\" clip-path=\"url(#c{i + 1})\"/>"))));
        Throws<NotSupportedException>("svg: a paint of references without end", () => PdfGraphic.FromSvg(Svg("", $"fill=\"{string.Concat(Enumerable.Repeat("url(#a)", 100_000))}\"")));
        Ends("a rule of thousands of declarations for every element", Svg("<style>g{" + string.Concat(Enumerable.Range(0, 5000).Select(i => $"a{i}:x;")) + "}</style>" + string.Concat(Enumerable.Repeat("<g/>", 20_000))));
        // Read once and not for every element under them, classes by the hundred thousand cost little; so do rules without a semicolon between them.
        var sheet = Stopwatch.StartNew();
        PdfGraphic.FromSvg(Svg($"<g class=\"{string.Concat(Enumerable.Repeat("a ", 500_000))}\">" + string.Concat(Enumerable.Repeat("<g><g><g/></g></g>", 30_000)) + "</g><style>x{fill:red}</style>"));
        PdfGraphic.FromSvg(Svg("<style>" + string.Concat(Enumerable.Repeat("a{}", 400_000)) + "</style>"));
        Check("svg: long classes and long sheets are read soon", sheet.Elapsed < TimeSpan.FromSeconds(20), sheet.Elapsed.ToString());
        Ends("a gradient of thousands of stops for every shape", Svg("<linearGradient id=\"g\">" + string.Concat(Enumerable.Range(0, 20_000).Select(i => $"<stop offset=\"{i / 20000.0:0.#####}\"/>")) + "</linearGradient>" + string.Concat(Enumerable.Repeat("<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", 5000))));
        Ends("dashes by the thousand for every line", Svg("<g stroke=\"#000\" stroke-dasharray=\"" + string.Concat(Enumerable.Repeat("1 ", 50_000)) + "\">" + string.Concat(Enumerable.Repeat("<path d=\"M0 0h1\"/>", 2000)) + "</g>"));
        Ends("a shape of a million corners, copied", Svg("<polygon id=\"p\" fill=\"none\" points=\"" + string.Concat(Enumerable.Repeat("1 2 ", 500_000)) + "\"/>" + string.Concat(Enumerable.Repeat("<use href=\"#p\"/>", 200))));
        // A PNG of 60 000 by 60 000 pixels by its header, and nothing after it.
        byte[] claim = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0xEA, 0x60, 0, 0, 0xEA, 0x60, 8, 2, 0, 0, 0, 0, 0, 0, 0];
        Ends("a picture that says it is huge", Svg($"<image href=\"data:image/png;base64,{Convert.ToBase64String(claim)}\" width=\"9\" height=\"9\"/>"));
        Ends("more rules than work", Svg("<style>" + string.Concat(Enumerable.Repeat("g g g x{fill:red}", 20_000)) + "</style>" + string.Concat(Enumerable.Repeat("<g/>", 5000))));
        // An entity in the text of an element is passed over by the reader, which never opens the file.
        Equal("svg: an entity of another file in a text is not read", 6.75, PdfGraphic.FromSvg("<!DOCTYPE svg [<!ENTITY f SYSTEM \"file:///C:/Windows/win.ini\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"9\" height=\"9\"><desc>&f;</desc></svg>").Width);
    }

    private static void Documents()
    {
        PdfGraphic g = Graphic("<linearGradient id=\"g\"><stop/><stop offset=\"1\" stop-opacity=\"0\"/></linearGradient><rect width=\"90\" height=\"50\" fill=\"url(#g)\"/><text x=\"5\" y=\"80\">Text</text>");
        var one = new PdfDocument();
        for (int i = 0; i < 3; i++) one.AddPage().Canvas.Graphic(g, 0, 0, 100, 100);
        one.AddPage().Canvas.Graphic(g, 0, 0, 50, 50);
        Check("svg: the same bytes each time", Document(g).AsSpan().SequenceEqual(Document(g)));
        External.QpdfClean("svg", one.ToArray());

        byte[] Archive(PdfAProfile profile, PdfGraphic graphic)
        {
            var doc = new PdfDocument { PdfA = profile, PdfUA1 = true, Language = "en", Info = { Title = "Drawing" } };
            var font = doc.AddFont(TestData.Regular);
            new FlowDocument { Content = new Column(new TextBlock("Drawing", new TextStyle(new FontFamily(font, font), 12)) { HeadingLevel = 1 }, new ImageBox(graphic, 100, 100) { Alt = "A drawing" }) }.RenderTo(doc);
            return doc.ToArray();
        }
        byte[] pdf = Archive(PdfAProfile.A2a, g);
        Check("svg: in PDF/A and PDF/UA", pdf.Length > 0 && Encoding.Latin1.GetString(pdf).Contains("/S /Transparency", StringComparison.Ordinal));
        External.QpdfClean("svg, archived", pdf);
        Throws<InvalidOperationException>("svg: a page of another file is still refused in PDF/A", () => Archive(PdfAProfile.A2a, PdfGraphic.Load(Document(g))));
        Check("svg: a drawing drawn again from its PDF", PdfReader.Open(Document(PdfGraphic.Load(Document(g)))).ExtractText().Contains("Text", StringComparison.Ordinal));
    }

    /// <summary>A file changed at random is drawn or refused; nothing else comes of it.</summary>
    private static void Mutated()
    {
        string whole = Svg("<style>.a{fill:red;stroke:blue} g > .b{opacity:.5}</style><defs><linearGradient id=\"g\" spreadMethod=\"reflect\"><stop offset=\"0\" stop-color=\"red\"/><stop offset=\"1\" stop-opacity=\"0\"/></linearGradient><radialGradient id=\"r\" href=\"#g\" fx=\"0\"/><pattern id=\"p\" width=\"5\" height=\"5\" patternUnits=\"userSpaceOnUse\"><circle r=\"2\"/></pattern>" +
            "<clipPath id=\"c\"><circle r=\"20\"/><rect width=\"9\" height=\"9\"/></clipPath><mask id=\"m\"><rect width=\"50\" height=\"50\" fill=\"#fff\"/></mask><marker id=\"k\" orient=\"auto\" viewBox=\"0 0 9 9\"><path d=\"M0 0L9 9\"/></marker></defs>" +
            "<g transform=\"translate(1 2) rotate(30,4,5)\"><path class=\"b\" d=\"M1 1C2 2 3 3 4 4S5 5 6 6Q7 7 8 8T9 9A5 5 0 0 1 20 20Z\" fill=\"url(#g)\" marker-mid=\"url(#k)\" stroke-dasharray=\"3 2\"/></g><rect class=\"a\" width=\"50\" height=\"50\" clip-path=\"url(#c)\" mask=\"url(#m)\"/><use href=\"#p\" x=\"5\"/><ellipse cx=\"50\" cy=\"50\" rx=\"9\" ry=\"5\" fill=\"url(#p)\" stroke=\"url(#r)\"/><text x=\"5 9\" dy=\"1em\" text-anchor=\"middle\" font=\"bold 9px Sans\">ab <tspan baseline-shift=\"super\">c</tspan></text>");
        var random = new Random(20261227);
        string alphabet = "0123456789.-eE,%#\"<>/= ()abcghmprstuxyzMLCZ;:{}&";
        string? wrong = null;
        int drawn = 0;
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 4000 && wrong is null; i++)
        {
            var s = new StringBuilder(whole);
            for (int n = random.Next(1, 4); n > 0; n--)
            {
                int at = random.Next(s.Length);
                switch (random.Next(4))
                {
                    case 0: s.Remove(at, Math.Min(random.Next(1, 12), s.Length - at)); break;
                    case 1: s.Insert(at, alphabet[random.Next(alphabet.Length)]); break;
                    case 2: s.Insert(at, whole.Substring(random.Next(whole.Length - 20), random.Next(20))); break;
                    default: s[at] = alphabet[random.Next(alphabet.Length)]; break;
                }
            }
            string text = s.ToString();
            try { Document(PdfGraphic.FromSvg(text, Fonts)); drawn++; }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or ArgumentException { InnerException: null } && e is not ArgumentOutOfRangeException and not ArgumentNullException) { }
            catch (Exception e) { wrong = $"{e} from {text}"; }
        }
        Check("svg: changed at random, drawn or refused", wrong is null, wrong);
        Check("svg: changed at random, many are still drawn", drawn > 300, $"{drawn}");
        Check("svg: changed at random, in time", clock.Elapsed < TimeSpan.FromSeconds(90), clock.Elapsed.ToString());
    }

    /// <summary>The colours at a few points, as poppler paints them.</summary>
    private static void Painted()
    {
        PdfGraphic g = PdfGraphic.FromSvg(Svg("<linearGradient id=\"g\"><stop stop-color=\"red\"/><stop offset=\"1\" stop-color=\"blue\"/></linearGradient><clipPath id=\"c\"><circle cx=\"150\" cy=\"50\" r=\"40\"/><rect x=\"110\" y=\"100\" width=\"80\" height=\"20\"/></clipPath>" +
            "<rect width=\"100\" height=\"100\" fill=\"url(#g)\"/><rect x=\"100\" width=\"100\" height=\"150\" fill=\"lime\" clip-path=\"url(#c)\"/><g opacity=\".5\"><rect y=\"150\" width=\"80\" height=\"50\" fill=\"red\"/><rect y=\"150\" x=\"40\" width=\"80\" height=\"50\" fill=\"blue\"/></g>", "width=\"200\" height=\"200\""));
        var doc = new PdfDocument();
        PdfCanvas c = doc.AddPage(200, 200).Canvas;
        c.SetFillColor(new Color(1, 0, 0)); // what the page has set does not show in the drawing
        c.Graphic(g, 0, 0, 200, 200);
        if (External.Render(doc.ToArray()) is not { } image) return;
        void At(int x, int y, int red, int green, int blue)
        {
            var p = image.Rgb.AsSpan((y * image.Width + x) * 3, 3);
            Check($"svg: painted at {x},{y}", Math.Abs(p[0] - red) < 12 && Math.Abs(p[1] - green) < 12 && Math.Abs(p[2] - blue) < 12, $"{p[0]} {p[1]} {p[2]}");
        }
        At(2, 50, 252, 0, 3);
        At(50, 50, 128, 0, 128);
        At(150, 50, 0, 255, 0);
        At(105, 5, 255, 255, 255);
        At(150, 110, 0, 255, 0);
        At(20, 175, 255, 127, 127);
        At(60, 175, 127, 127, 255); // blue hides the red of its own group
        At(180, 180, 255, 255, 255);
    }
}
