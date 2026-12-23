using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>Redaction takes text out of the file itself: glyphs in an area go, the rest keeps its place.</summary>
internal static class RedactionTextTests
{
    internal const string Secret = "123456-789A";
    private const string Helvetica = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>";

    public static void Run()
    {
        ByText();
        ByArea();
        TextOperators();
        FormsAndPages();
        HiddenText();
        Unplaceable();
        MarkedContent();
        DocumentItems();
        Report();
    }

    /// <summary>A simple font with a width table, every glyph 500 units wide, so its places are exact.</summary>
    internal static string Widths() => "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /FirstChar 32 /LastChar 126 /Widths ["
        + string.Join(" ", Enumerable.Repeat("500", 95)) + "] >>";

    internal static byte[] ArkkiPage(string text, out double x, out double width)
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 12, 72, 100, text);
        page.Canvas.Text(font, 12, 72, 130, "Below the line " + Secret + " and more.");
        x = 72;
        width = font.Width(text, 12);
        return doc.ToArray();
    }

    /// <summary>Every page's text, joined, as the extractor reads it.</summary>
    internal static string AllText(byte[] pdf) => PdfReader.Open(pdf).ExtractText();

    /// <summary>The decoded content of every stream of the file, as Latin-1: what a byte search reads after qpdf uncompresses it.</summary>
    internal static string DecodedStreams(byte[] pdf)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var b = new StringBuilder();
        for (int n = 1; n < 100_000; n++)
        {
            PdfValue? v;
            try { v = reader.GetObject(n); } catch (InvalidDataException) { continue; }
            if (v is null) { if (n > 2000) break; continue; }
            if (v is PdfStream s)
            {
                try { b.Append(Encoding.Latin1.GetString(reader.Decode(s))); } catch (Exception) { b.Append(Encoding.Latin1.GetString(s.Data.Span)); }
            }
            b.Append('\n');
        }
        return b.ToString();
    }

    private static void ByText()
    {
        byte[] source = ArkkiPage("Personal identity code: " + Secret + " ends here.", out _, out _);
        PdfReader before = PdfReader.Open(source);
        PdfTextRun ends = before.FindText(0, "ends here.")[0];

        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Text(Secret));
        PdfReader after = PdfReader.Open(result.Pdf);
        string text = after.ExtractText();
        Check("text: the secret is gone from the page's text", !text.Contains("123456") && !text.Contains("789A"), text);
        Check("text: what was around it stays", text.Contains("Personal identity code:") && text.Contains("ends here.") && text.Contains("and more."), text);
        PdfTextRun endsAfter = after.FindText(0, "ends here.")[0];
        Check("text: the glyphs after it keep their places", Math.Abs(endsAfter.X - ends.X) < 0.01 && Math.Abs(endsAfter.Y - ends.Y) < 0.01, $"{ends.X} -> {endsAfter.X}");
        Equal("text: both places are marked", 2, result.Areas.Count);
        Equal("text: eleven glyphs in each", 11, result.Areas[0].Glyphs);
        Check("text: the areas remember the text", result.Areas.All(a => a.Text == Secret));
        Check("text: pypdf does not find it", External.PyPdf(result.Pdf, "r = pypdf.PdfReader(sys.argv[1])\nprint(''.join(p.extract_text() for p in r.pages))") is not { } py || !py.Contains("789A"));
        Check("text: poppler does not find it", External.PopplerText(result.Pdf) is not { } pt || !pt.Contains("789A"));
        External.QpdfClean("redaction: by text", result.Pdf);

        // Arkki writes text as glyph codes of its subset font: the codes of the secret are not in the bytes either.
        var alone = new PdfDocument();
        alone.AddPage().Canvas.Text(alone.AddFont(TestData.Regular), 12, 72, 100, Secret);
        byte[] aloneSource = alone.ToArray();
        byte[] codes = GlyphCodes(aloneSource);
        string aloneStreams = DecodedStreams(PdfRedactor.Redact(aloneSource, plan => plan.Text(Secret)).Pdf);
        Check("text: the secret's glyph codes are found in the source", codes.Length == 22);
        Check("text: and not in the redacted file, raw or as hexadecimal", !aloneStreams.Contains(Encoding.Latin1.GetString(codes))
            && !aloneStreams.Contains(Convert.ToHexString(codes), StringComparison.OrdinalIgnoreCase));

        // The same redaction writes the same bytes.
        Check("text: deterministic", PdfRedactor.Redact(source, plan => plan.Text(Secret)).Pdf.AsSpan().SequenceEqual(result.Pdf));
        Check("text: case is ignored when marking", !AllText(PdfRedactor.Redact(source, plan => plan.Text("123456-789a")).Pdf).Contains("789A"));
    }

    /// <summary>The bytes of the strings a one-line page shows, joined: the glyph codes its font writes the line with.</summary>
    private static byte[] GlyphCodes(byte[] pdf)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var contents = reader.Resolve(reader.Pages[0].Dict.Get("Contents"));
        var stream = (PdfStream)reader.Resolve(contents is PdfArray a ? a.Items[0] : contents)!;
        var tokens = new Arkki.Pdf.Redaction.ContentTokenizer(reader.Decode(stream), 64, _ => null);
        var codes = new List<byte>();
        while (tokens.Next(out var op))
            if (op.Name is "Tj" or "TJ")
                foreach (PdfValue v in op.Operands.SelectMany(o => o is PdfArray arr ? arr.Items : [o]))
                    if (v is PdfString s) codes.AddRange(s.Bytes);
        return [.. codes];
    }

    private static void ByArea()
    {
        byte[] source = ArkkiPage("Account FI21 1234 5600 0007 85 here", out _, out _);
        PdfReader reader = PdfReader.Open(source);
        PdfTextRun iban = reader.FindText(0, "1234 5600")[0];
        var box = new PdfBox(iban.X, iban.Y, iban.Width, iban.Height);
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, box));
        string text = PdfReader.Open(result.Pdf).ExtractText(0).Split('\n')[0];
        Check("area: the marked words are gone", !text.Contains("1234") && !text.Contains("5600"), text);
        Check("area: the words beside them stay whole", text.Contains("FI21") && text.Contains("0007"), text);
        Check("area: the glyphs of the words, and no more", result.Areas[0].Glyphs is 8 or 9, $"{result.Areas[0].Glyphs}");
        Throws<ArgumentOutOfRangeException>("area: a page the file does not have", () => PdfRedactor.Redact(source, plan => plan.Area(3, 0, 0, 10, 10)));
        Throws<ArgumentOutOfRangeException>("area: no width", () => PdfRedactor.Redact(source, plan => plan.Area(0, 0, 0, 0, 10)));
        Throws<ArgumentOutOfRangeException>("area: not finite", () => PdfRedactor.Redact(source, plan => plan.Area(0, double.NaN, 0, 5, 10)));
        Throws<ArgumentException>("text: empty", () => PdfRedactor.Redact(source, plan => plan.Text(" ")));
    }

    /// <summary>A hand-made page of one content stream, with the exact font as F1, the standard one as F2.</summary>
    internal static byte[] Page(string content, string extraResources = "", string pageExtra = "", params string[] more) =>
        Build([Catalog, Pages(3), $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 5 0 R /F2 6 0 R >> {extraResources} >> /Contents 4 0 R {pageExtra} >>",
            Stream("", content), Widths(), Helvetica, .. more]);

    private static void TextOperators()
    {
        // Kerned TJ arrays, character and word spacing, the ' and " operators, a rotated text matrix.
        string content = "BT /F1 10 Tf 100 700 Td [(AB) -200 (" + Secret + ") -50 (CD)] TJ ET\n"
            + "BT /F1 10 Tf 2 Tc 3 Tw 100 680 Td (x " + Secret + " y) Tj ET\n"
            + "BT /F1 10 Tf 12 TL 100 660 Td (first) Tj (" + Secret + " quoted) ' 1 2 (" + Secret + " double) \" ET\n"
            + "BT /F1 10 Tf 0 1 -1 0 300 300 Tm (" + Secret + " turned) Tj ET";
        byte[] source = Page(content);
        PdfReader reader = PdfReader.Open(source);
        PdfTextRun cd = reader.FindText(0, "CD")[0], y = reader.FindText(0, "y")[^1];
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Text(Secret));
        PdfReader after = PdfReader.Open(result.Pdf);
        string text = after.ExtractText();
        Check("operators: every occurrence is gone", !text.Contains("789A") && !text.Contains("12345"), text);
        Check("operators: the rest stays", text.Contains("AB") && text.Contains("CD") && text.Contains("quoted") && text.Contains("double") && text.Contains("turned"), text);
        Check("operators: a kerned array keeps the text after the gap in place", Math.Abs(after.FindText(0, "CD")[0].X - cd.X) < 0.01);
        Check("operators: spacing keeps the text after the gap in place", Math.Abs(after.FindText(0, "y")[^1].X - y.X) < 0.01);
        Equal("operators: five occurrences marked", 5, result.Areas.Count);
        string streams = DecodedStreams(result.Pdf);
        Check("operators: no string of the secret in the bytes", !streams.Contains(Secret) && !streams.Contains("789A"), streams);
    }

    private static void FormsAndPages()
    {
        // A form painted on two pages, and a form inside a form: the redacted page gets its own copies.
        string inner = Stream("/Type /XObject /Subtype /Form /BBox [0 0 600 800] /Resources << /Font << /F1 5 0 R >> >>", "BT /F1 10 Tf 100 500 Td (Inner " + Secret + ") Tj ET");
        string outer = Stream("/Type /XObject /Subtype /Form /BBox [0 0 600 800] /Resources << /Font << /F1 5 0 R >> /XObject << /In 8 0 R >> >>", "BT /F1 10 Tf 100 600 Td (Outer " + Secret + ") Tj ET /In Do");
        byte[] source = Build(Catalog, Pages(3, 9),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /XObject << /Out 7 0 R >> >> /Contents 4 0 R >>",
            Stream("", "/Out Do"), Widths(), Helvetica, outer, inner,
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /XObject << /Out 7 0 R >> >> /Contents 4 0 R >>");
        PdfReader reader = PdfReader.Open(source);
        var boxes = reader.SearchText(0, Secret).SelectMany(m => m.Boxes).ToList();
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => { foreach (PdfBox b in boxes) plan.Area(0, b); });
        PdfReader after = PdfReader.Open(result.Pdf);
        Check("forms: gone from both forms on the redacted page", !after.ExtractText(0).Contains("789A"), after.ExtractText(0));
        Check("forms: the words around stay", after.ExtractText(0).Contains("Outer") && after.ExtractText(0).Contains("Inner"));
        Check("forms: the other page keeps its own form whole", after.ExtractText(1).Contains("Outer " + Secret) && after.ExtractText(1).Contains("Inner " + Secret), after.ExtractText(1));
    }

    private static void HiddenText()
    {
        // Invisible text (an OCR layer), clipped text, a hidden layer and text of size zero all go.
        string content = "BT /F1 10 Tf 3 Tr 100 700 Td (" + Secret + ") Tj ET\n"
            + "q 0 0 10 10 re W n BT /F1 10 Tf 100 650 Td (" + Secret + ") Tj ET Q\n"
            + "/OC /L1 BDC BT /F1 10 Tf 100 600 Td (" + Secret + ") Tj ET EMC\n"
            + "BT /F1 0 Tf 100 550 Td (" + Secret + ") Tj ET";
        string ocg = "<< /Type /OCG /Name (Hidden) >>";
        byte[] source = Build(Catalog.Replace(">>", "/OCProperties << /OCGs [7 0 R] /D << /OFF [7 0 R] >> >> >>"), Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 5 0 R >> /Properties << /L1 7 0 R >> >> /Contents 4 0 R >>",
            Stream("", content), Widths(), Helvetica, ocg);
        var areas = new[] { (700.0, 10.0), (650, 10), (600, 10), (550, 10) };
        PdfRedactionResult result = PdfRedactor.Redact(source, plan =>
        {
            foreach (var (baseline, height) in areas) plan.Area(0, 95, 800 - baseline - 9, 70, height + 2);
        });
        Check("hidden: no glyph of the secret left", !DecodedStreams(result.Pdf).Contains("789A"));
        Equal("hidden: four times eleven glyphs", 44, result.Areas.Sum(a => a.Glyphs));
        Check("hidden: the layer is still hidden", PdfReader.Open(result.Pdf).Catalog!.Get("OCProperties") is not null);
    }

    private static void Unplaceable()
    {
        // Helvetica without widths: places are not exact, so a string whose line reaches the area goes whole, and a
        // string on another line stays.
        string content = "BT /F2 10 Tf 100 700 Td (Name " + Secret + " end) Tj ET BT /F2 10 Tf 100 650 Td (Other line) Tj ET";
        byte[] source = Page(content);
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, 150, 90, 40, 12));
        string text = AllText(result.Pdf);
        Check("unplaceable: the string reaching the area went whole", !text.Contains("Name") && !text.Contains("789A"), text);
        Check("unplaceable: another line stays", text.Contains("Other line"), text);
        Equal("unplaceable: counted as removed whole", 1, result.Areas[0].TextsRemovedWhole);

        // A Type 3 font and vertical writing are never placed.
        string type3 = "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] /CharProcs << /a 8 0 R >> /Encoding << /Differences [65 /a] >> /FirstChar 65 /LastChar 65 /Widths [1000] /Resources << >> >>";
        byte[] t3 = Build(Catalog, Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /T3 5 0 R >> >> /Contents 4 0 R >>",
            Stream("", "BT /T3 10 Tf 100 700 Td (AAAA) Tj ET BT /T3 10 Tf 100 400 Td (AA) Tj ET"), type3, Helvetica, "null", Stream("", "1000 0 0 0 1000 1000 d1 0 0 1000 1000 re f"));
        PdfRedactionResult t3Result = PdfRedactor.Redact(t3, plan => plan.Area(0, 300, 90, 20, 12));
        Equal("type 3: the string on the area's line goes whole", 1, t3Result.Areas[0].TextsRemovedWhole);
    }

    private static void MarkedContent()
    {
        string content = "/Span << /ActualText (" + Secret + ") /Alt (" + Secret + ") >> BDC BT /F1 10 Tf 100 700 Td (" + Secret + ") Tj ET EMC\n"
            + "/Span << /ActualText (kept) >> BDC BT /F1 10 Tf 100 600 Td (elsewhere) Tj ET EMC";
        PdfRedactionResult result = PdfRedactor.Redact(Page(content), plan => plan.Text(Secret));
        string streams = DecodedStreams(result.Pdf);
        Check("marked content: the text equivalents of a sequence that lost glyphs go", !streams.Contains(Secret), streams);
        Check("marked content: another sequence keeps its own", streams.Contains("(kept)"), streams);
    }

    private static void DocumentItems()
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 12, 72, 100, "Patient " + Secret);
        page.Canvas.Text(font, 12, 72, 200, "Second part");
        doc.Info.Title = "Record of " + Secret;
        doc.Info.Author = "Clinic";
        doc.Outline.Add("About " + Secret, page).Add("Child heading", page, 200);
        doc.Outline.Add("Second part", page, 200);
        doc.Attach("notes.txt", Encoding.UTF8.GetBytes("about " + Secret), "text/plain");
        page.AddTextField("patient", 72, 300, 200, 20, "Value " + Secret);
        page.AddTextField("other", 72, 340, 200, 20, "Harmless");
        byte[] source = doc.ToArray();

        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Text(Secret));
        PdfReader after = PdfReader.Open(result.Pdf);
        Check("document: no information", after.Info.Title is null && after.Info.Author is null);
        Check("document: no bookmarks", after.GetBookmarks().Count == 0);
        Check("document: no attachments", after.GetAttachments().Count == 0);
        Check("document: the report names them", result.RemovedFromDocument.Contains("Document information") && result.RemovedFromDocument.Contains("Bookmarks")
            && result.RemovedFromDocument.Contains("Attachments"), string.Join(", ", result.RemovedFromDocument));
        Check("document: a field whose value repeats the words goes", after.GetFormFields().All(f => f.Name != "patient") && after.GetFormFields().Any(f => f.Name == "other"));
        Equal("document: counted", 1, result.FieldsWithText);
        Check("document: no byte of the words in the file", !DecodedStreams(result.Pdf).Contains(Secret) && !Encoding.Latin1.GetString(result.Pdf).Contains(Secret));

        PdfRedactionResult kept = PdfRedactor.Redact(source, plan => { plan.Text(Secret); plan.KeepBookmarks = true; plan.KeepDocumentInfo = true; plan.KeepAttachments = true; });
        PdfReader keptReader = PdfReader.Open(kept.Pdf);
        var titles = keptReader.GetBookmarks().Select(b => b.Title).ToList();
        Check("keep: a bookmark quoting the words goes, its child takes its place", titles.SequenceEqual(["Child heading", "Second part"]), string.Join("|", titles));
        Check("keep: the information stays without the entry that quotes the words", keptReader.Info.Author == "Clinic" && keptReader.Info.Title is null);
        Check("keep: the attachment stays", keptReader.GetAttachments().Count == 1);
    }

    private static void Report()
    {
        // An earlier revision that still holds the words never reaches the new file.
        byte[] first = Page("BT /F1 10 Tf 100 700 Td (" + Secret + ") Tj ET");
        string update = $"4 0 obj\n{Stream("", "BT /F1 10 Tf 100 700 Td (Revised text) Tj ET")}\nendobj\n";
        int start = first.Length;
        string text = Encoding.Latin1.GetString(first);
        int prevXref = int.Parse(text[(text.LastIndexOf("startxref", StringComparison.Ordinal) + 10)..].Split('\n')[0]);
        string tail = update + $"xref\n4 1\n{start:D10} 00000 n \ntrailer\n<< /Size 7 /Root 1 0 R /Prev {prevXref} >>\nstartxref\n{start + update.Length}\n%%EOF\n";
        byte[] revised = [.. first, .. Encoding.Latin1.GetBytes(tail)];
        PdfRedactionResult result = PdfRedactor.Redact(revised, plan => plan.Area(0, 300, 300, 10, 10));
        Check("revisions: the earlier revision is not in the file", !Encoding.Latin1.GetString(result.Pdf).Contains(Secret) && !DecodedStreams(result.Pdf).Contains(Secret));
        Check("revisions: the page shows the last revision", AllText(result.Pdf).Contains("Revised text"));
        Check("report: an area with nothing in it removed nothing", !result.Areas[0].RemovedAnything);
    }
}
