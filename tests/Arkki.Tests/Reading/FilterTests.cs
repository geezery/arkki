using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The stream filters, against data other programs coded: libtiff (through Pillow) made the fax images, pypdf the LZW
/// data and libjpeg the JPEG files. What the filters give is what redaction blanks and text extraction reads.
/// </summary>
internal static class FilterTests
{
    private const int Width = 45, Height = 20;

    private const string Group4 =
        "PsvEfI+R8jojojojojoj5HwS////9f///4SSXpf7C9k1ESpJaQiwthMLCSS6WUOUOEFsLvBBJJJaQiLC2CbNkEgkkkjjlDlDhBNBBMEGTUYQSCSSSSSSQQTQQTU+wkEEE0" +
        "kkkkkEE0glJqKCEIIUkkkkkkkggmEwmfYQhBMJhNJJJJJJJKTUYIMJpIIJpJJJJIIJqbIEGCDCaCCaSSSSSQUmrNsJhMJoIIREUkkgsGG22wtkdEdEdAktJLDbb7CxEdLq" +
        "bJuwmFsjojoElpJQ22C9hf6Xq////8AEAEA=";
    private const string Group3 =
        "AB9vD4+PjodDodDofHx8cAH28Pj4+Oh0Oh0Oh8fHxwAeN4fHx8dDodDodD4+PjgA2Tw8PjofHQ6HQ+Oh8eABNRHnx8fHQ4x0Pj4+ACajiffHQ+Oh0Oh0PjofdAAmrtvvj4" +
        "6HEHQ+PuADZPDw+Oh8dDodD46Hx4AE1HE++Oh8dDodDofHQ+6AB9vD4+PjodDodDofHx8cAE1Fdjw+PjodDodDodD4+PgA+3h8fHx0Oh0Oh0Pj4+OACajiffHQ+Oh0Oh0P" +
        "jofdAA2Tw8PjofHQ6HQ+Oh8eABNXbffHx0OIOh8fcAE1HE++Oh8dDodDofHQ+6ABNRHnx8fHQ4x0Pj4+ADZPDw+Oh8dDodD46Hx4AHjeHx8fHQ6HQ6HQ+Pj44APt4fHx8d" +
        "DodDodD4+Pjg==";
    private const string Group3Mixed =
        "AB+3h8fHx0Oh0Oh0Pj4+OAC////4APjeHx8fHQ6HQ6HQ+Pj44AIJJL0v9hewAZqI8+Pj46HGOh8fHwAUJJLpZQ5Q4QWwu4AM1dt98fHQ4g6Hx9wARsgkEkkkccococIJoI" +
        "JggwAZqOJ98dD46HQ6HQ+Oh90ACPsJBBBNJJJJJBBNIJQAZqK7Hh8fHQ6HQ6HQ6Hx8fABH2EIQTCYTSSSSSSSSgAzUcT746Hx0Oh0Oh8dD7oAEbIEGCDCaCCaSSSSSQUAG" +
        "au2++PjocQdD4+4AKDDbbYWyOiOiOgSWklABmojz4+PjocY6Hx8fABGybsJhbI6I6BJaSUAHxvD4+PjodDodDofHx8cAE////8A=";
    private const string Lzw =
        "gAAgQBAQDAACAgBAgCAAEAYCAMRggDAkHhMLAEPAMCjkTi0KhkOiESgsVhEgjMQjkDgsfjEiiUTk0XhkalYAj0nl8akkUl01lUrnM0hs8iMln8pjdCls6kNGmVJm1Mg1Oo" +
        "sjo8+q1TjtNokwnszlFcllVr9QpFboNds0osFZsUYsk4r1utFaolzod2rFRtVLtlJt9+vNrsuCu9xoGAw9WwdpwuMultnd9yFjw2TxGWvGYyV7ysxy9yzOgp+cxVKm+mq+" +
        "izukz910NhqWl2Wn12pvW31u0v+r3mP1+L4GU3G+yPFze52ux429uHN5WOxPSqnL5Ge6dn1HWwPU7u/6/g5ni7/c8vJ8fo7Ow7d89Pa9fw9vE+ez6Pmxvs/Pq876P6+T/v" +
        "wwkBP3AECvc+7jwDBUBwZBL7Qe6EItVBcKNHCUDwJDMLQm4TdNs58QO9DcIQ63cRuq/TNPI+sPRNDDhxhFr+QrFLsQbDUawRFERRzG8fxdHUaNZEkWSNFb/RjI8lx5DkZx" +
        "xIcgudIEfSrKcrvfKEQyxG0tQvJsDSfE8oyFL8zS9Hs0y3MsuzbGU3zDJUxyS8MnTs+MHSZOk9zJOMSz/MU/TzF8pTROUPz7HdCyJQ810TPk7zq4NFyLStJ0JTE9UZTdDT" +
        "PSFA0bKk4UHTsVUzU8rTZOdU0vVFOVfVdI0FS1Hy5UVPUdUFcSRXVSVbWNbzdXNYU/NVezxX8wUVV1h0BX1jV3ZFiWjWdi2va0s1ZZthVAgIA=";

