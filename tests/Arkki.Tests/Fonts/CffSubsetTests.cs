using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Subsets of fonts with CFF outlines, made from a name-keyed font and a CID-keyed one whose character ids are not its
/// glyph numbers (Data/Fonts/README.md).
/// </summary>
internal static class CffSubsetTests
{
    private const string Latin = "CFF Ääkköset 123 fi & ½", Japanese = "Lasku 日本語 請求書 カナ Äö";

    public static readonly byte[] NameKeyedFile = Read("SourceSans3-Regular.otf"), CidKeyedFile = Read("ArkkiTestCid-Regular.otf");

    private static byte[] Read(string file) => File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Fonts", file));

    public static void Run()
    {
        Tables();
        Switch();
        OutlinesAreKept();
        SameAsWhole();
        IdsThatAreNotGlyphNumbers();
        UsageSaysWhatIsEmbedded();
        FieldFont();
        Damaged();
    }

    private static byte[] Draw(TrueTypeFont face, string text, bool subset, double size = 20)
    {
        var doc = new PdfDocument { SubsetCffFonts = subset, Info = { CreationDate = TestData.Date } };
        doc.AddPage(300, 60).Canvas.Text(doc.AddFont(face), size, 20, 40, text);
        return doc.ToArray();
    }

    /// <summary>The first page's font: its descendant and its embedded program.</summary>
    private static (string BaseFont, string? Subtype, byte[] Program) Embedded(byte[] pdf)
    {
        PdfReader r = PdfReader.Open(pdf);
        var resources = (PdfDict)r.Resolve(r.Pages[0].Resources)!;
        var fonts = (PdfDict)r.Resolve(resources.Get("Font"))!;
        var font = (PdfDict)r.Resolve(fonts.Entries.First().Value)!;
        var cid = (PdfDict)r.Resolve(((PdfArray)r.Resolve(font.Get("DescendantFonts"))!).Items[0])!;
        var descriptor = (PdfDict)r.Resolve(cid.Get("FontDescriptor"))!;
        var stream = (PdfStream)r.Resolve(descriptor.Get("FontFile3"))!;
        return (((PdfName)r.Resolve(cid.Get("BaseFont"))!).Encoded, (r.Resolve(stream.Get("Subtype")) as PdfName)?.Encoded, StreamDecoder.Decode(stream, r.Resolve));
    }

    private static void Tables()
    {
        CffTable name = TrueTypeFont.Load(NameKeyedFile).Cff!, cid = TrueTypeFont.Load(CidKeyedFile).Cff!;
        Check("the name-keyed font is read", name is { IsCidKeyed: false, HasIdentityCharset: true, Fonts.Count: 1 } && name.CharStrings.Count == TrueTypeFont.Load(NameKeyedFile).GlyphCount);
        Check("the CID-keyed font is read, and its ids are not its glyph numbers", cid is { IsCidKeyed: true, HasIdentityCharset: false, Fonts.Count: > 1 } && cid.CharStrings.Count == TrueTypeFont.Load(CidKeyedFile).GlyphCount);
        Check("a TrueType font has no CFF table", TestData.Regular.Cff is null);
    }

    private static void Switch()
    {
        TrueTypeFont face = TrueTypeFont.Load(NameKeyedFile);
        byte[] whole = Draw(face, Latin, subset: false), subset = Draw(face, Latin, subset: true);
        var (wholeName, wholeType, wholeProgram) = Embedded(whole);
        Check("without the switch the whole font is embedded, as in 1.2.2", wholeType == "OpenType" && wholeName == "SourceSans3-Regular" && wholeProgram.AsSpan().SequenceEqual(NameKeyedFile), wholeType);
        var (name, type, program) = Embedded(subset);
        Check("a subset is a bare CFF program under a tagged name", type == "CIDFontType0C" && name.Length > 7 && name[6] == '+' && name.EndsWith("SourceSans3-Regular", StringComparison.Ordinal), $"{type} {name}");
        Check("the program has the name the PDF gives it", Encoding.Latin1.GetString(program).Contains(name));
        Check("a subset is a small part of the font", subset.Length < 12_000 && whole.Length > 150_000, $"{subset.Length} of {whole.Length} bytes");
        Console.WriteLine($"      sizes: one line in {name[7..]}: {whole.Length} bytes with the whole font, {subset.Length} with its subset");
        Check("a subset is deterministic", subset.AsSpan().SequenceEqual(Draw(TrueTypeFont.Load(NameKeyedFile), Latin, subset: true)));

        // The switch is for CFF fonts alone.
        Check("a TrueType font is written the same with the switch on", Draw(TestData.Regular, "Hello", true).AsSpan().SequenceEqual(Draw(TestData.Regular, "Hello", false)));
        // A document that adds the font and draws nothing with it embeds nothing.
        var unused = new PdfDocument { SubsetCffFonts = true };
        unused.AddFont(face);
        unused.AddPage();
        Check("a CFF font that draws nothing is not embedded", unused.ToArray().Length < 2000);
        // A document saved again after more was drawn has the new glyphs too.
        var again = new PdfDocument { SubsetCffFonts = true, Info = { CreationDate = TestData.Date } };
        PdfFont font = again.AddFont(face);
        PdfPage page = again.AddPage(300, 60);
        page.Canvas.Text(font, 20, 20, 40, "CFF");
        byte[] first = again.ToArray();
        page.Canvas.Text(font, 20, 150, 40, "xyz");
        byte[] second = again.ToArray();
        Check("a second save has the glyphs drawn since the first", Kept(Embedded(second).Program).Count == Kept(Embedded(first).Program).Count + 3);
    }

