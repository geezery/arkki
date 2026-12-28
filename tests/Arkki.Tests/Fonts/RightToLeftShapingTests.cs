using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Arabic and Hebrew letters: the forms they take, ligatures, marks on their letters, and fonts whose tables are damaged.</summary>
internal static class RightToLeftShapingTests
{
    private static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", name + ".ttf"));

    public static void Run()
    {
        TrueTypeFont amiri = TrueTypeFont.Load(Bytes("Amiri-Regular")), plex = TrueTypeFont.Load(Bytes("IBMPlexSansArabic-Regular")), hebrew = TrueTypeFont.Load(Bytes("IBMPlexSansHebrew-Regular"));
        Forms(plex);
        Marks(amiri, plex, hebrew);
        Reference(amiri, plex, hebrew);
        MarkOrder(amiri, plex, TestData.Regular);
        Joiners(amiri, plex);
        LikeHarfBuzz(amiri, plex, hebrew, TestData.Regular);
        Languages(amiri, plex);
        OnThePage();
        Audited(amiri, plex);
        Damaged("Amiri-Regular", "بِسْمِ ٱللَّهِ لا كَلِمَاتٌ");
        Damaged("IBMPlexSansArabic-Regular", "بِسْمِ ٱللَّهِ لا كَلِمَاتٌ");
        Damaged("IBMPlexSansHebrew-Regular", "בְּרֵאשִׁית בָּרָא");
    }

    /// <summary>Cases that a review of the shaping found.</summary>
    private static void Audited(TrueTypeFont amiri, TrueTypeFont plex)
    {
        // Hebrew before Arabic in one run: each stretch is shaped as its own script, so the Arabic is joined as it is alone.
        List<PlacedGlyph> alone = RightToLeftShaper.Shape(plex, "مرحبا"), mixed = RightToLeftShaper.Shape(plex, "\u05E9 مرحبا");
        Check("Arabic after Hebrew is shaped as Arabic", mixed.Count == alone.Count + 2 && mixed.Take(alone.Count).Select(g => g.Glyph).SequenceEqual(alone.Select(g => g.Glyph))
            && mixed.Take(alone.Count).Select(g => g.Start - 2).SequenceEqual(alone.Select(g => g.Start)), $"{string.Join(' ', mixed.Select(g => g.Glyph))} | {string.Join(' ', alone.Select(g => g.Glyph))}");
        Equal("every character of both stretches belongs to a glyph", 7, mixed.Sum(g => g.Length));

        // A sign that stands in the line and joins nothing: the letters on its two sides do not reach for each other.
        Check("the end of an ayah parts the letters around it", Glyphs(amiri, "ب\u06DDب") is [var last, _, var first] && last == Glyphs(amiri, "ب")[0] && first == last, string.Join(' ', Glyphs(amiri, "ب\u06DDب")));

        // A word with its vowel signs, whose letters make a ligature with a sign inside: read back as it was written.
        foreach (var (name, face) in new[] { ("Amiri", amiri), ("Plex", plex) })
        {
            var doc = new PdfDocument();
            doc.AddPage(300, 100).Canvas.Text(doc.AddFont(face), 24, 20, 60, "سَلَام عَلَيْكُم");
            PdfReader reader = PdfReader.Open(doc.ToArray());
            Equal($"{name}: a word with vowel signs is read back whole", "سَلَام عَلَيْكُم", reader.ExtractText(0));
            Equal($"{name}: and found", 1, reader.SearchText("سَلَام").Count);
        }

        // A line is as wide as its words and the spaces between them: lines are broken by that sum.
        foreach (var (name, face) in new[] { ("Amiri", amiri), ("Plex", plex) })
        {
            var doc = new PdfDocument();
            PdfFont font = doc.AddFont(face);
            string[] words = ["این", "کتاب", "که", "گفت", "لا"];
            Close($"{name}: words measure the same alone and in a line", words.Sum(w => font.Width(w, 20)) + (words.Length - 1) * font.Width(" ", 20), font.Width(string.Join(' ', words), 20), 0.001);
        }
    }

