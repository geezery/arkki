using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Two pictures of a page compared: what counts as different, where the differences are said to be, and the picture of them.</summary>
internal static class RenderCompareTests
{
    public static void Run()
    {
        SameAndDifferent();
        Places();
        Sizes();
        Tolerance();
        Documents();
    }

    private static PdfPageImage Draw(string content, double dpi = 72, string page = "", PdfBox? area = null, Color? background = null, bool clear = false) =>
        PdfReader.Open(RenderSamples.Page(content, "", page)).RenderPage(0, new PdfRenderOptions { Dpi = dpi, Area = area, Background = clear ? null : background ?? Color.White });

    private static bool Close(PdfBox box, double x, double y, double width, double height, double within = 0.01) =>
        Math.Abs(box.X - x) <= within && Math.Abs(box.Y - y) <= within && Math.Abs(box.Width - width) <= within && Math.Abs(box.Height - height) <= within;

    private static void SameAndDifferent()
    {
        const string square = "1 0 0 rg 10 10 30 30 re f";
        PdfImageDifference none = Draw(square).Compare(Draw(square));
        Check("compare: a page is the same as itself", none.IsSame && none.DifferentPixels == 0 && none.Areas.Count == 0);
        Equal("compare: nothing to say", "The pictures are the same.", none.ToString());

        // A square of 10 points more at the page's point (60, 20) from the bottom, which is (60, 70) from the top.
        PdfImageDifference one = Draw(square).Compare(Draw(square + " 0 0 1 rg 60 20 10 10 re f"));
        Check("compare: a square more is seen", !one.IsSame);
        Equal("compare: every pixel of the square is counted", 100, one.DifferentPixels);
        Equal("compare: the size compared", (100, 100), (one.Width, one.Height));
        Check("compare: one area, where the square is", one.Areas.Count == 1 && Close(one.Areas[0], 60, 70, 10, 10), string.Join("; ", one.Areas));
        Equal("compare: the difference in words", "100 of 10000 pixels differ, in 1 area.", one.ToString());

        // The same colour under no opacity at all is no difference: nobody sees it.
        PdfPageImage clear = Draw(square, clear: true);
        Check("compare: transparent paper is the same as itself", clear.Compare(Draw(square, clear: true)).IsSame);
        Equal("compare: paper against no paper", 10000 - 900, clear.Compare(Draw(square)).DifferentPixels);

        Throws<ArgumentNullException>("compare: with nothing", () => clear.Compare(null!));
        Throws<ArgumentOutOfRangeException>("compare: a tolerance below zero", () => clear.Compare(clear, -1));
        Throws<ArgumentOutOfRangeException>("compare: a tolerance above a byte", () => clear.Compare(clear, 256));

        // The picture of the difference: red where the pages differ, and the rest of the first page faint.
        PdfPageImage shown = PdfReader.Open(Picture(one.ToPng(), 100, 100)).RenderPage(0, new PdfRenderOptions { Dpi = 72 });
        Equal("compare: the picture marks the difference in red", "DC0000", Pixel(shown, 65, 75));
        Equal("compare: the picture leaves the paper white", "FFFFFF", Pixel(shown, 80, 20));
        Equal("compare: the picture shows the first page faintly", "CDCDCD", Pixel(shown, 20, 75));
    }

    private static string Pixel(PdfPageImage image, int x, int y) => Convert.ToHexString(image.Pixels.Span.Slice((y * image.Width + x) * 4, 3));

    private static byte[] Picture(byte[] png, int width, int height)
    {
        var doc = new PdfDocument();
        doc.AddPage(width, height).Canvas.Image(PdfImage.Load(png), 0, 0, width, height);
        return doc.ToArray();
    }

