using System.Text;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Text in fonts without a /ToUnicode map, or with one that leaves characters out: it is read from the encoding, the
/// glyph names and the font program, and what none of them tells is U+FFFD and in the read report, never a guess.
/// </summary>
internal static class FontTextTests
{
    public static void Run()
    {
        Encodings();
        NamedGlyphs();
        NameTables();
        CompositeFonts();
        EmbeddedSimpleFonts();
        Unidentified();
        DamagedPrograms();
        RightToLeft();
    }

    /// <summary>Text from right to left, where the order it is read in is worked out from the page.</summary>
    private static void RightToLeft()
    {
        const string Hebrew = "/Subtype /Type1 /BaseFont /Own /Encoding << /BaseEncoding /WinAnsiEncoding /Differences [200 /afii57664 /afii57665] >>";
        // Letters and numbers by turns, and one Hebrew letter that has the line looked at: each number walked back over all before it.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string turns = Text(Hebrew, string.Concat(Enumerable.Repeat("6131", 150_000)) + "C8");
        Check("a long line of letters and numbers by turns is read soon", turns.Length > 300_000 && clock.Elapsed.TotalSeconds < 20, $"{turns.Length} characters in {clock.Elapsed.TotalSeconds:0} s");

        // A sign of another font between Hebrew words is one character, though it takes two units of UTF-16.
        string page = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            $"<< /Type /Page /Parent 2 0 R /Resources << /Font << /H << /Type /Font {Hebrew} >> /E << /Type /Font /Subtype /Type1 /BaseFont /Signs /ToUnicode 5 0 R >> >> >> /Contents 4 0 R >>",
            HandMadePdf.Stream("", "BT /H 10 Tf 10 50 Td <C8C9> Tj /E 10 Tf 20 0 Td <41> Tj /H 10 Tf 20 0 Td <C8C9> Tj ET"),
            HandMadePdf.Stream("", "1 beginbfchar <41> <D83DDC4D> endbfchar"))).ExtractText(0);
        Check("a sign outside the first plane stays whole between Hebrew words", page.Contains("\U0001F44D", StringComparison.Ordinal) && !page.Replace("\U0001F44D", "", StringComparison.Ordinal).Any(char.IsSurrogate), string.Join(" ", page.Select(c => ((int)c).ToString("X4"))));

        // A vowel sign and a dagesh drawn in one order and told in another: what a sequence says is taken, also when it is marks alone.
        string told = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Resources << /Font << /H << /Type /Font /Subtype /Type1 /BaseFont /Own /FirstChar 200 /LastChar 202 /Widths [600 0 0] "
            + "/Encoding << /BaseEncoding /WinAnsiEncoding /Differences [200 /uni05D1 /uni05B8 /uni05BC] >> >> >> >> /Contents 4 0 R >>",
            HandMadePdf.Stream("", "BT /H 10 Tf 10 50 Td /Span << /ActualText <FEFF05BC05B8> >> BDC <C9CA> Tj EMC <C8> Tj ET"))).ExtractText(0);
        Equal("marks alone are read as their sequence says", "\u05D1\u05BC\u05B8", told);

        ReadingOrders();
    }

    /// <summary>
    /// The order a line is read in, from its runs as they are seen from the left: what other programs write, where a
    /// run is a word, a number or a sign. "~" before a run says that nothing is seen between it and the one before.
    /// </summary>
    private static void ReadingOrders()
    {
        static string Read(bool leans, params string[] seen)
        {
            string[] runs = [.. seen.Select(r => r.TrimStart('~'))];
            return ReadingOrder.Of(runs, i => seen[i].StartsWith('~') ? null : ' ', leans) is var (order, _)
                ? string.Concat(order.Select(o => (o.Space ? " " : "") + runs[o.Index])) : string.Join(' ', runs);
        }

        // After Arabic letters a number is an Arabic number, whose signs are seen at its other side; in Hebrew they stay.
        Equal("a percentage after Arabic", "الخصم 15% على الطلب", Read(true, "الطلب", "على", "%", "~15", "الخصم"));
        Equal("a percentage at the end of an Arabic line", "الخصم 15%", Read(true, "%", "~15", "الخصم"));
        Equal("a percentage after Hebrew", "הנחה 15% על", Read(true, "על", "15", "~%", "הנחה"));
        Equal("a range after Arabic", "الصفحات 10-20 من", Read(true, "من", "20", "~-", "~10", "الصفحات"));
        Equal("a date after Arabic", "التاريخ 2026-12-28", Read(true, "28", "~-", "~12", "~-", "~2026", "التاريخ"));
        Equal("an amount in Arabic digits", "السعر ١٢٣ ريال", Read(true, "ريال", "١٢٣", "السعر"));
        // A number beside a word that runs to the right is read with it as it stands.
        Equal("a name with a number", "דגם iPhone 15 חדש", Read(true, "חדש", "iPhone", "15", "דגם"));
        Equal("a number with a unit", "משקל 12 kg נטו", Read(true, "נטו", "12", "kg", "משקל"));
        // Which way a line runs, on a page that does not say.
        Equal("a long address between Arabic words", "الموقع https://example.com/path?q=1 للمزيد", Read(false, "للمزيد", "https://example.com/path?q=1", "الموقع"));
        Equal("an English line with a Hebrew word", "The word שלום means peace", Read(false, "The word", "שלום", "means peace"));
        Equal("an English line that ends in Hebrew", "Hello שלום", Read(false, "Hello", "שלום"));
        // Brackets are seen as ( and ) from the left; a pair among other signs still finds its other half.
        Equal("brackets beside other signs", "חדש, (R2). X200, מחיר", ReadTurned("מחיר", ",", "~X200", ".(", "~R2", "~)", ",", "~חדש"));

        // A run of letters has been turned to the order it is read in when the line is looked at: its last character is
        // then at its left, and it is the one at the right that may end the sentence.
        string[] turned = ["חדש", "ABC", "שלום!"];
        Check("a first word with its exclamation mark does not end the line at the right",
            ReadingOrder.Of(turned, _ => ' ', leansLeft: true, i => i != 1) is var (order, _) && order.Select(o => o.Index).SequenceEqual([2, 1, 0]));

        // As the reader does it: the signs that stand at odd levels are turned before the line is put together.
        static string ReadTurned(params string[] seen)
        {
            string[] runs = [.. seen.Select(r => r.TrimStart('~'))];
            char? Between(int i) => seen[i].StartsWith('~') ? null : ' ';
            if (ReadingOrder.Of(runs, Between, true) is not var (_, levels)) return "";
            bool[] wasTurned = [.. runs.Select((r, i) => (levels[i] & 1) == 1 && !r.Any(char.IsLetterOrDigit))];
            for (int i = 0; i < runs.Length; i++)
                if (wasTurned[i]) runs[i] = string.Concat(runs[i].Reverse().Select(c => ReadingOrder.Unmirrored(c.ToString())));
            return ReadingOrder.Of(runs, Between, true, i => wasTurned[i]) is var (order, _) ? string.Concat(order.Select(o => (o.Space ? " " : "") + runs[o.Index])) : "";
        }
    }

    private static PdfReader Open(string font, string codes, params string[] more) => PdfReader.Open(HandMadePdf.Build([HandMadePdf.Catalog, HandMadePdf.Pages(3),
        $"<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 << /Type /Font {font} >> >> >> /Contents 4 0 R >>",
        HandMadePdf.Stream("", $"BT /F1 10 Tf <{codes}> Tj ET"), .. more]));

    private static string Text(string font, string codes, params string[] more) => Open(font, codes, more).ExtractText(0);

    private static string Hex(params int[] glyphs) => string.Concat(glyphs.Select(g => g.ToString("X4")));

    private static byte[] FontFile(params string[] path) => File.ReadAllBytes(Path.Combine([TestData.Root, .. path]));

    private static string Program(byte[] data, string entries = "") => HandMadePdf.Stream(entries, Encoding.Latin1.GetString(data));

    private static void Encodings()
    {
        Equal("a Type 1 font without an encoding has the standard one", "’‘“”fiÆ—".Replace("fi", "\uFB01"), Text("/Subtype /Type1 /BaseFont /Helvetica", "2760AABAAEE1D0"));
        Equal("WinAnsiEncoding", "€Š–ä-", Text("/Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding", "808A96E4AD"));
        Equal("MacRomanEncoding", "ÄÖäö•", Text("/Subtype /TrueType /BaseFont /Arial /Encoding /MacRomanEncoding", "80858A9AA5"));
        Equal("the Symbol font", "αβ≤∞", Text("/Subtype /Type1 /BaseFont /Symbol", "6162A3A5"));
        Equal("the ZapfDingbats font", "✔✘❨❵", Text("/Subtype /Type1 /BaseFont /ZapfDingbats", "3438808D"));
    }

    private static void NamedGlyphs()
    {
        Equal("glyph names of an encoding's differences", "Äa€ffi😀ab", Text(
            "/Subtype /Type1 /BaseFont /ABCDEF+Own /Encoding << /BaseEncoding /WinAnsiEncoding /Differences [1 /Adieresis /a.sc /uni20AC /f_f_i 9 /u1F600] >>", "01020304096162"));
        Equal("an escaped glyph name", "Ä", Text("/Subtype /Type1 /Encoding << /Differences [1 /Adi#65resis] >>", "01"));
        Equal("a Type 3 font's glyph names", "AB", Text("/Subtype /Type3 /Encoding << /Differences [1 /A /B] >>", "0102"));
        Equal("a /ToUnicode map comes first, and the encoding fills what it leaves out", "xB", Open(
            "/Subtype /Type1 /ToUnicode 5 0 R /Encoding /WinAnsiEncoding", "4142", HandMadePdf.Stream("", "1 beginbfchar <41> <0078> endbfchar")).ExtractText(0));
        foreach (string name in (string[])["g23", "uni12", "uniD800", "u110000", "uni20ac", "f_g23", "", "_", "a_", "_a", "f__i", "_.alt", new string('a', 1000)])
            Check($"the name '{(name.Length > 20 ? "long" : name)}' tells no character", GlyphNames.ToText(name) is null);
        Equal(".notdef draws no character", "", GlyphNames.ToText(".notdef"));
        // No guesses: a font of signs is not read as letters, and a code that the font's own program gives a nameless glyph is no letter either.
        Equal("a font of signs that is not in the file tells no letters", "\uFFFD", Text("/Subtype /TrueType /BaseFont /Wingdings /FontDescriptor 5 0 R", "41", "<< /Type /FontDescriptor /FontName /Wingdings /Flags 4 >>"));
        // The signs of ZapfDingbats have names of their own, which tell nothing in any other font.
        Equal("ZapfDingbats: a sign named in the differences", "\u25A0\u2714", Text("/Subtype /Type1 /BaseFont /ZapfDingbats /Encoding << /Differences [110 /a73 65 /a20] >>", "6E41"));
        Equal("the same names in another font tell nothing", "\uFFFD", Text("/Subtype /Type1 /BaseFont /Own /Encoding << /Differences [110 /a73] >>", "6E"));
        Equal("Symbol with a style in its name is Symbol", "\u03B1", Text("/Subtype /Type1 /BaseFont /Symbol,Bold", "61"));
        Equal("a code the program gives a glyph of no telling name is unknown, not the standard's letter", "\uFFFDB", Text("/Subtype /Type1 /BaseFont /Own /FontDescriptor 5 0 R", "4142",
            "<< /Type /FontDescriptor /FontName /Own /Flags 32 /FontFile 6 0 R >>", HandMadePdf.Stream("", "%!PS-AdobeFont-1.0: Own\n/Encoding 256 array\ndup 65 /g23 put\ndup 66 /B put\nreadonly def\ncurrentfile eexec\n")));
        Equal("a name of a part of nothing is no character, and the text is read", "\uFFFDB", Text("/Subtype /Type1 /Encoding << /Differences [1 /_ /B] >>", "0102"));
    }

    /// <summary>The lists of standard names, checked against fonts that state both the names and the characters of their glyphs.</summary>
    private static void NameTables()
    {
        Equal("the CFF standard strings", 391, StandardGlyphNames.Cff.Length);
        Equal("the Macintosh glyph order", 258, StandardGlyphNames.Macintosh.Length);
        Check("a sample of the CFF strings is in its place", StandardGlyphNames.Cff[149] == "germandbls" && StandardGlyphNames.Cff[228] == "zcaron" && StandardGlyphNames.Cff[268] == "ffl"
            && StandardGlyphNames.Cff[378] == "Ydieresissmall");

        byte[] otf = FontFile("tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf");
        Agree("SourceSans3-Regular.otf", otf);
        foreach (string file in (string[])["LiberationSans-Regular.ttf", "IBMPlexSans-Regular.ttf", "IBMPlexSansCondensed-Regular.otf", "Spectral-Regular.ttf", "DMSerifDisplay-Regular.ttf"])
            Agree(file, FontFile("samples", "fonts", file));

        static void Agree(string file, byte[] data)
        {
            TrueTypeFont font = TrueTypeFont.Load(data);
            // Without its character map only the names are left to say what a glyph is.
            byte[] nameless = (byte[])data.Clone();
            int at = nameless.AsSpan(0, 1000).IndexOf("cmap"u8);
            nameless[at] = (byte)'x';
            EmbeddedTrueType names = EmbeddedTrueType.TryRead(nameless, _ => true)!, map = EmbeddedTrueType.TryRead(data, _ => true)!;
            var wrong = new List<string>();
            int named = 0;
            for (int c = 0x21; c < 0x180; c++)
            {
                if (font.GlyphIndex(c) is not (> 0 and int glyph) || c is >= 0x7F and <= 0xA0) continue;
                if (c is 0xB2 or 0xB3 or 0xB9) continue; // Source Sans calls ² "two.sups", a variant of 2
                string own = ((char)c).ToString();
                if (map.TextOfGlyph(glyph) is not { } mapped || (mapped != own && font.GlyphIndex(mapped[0]) != glyph)) wrong.Add($"{own} maps to {map.TextOfGlyph(glyph)}");
                if (names.TextOfGlyph(glyph) is not { } text) continue;
                named++;
                // One glyph can serve several characters, and is then named after one of them.
                if (text != own && (text.Length != 1 || font.GlyphIndex(text[0]) != glyph)) wrong.Add($"{own} is named {text}");
            }
            Check($"{file}: names and character map agree", wrong.Count == 0 && named > 150, $"{named} named; {string.Join(", ", wrong.Take(8))}");
        }
    }

    private static void CompositeFonts()
    {
        CidsThatAreNotGlyphNumbers();
        Equal("a predefined Unicode CMap", "Aあ😀", Text("/Subtype /Type0 /Encoding /UniJIS-UTF16-H", "00413042D83DDE00"));
        Equal("a UTF-32 CMap", "A😀", Text("/Subtype /Type0 /Encoding /UniJIS-UTF32-H", "000000410001F600"));

        TrueTypeFont liberation = TestData.Regular;
        string glyphs = Hex("Äiti €".Select(c => liberation.GlyphIndex(c)).ToArray());
        string file = Program(liberation.FileData.ToArray());
        const string font = "/Subtype /Type0 /BaseFont /ABCDEF+LiberationSans /Encoding /Identity-H /DescendantFonts [<< /Subtype /CIDFontType2 /FontDescriptor << /FontFile2 5 0 R >>";
        Equal("glyph numbers of an embedded TrueType font", "Äiti €", Text($"{font} >>]", glyphs, file));

        // CIDs 1 and 2 through a map to the glyphs of B and A.
        string map = Program([0, 0, 0, (byte)liberation.GlyphIndex('B'), 0, (byte)liberation.GlyphIndex('A')]);
        Equal("a map from CIDs to glyphs", "BA", Text($"{font} /CIDToGIDMap 6 0 R >>]", "00010002", file, map));

        byte[] otf = FontFile("tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf");
        TrueTypeFont source = TrueTypeFont.Load(otf);
        Equal("glyph names of a bare CFF font", "Äß", Text("/Subtype /Type0 /Encoding /Identity-H /DescendantFonts [<< /Subtype /CIDFontType0 /FontDescriptor << /FontFile3 5 0 R >> >>]",
            Hex(source.GlyphIndex('Ä'), source.GlyphIndex('ß')), Program(Cff(otf), "/Subtype /CIDFontType0C")));
    }

    /// <summary>A whole OpenType font whose CIDs are not its glyph numbers: the font's own table leads from one to the other.</summary>
    private static void CidsThatAreNotGlyphNumbers()
    {
        byte[] otf = CffSubsetTests.CidKeyedFile;
        TrueTypeFont face = TrueTypeFont.Load(otf);
        var cids = face.Cff!.GlyphsOfCids!.ToDictionary(p => p.Value, p => p.Key);
        const string text = "日本語 請求書";
        string codes = Hex(text.Select(c => cids[face.GlyphIndex(c)]).ToArray());
        Check("the test's CIDs are not glyph numbers", text.Any(c => cids[face.GlyphIndex(c)] != face.GlyphIndex(c)));
        Equal("CIDs of an OpenType font that numbers its glyphs otherwise", text, Text("/Subtype /Type0 /Encoding /Identity-H /DescendantFonts [<< /Subtype /CIDFontType0 /FontDescriptor << /FontFile3 5 0 R >> >>]",
            codes, Program(otf, "/Subtype /OpenType")));
    }

    /// <summary>The 'CFF ' table of an OpenType font, which is what a PDF embeds by itself.</summary>
    private static byte[] Cff(byte[] otf)
    {
        int record = otf.AsSpan(0, 1000).IndexOf("CFF "u8);
        int Number(int at) => otf[at] << 24 | otf[at + 1] << 16 | otf[at + 2] << 8 | otf[at + 3];
        return otf.AsSpan(Number(record + 8), Number(record + 12)).ToArray();
    }

    private static void EmbeddedSimpleFonts()
    {
        const string type1 = "/Subtype /Type1 /BaseFont /ABCDEF+Own /FontDescriptor << /Flags 4 /FontFile 5 0 R >>";
        Equal("a Type 1 font's own encoding", "Äß", Text(type1, "0102", HandMadePdf.Stream("",
            "%!PS-AdobeFont-1.0: Own\n/Encoding 256 array\n0 1 255 {1 index exch /.notdef put} for\ndup 1 /Adieresis put\ndup 2/germandbls put\nreadonly def\ncurrentfile eexec\ndup 1 /B put")));
        Equal("a Type 1 font that names the standard encoding", "A\uFB01", Text(type1, "41AE", HandMadePdf.Stream("", "/Encoding StandardEncoding def eexec")));
        Equal("differences on top of the font's own encoding", "BÄ", Text(type1 + " /Encoding << /Differences [1 /B] >>", "0102", HandMadePdf.Stream("",
            "/Encoding 256 array dup 1 /A put dup 2 /Adieresis put readonly def eexec")));
        string cff = Program(Cff(FontFile("tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf")), "/Subtype /Type1C");
        Equal("a CFF font's own encoding", "A’", Text("/Subtype /Type1 /FontDescriptor << /Flags 4 /FontFile3 5 0 R >>", "4127", cff));
        Equal("a TrueType font's own codes", "AÄ", Text("/Subtype /TrueType /FontDescriptor << /Flags 4 /FontFile2 5 0 R >>", "4180", Program(TestData.Regular.FileData.ToArray())));
    }

    private static void Unidentified()
    {
        PdfReader named = Open("/Subtype /Type1 /BaseFont /ABCDEF+Secret /Encoding << /Differences [1 /g1 /g2 /A] >>", "01020103");
        Equal("a character nothing identifies is U+FFFD", "\uFFFD\uFFFD\uFFFDA", named.ExtractText(0));
        PdfReadReport report = named.GetReadReport();
        Check("the read report names the font and counts the characters", !report.IsComplete && report.Issues is [{ Kind: PdfReadIssueKind.UnknownCharacters, PageIndex: 0, Count: 3, FontName: "Secret", Detail: null }]);
        Equal("a finding in words", "page index 0: 3 unidentified character(s) in font Secret", report.Issues[0].ToString());

        PdfReader composite = Open("/Subtype /Type0 /Encoding /Identity-H /DescendantFonts [<< /Subtype /CIDFontType2 >>]", "00010002");
        Equal("glyph numbers of a font that is not in the file", "\uFFFD\uFFFD", composite.ExtractText(0));
        Check("a font without a name", composite.GetReadReport(0).Issues is [{ FontName: null, Count: 2 }]);
        Equal("a symbolic font whose program does not tell is not read as Latin letters", "\uFFFD",
            Text("/Subtype /TrueType /FontDescriptor << /Flags 4 /FontFile2 5 0 R >>", "41", HandMadePdf.Stream("", "no font at all")));

        PdfReader content = PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", HandMadePdf.Stream("/Filter /NoSuchDecode", "x")));
        Check("content that cannot be decoded is reported", content.GetReadReport().Issues is [{ Kind: PdfReadIssueKind.UnreadableContent, Count: 1, FontName: null, Detail: { } why }] && why.Contains("NoSuchDecode"));

        foreach (string file in (string[])["arkki-2pages", "ghostscript", "libreoffice", "objstm", "uncompressed", "quartz-links"])
            Check($"{file}: everything is read", PdfReader.Open(TestData.Pdf(file)).GetReadReport().IsComplete, string.Join("; ", PdfReader.Open(TestData.Pdf(file)).GetReadReport().Issues));
        Throws<ArgumentOutOfRangeException>("a report of a page that is not there", () => named.GetReadReport(1));
    }

    /// <summary>A damaged font program costs its characters, never the page.</summary>
    private static void DamagedPrograms()
    {
        var random = new Random(14);
        byte[] ttf = TestData.Regular.FileData.ToArray(), cff = Cff(FontFile("tests", "Arkki.Tests", "Data", "Fonts", "SourceSans3-Regular.otf"));
        string? problem = null;
        for (int i = 0; i < 300 && problem is null; i++)
        {
            byte[] data = (byte[])(i % 2 == 0 ? ttf : cff).Clone();
            if (i % 5 == 0) data = data[..random.Next(data.Length)];
            // Most of the damage goes where the tables and their offsets are.
            for (int k = 0; k < 12 && data.Length > 0; k++) data[random.Next(k < 8 ? Math.Min(data.Length, 3000) : data.Length)] = (byte)random.Next(256);
            try { Read(data, i % 2 == 0); }
            catch (Exception e) { problem = $"round {i}: {e.GetType().Name}: {e.Message}"; }
        }
        Check("damaged font programs are read past", problem is null, problem);

        // A font of one table: 65 535 character maps that are all the same one, of a million parts that map nothing.
        // Each part is a turn of a loop, and they are counted, or this would take minutes.
        const int Maps = 65_535, Parts = 1_000_000;
        var hostile = new byte[28 + 4 + Maps * 8 + 16 + Parts * 12];
        void U32(int at, uint v) => System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(hostile.AsSpan(at), v);
        U32(0, 0x00010000);
        (hostile[5], hostile[12], hostile[13], hostile[14], hostile[15]) = (1, (byte)'c', (byte)'m', (byte)'a', (byte)'p');
        U32(20, 28);
        U32(24, (uint)hostile.Length - 28);
        (hostile[30], hostile[31]) = (0xFF, 0xFF);
        int map = 4 + Maps * 8;
        for (int i = 0; i < Maps; i++) { hostile[28 + 4 + i * 8 + 1] = 3; hostile[28 + 4 + i * 8 + 3] = 1; U32(28 + 4 + i * 8 + 4, (uint)map); }
        hostile[28 + map + 1] = 12;
        U32(28 + map + 12, Parts);
        for (int i = 0; i < Parts; i++) U32(28 + map + 16 + i * 12, 1);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        EmbeddedTrueType? spun = EmbeddedTrueType.TryRead(hostile, _ => true);
        spun?.GlyphOfCharacter('A');
        Check("a font's character maps are read within a budget", clock.Elapsed.TotalSeconds < 10, $"{clock.Elapsed.TotalSeconds:0} s");

        static void Read(byte[] data, bool trueType)
        {
            if (trueType)
            {
                EmbeddedTrueType? font = data.Length < 12 ? null : TryRead(data);
                for (int g = 0; g < 300; g++) { font?.TextOfGlyph(g); font?.GlyphOfCode(g); }
            }
            else CffNames.TryRead(data);
        }
        static EmbeddedTrueType? TryRead(byte[] data)
        {
            try { return EmbeddedTrueType.TryRead(data, _ => true); }
            catch (InvalidDataException) { return null; }
        }
    }
}
