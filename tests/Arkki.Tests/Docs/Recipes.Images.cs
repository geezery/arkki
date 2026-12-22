using Arkki.Pdf;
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
    }
}