    private static int[] Glyphs(TrueTypeFont face, string text) => [.. RightToLeftShaper.Shape(face, text).Select(g => g.Glyph)];

    private static void Forms(TrueTypeFont plex)
    {
        int alone = Glyphs(plex, "ب")[0];
        int[] three = Glyphs(plex, "ببب"), broken = Glyphs(plex, "ب\u200Cب"), reaching = Glyphs(plex, "ب\u200D");
        Check("a letter has four forms", new[] { alone, three[0], three[1], three[2] }.Distinct().Count() == 4);
        Check("a non-joiner keeps letters apart, and is not drawn", broken.Length == 2 && broken[0] == alone && broken[1] == alone);
        Check("a joiner makes a letter reach out", reaching.Length == 1 && reaching[0] == three[2]);
        Check("a letter that joins only backwards starts anew after it", Glyphs(plex, "دب") is var after && after[0] == alone);
        Check("a vowel sign does not part letters", Glyphs(plex, "بَب").Contains(three[2]));
        Equal("lam and alef are one glyph", 1, Glyphs(plex, "لا").Length);
        PlacedGlyph ligature = RightToLeftShaper.Shape(plex, "لا")[0];
        Equal("a ligature stands for both letters", (0, 2), (ligature.Start, ligature.Length));
        Check("a bracket is drawn as its mirror image", Glyphs(plex, "(")[0] == plex.GlyphIndex(')'));
        Check("alef and madda are the letter with madda", Glyphs(plex, "\u0627\u0653").SequenceEqual(Glyphs(plex, "\u0622")));
        // A font without Arabic tables still shows the letters, unjoined.
        TrueTypeFont bare = TrueTypeFont.Load(new FontBuilder(Bytes("IBMPlexSansArabic-Regular")).Without("GSUB", "GPOS", "GDEF").Build());
        Check("without tables the letters are drawn as they are", Glyphs(bare, "ببب").All(g => g == bare.GlyphIndex('ب')));
    }

    private static void Marks(TrueTypeFont amiri, TrueTypeFont plex, TrueTypeFont hebrew)
    {
        foreach (var (name, face, text) in new[] { ("Amiri", amiri, "بَ"), ("Plex Arabic", plex, "بَ"), ("Plex Hebrew", hebrew, "בָ") })
        {
            List<PlacedGlyph> glyphs = RightToLeftShaper.Shape(face, text);
            PlacedGlyph mark = glyphs[0], letter = glyphs[^1];
            Check($"{name}: a mark is drawn before its letter, takes no room and stands over it", glyphs.Count >= 2 && mark.Advance == 0 && mark.OffsetX > 0 && mark.OffsetX < letter.Advance, $"{mark} {letter}");
            Equal($"{name}: a mark changes no width", RightToLeftShaper.Shape(face, text.AsSpan(0, 1)).Sum(g => g.Advance), glyphs.Sum(g => g.Advance));
        }
        // The upper of two marks is moved by the lower one, whichever was typed first.
        string shaddaFirst = "ب\u0651\u064E", fathaFirst = "ب\u064E\u0651";
        Check("a shadda stands nearest its letter", Glyphs(plex, shaddaFirst).SequenceEqual(Glyphs(plex, fathaFirst)));
    }

