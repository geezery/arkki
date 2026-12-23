using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of the wiki's pages on redaction (Editing and Merging, Security Model).
internal static partial class Recipes
{
    static partial void RunRedactionRecipes()
    {
        RedactByText();
        RedactSearchBoxes();
        RedactKeepItems();
    }

    /// <summary>A received file with a personal identity code on its first page.</summary>
    private static byte[] Statement()
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 12, 72, 100, "Customer: Maija Meikäläinen, 131052-308T");
        page.Canvas.Text(font, 12, 72, 120, "Account FI21 1234 5600 0007 85");
        doc.Info.Title = "Statement for 131052-308T";
        doc.Outline.Add("Customer", page);
        return doc.ToArray();
    }

    private static void RedactByText()
    {
        byte[] pdf = Statement();
        var printed = new Printed();
        #region redact-by-text
        PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
        {
            plan.Text("131052-308T");                 // every place it is written, on every page
            plan.Area(0, 72, 108, 200, 16);            // and an area of the first page, in canvas points
        });
        foreach (PdfRedactionAreaReport area in result.Areas)
            Console.WriteLine($"page {area.PageIndex + 1}: {area.Glyphs} glyphs, "
                + $"{area.ImagesBlanked} images blanked, {area.Paths} paths cut");
        Console.WriteLine("removed: " + string.Join(", ", result.RemovedFromDocument));
        File.WriteAllBytes("redacted.pdf", result.Pdf);
        #endregion
        File.Delete("redacted.pdf");
        string text = PdfReader.Open(result.Pdf).ExtractText();
        Check("recipe redact-by-text", !text.Contains("308T") && !text.Contains("5600") && printed.Text.Contains("page 1: 11 glyphs")
            && printed.Text.Contains("Document information") && printed.Text.Contains("Bookmarks"), printed.Text);
    }

    private static void RedactSearchBoxes()
    {
        byte[] pdf = Statement();
        #region redact-search-boxes
        // Mark what search finds, after reading it: a box of a match can be given to Area as it is.
        PdfReader reader = PdfReader.Open(pdf);
        var matches = reader.SearchText("FI21 1234", new PdfTextSearchOptions { IgnoreCase = true });
        PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
        {
            foreach (PdfTextMatch match in matches)
                foreach (PdfBox box in match.Boxes) plan.Area(match.PageIndex, box, new Color(0.2, 0.2, 0.2));
        });
        #endregion
        string text = PdfReader.Open(result.Pdf).ExtractText();
        Check("recipe redact-search-boxes", !text.Contains("1234") && text.Contains("5600"), text);
    }

    private static void RedactKeepItems()
    {
        byte[] pdf = Statement();
        #region redact-keep-items
        PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
        {
            plan.Text("131052-308T");
            plan.KeepDocumentInfo = true;   // an entry that holds the text is left out all the same
            plan.KeepBookmarks = true;      // titles and places only; a title that holds the text goes
            plan.KeepAttachments = true;    // attached files are kept as they are, unredacted
        });
        #endregion
        PdfReader after = PdfReader.Open(result.Pdf);
        Check("recipe redact-keep-items", after.Info.Title is null && after.GetBookmarks().Count == 1);
    }
}