    public static void Run()
    {
        ByteCodes();
        LzwCodes();
        Faxes();
        FaxRowsAtWholeBytes();
        FaxDamage();
        Jpegs();
        Predictors();
        Limits();
        Reported();
        Damaged();
    }

    private static Exception Over() => new InvalidDataException("over the limit");

    private static byte[] Decode(string entries, byte[] data) =>
        PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R >>",
            HandMadePdf.Stream(entries, Encoding.Latin1.GetString(data)))) is var reader ? reader.Decode((PdfStream)reader.GetObject(4)!) : [];

    private static string Text(string entries, string data) => Encoding.Latin1.GetString(Decode(entries, Encoding.Latin1.GetBytes(data)));

    private static void ByteCodes()
    {
        Equal("ASCIIHex, with white space and an odd digit", "Hi 0", Text("/Filter /ASCIIHexDecode", "48 6\n9203>"));
        Equal("ASCII85", "Man is distinguished", Text("/Filter /ASCII85Decode", "9jqo^BlbD-BleB1DJ+*+F(f,q~>"));
        Equal("ASCII85 with a z, white space and an opening mark", "\0\0\0\0Man ", Text("/Filter /A85", "<~z9jq\no^~>"));
        Equal("RunLength", "abcxxxxx", Text("/Filter /RunLengthDecode", "\u0002abc\u00FCx\u0080zzz"));
        Equal("filters one after the other, and an escaped name", "abc", Text("/Filter [/ASCII#48exDecode /RunLengthDecode]", "02 61 62 63 80>"));
        Throws<InvalidDataException>("ASCIIHex with another letter", () => Text("/Filter /ASCIIHexDecode", "4x>"));
        Throws<InvalidDataException>("ASCII85 with a group too great", () => Text("/Filter /ASCII85Decode", "uuuuu~>"));
        Throws<InvalidDataException>("ASCII85 with one digit left", () => Text("/Filter /ASCII85Decode", "9jqo^B~>"));
        PdfReader page = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F << /Subtype /Type1 /Encoding /WinAnsiEncoding >> >> >> >>",
            HandMadePdf.Stream("/Filter /ASCIIHexDecode", Convert.ToHexString("BT /F 9 Tf (Read) Tj ET"u8) + ">")));
        Equal("text of a page in another filter", "Read", page.ExtractText(0));
    }

    private static void LzwCodes()
    {
        byte[] expected = [.. Enumerable.Range(0, 4000).Select(i => (byte)(i * i / 7 % 5))];
        Check("LZW over the change of code lengths", LzwDecoder.Decode(Convert.FromBase64String(Lzw), 1, long.MaxValue, Over).SequenceEqual(expected));
        // The example of ISO 32000-1, 7.4.4.2.
        Check("LZW: the standard's example", Decode("/Filter /LZWDecode", [0x80, 0x0B, 0x60, 0x50, 0x22, 0x0C, 0x0C, 0x85, 0x01]).SequenceEqual(new byte[] { 45, 45, 45, 45, 45, 65, 45, 45, 45, 66 }));
        Throws<InvalidDataException>("LZW with a code not defined", () => Decode("/Filter /LZWDecode", [0xFF, 0xFF, 0xFF]));
    }

    private static bool Black(int x, int y) => (x * x + 3 * y * y) / 40 % 3 == 0;

    private static void Faxes()
    {
        // The images were coded with black and white the other way round, as TIFF files usually have them.
        foreach (var (name, k, data) in new[] { ("Group 4", -1, Group4), ("Group 3", 0, Group3), ("Group 3 in two dimensions", 1, Group3Mixed) })
        {
            byte[] coded = Convert.FromBase64String(data);
            byte[] image = Decode($"/Filter /CCITTFaxDecode /DecodeParms << /K {k} /Columns {Width} /BlackIs1 true >>", coded);
            Check($"{name}: every pixel", image.Length == 6 * Height && AllPixels((x, y) => (image[y * 6 + x / 8] >> (7 - x % 8) & 1) == (Black(x, y) ? 0 : 1)));
            byte[] other = Decode($"/Filter /CCF /DecodeParms << /K {k} /Columns {Width} /Rows 7 >>", coded);
            Check($"{name}: the other colours, and as many rows as asked for", other.Length == 6 * 7 && other[0] == (byte)~image[0]);
        }
        Check("a white row and then the end", CcittDecoder.Decode([0b1000_0000, 0b0000_1000, 0b0000_0000, 0b1000_0000], -1, 16, 0, false, false, false, 99, Over).SequenceEqual(new byte[] { 0xFF, 0xFF }));
        foreach (string words in (string[])[CcittCodes.WhiteWords + " " + CcittCodes.LongWords, CcittCodes.BlackWords + " " + CcittCodes.LongWords])
        {
            string[] all = words.Split(' ');
            Check("no fax code word begins another", all.Length == 64 + 27 + 13 && !all.Any(a => all.Any(b => a != b && b.StartsWith(a, StringComparison.Ordinal))) && all.Distinct().Count() == all.Length);
        }

        static bool AllPixels(Func<int, int, bool> right)
        {
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) if (!right(x, y)) return false;
            return true;
        }
    }

    /// <summary>Rows that start at whole bytes, as TIFF's compression 2 and some scanners write them.</summary>
    private static void FaxRowsAtWholeBytes()
    {
        // Three white rows of 2480 pixels, without words for the end of a line: the zeros that fill a byte and the seven
        // that a wide run begins with were taken for such a word, and rows were lost.
        byte[] wide = Decode("/Filter /CCITTFaxDecode /DecodeParms << /K 0 /Columns 2480 /Rows 3 /EncodedByteAlign true >>", [0x01, 0xD0, 0xB0, 0x01, 0xD0, 0xB0, 0x01, 0xD0, 0xB0]);
        Check("fax: wide rows at whole bytes are all read", wide.Length == 3 * 310 && wide.All(b => b == 0xFF), $"{wide.Length} bytes");
        // The word at the start of each row, and the row right after it.
        foreach (string k in (string[])["0", "0 /EndOfLine true"])
        {
            byte[] marked = Decode($"/Filter /CCITTFaxDecode /DecodeParms << /K {k} /Columns 16 /Rows 3 /EncodedByteAlign true >>", [0x00, 0x1A, 0x80, 0x00, 0x1A, 0x80, 0x00, 0x1A, 0x80]);
            Check($"fax: rows at whole bytes that begin with the word for the end of a line (K {k})", marked.Length == 6 && marked.All(b => b == 0xFF), $"{marked.Length} bytes");
        }
    }

    private static void FaxDamage()
    {
        // Three rows, each after a word for the end of a line; the second has a run longer than the row. The word before
        // the third tells where to go on, as a fax machine does: only the damaged row is lost.
        foreach (string align in (string[])["", " /EncodedByteAlign true"])
        {
            byte[] rows = Decode($"/Filter /CCITTFaxDecode /DecodeParms << /K 0 /Columns 16 /Rows 3 /BlackIs1 true{align} >>", [0x00, 0x19, 0x8A, 0x00, 0x11, 0xB0, 0x00, 0x19, 0x8A]);
            Equal($"fax: the rows after a damaged one are read{align}", "00FF-0000-00FF", string.Join('-', rows.Chunk(2).Select(Convert.ToHexString)));
        }
        // Group 4 has no such words, and what follows a damaged row cannot be told from it.
        byte[] good = Convert.FromBase64String(Group4);
        int at = good.Length * 2 / 3;
        byte[] broken = [.. good.AsSpan(0, at), 0x00, 0x00, 0x00, .. good.AsSpan(at + 3)];
        Check("fax: Group 4 ends at the damage", Decode($"/Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns {Width} >>", broken).Length < Decode($"/Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns {Width} >>", good).Length);
    }

    private static void Jpegs()
    {
        string folder = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images");
        foreach (var (name, components, tolerance) in new[] { ("redact-gray.jpg", 1, 0), ("redact-444-restart.jpg", 3, 0), ("redact-420.jpg", 3, 160), ("redact-420-restart.jpg", 3, 160) })
        {
            string path = Path.Combine(folder, name);
            byte[] samples = Decode("/Filter /DCTDecode", File.ReadAllBytes(path));
            Equal($"{name}: a sample for each component", 96 * 64 * components, samples.Length);
            // libjpeg smooths colour stored at half the size, which a PDF does not ask for: only its mean is compared.
            string script = "from PIL import Image\nimport sys\na = Image.open(sys.argv[2]).tobytes(); b = open(sys.argv[1], 'rb').read()\n"
                + "d = [abs(x - y) for x, y in zip(a, b)]\nprint(len(a) == len(b), max(d), sum(d) // len(d))";
            var r = External.Run("python3", samples, "-c", script, "{file}", path);
            if (r is { Exit: 0 } ok)
                Check($"{name}: the samples libjpeg gives", ok.StandardOutput.Trim().Split(' ') is ["True", var max, var mean] && int.Parse(max) <= tolerance && int.Parse(mean) <= 4, ok.StandardOutput);
        }
        Throws<NotSupportedException>("a progressive JPEG", () => Decode("/Filter /DCTDecode", File.ReadAllBytes(Path.Combine(folder, "redact-progressive.jpg"))));
        byte[] gray = File.ReadAllBytes(Path.Combine(folder, "redact-gray.jpg")), cut = gray[..^200];
        Throws<InvalidDataException>("a JPEG cut short", () => Decode("/Filter /DCTDecode", cut));
        Check("a JPEG without the marker for its end is read", gray[^2..] is [0xFF, 0xD9] && Decode("/Filter /DCTDecode", gray[..^2]).SequenceEqual(Decode("/Filter /DCTDecode", gray)));
        // A header of a picture of 8184 by 8184 and nothing after it: no memory is taken for what the file cannot hold.
        byte[] claim = [0xFF, 0xD8, 0xFF, 0xC0, 0, 11, 8, 0x1F, 0xF8, 0x1F, 0xF8, 1, 1, 0x11, 0];
        long before = GC.GetAllocatedBytesForCurrentThread();
        Throws<InvalidDataException>("a JPEG that says it is larger than its data", () => Decode("/Filter /DCTDecode", claim));
        Check("a JPEG's size is not believed before its data is there", GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
    }

    private static void Predictors()
    {
        Check("a TIFF predictor on 4-bit samples", Decode("/Filter /ASCIIHexDecode", "12>"u8.ToArray()).SequenceEqual(new byte[] { 0x12 })
            && DecodeLzw("/Predictor 2 /BitsPerComponent 4 /Columns 4", [0x11, 0x1F]).SequenceEqual(new byte[] { 0x12, 0x32 }));
        Check("a TIFF predictor on 16-bit samples", DecodeLzw("/Predictor 2 /BitsPerComponent 16 /Columns 2", [0x00, 0xFF, 0x00, 0x02]).SequenceEqual(new byte[] { 0x00, 0xFF, 0x01, 0x01 }));

        // Every byte by itself, as codes of nine bits.
        static byte[] DecodeLzw(string parms, byte[] data)
        {
            string bits = string.Concat(data.Select(b => Convert.ToString(b, 2).PadLeft(9, '0'))) + "100000001";
            bits = bits.PadRight((bits.Length + 7) / 8 * 8, '0');
            byte[] coded = [.. bits.Chunk(8).Select(c => Convert.ToByte(new string(c), 2))];
            return Decode($"/Filter /LZWDecode /DecodeParms << {parms} >>", coded);
        }
    }

    private static void Limits()
    {
        var small = new PdfReaderOptions { MaxDecodedStreamBytes = 1000 };
        void Refused(string name, string entries, byte[] data)
        {
            PdfReader reader = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), "<< /Type /Page /Parent 2 0 R >>",
                HandMadePdf.Stream(entries, Encoding.Latin1.GetString(data))), small);
            Throws<InvalidDataException>($"{name}: more than the limit", () => reader.Decode((PdfStream)reader.GetObject(4)!));
        }
        Refused("RunLength", "/Filter /RunLengthDecode", [.. Enumerable.Repeat(new byte[] { 0x81, 0 }, 10).SelectMany(b => b)]);
        Refused("ASCII85", "/Filter /ASCII85Decode", [.. Enumerable.Repeat((byte)'z', 300)]);
        Refused("LZW", "/Filter /LZWDecode", Convert.FromBase64String(Lzw));
        Refused("fax", "/Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 60000 >>", [0xFF, 0xFF]);
        Refused("JPEG", "/Filter /DCTDecode", File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", "redact-gray.jpg")));
    }

    private static void Reported()
    {
        static string Image(string filter) => HandMadePdf.Stream($"/Type /XObject /Subtype /Image /Width 1 /Height 1 {filter}", "x");
        PdfReader reader = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /XObject << /A 5 0 R /B 6 0 R /C 7 0 R >> >> >>",
            HandMadePdf.Stream("", "/A Do /A Do /B Do /C Do"), Image("/Filter /JBIG2Decode"), Image("/Filter [/FlateDecode /JPXDecode]"), Image("/Filter /CCITTFaxDecode")));
        PdfReadReport report = reader.GetReadReport();
        Check("pictures in other codings are in the read report, each once", !report.IsComplete && report.IsTextComplete
            && report.Issues.Select(i => (i.Kind, i.Count, i.Detail)).SequenceEqual([(PdfReadIssueKind.UnreadableImage, 1, "JBIG2Decode"), (PdfReadIssueKind.UnreadableImage, 1, "JPXDecode")]));
        Equal("a picture in words", "page index 0: 1 picture(s) not read: JBIG2Decode", report.Issues[0].ToString());

        // A JPEG behind another filter is looked at too: its header tells whether it can be read.
        string folder = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images");
        static string Hex(string path) => HandMadePdf.Stream("/Type /XObject /Subtype /Image /Width 96 /Height 64 /Filter [/ASCIIHexDecode /DCTDecode]", Convert.ToHexString(File.ReadAllBytes(path)) + ">");
        PdfReader wrapped = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /XObject << /A 5 0 R /B 6 0 R >> >> >>",
            HandMadePdf.Stream("", "/A Do /B Do"), Hex(Path.Combine(folder, "redact-progressive.jpg")), Hex(Path.Combine(folder, "redact-gray.jpg"))));
        Check("a progressive JPEG behind another filter is reported, and a plain one is not",
            wrapped.GetReadReport().Issues is [{ Kind: PdfReadIssueKind.UnreadableImage, Count: 1, Detail: "progressive or unusual JPEG" }], string.Join("; ", wrapped.GetReadReport().Issues));
    }

    /// <summary>Damaged data ends in a result or in damage, never in another exception.</summary>
    private static void Damaged()
    {
        var random = new Random(7);
        string folder = Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images");
        (string Entries, byte[] Data)[] all =
        [
            ("/Filter /LZWDecode", Convert.FromBase64String(Lzw)), ("/Filter /RunLengthDecode", [2, 1, 2, 3, 200, 5]), ("/Filter /ASCII85Decode", "9jqo^BlbD-BleB1DJ+*+F(f,q~>"u8.ToArray()),
            ($"/Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns {Width} >>", Convert.FromBase64String(Group4)),
            ($"/Filter /CCITTFaxDecode /DecodeParms << /K 0 /Columns {Width} /EncodedByteAlign true >>", Convert.FromBase64String(Group3)),
            ($"/Filter /CCITTFaxDecode /DecodeParms << /K 4 /Columns {Width} >>", Convert.FromBase64String(Group3Mixed)),
            ("/Filter /DCTDecode", File.ReadAllBytes(Path.Combine(folder, "redact-420-restart.jpg"))),
        ];
        string? problem = null;
        for (int i = 0; i < 1400 && problem is null; i++)
        {
            var (entries, source) = all[i % all.Length];
            byte[] data = (byte[])source.Clone();
            for (int k = random.Next(1, 5); k > 0; k--) data[random.Next(data.Length)] = (byte)random.Next(256);
            try { Decode(entries, data); }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException) { }
            catch (Exception e) { problem = $"{entries}: {e.GetType().Name}: {e.Message} {e.StackTrace}"; }
        }
        Check("damaged streams end in a result or a refusal", problem is null, problem);
    }
}