    /// <summary>
    /// Whole phrases, as they were when every glyph and place was the one HarfBuzz gives for the same font, word by word:
    /// how many glyphs, how wide, and a sum over every glyph and place.
    /// </summary>
    private static void Reference(TrueTypeFont amiri, TrueTypeFont plex, TrueTypeFont hebrew)
    {
        var said = new StringBuilder();
        foreach (var (face, text) in new[]
        {
            (amiri, "السلام عليكم ورحمة الله وبركاته"), (amiri, "بِسْمِ ٱللَّهِ ٱلرَّحْمَـٰنِ ٱلرَّحِيمِ"), (amiri, "نَحْنُ نَقُصُّ عَلَيْكَ أَحْسَنَ ٱلْقَصَصِ"), (amiri, "پیشنهاد گفتگو چهار ژرف"),
            (plex, "السلام عليكم ورحمة الله وبركاته"), (plex, "بِسْمِ ٱللَّهِ ٱلرَّحْمَـٰنِ ٱلرَّحِيمِ"), (plex, "شُكْرًا جَزِيلًا، إِنَّ ٱلَّذِينَ آمَنُوا"), (hebrew, "בְּרֵאשִׁית בָּרָא אֱלֹהִים אֵת הַשָּׁמַיִם"),
        })
        {
            List<PlacedGlyph> glyphs = RightToLeftShaper.Shape(face, text);
            uint sum = 2166136261;
            foreach (PlacedGlyph g in glyphs) foreach (int v in (ReadOnlySpan<int>)[g.Glyph, g.Advance, g.OffsetX, g.OffsetY]) sum = (sum ^ (uint)v) * 16777619;
            said.Append(CultureInvariant($"{glyphs.Count} {glyphs.Sum(g => g.Advance)} {sum:X8}\n"));
        }
        Equal("phrases are shaped as when they were compared with a browser's", Expected.ReplaceLineEndings("\n"), said.ToString().TrimEnd());
    }

    private static string CultureInvariant(FormattableString s) => FormattableString.Invariant(s);

    private const string Expected = """
        31 9812 4BF46813
        38 7207 1A77FA92
        42 10572 5F3417A2
        22 8805 BF881197
        30 11539 91CB6399
        36 8830 EFDDE563
        38 9383 E18B9DA8
        37 12842 954AB5A0
        """;

    /// <summary>
    /// The marks on one letter are shaped in the order fonts are made for, whichever order they were typed in. Unicode's own
    /// order has a Hebrew dagesh after the vowel and the dot of shin after both, where a font looks for them at the letter.
    /// </summary>
    private static void MarkOrder(TrueTypeFont amiri, TrueTypeFont plex, TrueTypeFont liberation)
    {
        // Liberation Sans draws bet with its dagesh, and shin with its dot, as glyphs of their own, and has no other place for the two marks.
        int[] vowelFirst = Glyphs(liberation, "\u05D1\u05B8\u05BC"), dageshFirst = Glyphs(liberation, "\u05D1\u05BC\u05B8");
        Check("a dagesh typed after the vowel is shaped as one typed before it", vowelFirst.SequenceEqual(dageshFirst), $"{string.Join(' ', vowelFirst)} | {string.Join(' ', dageshFirst)}");
        Check("and the letter is the font's bet with a dagesh", vowelFirst.Length == 2 && vowelFirst[^1] == liberation.GlyphIndex(0xFB31), string.Join(' ', vowelFirst));
        Check("the dot of shin after a vowel is on its shin", Glyphs(liberation, "\u05E9\u05B8\u05C1") is [_, var shin] && shin == liberation.GlyphIndex(0xFB2A), string.Join(' ', Glyphs(liberation, "\u05E9\u05B8\u05C1")));
        Check("a shin with dagesh, vowel and dot in Unicode's order is the font's own glyph", Glyphs(liberation, "\u05E9\u05B8\u05BC\u05C1").Contains(liberation.GlyphIndex(0xFB2C)));
        // A meteg typed last stands between a patah and a sheva.
        Check("a meteg goes between two vowels below", Glyphs(liberation, "\u05DC\u05B7\u05B0\u05BD").SequenceEqual(Glyphs(liberation, "\u05DC\u05B7\u05BD\u05B0")));

        foreach (var (name, face) in new[] { ("Amiri", amiri), ("Plex", plex) })
        {
            Check($"{name}: a shadda typed after two vowels is nearest its letter", Glyphs(face, "\u0628\u064E\u064F\u0651").SequenceEqual(Glyphs(face, "\u0628\u0651\u064E\u064F")));
            Check($"{name}: a hamza typed after a vowel makes the letter with a hamza", Glyphs(face, "\u0627\u064E\u0654").SequenceEqual(Glyphs(face, "\u0623\u064E")));
            Check($"{name}: a madda finds its alef over a vowel below", Glyphs(face, "\u0627\u064D\u0653").SequenceEqual(Glyphs(face, "\u0622\u064D")));
            Check($"{name}: a letter with a hamza and a vowel is one letter still", Glyphs(face, "\u0623\u064E").Length == 2);
        }
        // Every character still belongs to a glyph, so that the text can be read back.
        List<PlacedGlyph> placed = RightToLeftShaper.Shape(liberation, "\u05E9\u05B8\u05BC\u05C1\u05DC");
        Equal("marks that were moved keep their characters", 5, placed.Select(g => (g.Start, g.Length)).Distinct().Sum(c => c.Length));

        var doc = new PdfDocument();
        doc.AddPage(300, 100).Canvas.Text(doc.AddFont(liberation), 24, 20, 60, "\u05D1\u05B8\u05BC\u05E8\u05B8\u05D0 \u05E9\u05B8\u05C1\u05DC\u05D5\u05B9\u05DD");
        PdfReader reader = PdfReader.Open(doc.ToArray());
        Equal("Hebrew with its marks is read back as it was written", "\u05D1\u05B8\u05BC\u05E8\u05B8\u05D0 \u05E9\u05B8\u05C1\u05DC\u05D5\u05B9\u05DD", reader.ExtractText(0));
        Equal("and found", 1, reader.SearchText("\u05E9\u05B8\u05C1\u05DC\u05D5\u05B9\u05DD").Count);
    }

