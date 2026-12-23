using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of docs/wiki/Diagnostics.md on where elements land and what is too wide.
internal static partial class Recipes
{
    private static void RunDiagnosticsRecipes()
    {
        var (_, _, body) = Given();
        var table = new Table([new TableColumn(Len.Pt(400)), new TableColumn(Len.Pt(200))]).AddRow(body, "Machining", "258,00");
        var flow = new FlowDocument { Content = new Column(new TextBlock("Total to pay", body), table), PageWidth = 500 };
        LayoutReport report = flow.Diagnose();

        #region layout-places
        foreach (ElementBox box in report.Pages[0].Elements)
            if (box.Area == PageArea.Content && box.Element.StartsWith("text \"Total"))
                Console.WriteLine($"The total is {box.X:0} pt from the left, {box.Y:0} pt from the top");
        #endregion
        Check("recipe layout-places finds the total", report.Pages[0].Elements.Any(b => b.Element == "text \"Total to pay\""));

        #region layout-overflow
        foreach (PageReport page in report.Pages)
            foreach (LayoutOverflow overflow in page.Overflows)
                Console.WriteLine(
                    $"Page {page.PageNumber}: {overflow.Element} is {overflow.Excess:0.#} pt too wide");
        #endregion
        Check("recipe layout-overflow finds the table", report.Pages[0].Overflows is [{ Element: "table of 1 rows" }]);

        var appendix = new FlowDocument { Content = new TextBlock("Appendix", body) };
        #region layout-diagnose-all
        // The sections FlowDocument.RenderAll(doc, flow, appendix) would render.
        LayoutReport whole = FlowDocument.DiagnoseAll(flow, appendix);
        #endregion
        Check("recipe layout-diagnose-all numbers the pages over both", whole.Pages[^1].PageNumber == 2);
    }
}
