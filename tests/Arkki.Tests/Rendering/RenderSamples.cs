using System.Text;

namespace Arkki.Tests;

/// <summary>
/// Small pages written by hand, each with something a page can be drawn with, and the colours some of its points must
/// have. The points are in the page's own coordinates, from the bottom-left corner of a page of 100 by 100 points.
/// </summary>
internal static class RenderSamples
{
    /// <param name="Name">What the page shows.</param>
    /// <param name="Pdf">The file.</param>
    /// <param name="Points">Places and the colours they must have, as hexadecimal digits.</param>
    /// <param name="Near">How far a colour may be from that.</param>
    public sealed record Sample(string Name, byte[] Pdf, (double X, double Y, string Color)[] Points, int Near = 2);

    private const string White = "FFFFFF", Black = "000000", Red = "FF0000", Green = "00FF00", Blue = "0000FF";

    /// <summary>A page of 100 by 100 points; the objects after its content and resources are numbered from 6.</summary>
    public static byte[] Page(string content, string resources = "", string page = "", params string[] objects) => HandMadePdf.Build(
    [
        HandMadePdf.Catalog, HandMadePdf.Pages(3),
        $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources 5 0 R {page} >>",
        HandMadePdf.Stream("", content), $"<< {resources} >>", .. objects,
    ]);

    private static string Function(string from, string to) => $"<< /FunctionType 2 /Domain [0 1] /C0 [{from}] /C1 [{to}] /N 1 >>";

