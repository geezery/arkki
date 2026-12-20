using System.IO.Compression;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Pair kerning (GPOS in both pair formats and behind extension lookups, and the kern table) and standard
/// ligatures (GSUB), from the tables to the page; and the same tables damaged.
/// </summary>
internal static class ShapingTests
{
    private static readonly byte[] File = System.IO.File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));

    public static void Run()
    {
        TrueTypeFont regular = TestData.Regular;
        int G(int c) => regular.GlyphIndex(c);

        RealTables(regular, G);
        TrueTypeFont made = TrueTypeFont.Load(Synthetic(G));
        MadeTables(made, G);
        OnThePage(made);
        DamagedTables(G);
    }

    /// <summary>A font with hand-written tables: class pairs, glyph pairs behind an extension, and three ligatures.</summary>
    private static byte[] Synthetic(Func<int, int> G)
    {
        byte[] classes = FontBuilder.ClassPairs([G('A'), G('B'), G('C')], [G('A')], [G('V'), G('W')], -200);
        byte[] shadowed = FontBuilder.GlyphPairs((G('A'), G('V'), -50), (G('B'), G('V'), -30), (G('L'), G('T'), -90));
        byte[] extended = FontBuilder.Extension(2, FontBuilder.GlyphPairs((G('T'), G('o'), -120), (G('A'), G('V'), -10)));
        byte[] gpos = FontBuilder.LayoutTable("kern", (2, [classes, shadowed]), (9, [extended]));
        // The longer ligature comes first, as in a real font. "ffi" becomes '#', a glyph no text here uses otherwise.
        byte[] direct = FontBuilder.Ligatures(([G('f'), G('f'), G('i')], G('#')), ([G('f'), G('i')], G(0xFB01)));
        byte[] behind = FontBuilder.Extension(4, FontBuilder.Ligatures(([G('f'), G('l')], G(0xFB02))));
        byte[] gsub = FontBuilder.LayoutTable("liga", (4, [direct]), (7, [behind]));
        return new FontBuilder(File).With("GPOS", gpos).With("GSUB", gsub).Without("kern").Build();
    }

    private static void RealTables(TrueTypeFont regular, Func<int, int> G)
    {
        // Liberation Sans carries the same Latin pairs twice: in GPOS and in the old kern table. Two parsers, one answer.
        TrueTypeFont kernOnly = TrueTypeFont.Load(new FontBuilder(File).Without("GPOS").Build());
        TrueTypeFont neither = TrueTypeFont.Load(new FontBuilder(File).Without("GPOS", "kern").Build());
        Check("a font with GPOS has kerning", regular.Kerning is not null);
        Check("a font with only a kern table has kerning", kernOnly.Kerning is not null);
        Check("a font with neither has none", neither.Kerning is null);
        Check("Liberation Sans has no standard ligatures", regular.Ligatures is null);

        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,-:;'1234567890";
        int pairs = 0, differ = 0;
        foreach (char a in letters)
        {
            foreach (char b in letters)
            {
                int gpos = regular.Kerning!.Adjust(OpenTypeLayout.Latin, G(a), G(b)), kern = kernOnly.Kerning!.Adjust(OpenTypeLayout.Latin, G(a), G(b));
                if (gpos != 0) pairs++;
                if (gpos != kern) differ++;
            }
        }
        Check("GPOS kerns many pairs of letters", pairs > 50, pairs.ToString());
        Equal("the kern table gives the same values as GPOS", 0, differ);
        Check("AV is kerned tighter", regular.Kerning!.Adjust(OpenTypeLayout.Latin, G('A'), G('V')) < -50);
        Equal("Cyrillic text uses the lookups its script names, here the same ones", regular.Kerning.Adjust(OpenTypeLayout.Cyrillic, G('A'), G('V')),
            regular.Kerning.Adjust(OpenTypeLayout.Latin, G('A'), G('V')));

        List<ShapedGlyph> shaped = GlyphShaper.Shape(regular, "AVA", kerning: true, ligatures: true);
        Equal("shaping keeps one glyph per letter", 3, shaped.Count);
        Check("the kerning sits on the first glyph of a pair", shaped[0].Kern < 0 && shaped[1].Kern < 0 && shaped[2].Kern == 0);
        // The font does kern a space against A; Arkki does not, so that words measure the same alone and in a line.
        Check("the font kerns space and A", regular.Kerning.Adjust(OpenTypeLayout.Latin, G(' '), G('A')) != 0);
        Check("no kerning against a space", GlyphShaper.Shape(regular, "V A", true, false).All(g => g.Kern == 0));
        Check("no kerning when it is not asked for", GlyphShaper.Shape(regular, "AVA", false, true).All(g => g.Kern == 0));

        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(regular);
        double k = regular.Kerning.Adjust(OpenTypeLayout.Latin, G('A'), G('V')) * 10.0 / regular.UnitsPerEm;
        Check("kerned width is the plain width plus the pair's value", Math.Abs(font.Width("AV", 10, true, false) - (font.Width("AV", 10) + k)) < 1e-9);
        Equal("the public width never kerns", regular.Advance(G('A')) + regular.Advance(G('V')), (int)Math.Round(font.Width("AV", 1) * regular.UnitsPerEm));

        Equal("script of a word", OpenTypeLayout.Cyrillic, OpenTypeLayout.ScriptOf("12 Иван"));
        Equal("text without letters is shaped as Latin", OpenTypeLayout.Latin, OpenTypeLayout.ScriptOf("12,50 €"));
    }

    private static void MadeTables(TrueTypeFont made, Func<int, int> G)
    {
        KerningData kerning = made.Kerning!;
        int Pair(char a, char b) => kerning.Adjust(OpenTypeLayout.Latin, G(a), G(b));
        Equal("class pair plus the pair of the second lookup", -210, Pair('A', 'V'));
        Equal("class pair for another glyph of the second class", -200, Pair('A', 'W'));
        Equal("a covered glyph of class 0 ends the lookup with no kerning", 0, Pair('B', 'V'));
        Equal("a glyph the class table does not cover goes on to the next subtable", -90, Pair('L', 'T'));
        Equal("a pair behind an extension lookup", -120, Pair('T', 'o'));
        Equal("the advance is read past the placement field", -120, Pair('T', 'o'));
        Equal("an unknown pair", 0, Pair('o', 'T'));
        Equal("a script the font does not name uses Latin's lookups", -120, kerning.Adjust(OpenTypeLayout.Greek, G('T'), G('o')));

        string text = "office fit flat fi";
        List<ShapedGlyph> shaped = GlyphShaper.Shape(made, text, kerning: false, ligatures: true);
        Equal("ligatures: glyph count", text.Length - 5, shaped.Count);
        Check("ffi takes the longer ligature", shaped[1].Glyph == G('#') && shaped[1].Characters == 3 && text.Substring(shaped[1].Start, shaped[1].Length) == "ffi");
        Check("fi becomes one glyph", shaped[5].Glyph == G(0xFB01) && text.Substring(shaped[5].Start, shaped[5].Length) == "fi");
        Check("fl behind an extension lookup becomes one glyph", shaped[8].Glyph == G(0xFB02) && shaped[8].Characters == 2);
        Check("a ligature at the end of the text", shaped[^1].Glyph == G(0xFB01));
        Equal("no ligatures when they are not asked for", text.Length, GlyphShaper.Shape(made, text, true, false).Count);
        Equal("f at the end of the text stays f", G('f'), GlyphShaper.Shape(made, "ff", false, true)[^1].Glyph);
    }

    private static void OnThePage(TrueTypeFont made)
    {
        static string Content(PdfDocument d) => Encoding.Latin1.GetString(d.ToArray());
        PdfDocument New(out TextStyle style)
        {
            var d = new PdfDocument { Compression = CompressionLevel.NoCompression, Info = { CreationDate = TestData.Date } };
            style = new TextStyle(new FontFamily(d.AddFont(made), d.AddFont(TestData.Bold)), 10);
            return d;
        }
        const string text = "AVATAR To fit office flat";

        PdfDocument off = New(out TextStyle plain);
        new FlowDocument { Content = new TextBlock(text, plain) }.RenderTo(off);
        string offContent = Content(off);
        Check("kerning and ligatures are off by default", !offContent.Contains(" TJ") && !offContent.Contains("] TJ"));
        PdfDocument viaCanvas = New(out TextStyle canvasStyle);
        new FlowDocument { Content = new Custom(20, (c, x, y, _) => { c.SetFillColor(Color.Black); c.Text(canvasStyle.Font, 10, x, y + TextFragmentBaseline(canvasStyle), text); }) }.RenderTo(viaCanvas);
        Check("a paragraph without them is drawn exactly as the canvas draws text", offContent == Content(viaCanvas));

        PdfDocument on = New(out TextStyle body);
        TextStyle shaped = body with { Kerning = true, Ligatures = true };
        new FlowDocument { Content = new TextBlock(text, shaped) }.RenderTo(on);
        byte[] pdf = on.ToArray();
        string content = Encoding.Latin1.GetString(pdf);
        Check("kerned text is written with TJ", content.Contains("] TJ"));
        Check("tighter kerning is a positive TJ number", content.Contains($"> {210 * 1000.0 / made.UnitsPerEm:0.####}".Replace(',', '.') + " <"), content[..Math.Min(content.Length, 600)]);
        string extracted = PdfReader.Open(pdf).ExtractText(0);
        Check("ligated and kerned text reads back as its letters", extracted.Contains(text), extracted);
        External.QpdfClean("kerned and ligated text", pdf);
        string? poppler = External.PopplerText(pdf);
        if (poppler is not null) Check("poppler reads the letters behind the ligatures", poppler.Contains(text), poppler);

        // Kerning changes what fits on a line; that is why it is opt-in.
        PdfFont font = shaped.Font;
        double kerned = font.Width("AVAVAV", 10, true, false), unkerned = font.Width("AVAVAV", 10);
        Check("kerned text is narrower", kerned < unkerned - 1);
        double room = 2 * kerned + font.Width(" ", 10) + 0.01;
        Equal("kerned words fit where plain ones wrap", "1 2",
            $"{TextWrapper.Wrap([new TextSpan("AVAVAV AVAVAV", shaped)], room).Count} {TextWrapper.Wrap([new TextSpan("AVAVAV AVAVAV", body)], room).Count}");
        var twoSpans = TextWrapper.Wrap([new TextSpan("AVA", shaped), new TextSpan("VAV AVAVAV", shaped)], room);
        Equal("a word given in two spans is kerned across them", 1, twoSpans.Count);
        Equal("ligated text is as wide as its ligature glyphs", font.Width("o#ce", 10), font.Width("office", 10, false, true));
        var hard = TextWrapper.Wrap([new TextSpan("AVAVAVAVAVAVAVAVAVAVAVAV", shaped)], 40);
        Check("a long kerned word broken by character fills its lines", hard.Count > 1 && hard.All(l => l.Pieces.Sum(p => p.Width) <= 40.001)
            && hard.Take(hard.Count - 1).All(l => l.Pieces.Sum(p => p.Width) > 40 - 8));

        // Justified, right-aligned and hyphenated lines are measured the same way they are drawn.
        PdfDocument flow = New(out TextStyle flowBody);
        TextStyle flowShaped = flowBody with { Kerning = true, Ligatures = true };
        string paragraph = string.Join(" ", Enumerable.Repeat("AVATAR office To WAVE fit flat Tomorrow", 12));
        new FlowDocument
        {
            Content = new Column(new TextBlock(paragraph, flowShaped, HAlign.Justify), new TextBlock("To AVATAR", flowShaped, HAlign.Right),
                new ListBlock(flowShaped, ListMarker.Number).Add("AVATAR office")) { Spacing = 6 },
        }.RenderTo(flow);
        byte[] flowPdf = flow.ToArray();
        Check("a justified kerned paragraph reads back whole", Squash(PdfReader.Open(flowPdf).ExtractText(0)).Contains(Squash(paragraph)));
        External.QpdfClean("justified kerned text", flowPdf);
        string? bbox = External.Run("pdftotext", flowPdf, "-bbox", "{file}", "-")?.Output;
        if (bbox is not null)
        {
            var ends = System.Text.RegularExpressions.Regex.Matches(bbox, "xMax=\"([\\d.]+)\"").Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            double edge = PageSize.A4.Width - new FlowDocument { Content = new Spacer(0) }.Margins.Right;
            Check("kerned lines end at the right edge, not past it", ends.Max() < edge + 0.6 && ends.Count(e => Math.Abs(e - edge) < 0.6) >= 3, $"{ends.Max()} vs {edge}");
        }
    }

    private static double TextFragmentBaseline(TextStyle style) =>
        (style.LineAdvance - (style.Font.Ascent - style.Font.Descent) * style.Size) / 2 + style.Font.Ascent * style.Size;

    private static string Squash(string s) => string.Concat(s.Where(c => !char.IsWhiteSpace(c)));

    private static void DamagedTables(Func<int, int> G)
    {
        // Mutations inside the three tables: the font still loads, and shaping gives a result or InvalidDataException.
        var failures = new List<string>();
        int damaged = 0, cases = 0;
        var work = Task.Run(() =>
        {
            var rng = new Random(20261220);
            foreach (byte[] seed in (byte[][])[File, Synthetic(G), new FontBuilder(File).Without("GPOS").Build()])
            {
                var ranges = TableRanges(seed).Where(t => t.Tag is "GPOS" or "GSUB" or "kern").ToList();
                for (int i = 0; i < 400; i++)
                {
                    byte[] mutated = (byte[])seed.Clone();
                    var (_, offset, length) = ranges[rng.Next(ranges.Count)];
                    // Mostly the head of the table, where the offsets and counts are.
                    int span = rng.Next(3) == 0 ? length : Math.Min(length, 160);
                    for (int j = rng.Next(1, 5); j > 0; j--)
                        mutated[offset + rng.Next(span)] = rng.Next(4) switch { 0 => 0xFF, 1 => 0, _ => (byte)rng.Next(256) };
                    cases++;
                    if (Shape(mutated) is { } problem) { if (problem.Length == 0) damaged++; else if (failures.Count < 5) failures.Add(problem); }
                }
            }
            foreach (var (name, table, data) in Traps(G))
            {
                string? problem = Shape(new FontBuilder(File).Without("GPOS", "GSUB", "kern").With(table, data).Build());
                Check($"font trap: {name}", problem is null or "", problem);
            }
        });
        Check("mutated font tables end in time", work.Wait(TimeSpan.FromSeconds(120)));
        Check($"{cases} mutated kerning and ligature tables give a result or InvalidDataException", failures.Count == 0, string.Join("\n", failures));
        Check("some of the mutations were caught as damage", damaged > 10, damaged.ToString());

        // The damage shows when the table is first asked for, and again every time after.
        byte[] broken = new FontBuilder(File).With("GPOS", [0, 1, 0, 0, 0, 10, 0, 10, 0, 10, 0xFF, 0xFF, 0xFF]).Build();
        TrueTypeFont font = TrueTypeFont.Load(broken);
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(font), doc.AddFont(font)), 10) { Kerning = true };
        Throws<InvalidDataException>("a damaged GPOS table fails when kerning is used", () => new TextBlock("AV", style).Layout(100, 100));
        Throws<InvalidDataException>("and fails the same way the second time", () => new TextBlock("AV", style).Layout(100, 100));
        Equal("the same font without kerning lays out", LayoutStatus.Full, new TextBlock("AV", style with { Kerning = false }).Layout(100, 100).Status);
    }

    /// <summary>Null for a result, "" for a documented exception, else a description of what went wrong.</summary>
    private static string? Shape(byte[] fontFile)
    {
        try
        {
            TrueTypeFont font = TrueTypeFont.Load(fontFile);
            GlyphShaper.Shape(font, "AVATAR To fit office flat WAVE. Ту Ау 11", kerning: true, ligatures: true);
            return null;
        }
        catch (InvalidDataException) { return ""; }
        catch (NotSupportedException) { return ""; }
        catch (Exception e) { return $"{e.GetType().Name}: {e.Message}"; }
    }

    private static IEnumerable<(string Tag, int Offset, int Length)> TableRanges(byte[] font)
    {
        int count = font[4] << 8 | font[5];
        for (int i = 0; i < count; i++)
        {
            int rec = 12 + i * 16;
            yield return (Encoding.ASCII.GetString(font, rec, 4),
                (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(rec + 8)), (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(rec + 12)));
        }
    }

    private static IEnumerable<(string Name, string Table, byte[] Data)> Traps(Func<int, int> G)
    {
        yield return ("a GPOS table of 0xFF", "GPOS", Enumerable.Repeat((byte)0xFF, 70_000).ToArray());
        yield return ("a GPOS header and nothing else", "GPOS", [0, 1, 0, 0, 0, 10, 0, 10, 0, 10]);
        yield return ("an empty GSUB table", "GSUB", []);
        yield return ("a kern table that claims 65535 subtables", "kern", [0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 1, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0]);
        yield return ("a kern table cut inside its pairs", "kern", FontBuilder.KernTable((G('A'), G('V'), -100), (G('T'), G('o'), -80))[..^5]);

        // One subtable of 3000 pairs behind 30000 offsets: the table is small, the work it asks for is not.
        var same = new FontBuilder.Bytes().U16(1).U16(0).U16(10).U16(28).U16(40);
        same.U16(1).Ascii("latn").U16(8).U16(4).U16(0).U16(0).U16(0xFFFF).U16(1).U16(0);
        same.U16(1).Ascii("kern").U16(8).U16(0).U16(1).U16(0);
        same.U16(1).U16(4).U16(2).U16(0).U16(30_000);
        for (int i = 0; i < 30_000; i++) same.U16(6 + 60_000);
        same.Raw(FontBuilder.GlyphPairs([.. Enumerable.Range(0, 3000).Select(i => (G('A'), 100 + i, -1))]));
        yield return ("one subtable used by 30000 offsets", "GPOS", same.ToArray());

        // A class definition whose ranges each cover every glyph.
        var classes = new FontBuilder.Bytes().U16(2).U16(16 + 8).U16(4).U16(0).U16(16 + 8 + 10).U16(16 + 8 + 10).U16(2).U16(2);
        classes.U16(0).U16(0).U16(0).U16(-5);
        classes.U16(2).U16(1).U16(0).U16(0xFFFF).U16(0);
        classes.U16(2).U16(60_000);
        for (int i = 0; i < 60_000; i++) classes.U16(0).U16(0xFFFF).U16(1);
        yield return ("class ranges that each cover every glyph", "GPOS", FontBuilder.LayoutTable("kern", (2, [classes.ToArray()])));

        // A class matrix of 65535 x 65535 values in a table of a few bytes.
        var matrix = new FontBuilder.Bytes().U16(2).U16(16).U16(4).U16(0).U16(22).U16(22).U16(0xFFFF).U16(0xFFFF);
        matrix.U16(1).U16(1).U16(5).U16(1).U16(5).U16(0).U16(0);
        yield return ("a class matrix larger than the table", "GPOS", FontBuilder.LayoutTable("kern", (2, [matrix.ToArray()])));

        yield return ("a ligature with no components", "GSUB", FontBuilder.LayoutTable("liga", (4, [Zeroed(FontBuilder.Ligatures(([G('f'), G('i')], G('#'))), 14)])));
        yield return ("an extension that points past the table", "GSUB", FontBuilder.LayoutTable("liga", (7, [[0, 1, 0, 4, 0x7F, 0xFF, 0xFF, 0xFF]])));
        yield return ("an extension that points at itself", "GPOS", FontBuilder.LayoutTable("kern", (9, [[0, 1, 0, 2, 0, 0, 0, 0]])));
    }

    /// <summary>The bytes with the 16-bit number at <paramref name="at"/> set to zero.</summary>
    private static byte[] Zeroed(byte[] data, int at)
    {
        byte[] copy = (byte[])data.Clone();
        copy[at] = copy[at + 1] = 0;
        return copy;
    }
}
