using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

// The examples of the wiki's Reading page.
internal static partial class Recipes
{
    static partial void RunReadingRecipes()
    {
        ReadingOpen();
        ReadingSearch();
        ReadingLines();
        ReadingReport();
        ReadingComments();
        ReadingActiveContent();
        ReadingNavigation();
        ReadingLimits();
        RunFileRecipes();
    }

    /// <summary>What an example prints: started before its region, and read after it.</summary>
    private sealed class Printed : IDisposable
    {
        private readonly TextWriter _console = Console.Out;
        private readonly StringWriter _text = new() { NewLine = "\n" };

        public Printed() => Console.SetOut(_text);

        public string Text
        {
            get
            {
                Dispose();
                return _text.ToString();
            }
        }

        public void Dispose() => Console.SetOut(_console);
    }

    /// <summary>A two-page invoice from Konepaja Oy: a label over two lines, a table and two columns.</summary>
    private static byte[] ReceivedInvoice()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        doc.Info.Title = "Invoice 12345";
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfCanvas c = doc.AddPage().Canvas;
        c.Text(font, 12, 50, 60, "Invoice number");
        c.Text(font, 12, 140, 60, "12345");
        c.Text(font, 10, 50, 130, "Ostaja Ky");
        c.Text(font, 10, 50, 145, "Satamakatu 1");
        c.Text(font, 10, 320, 130, "Konepaja Oy");
        c.Text(font, 10, 50, 300, "Total");
        c.Text(font, 10, 450, 300, "378,00");
        c.Text(font, 10, 50, 600, "Signature of the authorised");
        c.Text(font, 10, 50, 612, "representative");
        doc.AddPage().Canvas.Text(font, 12, 50, 60, "Invoice number 12345, page 2");
        return doc.ToArray();
    }

    private static void ReadingOpen()
    {
        byte[] received = ReceivedInvoice();
        var printed = new Printed();
        #region reading-open
        PdfReader reader = PdfReader.Open(received);          // a byte[] or a Stream
        Console.WriteLine($"{reader.PageCount} pages, \"{reader.Info.Title}\", PDF {reader.Version}");

        string first = reader.ExtractText(0);                 // pages are counted from zero
        string everything = reader.ExtractText();
        #endregion
        Check("recipe reading-open", printed.Text.StartsWith("2 pages, \"Invoice 12345\", PDF ") && first.Contains("Total") && everything.Contains("page 2"));

        byte[] upload = Encoding.ASCII.GetBytes("<html>404 Not Found</html>");
        string? password = null;
        printed = new Printed();
        #region reading-failures
        try
        {
            PdfReader file = PdfReader.Open(upload, password);
            Console.WriteLine(file.ExtractText());
        }
        catch (PdfPasswordException) { Console.WriteLine("The file needs a password, or another one."); }
        catch (InvalidDataException e) { Console.WriteLine($"The file is damaged or refused: {e.Message}"); }
        catch (NotSupportedException e) { Console.WriteLine($"Arkki does not read this: {e.Message}"); }
        #endregion
        Check("recipe reading-failures", printed.Text.StartsWith("The file is damaged or refused: Not a PDF file"));
    }

    private static void ReadingSearch()
    {
        byte[] received = ReceivedInvoice();
        PdfReader reader = PdfReader.Open(received);
        var printed = new Printed();
        #region reading-search
        foreach (PdfTextMatch m in reader.SearchText("Invoice number 12345"))
            Console.WriteLine($"page {m.PageIndex + 1}: {m.Text}");
        #endregion
        Equal("recipe reading-search", "page 1: Invoice number 12345\npage 2: Invoice number 12345\n", printed.Text);

        #region reading-search-label
        var loose = new PdfTextSearchOptions
        {
            IgnoreCase = true,
            IgnoreCharacterForms = true,
            WholeWords = true,
        };
        PdfTextMatch label = reader.SearchText(0, "signature of the authorised representative", loose)[0];

        // The label wraps, so it has two boxes. The field goes under the last one.
        PdfBox last = label.Boxes[^1];
        PdfDocument doc = PdfDocument.Open(received);
        doc.Pages[0].AddSignatureField("signer", last.X, last.Bottom + 4, 180, 40);
        byte[] prepared = doc.ToArray();
        #endregion
        Check("recipe reading-search-label", label.Boxes.Count == 2 && label.Text == "Signature of the authorised\nrepresentative"
            && PdfReader.Open(prepared).GetFormFields().Single().Name == "signer");
    }

    private static void ReadingLines()
    {
        PdfReader reader = PdfReader.Open(ReceivedInvoice());
        var printed = new Printed();
        #region reading-lines
        foreach (PdfTextLine line in reader.GetTextLines(0))
            Console.WriteLine($"{line.Text}   ({line.Runs.Count} pieces)");      // "Total 378,00   (2 pieces)"
        #endregion
        string lines = printed.Text;
        Check("recipe reading-lines", lines.Contains("Total 378,00   (2 pieces)\n") && lines.Contains("Ostaja Ky Konepaja Oy   (2 pieces)\n"), lines);

        #region reading-area
        string buyer = reader.ExtractText(0, new PdfBox(X: 50, Y: 115, Width: 220, Height: 60));
        string seller = reader.ExtractText(0, new PdfBox(X: 300, Y: 115, Width: 220, Height: 60));
        #endregion
        Equal("recipe reading-area", ("Ostaja Ky\nSatamakatu 1", "Konepaja Oy"), (buyer, seller));
    }

    private static void ReadingReport()
    {
        byte[] received = Build("<< /Type /Catalog /Pages 2 0 R >>", Pages(3),
            "<< /Type /Page /Parent 2 0 R /Resources << /Font << /F << /Type /Font /Subtype /Type1 /BaseFont /ABCDEF+Oddity /Encoding << /Differences [1 /T /g7 /g8] >> >> >> >> /Contents 4 0 R >>",
            Stream("", "BT /F 12 Tf <010203> Tj ET"));
        var printed = new Printed();
        #region reading-report
        PdfReader reader = PdfReader.Open(received);
        PdfReadReport report = reader.GetReadReport();          // or of one page: GetReadReport(0)
        if (!report.IsComplete)
            foreach (PdfReadIssue issue in report.Issues)
                Console.WriteLine(issue);      // "page index 0: 2 unidentified character(s) in font Oddity"
        #endregion
        Equal("recipe reading-report", "page index 0: 2 unidentified character(s) in font Oddity\n", printed.Text);
        Equal("recipe reading-report: the text", "T\uFFFD\uFFFD", reader.ExtractText());
    }

    /// <summary>A contract page with a highlighted price, a thread of two replies under it, and two links.</summary>
    private static byte[] ReviewedContract() => Build(
        "<< /Type /Catalog /Pages 2 0 R >>", Pages(3, 4),
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 5 0 R /Resources << /Font << /F 6 0 R >> >> /Annots [7 0 R 8 0 R 9 0 R 10 0 R 11 0 R] >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
        Stream("", "BT /F 12 Tf 50 700 Td (The price is 100 euros) Tj ET"),
        $"<< /Type /Font /Subtype /TrueType /BaseFont /Helvetica /FirstChar 32 /LastChar 126 /Widths [{string.Join(' ', Enumerable.Repeat("500", 95))}] /Encoding /WinAnsiEncoding >>",
        "<< /Type /Annot /Subtype /Highlight /Rect [50 696 200 712] /QuadPoints [128 712 188 712 128 696 188 696] /T (Maija) /Contents (Too high) >>",
        "<< /Type /Annot /Subtype /Text /Rect [50 640 70 660] /IRT 7 0 R /T (Ville) /Contents (It includes delivery) >>",
        "<< /Type /Annot /Subtype /Text /Rect [50 600 70 620] /IRT 8 0 R /T (Maija) /Contents (Fine then) >>",
        "<< /Type /Annot /Subtype /Link /Rect [50 500 90 512] /A << /S /URI /URI (https://example.com/terms) >> >>",
        "<< /Type /Annot /Subtype /Link /Rect [50 480 90 492] /Dest [4 0 R /XYZ 0 700 null] >>");

    private static void ReadingComments()
    {
        PdfReader reader = PdfReader.Open(ReviewedContract());
        var printed = new Printed();
        #region reading-comments
        IReadOnlyList<PdfAnnotationInfo> notes = reader.GetAnnotations(0);

        // ReplyTo is the place of the answered note in the same list.
        ILookup<int?, int> replies = Enumerable.Range(0, notes.Count).ToLookup(i => notes[i].ReplyTo);

        void Print(int index, int depth)
        {
            PdfAnnotationInfo note = notes[index];
            string indent = new(' ', depth * 2);
            if (note.Contents is not null) Console.WriteLine($"{indent}{note.Author}: {note.Contents}");
            if (depth < 50) foreach (int reply in replies[index]) Print(reply, depth + 1);
        }
        foreach (int start in replies[null]) Print(start, 0);
        // Maija: Too high
        //   Ville: It includes delivery
        //     Maija: Fine then
        #endregion
        Equal("recipe reading-comments", "Maija: Too high\n  Ville: It includes delivery\n    Maija: Fine then\n", printed.Text);

        printed = new Printed();
        #region reading-marked
        foreach (PdfAnnotationInfo a in reader.GetAnnotations(0))
        {
            string words = string.Join(" ", a.Boxes.Select(b => reader.ExtractText(0, b)));
            if (a.Kind is PdfAnnotationKind.Highlight or PdfAnnotationKind.StrikeOut)
                Console.WriteLine($"{a.Kind}: \"{words}\"");
            if (a.Kind == PdfAnnotationKind.Link)
                Console.WriteLine($"Link to {a.Uri ?? $"page {a.Destination?.PageIndex + 1}"}");
        }
        #endregion
        Equal("recipe reading-marked", "Highlight: \"100 euros\"\nLink to https://example.com/terms\nLink to page 2\n", printed.Text);
    }

    private static void ReadingActiveContent()
    {
        PdfReader reader = PdfReader.Open(Build(
            "<< /Type /Catalog /Pages 2 0 R /OpenAction << /S /JavaScript /JS (app.alert\\(1\\)) >> >>", Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [<< /Subtype /Link /Rect [0 0 9 9] /A << /S /URI /URI (https://example.com/) >> >>] >>"));
        var printed = new Printed();
        #region reading-active-content
        PdfActiveContent report = reader.GetActiveContent();
        bool hold = !report.IsComplete                       // something could not be read: suspect
            || report.HasJavaScript || report.HasLaunchActions || report.HasEmbeddedFiles
            || report.Has(PdfActiveContentKind.SubmitForm)
            || report.Has(PdfActiveContentKind.ExternalStream)
            || report.Has(PdfActiveContentKind.XfaForm);
        Console.WriteLine(hold ? "Hold this file for a closer look." : "Nothing found.");

        foreach (PdfActiveContentItem item in report.Items)
            Console.WriteLine(item);   // "JavaScript in document, when the document is opened: 12 characters"
        #endregion
        Equal("recipe reading-active-content", "Hold this file for a closer look.\nJavaScript in document, when the document is opened: 12 characters\n"
            + "URI in annotation (page index 0): https://example.com/\n", printed.Text);
    }

    /// <summary>A manual of six pages: a preface in roman numbers, two chapters, an appendix, and a trimmed first page.</summary>
    private static byte[] Manual() => Build([
        "<< /Type /Catalog /Pages 2 0 R /PageLabels << /Nums [0 << /S /r >> 2 << /S /D >> 4 << /S /D /P (A-) >>] >> "
            + "/Names << /Dests << /Names [(chapter-1) [5 0 R /XYZ 0 700 null] (chapter-2) [6 0 R /XYZ 0 800 null]] >> >> >>",
        Pages(3, 4, 5, 6, 7, 8),
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 620 820] /TrimBox [10 10 610 810] /BleedBox [1 1 619 819] >>",
        .. Enumerable.Repeat("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", 5)]);

    private static void ReadingNavigation()
    {
        PdfReader reader = PdfReader.Open(Manual());
        var printed = new Printed();
        #region reading-labels
        IReadOnlyList<string>? labels = reader.GetPageLabels();       // "i", "ii", "1", "2", "A-1", "A-2"
        string shown = labels?[4] ?? "5";                             // null: the pages have numbers only
        // The page a person calls "2"; -1 when there is none.
        int index = labels is null ? 3 : labels.ToList().IndexOf("2");
        #endregion
        #region reading-destinations
        foreach (PdfDestination d in reader.GetNamedDestinations())   // what manual.pdf#chapter-1 opens
            Console.WriteLine($"{d.Name}: page index {d.PageIndex}, {d.Top} points down");
        #endregion
        Equal("recipes reading-labels and reading-destinations", "A-1 3 chapter-1: page index 2, 100 points down\nchapter-2: page index 3, 0 points down\n",
            $"{shown} {index} {printed.Text}");

        PdfDocument doc = PdfDocument.Open(Manual());
        printed = new Printed();
        #region reading-boxes
        PdfPageBoxes boxes = reader.GetPageBoxes(0);
        Console.WriteLine($"finished size {boxes.TrimBox.Width} x {boxes.TrimBox.Height} points, "
            + $"turned {boxes.Rotation} degrees");

        PdfBox trim = boxes.ToCanvas(boxes.TrimBox);                  // where to draw on the page's canvas
        doc.Pages[0].Canvas.StrokeRect(trim.X, trim.Y, trim.Width, trim.Height);
        #endregion
        Equal("recipe reading-boxes", "finished size 600 x 800 points, turned 0 degrees\n", printed.Text);
        Equal("recipe reading-boxes gives canvas coordinates", new PdfBox(10, 10, 600, 800), trim);
    }

    private static void ReadingLimits()
    {
        using var stream = new MemoryStream(ReceivedInvoice());
        var printed = new Printed();
        #region reading-limits
        var limits = new PdfReaderOptions
        {
            MaxPages = 500,
            MaxObjects = 200_000,
            MaxDecodedStreamBytes = 32 * 1024 * 1024,        // one stream
            MaxTotalDecodedBytes = 256L * 1024 * 1024,       // all of them together
            MaxNestingDepth = 64,
            MaxCharactersPerPage = 200_000,
        };
        try
        {
            PdfReader upload = PdfReader.Open(stream, limits);
            Console.WriteLine(upload.ExtractText());          // the limits hold here too
        }
        catch (InvalidDataException e)
        {
            Console.WriteLine($"Refused: {e.Message}");       // the message names the limit
        }
        #endregion
        Check("recipe reading-limits lets an ordinary file through", printed.Text.Contains("378,00"));
        Throws<InvalidDataException>("and stops one page too many", () => PdfReader.Open(ReceivedInvoice(), new PdfReaderOptions { MaxPages = 1 }));
    }
}
