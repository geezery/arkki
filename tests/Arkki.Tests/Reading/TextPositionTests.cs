using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>Text comes back with the boxes it covers, in the coordinates the canvas draws in.</summary>
internal static class TextPositionTests
{
    private const string Helvetica = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>";

    public static void Run()
    {
        OnTheCanvas();
        RunsAndGaps();
        CropBoxAndRotation();
        FormsAndOperators();
        OtherProducers();
        NextToTheWords();
    }

    private static bool Near(double a, double b, double tolerance = 0.05) => Math.Abs(a - b) <= tolerance;

    private static void OnTheCanvas()
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 12, 72, 100, "Signature: here");
        page.Canvas.TextRotated(font, 10, 300, 400, 90, "Turned");
        PdfReader reader = PdfReader.Open(doc.ToArray());

        PdfTextRun run = reader.ExtractTextRuns(0)[0];
        Equal("run: text", "Signature: here", run.Text);
        Check("run: starts where the canvas drew it", Near(run.X, 72), $"{run.X}");
        Check("run: as wide as the font says", Near(run.Width, font.Width("Signature: here", 12)), $"{run.Width}");
        Check("run: from the ascent above the baseline", Near(run.Y, 100 - font.Ascent * 12), $"{run.Y}");
        Check("run: to the descent below it", Near(run.Y + run.Height, 100 - font.Descent * 12), $"{run.Y + run.Height}");
        Check("run: font size", Near(run.FontSize, 12));

        PdfTextRun found = reader.FindText(0, "here").Single();
        Equal("find: the found text", "here", found.Text);
        Check("find: its own box", Near(found.X, 72 + font.Width("Signature: ", 12)) && Near(found.Width, font.Width("here", 12)), $"{found.X} {found.Width}");
        Check("find: same line as the run", Near(found.Y, run.Y) && Near(found.Height, run.Height));
        Equal("find: case matters", 0, reader.FindText(0, "SIGNATURE").Count);
        Equal("find: unless asked not to", "Signature", reader.FindText(0, "SIGNATURE", ignoreCase: true).Single().Text);
        Equal("find: every occurrence", 3, reader.FindText(0, "e").Count(r => r.Y < 200));
        Equal("find: nothing", 0, reader.FindText(0, "missing").Count);
        Throws<ArgumentException>("find: empty text is refused", () => reader.FindText(0, ""));
        Throws<ArgumentOutOfRangeException>("find: a page that is not there", () => reader.FindText(1, "x"));
        Throws<ArgumentOutOfRangeException>("runs: a page that is not there", () => reader.ExtractTextRuns(-1));

        // Text turned a quarter: it reads upwards from (300, 400), so its box is tall and narrow.
        PdfTextRun turned = reader.FindText(0, "Turned").Single();
        double length = font.Width("Turned", 10);
        Check("turned text: a tall box", Near(turned.Height, length) && Near(turned.Width, (font.Ascent - font.Descent) * 10), $"{turned.Width} x {turned.Height}");
        Check("turned text: ends at its starting point", Near(turned.Y + turned.Height, 400) && Near(turned.X, 300 - font.Ascent * 10), $"{turned.X} {turned.Y}");
    }

    private static void RunsAndGaps()
    {
        // The cells of a table row are runs of their own; the styles of one paragraph are one run.
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]);
        table.AddRow(style, "Machining", "258,00");
        new FlowDocument
        {
            Content = new Column(
                new TextBlock([new TextSpan("Due ", style), new TextSpan("today", style with { Bold = true }), new TextSpan(".", style)]),
                table),
        }.RenderTo(doc);
        IReadOnlyList<PdfTextRun> runs = PdfReader.Open(doc.ToArray()).ExtractTextRuns(0);
        Equal("runs: paragraph, then the cells", "Due today.|Machining|258,00", string.Join("|", runs.Select(r => r.Text)));
        Check("runs: the cells share a line", Near(runs[1].Y, runs[2].Y) && runs[2].X > runs[1].X + runs[1].Width + 100);
        Check("runs: the right cell ends inside the page", runs[2].X + runs[2].Width < doc.Pages[0].Width - 20, $"{runs[2].X + runs[2].Width}");
    }

    internal static byte[] OnePage(string pageEntries, string content, params string[] more) => Build([Catalog, Pages(3),
        $"<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 5 0 R >> /XObject << /Fm 6 0 R >> >> /Contents 4 0 R {pageEntries} >>",
        Stream("", content), Helvetica, .. more]);

    private static void CropBoxAndRotation()
    {
        // Helvetica without widths has those of the standard font: Hello is 2278 thousandths wide.
        const string content = "BT /F1 10 Tf 100 700 Td (Hello) Tj ET";
        PdfTextRun plain = PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", content)).ExtractTextRuns(0).Single();
        Check("media box: x from the left, y from the top", Near(plain.X, 100) && Near(plain.Y + plain.Height, 100 + 2) && Near(plain.Width, 22.78), $"{plain.X} {plain.Y} {plain.Width} {plain.Height}");
        // In a font nobody knows, every glyph counts as half the font size wide.
        byte[] unknown = Build([Catalog, Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>", Stream("", content), Helvetica.Replace("Helvetica", "Oddity")]);
        Check("a font without widths", Near(PdfReader.Open(unknown).ExtractTextRuns(0).Single().Width, 25));

        // A crop box that starts inside the sheet moves the origin, exactly as it does for the canvas.
        byte[] cropped = OnePage("/MediaBox [0 0 600 800] /CropBox [50 60 550 760]", content);
        PdfTextRun inCrop = PdfReader.Open(cropped).ExtractTextRuns(0).Single();
        Check("crop box: measured from the visible corner", Near(inCrop.X, 50) && Near(inCrop.Y + inCrop.Height, 60 + 2), $"{inCrop.X} {inCrop.Y}");

        // The page's rotation turns what the viewer shows, not the canvas: the box is where a stamp would cover the text.
        byte[] rotated = OnePage("/MediaBox [0 0 600 800] /CropBox [50 60 550 760] /Rotate 90", content);
        PdfTextRun onRotated = PdfReader.Open(rotated).ExtractTextRuns(0).Single();
        Check("rotated page: canvas coordinates all the same", Near(onRotated.X, inCrop.X) && Near(onRotated.Y, inCrop.Y));

        // Proof by drawing: text stamped at the found box's corner is found again at the same place.
        PdfDocument doc = PdfDocument.Open(rotated);
        PdfFont font = doc.AddFont(TestData.Regular);
        doc.Pages[0].Canvas.Text(font, 10, onRotated.X, onRotated.Y + onRotated.Height, "Stamp");
        PdfTextRun stamp = PdfReader.Open(doc.ToArray()).FindText(0, "Stamp").Single();
        Check("a stamp drawn at a found box lands on it", Near(stamp.X, onRotated.X) && Near(stamp.Y + stamp.Height, onRotated.Y + onRotated.Height - font.Descent * 10), $"{stamp.X} {stamp.Y}");
    }

    private static void FormsAndOperators()
    {
        // A scaled and moved coordinate system, restored afterwards.
        PdfReader scaled = PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", "q 2 0 0 2 50 100 cm BT /F1 10 Tf 10 20 Td (Big) Tj ET Q BT /F1 10 Tf 10 20 Td (Small) Tj ET"));
        IReadOnlyList<PdfTextRun> two = scaled.ExtractTextRuns(0);
        Check("cm: scale and move", Near(two[0].X, 70) && Near(two[0].FontSize, 20) && Near(two[0].Width, 28.9) && Near(two[0].Y + two[0].Height, 800 - 140 + 4), $"{two[0].X} {two[0].Y} {two[0].Width}");
        Check("Q: restored", Near(two[1].X, 10) && Near(two[1].FontSize, 10));

        // Kerned pieces of one word are one run; a wide gap inside a line is a space.
        PdfReader kerned = PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 100 700 Td [(Sig) -20 (nature:)] TJ 0 -20 Td [(Hello) -400 (World)] TJ ET"));
        Equal("TJ: kerning keeps the word whole, a gap is a space", "Signature:|Hello World", string.Join("|", kerned.ExtractTextRuns(0).Select(r => r.Text)));
        PdfTextRun across = kerned.FindText(0, "gnat").Single();
        Check("TJ: a found word spans the pieces", Near(across.X, 108.89) && Near(across.Width, 19.46 + 0.2), $"{across.X} {across.Width}");
        Check("TJ: the kerning moves what follows", Near(kerned.FindText(0, "nature").Single().X, 114.65));

        // Character and word spacing, horizontal scaling and rise move what follows.
        PdfReader spaced = PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 2 Tc 3 Tw 50 Tz 4 Ts 100 700 Td (a b) Tj ET"));
        PdfTextRun s = spaced.ExtractTextRuns(0).Single();
        // A letter is 2.78 wide at half scale and the space 1.39; the gaps add (2 + 3) / 2 after the space and 2 / 2 after a letter.
        Check("Tc, Tw, Tz: advance", Near(s.Width, 2.78 + 1 + 1.39 + 2.5 + 2.78), $"{s.Width}");
        Check("Ts: rise lifts the box", Near(s.Y + s.Height, 100 + 2 - 4), $"{s.Y + s.Height}");

        // Text inside a form XObject, placed by the form's matrix; the form also tries to draw itself.
        string form = Stream("/Type /XObject /Subtype /Form /BBox [0 0 200 50] /Matrix [1 0 0 1 300 400] /Resources << /Font << /F9 5 0 R >> /XObject << /Fm 6 0 R >> >>",
            "BT /F9 10 Tf 5 5 Td (Inside) Tj ET /Fm Do");
        PdfReader withForm = PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 10 10 Td (Before) Tj ET q /Fm Do Q BT 10 30 Td (After) Tj ET", form));
        IReadOnlyList<PdfTextRun> three = withForm.ExtractTextRuns(0);
        Equal("form: its text is read in place", "Before|Inside|After", string.Join("|", three.Select(r => r.Text)));
        Check("form: placed by its matrix", Near(three[1].X, 305) && Near(three[1].Y + three[1].Height, 800 - 405 + 2), $"{three[1].X} {three[1].Y}");
        Check("form: the page's font is back afterwards", Near(three[2].FontSize, 10) && Near(three[2].X, 10));
        Check("form: plain text has it too", withForm.ExtractText(0).Contains("Inside"), withForm.ExtractText(0));

        // More text than a page holds is refused rather than gathered.
        byte[] flood = OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf (" + new string('a', ReaderLimits.CharactersPerPage + 1) + ") Tj ET");
        Throws<InvalidDataException>("a page with millions of characters is refused", () => PdfReader.Open(flood).ExtractTextRuns(0));

        // Text scaled to nothing has no box and no run.
        Equal("degenerate text is skipped", 0, PdfReader.Open(OnePage("/MediaBox [0 0 600 800]", "BT /F1 10 Tf 0 0 0 0 5 5 Tm (Gone) Tj ET")).ExtractTextRuns(0).Count);
    }

    private static void OtherProducers()
    {
        foreach (string name in (string[])["ghostscript", "objstm", "uncompressed", "arkki-2pages"])
        {
            PdfReader reader = PdfReader.Open(TestData.Pdf(name));
            PdfTextRun second = reader.FindText(1, "Second page").Single();
            var (w, h) = reader.GetPageSize(1);
            Check($"{name}: found text lies on the page", second.X > 0 && second.X + second.Width < w && second.Y > 0 && second.Y + second.Height < h && second.Width > 30 && second.Height > 5,
                $"{second.X} {second.Y} {second.Width} {second.Height}");
        }
        PdfReader lo = PdfReader.Open(TestData.Pdf("libreoffice"));
        PdfTextRun finnish = lo.FindText(0, "äöå").Single();
        Check("libreoffice: Finnish letters are found with a box", finnish.Width > 10 && finnish.Height > 5, $"{finnish.Width} {finnish.Height}");
    }

    /// <summary>The use the feature is for: a signature field placed next to the words on a contract.</summary>
    private static void NextToTheWords()
    {
        var contract = new PdfDocument();
        PdfFont font = contract.AddFont(TestData.Regular);
        contract.AddPage().Canvas.Text(font, 11, 60, 700, "Signature:");
        byte[] pdf = contract.ToArray();

        PdfTextRun label = PdfReader.Open(pdf).FindText(0, "Signature:").Single();
        PdfDocument doc = PdfDocument.Open(pdf);
        doc.Pages[0].AddSignatureField("signer", label.X + label.Width + 6, label.Y - 20, 180, label.Height + 24);
        byte[] ready = doc.ToArray();
        Equal("a signature field next to the found words", PdfFieldKind.Signature, PdfReader.Open(ready).GetFormFields().Single().Kind);
        External.QpdfClean("signature field next to found text", ready);
    }
}
