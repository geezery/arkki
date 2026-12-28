using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of the wiki's page about pages as pictures.
internal static partial class Recipes
{
    private static void RunPictureRecipes()
    {
        byte[] pdf = ReceivedInvoice();
        var written = new Dictionary<string, byte[]>();
        var File = new { WriteAllBytes = (Action<string, byte[]>)written.Add };

        #region picture-page
        PdfReader reader = PdfReader.Open(pdf);

        // The whole page on white, for a screen.
        File.WriteAllBytes("page.png", reader.RenderPage(0).ToPng());

        // Every page at a resolution for printing.
        for (int i = 0; i < reader.PageCount; i++)
        {
            PdfPageImage page = reader.RenderPage(i, new PdfRenderOptions { Dpi = 200 });
            File.WriteAllBytes($"page-{i + 1}.jpg", page.ToJpeg());
        }

        // A thumbnail 200 pixels wide.
        PdfPageImage small = reader.RenderPage(0, new PdfRenderOptions { Width = 200 });
        #endregion
        Check("wiki: a page as a picture", small.Width == 200 && small.Height == 283 && written.Count == 1 + reader.PageCount && written["page.png"][1] == 'P' && written["page-1.jpg"][1] == 0xD8, $"{small.Width} by {small.Height}, {written.Count}");

        using var printed = new Printed();
        #region picture-issues
        PdfPageImage picture = reader.RenderPage(0);
        foreach (PdfRenderIssue issue in picture.Issues)
            Console.WriteLine(issue);      // "214 character(s) drawn with letters of another font than Calibri"
        if (!picture.IsComplete)
            Console.WriteLine("Something on the page is not in the picture.");
        #endregion
        Check("wiki: a page with its own fonts has nothing to tell", printed.Text.Length == 0, printed.Text);

        byte[] calibri = System.IO.File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "IBMPlexSans-Regular.ttf"));
        #region picture-fonts
        var fonts = new Dictionary<string, byte[]> { ["Calibri"] = calibri };
        var own = new PdfRenderOptions { FindFont = name => fonts.GetValueOrDefault(name) };
        PdfPageImage right = reader.RenderPage(0, own);
        #endregion
        Check("wiki: a font that is found", right.IsComplete);

        byte[] upload = pdf;
        #region picture-timeout
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            var limits = new PdfRenderOptions { Width = 200, MaxPixels = 1_000_000 };
            byte[] thumbnail = PdfReader.Open(upload).RenderPage(0, limits, time.Token).ToJpeg(80);
            File.WriteAllBytes("thumbnail.jpg", thumbnail);
        }
        catch (OperationCanceledException) { Console.WriteLine("The page took too long to draw."); }
        catch (InvalidDataException e) { Console.WriteLine($"The page was refused: {e.Message}"); }
        #endregion
        Check("wiki: a thumbnail within its time", written.ContainsKey("thumbnail.jpg"));

        #region picture-area
        // The box around the total, large enough to read, with nothing behind it.
        PdfBox total = reader.SearchText("378,00")[0].Boxes[0];
        PdfPageImage cut = reader.RenderPage(0, new PdfRenderOptions
        {
            Area = new PdfBox(total.X - 5, total.Y - 5, total.Width + 10, total.Height + 10),
            Dpi = 300,
            Background = null,
        });
        #endregion
        Check("wiki: a part of a page", cut.Width is > 100 and < 300 && cut.Pixels.Span[3] == 0, $"{cut.Width}");
        PdfDocument changed = PdfDocument.Open(pdf);
        changed.Pages[0].Canvas.Text(changed.AddFont(TestData.Bold), 14, 100, 300, "PAID");
        byte[] approved = pdf, made = changed.ToArray();
        using var said = new Printed();
        #region picture-compare
        PdfReader before = PdfReader.Open(approved), after = PdfReader.Open(made);
        for (int i = 0; i < Math.Min(before.PageCount, after.PageCount); i++)
        {
            PdfImageDifference difference = before.RenderPage(i).Compare(after.RenderPage(i));
            if (difference.IsSame) continue;
            Console.WriteLine($"Page {i + 1}: {difference}");   // "403 of 891662 pixels differ, in 1 area."
            foreach (PdfBox area in difference.Areas)
            {
                string was = before.ExtractText(i, area), now = after.ExtractText(i, area);
                Console.WriteLine($"  \"{was}\" is now \"{now}\"");      // "" is now "PAID"
            }
            File.WriteAllBytes($"page-{i + 1}-changes.png", difference.ToPng());
        }
        #endregion
        Check("wiki: two versions compared", said.Text.StartsWith("Page 1: ", StringComparison.Ordinal) && said.Text.Contains("403 of 891662 pixels differ, in 1 area.\n  \"\" is now \"PAID\"") && written.ContainsKey("page-1-changes.png"), said.Text);
    }
}