    /// <summary>The glyphs of a program that are more than an empty charstring.</summary>
    private static List<int> Kept(byte[] program)
    {
        CffTable t = CffTable.TryRead(program)!;
        return [.. Enumerable.Range(0, t.CharStrings.Count).Where(g => !t.CharStrings[g].SequenceEqual("\u000E"u8))];
    }

    /// <summary>
    /// Read back, the subset has the source's own bytes for every drawn glyph, under the same number and with the same
    /// private values, every subroutine a kept glyph calls is the source's, and nothing else is there.
    /// </summary>
    private static void OutlinesAreKept()
    {
        foreach (var (file, text) in new[] { (NameKeyedFile, Latin), (CidKeyedFile, Japanese) })
        {
            TrueTypeFont face = TrueTypeFont.Load(file);
            string name = face.PostScriptName;
            CffTable source = face.Cff!;
            CffTable? subset = CffTable.TryRead(Embedded(Draw(face, text, subset: true)).Program);
            Check($"{name}: the subset reads back, with a glyph's number as its id", subset is { IsCidKeyed: true, HasIdentityCharset: true });
            if (subset is null) continue;
            int[] drawn = [.. text.EnumerateRunes().Select(r => face.GlyphIndex(r.Value)).Append(0).Distinct().Order()];
            Check($"{name}: the subset's top dictionary begins with Adobe-Identity-0", subset.Top.Entries[0].Operator == CffDict.Ros && subset.Top.Integers(CffDict.Ros) is [391, 392, 0]);
            Equal($"{name}: nothing follows the last drawn glyph", drawn[^1] + 1, subset.CharStrings.Count);
            Check($"{name}: every drawn glyph is the source's", drawn.All(g => subset.CharStrings[g].SequenceEqual(source.CharStrings[g])));
            Check($"{name}: every other glyph is empty", Enumerable.Range(0, subset.CharStrings.Count).Except(drawn).All(g => subset.CharStrings[g] is [14]));
            Check($"{name}: a glyph has the private values it had", drawn.All(g => SamePrivate(source.Fonts[source.FontOf(g)].Private, subset.Fonts[subset.FontOf(g)].Private)));
            Check($"{name}: font dictionaries nothing uses are left out", subset.Fonts.Count == drawn.Select(source.FontOf).Distinct().Count());

            CffSubroutines before = CffSubroutines.Find(source, drawn)!, after = CffSubroutines.Find(subset, drawn)!;
            Check($"{name}: the same subroutines are called", before.Global.AsSpan().SequenceEqual(after.Global));
            Check($"{name}: a called subroutine is the source's and the others are empty",
                Enumerable.Range(0, source.GlobalSubrs.Count).All(i => after.Global[i] ? subset.GlobalSubrs[i].SequenceEqual(source.GlobalSubrs[i]) : subset.GlobalSubrs[i] is [11]));
            Check($"{name}: so are the local ones", drawn.All(g =>
            {
                int from = source.FontOf(g), to = subset.FontOf(g);
                CffIndex was = source.Fonts[from].Subrs, now = subset.Fonts[to].Subrs;
                return was.Count == now.Count && Enumerable.Range(0, was.Count).All(i => before.Local[from][i] == after.Local[to][i]
                    && (after.Local[to][i] ? now[i].SequenceEqual(was[i]) : now[i] is [11]));
            }));
        }

        static bool SamePrivate(CffDict a, CffDict b)
        {
            var x = a.Entries.Where(e => e.Operator != CffDict.Subrs).ToList();
            var y = b.Entries.Where(e => e.Operator != CffDict.Subrs).ToList();
            return x.Count == y.Count && x.Zip(y).All(p => p.First.Operator == p.Second.Operator && p.First.Operands.Span.SequenceEqual(p.Second.Operands.Span));
        }
    }

