using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>One element drawn at a place on a page: where it lands, what it says it took, and that it is all or nothing.</summary>
internal static class DrawOnTests
{
    public static void Run()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        PdfPage page = doc.AddPage();
        double used = new TextBlock("first\nsecond", style).DrawOn(page.Canvas, 100, 200, 150);
        Equal("DrawOn returns the height the element took", 2 * style.LineAdvance, used);
        new TextBlock("below", style).DrawOn(page.Canvas, 100, 200 + used, 150);

        Throws<InvalidOperationException>("an element taller than the height given is refused", () => new TextBlock("hidden\nhidden\nhidden", style).DrawOn(page.Canvas, 0, 0, 150, 2 * style.LineAdvance));
        Throws<InvalidOperationException>("an element that would run off the page is refused", () => new TextBlock("hidden\nhidden", style).DrawOn(page.Canvas, 0, page.Height - style.LineAdvance, 150));
        Throws<ArgumentOutOfRangeException>("a width of zero is refused", () => new TextBlock("hidden", style).DrawOn(page.Canvas, 0, 0, 0));
        Throws<ArgumentNullException>("a canvas is needed", () => new TextBlock("hidden", style).DrawOn(null!, 0, 0, 100));

        PdfReader reader = PdfReader.Open(doc.ToArray());
        IReadOnlyList<PdfTextRun> runs = reader.ExtractTextRuns(0);
        Equal("what was refused left nothing on the page", "first|second|below", string.Join("|", runs.Select(r => r.Text.Trim())));
        Check("the element starts at the place given", runs.All(r => Math.Abs(r.X - 100) < 0.01) && runs[0].Y >= 199 && runs[0].Y < 200 + style.LineAdvance);
        Check("the next one stands below it", runs[2].Y >= 200 + used - 1);
    }
}