    /// <summary>A joiner between two Arabic letters joins them and keeps them two; in the rules of a font it is not in the way.</summary>
    private static void Joiners(TrueTypeFont amiri, TrueTypeFont plex)
    {
        foreach (var (name, face) in new[] { ("Amiri", amiri), ("Plex", plex) })
        {
            int[] ligature = Glyphs(face, "\u0644\u0627"), joined = Glyphs(face, "\u0644\u200D\u0627"), apart = Glyphs(face, "\u0644\u200C\u0627");
            // Amiri draws lam and alef as two glyphs made for each other, Plex as one.
            Check($"{name}: lam, a joiner and alef are two joined letters, and not the two of lam-alef", joined.Length == 2 && !joined.SequenceEqual(apart) && !joined.SequenceEqual(ligature), $"{string.Join(' ', joined)} | {string.Join(' ', apart)} | {string.Join(' ', ligature)}");
            Check($"{name}: and with a non-joiner two that stand alone", apart.SequenceEqual([Glyphs(face, "\u0627")[0], Glyphs(face, "\u0644")[0]]), string.Join(' ', apart));
        }
    }

    /// <summary>
    /// Words in which 1.4.0 differed from HarfBuzz, and Persian and Urdu: each was compared with HarfBuzz 12, glyph by glyph
    /// and place by place, when its sum was written here. With a language, the font is asked for its forms for it.
    /// </summary>
    private static void LikeHarfBuzz(TrueTypeFont amiri, TrueTypeFont plex, TrueTypeFont hebrew, TrueTypeFont liberation)
    {
        foreach (var (face, text, language, expected) in new[]
        {
            (amiri, "\u0644\u064C\u06A9", "", "4 1492 2A05B7D4"), // a lam that the font divides in two: the vowel is on the first
            (amiri, "\u0628\u06D3\u0652", "", "4 1159 27C5DBDF"),
            (amiri, "\u0628\u064E\u064F\u0651", "", "4 926 C099C943"),
            (amiri, "\u0627\u064D\u0653", "", "2 217 5B2C844D"),
            (amiri, "\u0644\u200D\u0627", "", "2 404 8439DE33"),
            (amiri, "\u0644\u200C\u0627", "", "2 820 4B4D8C08"),
            (amiri, "\u0630\u064E\u0670\u0644\u0650\u0643\u064E", "", "7 1453 495E6572"),
            (amiri, "\u067E\u06CC\u0634\u0646\u0647\u0627\u062F \u06A9\u062A\u0627\u0628\u200C\u0647\u0627 \u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645", "", "22 8302 7A7CF78A"),
            (amiri, "\u0679\u06BE\u06CC\u06A9 \u0644\u0691\u06A9\u06CC \u06C1\u06D2 \u0628\u06BE\u0627\u0626\u06CC", "", "18 6877 1C0DFA5D"),
            (amiri, "\u06F4\u06F5\u06F6\u06F7", "ur", "4 2340 77A19DB6"),
            (amiri, "\u06F4\u06F5\u06F6\u06F7", "fa", "4 2340 B1251449"),
            (plex, "\u0628\u064E\u064F\u0651", "", "3 839 7D3DAA67"),
            (plex, "\u0627\u064E\u0654", "", "2 224 2D7A1B84"),
            (plex, "\u0644\u0650\u0644\u064E\u0651\u0670\u0647\u0650 \u0671\u0644\u0644\u064E\u0651\u0647\u064F", "", "14 2578 0834E95D"),
            (plex, "\u06AF\u0641\u062A\u06AF\u0648 \u0679\u06BE\u06CC\u06A9 \u06C1\u06D2", "", "13 5232 8A389441"),
            (plex, "\u06F4\u06F5\u06F6\u06F7", "ur", "4 2159 7837B864"),
            (hebrew, "\u05D1\u05B8\u05BC\u05E8\u05B8\u05D0 \u05E9\u05B8\u05BC\u05C1 \u05DB\u05B9\u05BC\u05DC", "", "12 3925 D633BD27"),
            (hebrew, "\u05D9\u05B4\u05E9\u05B0\u05C2\u05E8\u05B8\u05D0\u05B5\u05DC \u05D4\u05B7\u05E9\u05B8\u05BC\u05C1\u05DE\u05B7\u05D9\u05B4\u05DD", "", "19 5776 CE442B4C"),
            (liberation, "\u05D1\u05B8\u05BC\u05E8\u05B8\u05D0 \u05E9\u05B8\u05C1\u05DC\u05D5\u05B9\u05DD \u05D1\u05B0\u05BC\u05E8\u05B5\u05D0\u05E9\u05B4\u05C1\u05D9\u05EA", "", "21 16209 CA952777"),
            (liberation, "\u05DC\u05B7\u05B0\u05BD", "", "4 1085 CB3B8378"),
        })
        {
            List<PlacedGlyph> glyphs = RightToLeftShaper.Shape(face, text, OpenTypeLayout.LanguageSystem(language));
            uint sum = 2166136261;
            foreach (PlacedGlyph g in glyphs) foreach (int v in (ReadOnlySpan<int>)[g.Glyph, g.Advance, g.OffsetX, g.OffsetY]) sum = (sum ^ (uint)v) * 16777619;
            string codes = string.Concat(text.Select(c => c == ' ' ? " " : $"{(int)c:X4}"));
            Equal($"{face.PostScriptName} {codes} {language}: as HarfBuzz shapes it", expected, CultureInvariant($"{glyphs.Count} {glyphs.Sum(g => g.Advance)} {sum:X8}"));
        }
    }