    private static void SameAsWhole()
    {
        TrueTypeFont face = TrueTypeFont.Load(NameKeyedFile);
        byte[] whole = Draw(face, Latin, subset: false), subset = Draw(face, Latin, subset: true);
        External.QpdfClean("CFF whole font", whole);
        External.QpdfClean("CFF subset", subset);
        Check("the text is the same from the subset and the whole font", PdfReader.Open(subset).ExtractText(0) == PdfReader.Open(whole).ExtractText(0) && PdfReader.Open(subset).ExtractText(0).Contains(Latin));
        if (External.PopplerText(whole) is { } expected) Equal("poppler reads the same text from both", expected, External.PopplerText(subset));
        if (External.Render(whole, 150) is { } a && External.Render(subset, 150) is { } b)
            Check("the subset draws the page the whole font draws, pixel for pixel", a.Rgb.AsSpan().SequenceEqual(b.Rgb) && a.Rgb.Count(p => p < 128) > 500);
        if (External.Run("pdffonts", subset, "{file}") is { } fonts)
            Check("poppler sees an embedded subset", fonts.Output.Contains("CID Type 0C") && !fonts.Output.Contains("(OT)") && fonts.Output.Contains("yes yes yes"), fonts.Output);
    }

    /// <summary>
    /// The pages hold glyph numbers, and a CID-keyed font's own table says which glyph an id is. 1.2.2 embedded such a
    /// font whole, and viewers that follow the table drew other glyphs or none; so this font is subset unasked.
    /// </summary>
    private static void IdsThatAreNotGlyphNumbers()
    {
        TrueTypeFont face = TrueTypeFont.Load(CidKeyedFile);
        byte[] pdf = Draw(face, Japanese, subset: false);
        Equal("a font whose ids are not its glyph numbers is subset unasked", "CIDFontType0C", Embedded(pdf).Subtype);
        Check("and as with the switch on", pdf.AsSpan().SequenceEqual(Draw(face, Japanese, subset: true)));
        External.QpdfClean("CID-keyed CFF subset", pdf);
        if (External.PopplerText(pdf) is { } text) Check("poppler reads the Japanese text", text.Contains(Japanese), text);
        // 日本語 is drawn between x = 82 and 142; the space it once was is white.
        if (External.Render(pdf, 72) is { } px)
            Check("the Japanese characters are drawn", Enumerable.Range(20, 25).Sum(y => Enumerable.Range(84, 50).Count(x => px.Rgb[(y * px.Width + x) * 3] < 128)) > 100);
    }

    private static void UsageSaysWhatIsEmbedded()
    {
        TrueTypeFont name = TrueTypeFont.Load(NameKeyedFile), cid = TrueTypeFont.Load(CidKeyedFile);
        // A table that cannot be read cannot be subset: the font is embedded whole although a subset is asked for.
        byte[] broken = (byte[])NameKeyedFile.Clone();
        int at = Encoding.Latin1.GetString(broken, 0, 400).IndexOf("CFF ", StringComparison.Ordinal);
        broken.AsSpan(BinaryPrimitives.ReadInt32BigEndian(broken.AsSpan(at + 8)), 64).Fill(0xFF);

        foreach (var (what, face, text, set, expected) in new (string, TrueTypeFont, string, Action<PdfDocument>, bool)[]
        {
            ("a CFF font", name, Latin, _ => { }, false),
            ("a CFF font with SubsetCffFonts", name, Latin, d => d.SubsetCffFonts = true, true),
            ("a CFF font in PDF/A", name, Latin, d => d.PdfA = PdfAProfile.A2b, true),
            ("a CFF font whose ids are not its glyph numbers", cid, Japanese, _ => { }, true),
            ("a CFF font that cannot be subset", TrueTypeFont.Load(broken), Latin, d => d.SubsetCffFonts = true, false),
        })
        {
            var doc = new PdfDocument { Info = { CreationDate = TestData.Date, Title = "Usage" } };
            set(doc);
            doc.AddPage(300, 60).Canvas.Text(doc.AddFont(face), 20, 20, 40, text);
            bool before = doc.FontUsage[0].IsSubset;
            bool embedded = Embedded(doc.ToArray()).Subtype == "CIDFontType0C";
            Check($"{what}: IsSubset is {expected}, and so is the file", before == expected && embedded == expected && doc.FontUsage[0].IsSubset == expected, $"before {before}, file {embedded}");
        }
    }