    public static IEnumerable<Sample> All()
    {
        yield return new("rectangles, even and odd, and strokes",
            Page("1 0 0 rg 10 10 30 30 re f 0 0 1 rg 50 50 40 40 re 60 60 20 20 re f* 0 1 0 RG 6 w 10 70 m 40 70 l S"),
            [(25, 25, Red), (55, 55, Blue), (70, 70, White), (25, 70, Green), (5, 5, White)]);
        yield return new("nested clips",
            Page("q 20 20 60 60 re W n 1 0 0 rg 0 0 100 100 re f 50 0 50 100 re W n 0 0 1 rg 0 0 100 100 re f Q 0 1 0 rg 0 0 10 10 re f"),
            [(30, 50, Red), (70, 50, Blue), (10, 50, White), (90, 50, White), (5, 5, Green)]);
        yield return new("a triangle as a clip", Page("10 10 m 90 10 l 10 90 l h W n 1 0 0 rg 0 0 100 100 re f"), [(20, 20, Red), (80, 80, White), (30, 60, Red)]);
        yield return new("dashes", Page("10 w [20 20] 0 d 0 50 m 100 50 l S 0 0 1 RG [20 20] 20 d 0 20 m 100 20 l S"), [(10, 50, Black), (30, 50, White), (50, 50, Black), (10, 20, White), (30, 20, Blue)]);
        yield return new("caps and joins", Page("20 w 2 J 30 50 m 70 50 l S"), [(22, 50, Black), (78, 50, Black), (15, 50, White)]);
        yield return new("CMYK colours", Page("1 0 0 0 k 0 50 50 50 re f 0 0 1 0 k 50 50 50 50 re f 0 0 0 1 k 0 0 50 50 re f 0 1 1 0 k 50 0 50 50 re f"),
            [(25, 75, "00AEEF"), (75, 75, "FFF200"), (25, 25, "231F20"), (75, 25, "ED1C24")], 6);
        yield return new("a spot colour and an indexed one",
            Page("/Spot cs 1 scn 0 0 50 100 re f /Table cs 1 sc 50 0 50 100 re f",
                $"/ColorSpace << /Spot [/Separation /Orange /DeviceRGB {Function("1 1 1", "1 0.5 0")}] /Table [/Indexed /DeviceRGB 1 <FF000000FF00>] >>"),
            [(25, 50, "FF8000"), (75, 50, Green)]);
        yield return new("a calculated tint", Page("/N cs 0.5 0.25 scn 0 0 100 100 re f", "/ColorSpace << /N [/DeviceN [/A /B] /DeviceRGB 6 0 R] >>", "",
            HandMadePdf.Stream("/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1]", "{ 2 copy add 3 1 roll exch 0.4 gt { pop 1 } { pop 0 } ifelse 0 }")), [(50, 50, "BFFF00")]);
        yield return new("Lab colours", Page("/L cs 100 0 0 sc 0 0 50 100 re f 53.24 80.09 67.2 sc 50 0 50 100 re f",
            "/ColorSpace << /L [/Lab << /WhitePoint [0.9505 1 1.089] /Range [-128 127 -128 127] >>] >>"), [(25, 50, White), (75, 50, Red)], 4);
        yield return new("half opacity and a blend mode",
            Page("1 0 0 rg 0 0 100 100 re f /Half gs 0 0 1 rg 0 0 50 100 re f /Multiply gs 1 1 0 rg 50 0 50 50 re f 0 1 1 rg 50 50 50 50 re f",
                "/ExtGState << /Half << /ca 0.5 >> /Multiply << /ca 1 /BM /Multiply >> >>"), [(25, 50, "7F0080"), (75, 25, Red), (75, 75, Black)]);
        yield return new("a group that is laid on as one",
            Page("/Half gs /G Do", "/ExtGState << /Half << /ca 0.5 >> >> /XObject << /G 6 0 R >>", "",
                HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency >>", "1 0 0 rg 0 0 60 100 re f 0 0 1 rg 40 0 60 100 re f")),
            [(20, 50, "FF7F7F"), (50, 50, "7F7FFF"), (80, 50, "7F7FFF")]);
        yield return new("a mask of lightness", Page("/M gs 1 0 0 rg 0 0 100 100 re f", "/ExtGState << /M << /SMask << /S /Luminosity /G 6 0 R >> >> >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency /CS /DeviceGray >>", "1 g 0 0 40 100 re f 0.5 g 40 0 20 100 re f")),
            [(20, 50, Red), (50, 50, "FF7F7F"), (80, 50, White)]);
        yield return new("a mask of opacity, turned round", Page("/M gs 1 0 0 rg 0 0 100 100 re f",
            $"/ExtGState << /M << /SMask << /S /Alpha /G 6 0 R /TR {Function("1", "0")} >> >> >>", "",
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency >>", "0 0 50 100 re f")), [(25, 50, White), (75, 50, Red)]);
        foreach (Sample s in Shadings()) yield return s;
        foreach (Sample s in Pictures()) yield return s;
        foreach (Sample s in Texts()) yield return s;
        foreach (Sample s in Parts()) yield return s;
    }

    private static IEnumerable<Sample> Shadings()
    {
        string shading = $"/ColorSpace /DeviceRGB /Function {Function("1 0 0", "0 0 1")}";
        yield return new("a linear shading", Page("20 20 60 60 re W n /S sh", $"/Shading << /S << /ShadingType 2 /Coords [30 0 70 0] /Extend [true false] {shading} >> >>"),
            [(22, 50, Red), (50, 50, "7F0080"), (69, 50, "0600F9"), (75, 50, White), (10, 10, White)], 5);
        yield return new("a round shading", Page("/S sh", $"/Shading << /S << /ShadingType 3 /Coords [50 50 0 50 50 40] {shading} >> >>"), [(50, 50, Red), (70, 50, "7F0080"), (5, 5, White)], 6);
        yield return new("a shading as a pattern", Page("/Pattern cs /P scn 20 20 60 60 re f",
            $"/Pattern << /P << /PatternType 2 /Matrix [1 0 0 1 20 0] /Shading << /ShadingType 2 /Coords [0 0 60 0] /Background [0 1 0] {shading} >> >> >>"),
            [(21, 50, "FB0004"), (50, 50, "7F0080"), (90, 50, White)], 6);
        yield return new("a shading by place", Page("/S sh", "/Shading << /S << /ShadingType 1 /ColorSpace /DeviceRGB /Matrix [100 0 0 100 0 0] /Function 6 0 R >> >>", "",
            HandMadePdf.Stream("/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1]", "{ 0 }")), [(50, 25, "804000"), (10, 90, "1AE600")], 3);
        const string Mesh = "/ColorSpace /DeviceRGB /BitsPerCoordinate 8 /BitsPerComponent 8 /Decode [0 100 0 100 0 1 0 1 0 1]";
        string red = "\u00FF\0\0", green = "\0\u00FF\0", blue = "\0\0\u00FF";
        yield return new("triangles", Page("/S sh", "/Shading << /S 6 0 R >>", "",
            HandMadePdf.Stream($"/ShadingType 4 /BitsPerFlag 8 {Mesh}", $"\0\0\0{red}\0\u00FF\0{red}\0\0\u00FF{red}\u0001\u00FF\u00FF{red}")), [(20, 20, Red), (80, 80, Red)]);
        yield return new("a lattice", Page("/S sh", "/Shading << /S 6 0 R >>", "",
            HandMadePdf.Stream($"/ShadingType 5 /VerticesPerRow 2 {Mesh}", $"\0\0{red}\u00FF\0{red}\0\u00FF{blue}\u00FF\u00FF{blue}")), [(50, 50, "7F0080"), (50, 3, "F70008")], 5);
        // A square as a patch: its edge in twelve points, each a third of a side from the last.
        string edge = "\0\0\0U\0\u00AA\0\u00FFU\u00FF\u00AA\u00FF\u00FF\u00FF\u00FF\u00AA\u00FFU\u00FF\0\u00AA\0U\0";
        yield return new("a patch", Page("/S sh", "/Shading << /S 6 0 R >>", "", HandMadePdf.Stream($"/ShadingType 6 /BitsPerFlag 8 {Mesh}", $"\0{edge}{red}{red}{blue}{blue}")),
            [(50, 50, "7F0080"), (4, 50, "F5000A"), (96, 50, "0A00F5")], 6);
        yield return new("a patch with its inside given", Page("/S sh", "/Shading << /S 6 0 R >>", "",
            HandMadePdf.Stream($"/ShadingType 7 /BitsPerFlag 8 {Mesh}", $"\0{edge}UUU\u00AA\u00AA\u00AA\u00AAU{green}{green}{green}{green}")), [(50, 50, Green), (3, 97, Green)]);
        const string Cell = "/PatternType 1 /TilingType 1 /BBox [0 0 20 20] /XStep 20 /YStep 20 /Resources << >>";
        yield return new("a pattern of tiles", Page("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 6 0 R >>", "", HandMadePdf.Stream($"{Cell} /PaintType 1", "1 0 0 rg 0 0 10 20 re f")),
            [(5, 50, Red), (15, 50, White), (45, 11, Red), (55, 11, White)]);
        yield return new("tiles in the colour of the page", Page("/Any cs 0 0 1 /P scn 0 0 100 100 re f", "/ColorSpace << /Any [/Pattern /DeviceRGB] >> /Pattern << /P 6 0 R >>", "",
            HandMadePdf.Stream($"{Cell} /PaintType 2", "1 0 0 rg 0 0 10 20 re f")), [(5, 50, Blue), (15, 50, White)]);
        yield return new("many small tiles", Page("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 6 0 R >>", "",
            HandMadePdf.Stream("/PatternType 1 /TilingType 1 /BBox [0 0 4 4] /XStep 4 /YStep 4 /Resources << >> /PaintType 1", "0 1 0 rg 0 0 2 4 re f")), [(41, 50, Green), (43, 50, White), (45, 9, Green)]);
    }

    private static IEnumerable<Sample> Pictures()
    {
        const string Image = "/Type /XObject /Subtype /Image";
        // Two by two: red and green above, blue and white below.
        string four = "\u00FF\0\0\0\u00FF\0\0\0\u00FF\u00FF\u00FF\u00FF";
        string rgb = HandMadePdf.Stream($"{Image} /Width 2 /Height 2 /BitsPerComponent 8 /ColorSpace /DeviceRGB", four);
        (double, double, string)[] upright = [(30, 70, Red), (70, 70, Green), (30, 30, Blue), (70, 30, White)];
        yield return new("a picture", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), upright);
        yield return new("a mirrored picture", Page("-80 0 0 80 90 10 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), [(30, 70, Green), (70, 70, Red), (30, 30, White), (70, 30, Blue)]);
        yield return new("a picture upside down", Page("80 0 0 -80 10 90 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), [(30, 70, Blue), (70, 70, White), (30, 30, Red), (70, 30, Green)]);
        yield return new("a picture turned a quarter", Page("0 80 -80 0 90 10 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), [(30, 70, Green), (70, 70, White), (30, 30, Red), (70, 30, Blue)]);
        yield return new("a picture turned a quarter the other way", Page("0 -80 80 0 10 90 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), [(30, 70, Blue), (70, 70, Red), (30, 30, White), (70, 30, Green)]);
        yield return new("a picture turned an eighth", Page("50 50 -50 50 50 0 cm /I Do", "/XObject << /I 6 0 R >>", "", rgb), [(50, 15, Blue), (15, 50, Red), (50, 85, Green), (5, 5, White)]);
        yield return new("a picture inside the content", Page("80 0 0 80 10 10 cm BI /W 2 /H 2 /BPC 8 /CS /RGB ID " + four + " EI"), upright);
        yield return new("a stencil", Page("1 0 0 rg 80 0 0 80 10 10 cm BI /W 2 /H 2 /IM true /F /AHx ID 40 80 > EI"), [(30, 70, Red), (70, 70, White), (30, 30, White), (70, 30, Red)]);
        yield return new("a picture with a soft mask of another size", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream($"{Image} /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceRGB /SMask 7 0 R", "\u00FF\0\0"),
            HandMadePdf.Stream($"{Image} /Width 2 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray", "\u00FF\u0080")), [(30, 50, Red), (70, 50, "FF7F7F")]);
        yield return new("a picture with a stencil as its mask", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream($"{Image} /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Mask 7 0 R", "\u00FF\0\0"),
            HandMadePdf.Stream($"{Image} /Width 2 /Height 1 /BitsPerComponent 1 /ImageMask true", "@")), [(30, 50, Red), (70, 50, White)]);
        yield return new("a picture with a colour left out", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream($"{Image} /Width 2 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray /Mask [0 10]", "\u0005\u0080")), [(30, 50, White), (70, 50, "808080")]);
        yield return new("a picture of two bits, turned round", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream($"{Image} /Width 4 /Height 1 /BitsPerComponent 2 /ColorSpace /DeviceGray /Decode [1 0]", "\u001B")), [(20, 50, White), (40, 50, "AAAAAA"), (60, 50, "555555"), (80, 50, Black)]);
        yield return new("a picture of 16 bits in CMYK", Page("80 0 0 80 10 10 cm /I Do", "/XObject << /I 6 0 R >>", "",
            HandMadePdf.Stream($"{Image} /Width 1 /Height 1 /BitsPerComponent 16 /ColorSpace /DeviceCMYK", "\0\0\0\0\u00FF\u00FF\0\0")), [(50, 50, "FFF200")], 6);
    }

    private static IEnumerable<Sample> Texts()
    {
        const string Box = "1000 0 d0 0 0 500 1000 re f";
        yield return new("a font of drawings", Page("1 0 0 rg BT /F 40 Tf 10 30 Td (AB) Tj ET", "/Font << /F 6 0 R >>", "",
            "<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] /FontBBox [0 0 1000 1000] /FirstChar 65 /LastChar 66 /Widths [1000 1000] "
            + "/Encoding << /Differences [65 /a /b] >> /CharProcs << /a 7 0 R /b 8 0 R >> /Resources << >> >>",
            HandMadePdf.Stream("", Box), HandMadePdf.Stream("", "1000 0 0 0 1000 1000 d1 0 0 1 rg 0 0 500 1000 re f")), [(20, 50, Red), (40, 50, White), (60, 50, Red), (80, 50, White)]);
        yield return new("a Type 1 font", Page("0 0 1 rg BT /F 50 Tf 10 30 Td (AB) Tj ET", "/Font << /F 6 0 R >>", "",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Boxes /FirstChar 65 /LastChar 66 /Widths [700 700] /FontDescriptor 7 0 R >>",
            "<< /Type /FontDescriptor /FontName /Boxes /Flags 4 /FontFile 8 0 R >>", HandMadePdf.Stream("", Type1())), [(20, 50, Blue), (55, 50, Blue), (42, 50, White), (20, 75, White), (55, 75, White)]);
        yield return new("text as a clip", Page("BT /F 50 Tf 7 Tr 10 30 Td (A) Tj ET 1 0 0 rg 0 0 100 100 re f", "/Font << /F 6 0 R >>", "",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Boxes /FirstChar 65 /LastChar 65 /Widths [700] /FontDescriptor 7 0 R >>",
            "<< /Type /FontDescriptor /FontName /Boxes /Flags 4 /FontFile 8 0 R >>", HandMadePdf.Stream("", Type1())), [(20, 50, Red), (5, 5, White), (70, 50, White)]);
        yield return new("Helvetica, which is not in the file", Page("BT /F 100 Tf 10 10 Td (I) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >> >>"), [(24, 40, Black), (50, 40, White), (5, 40, White)]);
        yield return new("a tick of ZapfDingbats", Page("BT /F 100 Tf 10 20 Td (n) Tj ET", "/Font << /F << /Type /Font /Subtype /Type1 /BaseFont /ZapfDingbats >> >>"), [(50, 50, Black), (95, 50, White)]);
    }

    private static IEnumerable<Sample> Parts()
    {
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 50 50]";
        yield return new("a form, moved and cut", Page("1 0 0 1 20 20 cm /F Do", "/XObject << /F 6 0 R >>", "", HandMadePdf.Stream($"{Form} /Matrix [1 0 0 1 10 10]", "1 0 0 rg -50 -50 200 200 re f")),
            [(35, 35, Red), (75, 75, Red), (25, 25, White), (85, 85, White)]);
        yield return new("a layer that is off", HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /OCProperties << /OCGs [6 0 R 7 0 R] /D << /OFF [6 0 R] >> >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources 5 0 R >>",
            HandMadePdf.Stream("", "/OC /A BDC 1 0 0 rg 0 0 50 100 re f EMC /OC /B BDC 0 0 1 rg 50 0 50 100 re f EMC"), "<< /Properties << /A 6 0 R /B 7 0 R >> >>",
            "<< /Type /OCG /Name (A) >>", "<< /Type /OCG /Name (B) >>"), [(25, 50, White), (75, 50, Blue)]);
        yield return new("annotations", Page("", "", "/Annots [6 0 R 7 0 R 8 0 R]",
            "<< /Type /Annot /Subtype /Stamp /Rect [10 10 50 90] /AP << /N 9 0 R >> >>",
            "<< /Type /Annot /Subtype /Widget /Rect [60 10 90 40] /AS /On /AP << /N << /On 9 0 R /Off 10 0 R >> >> >>",
            "<< /Type /Annot /Subtype /Stamp /Rect [60 60 90 90] /F 2 /AP << /N 9 0 R >> >>",
            HandMadePdf.Stream(Form, "1 0 0 rg 0 0 50 50 re f"), HandMadePdf.Stream(Form, "0 0 1 rg 0 0 50 50 re f")), [(30, 80, Red), (75, 25, Red), (75, 75, White), (55, 50, White)]);
        yield return new("a page turned and cut", Page("1 0 0 rg 10 10 40 80 re f", "", "/Rotate 90 /CropBox [10 10 90 90]"), []);
    }

    /// <summary>A Type 1 font of two boxes: A drawn with lines, and B with a call of a subroutine and curves that end where a flex does.</summary>
    private static string Type1()
    {
        // rlineto of numbers from -107 to 107 takes a byte each; larger ones two.
        static string N(int v) => v is >= -107 and <= 107 ? $"{(char)(v + 139)}" : v > 0 ? $"{(char)((v - 108) / 256 + 247)}{(char)((v - 108) % 256)}" : $"{(char)((-v - 108) / 256 + 251)}{(char)((-v - 108) % 256)}";
        string start = $"{N(0)}{N(700)}\r", up = $"{N(800)}\a", down = $"{N(-800)}\a", right = $"{N(400)}\u0006", left = $"{N(-400)}\u0006", close = "\t", end = "\u000E";
        string a = $"{start}{N(50)}\u0016{up}{right}{down}{close}{end}";
        string b = $"{start}{N(50)}\u0016{N(0)}\n{N(400)}{N(0)}{N(0)}{N(-400)}{N(0)}{N(-400)}\b{left}{close}{end}";
        string sub = $"{up}\u000B";
        string body = $"dup /Private 8 dict dup begin /lenIV 4 def /Subrs 1 array dup 0 {Hidden(sub, 4330).Length} RD {Hidden(sub, 4330)} NP ND "
            + $"2 index /CharStrings 3 dict dup begin /.notdef {Hidden(end, 4330).Length} RD {Hidden(end, 4330)} ND /A {Hidden(a, 4330).Length} RD {Hidden(a, 4330)} ND /B {Hidden(b, 4330).Length} RD {Hidden(b, 4330)} ND end end mark currentfile closefile ";
        return "%!PS-AdobeFont-1.0: Boxes\n/FontMatrix [0.001 0 0 0.001 0 0] readonly def /Encoding 256 array 0 1 255 {1 index exch /.notdef put} for dup 65 /A put dup 66 /B put readonly def currentfile eexec\n"
            + Hidden(body, 55665);
    }

    /// <summary>The scrambling of a Type 1 font, after four bytes that mean nothing.</summary>
    private static string Hidden(string plain, int key)
    {
        var output = new StringBuilder();
        foreach (char p in "\u00C8\u00C9\u00CA\u00CB" + plain)
        {
            int c = (p ^ key >> 8) & 255;
            key = ((c + key) * 52845 + 22719) & 0xFFFF;
            output.Append((char)c);
        }
        return output.ToString();
    }
}
