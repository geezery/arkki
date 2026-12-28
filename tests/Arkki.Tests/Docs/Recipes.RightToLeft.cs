using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

internal static partial class Recipes
{
    private static void RunRightToLeftRecipes()
    {
        string folder = Path.Combine(TestData.Root, "samples", "fonts");
        byte[] arabicRegular = File.ReadAllBytes(Path.Combine(folder, "IBMPlexSansArabic-Regular.ttf")), arabicBold = File.ReadAllBytes(Path.Combine(folder, "IBMPlexSansArabic-SemiBold.ttf"));
        var (doc, latin, _) = Given();

        #region rtl-document
        // Latin letters come from the family you already have.
        var arabic = new FontFamily(doc.AddFont(arabicRegular), doc.AddFont(arabicBold)) { Fallbacks = [latin] };
        var body = new TextStyle(arabic, 11);

        var table = new Table([new(Len.Star()), new(Len.Pt(90)) { DecimalSeparator = '.' }]);
        table.AddRow(new TextBlock("طاولة مكتب", body), new TextBlock("1,450.00", body));
        table.AddRow(new TextBlock("مصباح مكتب LED", body), new TextBlock("129.90", body));

        doc.Language = "ar";
        new FlowDocument
        {
            Direction = TextDirection.RightToLeft,
            Content = new Column(
                new TextBlock("عرض سعر", body with { Size = 20, Bold = true }),
                new TextBlock("نشكركم على طلبكم، ويسعدنا أن نقدم لكم العرض التالي.", body),
                table),
        }.RenderTo(doc);
        #endregion

        PdfReader reader = PdfReader.Open(doc.ToArray());
        Check("wiki: right to left", reader.ExtractText(0).Contains("مصباح مكتب LED 129.90") && reader.SearchText("طاولة")[0].Boxes[0].X > 400, reader.ExtractText(0));

        var (part, fonts, _) = Given();
        var style = new TextStyle(new FontFamily(part.AddFont(arabicRegular), part.AddFont(arabicBold)) { Fallbacks = [fonts] }, 11);
        #region rtl-part
        // A contract in two languages, side by side: each column in its own direction.
        Element contract = new Row { Spacing = 20 }
            .Add(Len.Star(), new ListBlock(style, ListMarker.Number)
                .Add("The Supplier delivers the goods within four weeks."))
            .Add(Len.Star(), new ListBlock(style, ListMarker.Number)
                .Add("يسلّم المورّد البضاعة خلال أربعة أسابيع.")
                .Direction(TextDirection.RightToLeft));
        #endregion
        new FlowDocument { Content = contract }.RenderTo(part);
        Check("wiki: two directions", PdfReader.Open(part.ToArray()).SearchText("المورّد").Count == 1);
    }
}