    private static void FieldFont()
    {
        byte[] Form(bool subset)
        {
            var doc = new PdfDocument { SubsetCffFonts = subset, Info = { CreationDate = TestData.Date } };
            doc.Form.FieldFont = TrueTypeFont.Load(NameKeyedFile);
            doc.AddPage(300, 100).AddTextField("name", 20, 20, 200, 20, "Čapek");
            return doc.ToArray();
        }
        byte[] pdf = Form(true);
        Check("the form's own font is subset too", pdf.Length < 12_000 && Form(false).Length > 150_000, pdf.Length + " bytes");
        External.QpdfClean("form with a CFF subset", pdf);
    }

    /// <summary>
    /// A damaged CFF table is found when the document is saved, and is no error: the font is embedded whole, as it was
    /// before there were subsets. Whatever is read of it ends in a moment.
    /// </summary>
    private static void Damaged()
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n * 2 : 400;
        var rng = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int s) ? s : 23);
        int bad = 0, whole = 0, subsets = 0;
        double slowest = 0;
        foreach (var (file, text) in new[] { (NameKeyedFile, Latin), (CidKeyedFile, Japanese) })
        {
            int at = Encoding.Latin1.GetString(file, 0, 400).IndexOf("CFF ", StringComparison.Ordinal);
            int table = file[at + 8] << 24 | file[at + 9] << 16 | file[at + 10] << 8 | file[at + 11];
            int length = file[at + 12] << 24 | file[at + 13] << 16 | file[at + 14] << 8 | file[at + 15];
            for (int i = 0; i < iterations; i++)
            {
                byte[] m = (byte[])file.Clone();
                // Half the time near the start, where the dictionaries and the offsets are.
                int span = i % 2 == 0 ? Math.Min(length, 600) : length;
                for (int k = rng.Next(1, 12); k > 0; k--) m[table + rng.Next(span)] = (byte)rng.Next(256);
                var watch = Stopwatch.StartNew();
                try
                {
                    var doc = new PdfDocument { SubsetCffFonts = true, Compression = System.IO.Compression.CompressionLevel.NoCompression };
                    doc.AddPage(300, 60).Canvas.Text(doc.AddFont(TrueTypeFont.Load(m)), 20, 20, 40, text);
                    if (Embedded(doc.ToArray()).Subtype == "OpenType") whole++;
                    else subsets++;
                }
                catch (Exception e) { if (bad++ < 3) Console.WriteLine("  damaged CFF: " + e.GetType().Name + " " + e.Message); }
                slowest = Math.Max(slowest, watch.Elapsed.TotalSeconds);
            }
        }
        Equal($"{iterations * 2} fonts with a damaged CFF table are saved, as a subset or whole", 0, bad);
        Check("both ways were taken", whole > 0 && subsets > 0, $"{whole} whole, {subsets} subsets");
        Check("no damaged font takes long", slowest < 5, slowest + " s");

        // A subroutine that calls itself has no end. A drawn glyph's own is overwritten to do so.
        byte[] looped = TrueTypeFontTests.Table(NameKeyedFile, "CFF ");
        CffTable sound = CffTable.TryRead(looped)!;
        int[] glyphs = [.. Enumerable.Range(1, 200)];
        int called = Enumerable.Range(0, sound.GlobalSubrs.Count).First(i => CffSubroutines.Find(sound, glyphs)!.Global[i] && sound.GlobalSubrs[i].Length >= 12);
        int number = called - 107; // the bias of a font with fewer than 1240 subroutines
        ((byte[])[28, (byte)(number >> 8), (byte)number, 29]).CopyTo(looped, looped.AsSpan().IndexOf(sound.GlobalSubrs[called].ToArray()));
        Check("a subroutine that calls itself is found out", CffSubroutines.Find(CffTable.TryRead(looped)!, glyphs) is null);
        Check("a table cut anywhere is refused and does not throw", Enumerable.Range(0, 300).All(i => CffTable.TryRead(TrueTypeFontTests.Table(CidKeyedFile, "CFF ")[..(i * 7)]) is null));
    }
}