    /// <summary>A font's forms for one language are drawn when the document says that it is written in it.</summary>
    private static void Languages(TrueTypeFont amiri, TrueTypeFont plex)
    {
        uint urdu = OpenTypeLayout.LanguageSystem("ur");
        Equal("a language is known by its first part, in any case", (urdu, urdu, urdu, 0u, 0u, 0u), (OpenTypeLayout.LanguageSystem("ur-PK"), OpenTypeLayout.LanguageSystem("URD"), OpenTypeLayout.LanguageSystem("Ur_pk"),
            OpenTypeLayout.LanguageSystem(null), OpenTypeLayout.LanguageSystem("fi-FI"), OpenTypeLayout.LanguageSystem("x")));
        foreach (var (name, face) in new[] { ("Amiri", amiri), ("Plex", plex) })
        {
            // Six is one of the digits that Urdu writes otherwise than Persian, with the same character.
            const string Six = "\u06F6";
            int plain = Glyphs(face, Six)[0], inUrdu = RightToLeftShaper.Shape(face, Six, urdu)[0].Glyph;
            Check($"{name}: Urdu has a six of its own", plain != inUrdu && plain == face.GlyphIndex(0x6F6), $"{plain} {inUrdu}");
            Check($"{name}: Persian, and a language the font does not know, have the font's first one",
                RightToLeftShaper.Shape(face, Six, OpenTypeLayout.LanguageSystem("fa"))[0].Glyph == plain && RightToLeftShaper.Shape(face, Six, OpenTypeLayout.LanguageSystem("he"))[0].Glyph == plain);

            // Through a document: its language chooses, also when it is set after other text was drawn. Digits stand in
            // text that runs to the right, alone or among Arabic words, and have the language's form in both.
            var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression, Language = "fa" };
            PdfFont font = doc.AddFont(face);
            PdfCanvas canvas = doc.AddPage(200, 150).Canvas;
            double persian = font.Width(Six, 12);
            canvas.Text(font, 12, 20, 40, Six);
            doc.Language = "ur-PK";
            canvas.Text(font, 12, 20, 80, Six);
            canvas.Text(font, 12, 20, 120, "\u0642\u06CC\u0645\u062A \u06F6 \u0631\u0648\u067E\u06D2");
            byte[] pdf = doc.ToArray();
            string content = Encoding.Latin1.GetString(pdf);
            Equal($"{name}: the document's language chooses the digit, alone and in a sentence", (1, 2), (content.Split($"<{plain:X4}> Tj").Length - 1, content.Split($"<{inUrdu:X4}> Tj").Length - 1));
            Close($"{name}: and its width", face.Advance(inUrdu) * 12.0 / face.UnitsPerEm, font.Width(Six, 12), 0.001);
            Close($"{name}: the Persian one was measured as it was drawn", face.Advance(plain) * 12.0 / face.UnitsPerEm, persian, 0.001);
            Equal($"{name}: all are read as the digit that was written", "\u06F6\n\u06F6\n\u0642\u06CC\u0645\u062A \u06F6 \u0631\u0648\u067E\u06D2", PdfReader.Open(pdf).ExtractText(0));
        }
        // A sign of an amount stands in text that runs to the right, before the number or after it at the end of a Hebrew line.
        TrueTypeFont hebrew = TrueTypeFont.Load(Bytes("IBMPlexSansHebrew-Regular"));
        int sheqel = hebrew.GlyphIndex(0x20AA), own = hebrew.LocalForms(OpenTypeLayout.LanguageSystem("he"))?.GetValueOrDefault(sheqel) ?? 0;
        var price = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression, Language = "he-IL" };
        PdfCanvas at = price.AddPage(200, 100).Canvas;
        PdfFont priced = price.AddFont(hebrew);
        at.Text(priced, 12, 20, 40, "\u20AA120");
        at.Text(priced, 12, 20, 80, "\u05DE\u05D7\u05D9\u05E8 120 \u20AA");
        string drawn = Encoding.Latin1.GetString(price.ToArray());
        Check("a Hebrew document has the font's Hebrew sheqel sign, before a number and after it", own != 0 && own != sheqel && drawn.Split($"{own:X4}").Length - 1 >= 2 && !drawn.Contains($"<{sheqel:X4}", StringComparison.Ordinal), $"{sheqel:X4} {own:X4}");

        // A font without forms for the language, and a document without a language, are drawn as they always were.
        Check("a font with no forms for a language has none", TestData.Regular.LocalForms(urdu) is null && amiri.LocalForms(0) is null && amiri.LocalForms(OpenTypeLayout.LanguageSystem("he")) is null && amiri.LocalForms(urdu) is { Count: > 0 });
    }

    private static void OnThePage()
    {
        string[] lines = ["مرحبا بالعالم", "لَا إِلَٰهَ", "رقم 1234 (نسخة)", "שלום עולם!", "abc שלום def"];
        foreach (string name in new[] { "Amiri-Regular", "IBMPlexSansArabic-Regular" })
        {
            var doc = new PdfDocument();
            PdfFont font = doc.AddFont(Bytes(name));
            PdfCanvas canvas = doc.AddPage(400, 300).Canvas;
            for (int i = 0; i < 3; i++) canvas.Text(font, 18, 30, 40 + i * 40, lines[i]);
            PdfReader reader = PdfReader.Open(doc.ToArray());
            Equal($"{name}: the text is read back in the order it was written", string.Join('\n', lines[..3]), reader.ExtractText(0));
            Check($"{name}: and found", reader.SearchText("بالعالم").Count == 1 && reader.SearchText("إِلَٰهَ").Count == 1 && reader.SearchText("(نسخة)").Count == 1);
            PdfTextRun first = reader.ExtractTextRuns(0)[0];
            Close($"{name}: the text is as wide as it was measured", font.Width(lines[0], 18), first.Width, 0.05);
            IReadOnlyList<PdfTextMatch> word = reader.SearchText("مرحبا");
            Check($"{name}: the first word stands at the right", word.Count == 1 && Math.Abs(word[0].Boxes[0].Right - 30 - font.Width(lines[0], 18)) < 0.5, word[0].Boxes[0].ToString());
        }
        var mixed = new PdfDocument();
        PdfFont liberation = mixed.AddFont(TestData.Regular);
        PdfCanvas page = mixed.AddPage(400, 300).Canvas;
        page.Text(liberation, 18, 30, 40, lines[3]);
        page.TextRotated(liberation, 18, 30, 200, 30, lines[4]);
        PdfReader read = PdfReader.Open(mixed.ToArray());
        Equal("Hebrew, and Latin with Hebrew along a slope", (lines[3], 1, 1), (read.GetTextLines(0).Select(l => l.Text).FirstOrDefault(t => t.Contains("עולם")), read.SearchText("שלום def").Count, read.SearchText("abc שלום").Count));
        Check("joiners and direction marks are not missing characters", TestData.Regular.MissingCharacters("ש\u200F\u200D\u2067").Count == 0);

        // The value of a form field is drawn by the same letters.
        var form = new PdfDocument();
        form.Form.FieldFont = TrueTypeFont.Load(Bytes("IBMPlexSansArabic-Regular"));
        form.AddPage(300, 200).AddTextField("name", 20, 20, 200, 24, "ليلى حداد");
        Check("a form field shows Arabic", PdfReader.Open(form.ToArray()).GetFormFields()[0].Value == "ليلى حداد");
    }

    /// <summary>Bytes changed in the tables: the text is drawn somehow, or the font is refused as damaged, but nothing else happens and it ends.</summary>
    private static void Damaged(string name, string text)
    {
        byte[] file = Bytes(name);
        var random = new Random(20261227);
        string? wrong = null;
        int refused = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < 150 && wrong is null; round++)
        {
            var builder = new FontBuilder(file);
            foreach (string tag in new[] { "GSUB", "GPOS", "GDEF" })
            {
                byte[] table = [.. builder.Table(tag)];
                for (int k = random.Next(12); k > 0; k--) table[random.Next(round % 3 == 0 ? Math.Min(200, table.Length) : table.Length)] = (byte)(random.Next(4) == 0 ? 255 : random.Next(256));
                if (round % 10 == 9) table = table[..random.Next(12, table.Length)];
                builder.With(tag, table);
            }
            try { RightToLeftShaper.Shape(TrueTypeFont.Load(builder.Build()), text); }
            catch (InvalidDataException) { refused++; }
            catch (Exception e) { wrong = $"round {round}: {e}"; }
        }
        Check($"{name}: damaged tables end well", wrong is null, wrong ?? "");
        Check($"{name}: and soon", clock.Elapsed.TotalSeconds < 30, clock.Elapsed.ToString());
        Check($"{name}: some are refused", refused > 0);
    }
}
