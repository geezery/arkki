using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of docs/wiki/Fonts-Images-Barcodes.md on frames and anchors.
internal static partial class Recipes
{
    private static void RunImageRecipes()
    {
        var (doc, _, body) = Given();
        PdfImage photo = PdfImage.Load(File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", "orientation-1.jpg")));
        #region images-frame
        // A portrait in a column of any width: always three to four, cut at the bottom and never at the top.
        var portrait = new ImageBox(photo, maxWidth: Unit.Mm(60), maxHeight: Unit.Mm(80))
        {
            Fit = ImageFit.Cover,
            AspectRatio = 3.0 / 4,
            Anchor = new ImageAnchor(HAlign.Center, VAlign.Top),
        };
        #endregion
        new FlowDocument { Content = new Row().Add(Len.Star(), portrait).Add(Len.Star(2), new TextBlock("Anna", body)) }.RenderTo(doc);
        Check("recipe images-frame renders", PdfReader.Open(doc.ToArray()).ExtractText(0).Contains("Anna"));
        ImagesSvg();
    }

    private static void ImagesSvg()
    {
        var (doc, _, _) = Given();
        byte[] fontFile = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));
        #region images-svg
        string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 40">
              <circle cx="20" cy="20" r="16" fill="currentColor"/>
              <path d="M12 20l6 6 11-12" fill="none" stroke="white" stroke-width="4"/>
              <text x="44" y="26" font-family="Inter, sans-serif" font-size="18">Paid</text>
            </svg>
            """;
        SvgOptions options = new SvgOptions { CurrentColor = Color.FromHex("#2E8B57") }
            .AddFont("Inter", TrueTypeFont.Load(fontFile));   // bold and italic faces can follow
        PdfGraphic badge = PdfGraphic.FromSvg(svg, options);  // load once, share it

        PdfPage page = doc.AddPage();
        page.Canvas.Graphic(badge, 50, 50, badge.Width, badge.Height);
        var inFlow = new ImageBox(badge, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20)) { Alt = "Paid" };
        #endregion
        new FlowDocument { Content = inFlow }.RenderTo(doc);
        PdfReader made = PdfReader.Open(doc.ToArray());
        Check("recipe images-svg draws text", made.ExtractText(0).Contains("Paid") && made.ExtractText(1).Contains("Paid"));
    }
}