    private static void Places()
    {
        // Two changes far apart are two areas, from the top down; letters of one word are one.
        PdfImageDifference two = Draw("").Compare(Draw("0 g 70 10 20 5 re f 10 80 5 5 re f 17 80 5 5 re f 24 80 5 5 re f"), 0);
        Check("compare: areas from the top down, and pieces that lie close as one", two.Areas.Count == 2 && Close(two.Areas[0], 10, 15, 19, 5) && Close(two.Areas[1], 70, 85, 20, 5),
            string.Join("; ", two.Areas));

        // A finer picture says the same place.
        PdfImageDifference fine = Draw("", 300).Compare(Draw("0 g 30 40 12 6 re f", 300));
        Check("compare: the place does not depend on the resolution", fine.Areas.Count == 1 && Close(fine.Areas[0], 30, 54, 12, 6, 0.25), string.Join("; ", fine.Areas));

        // A part of the page: the area is where it is on the whole page.
        var part = new PdfBox(20, 30, 60, 50);
        PdfImageDifference inPart = Draw("", area: part).Compare(Draw("0 g 30 40 12 6 re f", area: part));
        Check("compare: a part of a page says places of the whole page", inPart.Areas.Count == 1 && Close(inPart.Areas[0], 30, 54, 12, 6), string.Join("; ", inPart.Areas));

        // A turned page is shown turned, and the place is still that of its canvas.
        foreach (int turn in new[] { 90, 180, 270 })
        {
            PdfImageDifference turned = Draw("", page: $"/Rotate {turn}").Compare(Draw("0 g 30 40 12 6 re f", page: $"/Rotate {turn}"));
            Check($"compare: the place on a page turned {turn}", turned.Areas.Count == 1 && Close(turned.Areas[0], 30, 54, 12, 6), string.Join("; ", turned.Areas));
        }
    }

    private static void Sizes()
    {
        PdfPageImage small = Draw("", area: new PdfBox(0, 0, 80, 100)), large = Draw("");
        PdfImageDifference d = small.Compare(large);
        Equal("compare: the size is that of the larger picture", (100, 100), (d.Width, d.Height));
        Equal("compare: what only one picture has is different", 2000, d.DifferentPixels);
        Check("compare: pictures of two sizes are never the same", !d.IsSame && !large.Compare(small).IsSame);
        Equal("compare: the picture of the difference has the larger size", (100, 100), Size(d.ToPng()));
    }

    private static (int, int) Size(byte[] png) => (png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23]);

    private static void Tolerance()
    {
        PdfPageImage a = Draw("0.5 g 0 0 100 100 re f"), b = Draw("0.51 g 0 0 100 100 re f");
        int apart = Math.Abs(a.Pixels.Span[0] - b.Pixels.Span[0]);
        Check("compare: two greys are apart", apart is > 0 and < 10, apart.ToString());
        Equal("compare: without tolerance a shade is a difference", 10000, a.Compare(b).DifferentPixels);
        Check("compare: within the tolerance it is none", a.Compare(b, apart).IsSame && !a.Compare(b, apart - 1).IsSame);
    }

    /// <summary>What the comparison is for: a document made twice, the second time with one word changed.</summary>
    private static void Documents()
    {
        static byte[] Letter(string amount)
        {
            var doc = new PdfDocument();
            doc.Info.CreationDate = TestData.Date;
            var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 11);
            new FlowDocument
            {
                Content = new Column(
                    new TextBlock("Dear customer,", style),
                    new TextBlock("The amount to pay is " + amount + ".", style),
                    new TextBlock("Kind regards", style)) { Spacing = 12 },
            }.RenderTo(doc);
            return doc.ToArray();
        }

        PdfReader before = PdfReader.Open(Letter("120,00")), after = PdfReader.Open(Letter("150,00"));
        PdfImageDifference d = before.RenderPage(0).Compare(after.RenderPage(0));
        Check("compare: one changed digit is one area", d.Areas.Count == 1, d.ToString());
        Equal("compare: the area gives the letters that changed", ("2", "5"),
            (before.ExtractText(0, Grow(d.Areas[0])).Trim(), after.ExtractText(0, Grow(d.Areas[0])).Trim()));
        Check("compare: the same document made twice is the same", before.RenderPage(0).Compare(PdfReader.Open(Letter("120,00")).RenderPage(0)).IsSame);
    }

    private static PdfBox Grow(PdfBox box) => new(box.X - 1, box.Y - 2, box.Width + 2, box.Height + 4);
}
