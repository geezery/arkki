using System.Globalization;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Search across runs and lines, text in reading order, and the text of a part of a page.</summary>
internal static class TextSearchTests
{
    public static void Run()
    {
        AcrossRuns();
        AcrossLines();
        Options();
        Lines();
        Area();
        TurnedText();
        Folding();
        ManyMatches();
        Arguments();
        BadPages();
    }

    /// <summary>One A4 page with these texts, drawn in this order.</summary>
    private static PdfReader Page(params (double X, double Y, string Text)[] texts) => PdfReader.Open(Document(texts));

    private static byte[] Document(params (double X, double Y, string Text)[] texts)
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        foreach (var (x, y, text) in texts) page.Canvas.Text(font, 10, x, y, text);
        return doc.ToArray();
    }

    private static string Show(IEnumerable<PdfTextMatch> matches) => string.Join("|", matches.Select(m => m.Text.Replace("\n", "/")));

    private static void AcrossRuns()
    {
        // A label and its number, drawn as three pieces: the gaps are 20 points and 100 points wide.
        PdfReader reader = Page((50, 100, "Invoice"), (105, 100, "number"), (240, 100, "12345"));
        Equal("one run at a time finds nothing", 0, reader.FindText(0, "Invoice number 12345").Count);
        var found = reader.SearchText("Invoice number 12345");
        Equal("text drawn in three pieces is found", 1, found.Count);
        Check("on its page, with one box around the line", found[0].PageIndex == 0 && found[0].Boxes.Count == 1);
        PdfBox box = found[0].Boxes[0];
        PdfTextRun first = reader.FindText(0, "Invoice")[0], last = reader.FindText(0, "12345")[0];
        Check("the box goes from the first piece to the last", Math.Abs(box.X - first.X) < 0.01 && Math.Abs(box.Right - (last.X + last.Width)) < 0.01 && Math.Abs(box.Y - first.Y) < 0.01, box.ToString());
        PdfBox part = reader.SearchText(0, "umber 123")[0].Boxes[0];
        Check("a match that starts and ends inside a piece has a box of its own size", part.X > 105 && part.Right < box.Right && part.Right > last.X, part.ToString());
        Equal("white space in the query is any white space", 1, reader.SearchText("  Invoice \t number\n12345 ").Count);
        Equal("a query without the space does not match", 0, reader.SearchText("Invoicenumber").Count);

        // A word drawn in pieces that touch: no space is read between them.
        byte[] split = TextPositionTests.OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 50 700 Td (Inv) Tj /F1 10.5 Tf (oice) Tj ET");
        Equal("a word drawn in pieces is one word", 1, PdfReader.Open(split).SearchText("Invoice", new PdfTextSearchOptions { WholeWords = true }).Count);

        // Drawn out of order: the reading order is the page's, not the file's.
        Equal("the order of drawing does not matter", 1, Page((240, 100, "12345"), (50, 100, "Invoice"), (105, 100, "number")).SearchText("Invoice number 12345").Count);
        Equal("bold made by drawing twice is read once", "Total 12", Page((50, 100, "Total"), (50.3, 100, "Total"), (90, 100, "12")).GetTextLines(0)[0].Text);
    }

    private static void AcrossLines()
    {
        PdfReader label = Page((50, 100, "Signature of the authorised"), (50, 113, "representative:"), (50, 300, "Page 1"));
        var found = label.SearchText("authorised representative:");
        Equal("a label that wraps is found", "authorised/representative:", Show(found));
        Check("with a box on each line", found[0].Boxes.Count == 2 && found[0].Boxes[1].Y > found[0].Boxes[0].Y && Math.Abs(found[0].Boxes[1].X - 50) < 1);

        // Two signature blocks side by side: each wraps inside its own column.
        PdfReader columns = Page((50, 100, "Signature of the"), (300, 100, "Signature of the"), (50, 113, "seller:"), (300, 113, "buyer:"));
        var buyer = columns.SearchText("Signature of the buyer:");
        Equal("text that wraps inside a column is found", "Signature of the/buyer:", Show(buyer));
        Check("in the right column", buyer[0].Boxes.All(b => b.X > 290));
        Equal("the other column too", 1, columns.SearchText("Signature of the seller:").Count);
        Equal("text across the columns is found as well", 1, columns.SearchText("seller: buyer:").Count);
        Equal("what both readings find is reported once", 2, columns.SearchText("Signature of the").Count);
        Equal("matches come from the top down, left to right", "50,300", string.Join(",", columns.SearchText("Signature of the").Select(m => Math.Round(m.Boxes[0].X))));

        // The whole document, page by page.
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        for (int i = 0; i < 3; i++) doc.AddPage().Canvas.Text(font, 10, 50, 100, i == 1 ? "Appendix" : "Terms and Terms");
        var all = PdfReader.Open(doc.ToArray()).SearchText("Terms");
        Equal("a document is searched page by page", "0,0,2,2", string.Join(",", all.Select(m => m.PageIndex)));
        Equal("text does not run from one page to the next", 0, PdfReader.Open(doc.ToArray()).SearchText("Terms Appendix").Count);
    }

    private static void Options()
    {
        PdfReader reader = Page((50, 100, "TOTAL total Subtotal totals ÄITI"));
        Equal("exact by default", 2, reader.SearchText("total").Count(m => m.Text == "total") + reader.SearchText("ÄITI").Count - 2);
        Equal("ignoring case", 4, reader.SearchText("total", new PdfTextSearchOptions { IgnoreCase = true }).Count);
        Equal("ignoring case beyond ASCII", 1, reader.SearchText("äiti", new PdfTextSearchOptions { IgnoreCase = true }).Count);
        Equal("whole words", "TOTAL|total", Show(reader.SearchText("total", new PdfTextSearchOptions { IgnoreCase = true, WholeWords = true })));
        Equal("a sign at the end of the query needs no word boundary", 1,
            Page((50, 100, "No.12345")).SearchText("No.", new PdfTextSearchOptions { WholeWords = true }).Count);

        // Characters that differ in form only: a ligature, full-width digits, an accent as a character of its own.
        byte[] forms = Mapped("<01> <0066FB01006E> <02> <FF11> <03> <FF12> <04> <00610308> <05> <0062>", "<01> Tj ( ) Tj <0203> Tj <04> Tj <05> Tj");
        PdfReader odd = PdfReader.Open(forms);
        var loose = new PdfTextSearchOptions { IgnoreCharacterForms = true };
        Equal("a ligature is its letters only when asked", "0,1", $"{odd.SearchText("fin").Count},{odd.SearchText("fin", loose).Count}");
        Equal("full-width digits match plain ones", 1, odd.SearchText("12", loose).Count);
        Equal("a composed letter matches a decomposed one", 1, odd.SearchText("äb", loose).Count);
        Equal("a letter does not match one with an accent", 0, odd.SearchText("a", loose).Count);
        Equal("the match shows the text as the page has it", "\uFF11\uFF12", Show(odd.SearchText("12", loose)));
    }

    /// <summary>A page whose one font maps its codes with these bfchar lines; code 32 is a space.</summary>
    private static byte[] Mapped(string map, string show)
    {
        string cmap = "1 begincodespacerange <00> <FF> endcodespacerange 9 beginbfchar <20> <0020> " + map + " endbfchar";
        return HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            HandMadePdf.Stream("", $"BT /F1 10 Tf 50 700 Td {show} ET"),
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 6 0 R >>", HandMadePdf.Stream("", cmap));
    }

    private static void Lines()
    {
        PdfReader reader = Page((400, 200, "258,00"), (50, 214, "Milling"), (50, 200, "Machining"), (400, 214, "12,00"), (50, 100, "Order 1187"));
        Equal("lines from top to bottom, cells from left to right", "Order 1187|Machining 258,00|Milling 12,00", string.Join("|", reader.GetTextLines(0).Select(l => l.Text)));
        PdfTextLine row = reader.GetTextLines(0)[1];
        Check("a line has its runs and the box around them", row.Runs.Count == 2 && row.Runs[1].Text == "258,00" && Math.Abs(row.Box.X - 50) < 1 && row.Box.Right > 400 && row.Box.Height < 15, row.Box.ToString());

        // A raised figure belongs to its line; two small lines beside one large do not become one.
        byte[] raised = TextPositionTests.OnePage("/MediaBox [0 0 600 800]", "BT /F1 12 Tf 50 700 Td (Area 12 m) Tj /F1 7 Tf 4 Ts (2) Tj 0 Ts /F1 12 Tf ( net) Tj 0 -14 Td (Next) Tj ET");
        Equal("a raised figure stays in its line", 2, PdfReader.Open(raised).GetTextLines(0).Count);
        byte[] large = TextPositionTests.OnePage("/MediaBox [0 0 600 800]", "BT /F1 9 Tf 50 711 Td (one) Tj 0 -11 Td (two) Tj /F1 24 Tf 200 0 Td (BIG) Tj ET");
        Equal("lines beside a large text stay apart", "one|two BIG", string.Join("|", PdfReader.Open(large).GetTextLines(0).Select(l => l.Text)));
        Equal("a page without text has no lines", 0, Page().GetTextLines(0).Count);

        byte[] file = Document((50, 100, "b"), (50, 100.2, "a"), (90, 100, "c"));
        static string Dump(byte[] pdf) => string.Join("\n", PdfReader.Open(pdf).GetTextLines(0).Select(l => l.Text + l.Box)) + Show(PdfReader.Open(pdf).SearchText("c"));
        Equal("reading twice gives the same", Dump(file), Dump(file));
    }

    private static void Area()
    {
        PdfReader reader = Page((50, 100, "Name: Maija Mallikas"), (50, 114, "Town: Espoo"), (300, 100, "Date"));
        PdfBox name = reader.SearchText("Maija Mallikas")[0].Boxes[0];
        Equal("the text inside a box", "Maija Mallikas", reader.ExtractText(0, name));
        Equal("a larger box takes the lines in it", "Name: Maija Mallikas\nTown: Espoo", reader.ExtractText(0, new PdfBox(40, 80, 200, 50)));
        Equal("the whole page", "Name: Maija Mallikas Date\nTown: Espoo", reader.ExtractText(0, new PdfBox(0, 0, 595, 842)));
        Equal("nothing there", "", reader.ExtractText(0, new PdfBox(0, 400, 100, 100)));
        Equal("a box with no size", "", reader.ExtractText(0, new PdfBox(0, 0, 0, 0)));

        // The crop box moves the origin; the box is in canvas coordinates all the same.
        byte[] cropped = TextPositionTests.OnePage("/MediaBox [0 0 600 800] /CropBox [100 100 500 700]", "BT /F1 10 Tf 150 650 Td (Here) Tj ET");
        Equal("on a cropped page", "Here", PdfReader.Open(cropped).ExtractText(0, new PdfBox(45, 35, 60, 20)));
    }

    private static void TurnedText()
    {
        // A page set sideways: every line is written upwards, and the page is turned to show it upright.
        byte[] sideways = TextPositionTests.OnePage("/MediaBox [0 0 600 800] /Rotate 90",
            "BT /F1 10 Tf 0 1 -1 0 100 50 Tm (First line of) Tj 0 1 -1 0 113 50 Tm (the text) Tj 0 1 -1 0 113 400 Tm (12,00) Tj ET");
        PdfReader reader = PdfReader.Open(sideways);
        Equal("lines of a turned page are read in its own direction", "First line of|the text 12,00", string.Join("|", reader.GetTextLines(0).Select(l => l.Text)));
        PdfTextMatch wrapped = reader.SearchText("line of the text")[0];
        Check("and searched so", wrapped.Boxes.Count == 2 && wrapped.Boxes[0].Height > wrapped.Boxes[0].Width);

        byte[] watermark = TextPositionTests.OnePage("/MediaBox [0 0 600 800]",
            "BT /F1 60 Tf 0.7071 0.7071 -0.7071 0.7071 100 200 Tm (DRAFT) Tj /F1 10 Tf 1 0 0 1 50 700 Tm (The terms of delivery) Tj 0 -12 Td (are as agreed.) Tj ET");
        Equal("a watermark comes after the text", "The terms of delivery|are as agreed.|DRAFT", string.Join("|", PdfReader.Open(watermark).GetTextLines(0).Select(l => l.Text)));
        Equal("and does not run into it", 0, PdfReader.Open(watermark).SearchText("agreed. DRAFT").Count);
    }

    private static void Folding()
    {
        static string Decomposed(string s) => UnicodeFolding.Decompose(s, []);
        Equal("a ligature", "ffi", Decomposed("\uFB03"));
        Equal("a Hangul syllable", "\u1112\u1161\u11AB", Decomposed("\uD55C"));
        Equal("marks go in the order of their classes", "a\u0323\u0308", Decomposed("a\u0308\u0323"));
        Equal("a composed letter with two marks", Decomposed("\u1EADx"), Decomposed("\u00E2\u0323x"));
        Equal("a character outside the basic plane", "A", Decomposed("\U0001D400"));
        Equal("half a surrogate pair is left alone", "\uD835x", Decomposed("\uD835x"));
        var origins = new List<int>();
        UnicodeFolding.Decompose("a\uFB01b", origins);
        Equal("each character knows where it came from", "0,1,1,2", string.Join(",", origins));
        var marks = new string('\u0308', 200_000);
        Equal("a letter with two hundred thousand marks", 200_001, Decomposed("a" + marks).Length);

        // Python's own table, for every character both know (a newer Unicode only adds characters).
        const string script = """
            import sys, unicodedata as u
            print(u.unidata_version)
            for c in range(0x110000):
                if 0xD800 <= c < 0xE000 or u.category(chr(c)) == 'Cn': continue
                d = u.normalize('NFKD', chr(c))
                if d != chr(c) or u.combining(chr(c)): print('%x %d %s' % (c, u.combining(chr(c)), ' '.join('%x' % ord(x) for x in d)))
            """;
        if (External.Run("python3", [], "-c", script) is { Exit: 0 } python)
        {
            string[] lines = python.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            // The table is Unicode 16's. A Python with a newer Unicode also lists characters added since, which the
            // table rightly does not know: those it leaves as they are (no decomposition, class 0) are passed over.
            bool newer = int.Parse(lines[0].Split('.')[0], CultureInfo.InvariantCulture) > 16;
            string? wrong = lines.Skip(1).FirstOrDefault(line =>
            {
                string[] f = line.Split(' ');
                int c = Convert.ToInt32(f[0], 16);
                string own = char.ConvertFromUtf32(c);
                if (newer && UnicodeFolding.CombiningClass(c) == 0 && Decomposed(own) == own) return false;
                string expected = string.Concat(f[2..].Select(x => char.ConvertFromUtf32(Convert.ToInt32(x, 16))));
                return UnicodeFolding.CombiningClass(c) != int.Parse(f[1], CultureInfo.InvariantCulture) || Decomposed(own) != expected;
            });
            Check("the folding table agrees with Python's", wrong is null, wrong);
        }
    }

    /// <summary>A page full of matches: each is found once, with its own text and box, however many there are.</summary>
    private static void ManyMatches()
    {
        var lines = Enumerable.Range(0, 70).Select(i => (50.0, 40.0 + i * 10, string.Join(" ", Enumerable.Repeat("abc", 40)))).ToArray();
        IReadOnlyList<PdfTextMatch> found = Page(lines).SearchText(0, "abc");
        Equal("every match on a full page", 70 * 40, found.Count);
        Check("each is the word, in one box", found.All(m => m.Text == "abc" && m.Boxes.Count == 1));
        Check("in reading order", found.Select(m => (m.Boxes[0].Y, m.Boxes[0].X)).SequenceEqual(found.Select(m => (m.Boxes[0].Y, m.Boxes[0].X)).OrderBy(p => p.Y).ThenBy(p => p.X)));
    }

    private static void Arguments()
    {
        PdfReader reader = Page((50, 100, "x"));
        Throws<ArgumentNullException>("a null text", () => reader.SearchText(null!));
        Throws<ArgumentException>("an empty text", () => reader.SearchText(""));
        Throws<ArgumentException>("only white space", () => reader.SearchText(0, " \n\t"));
        Throws<ArgumentOutOfRangeException>("a page that is not there", () => reader.SearchText(1, "x"));
        Throws<ArgumentOutOfRangeException>("lines of a page that is not there", () => reader.GetTextLines(-1));
        Throws<ArgumentException>("a rectangle with a negative width", () => reader.ExtractText(0, new PdfBox(0, 0, -1, 10)));
        Throws<ArgumentException>("a rectangle that is no rectangle", () => reader.ExtractText(0, new PdfBox(double.NaN, 0, 1, 10)));
    }

    private static void BadPages()
    {
        // Many thousands of pieces on one line and on thousands of lines: the work must stay in proportion.
        var one = new StringBuilder("BT /F1 1 Tf ");
        for (int i = 0; i < 40_000; i++) one.Append("1 0 0 1 ").Append(i * 3 % 100_000).Append(' ').Append(700 - i % 7 * 3).Append(" Tm (ab) Tj ");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        PdfReader crowded = PdfReader.Open(TextPositionTests.OnePage("/MediaBox [0 0 600 800]", one + "ET"));
        crowded.SearchText("ab ab ab ba");
        crowded.SearchText("ab", new PdfTextSearchOptions { WholeWords = true, IgnoreCase = true, IgnoreCharacterForms = true });
        crowded.GetTextLines(0);
        Check("a page of forty thousand pieces is searched in seconds", clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());

        // A page cut off in the middle of its text still gives the text before the cut.
        byte[] cut = TextPositionTests.OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 50 700 Td (Before the) Tj 0 -12 Td (cut) Tj 0 -12 Td (lost");
        Check("a truncated page gives what it has", PdfReader.Open(cut).SearchText("Before the cut").Count == 1);
        byte[] wild = TextPositionTests.OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 1e300 0 0 1e300 1e300 -1e300 Tm (far) Tj 1 0 0 1 50 700 Tm (near) Tj ET");
        Check("text with numbers no page has does not hide the rest", PdfReader.Open(wild).SearchText("near").Count == 1 && PdfReader.Open(wild).GetTextLines(0).Count >= 1);
    }
}
