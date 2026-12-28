using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of docs/wiki/Accessibility.md.
internal static partial class Recipes
{
    private static void RunAccessibilityRecipes()
    {
        AccessibilityBasics();
        AccessibilityCanvas();
        AccessibilityForm();
        AccessibilityOpened();
        AccessibilityReport();
    }

    private static void AccessibilityReport()
    {
        // A tagged page and one without tags, merged: the second is what the report finds.
        var tagged = new PdfDocument { Tagged = true, Language = "en", Info = { Title = "Contract", CreationDate = TestData.Date } };
        tagged.AddPage().Canvas.Text(tagged.AddFont(TestData.Regular), 16, 50, 50, "Contract", PdfTag.H1);
        var plain = new PdfDocument { Info = { CreationDate = TestData.Date } };
        plain.AddPage().Canvas.Text(plain.AddFont(TestData.Regular), 10, 50, 50, "An appendix from somewhere else");
        byte[] received = PdfDocument.Merge([tagged.ToArray(), plain.ToArray()]).ToArray();
        using var printed = new Printed();
        #region accessibility-report
        PdfTagReport report = PdfReader.Open(received).GetTagReport();
        if (!report.IsTagged)
            Console.WriteLine("No tags: a screen reader gets the text in the order it was drawn.");
        // "page index 1: content that is neither tagged nor decoration: 1 of text"
        foreach (PdfTagIssue issue in report.Issues)
            Console.WriteLine(issue);
        if (report.IsClean)
            Console.WriteLine("Nothing found. Now have a person listen to it.");
        #endregion
        Check("wiki: the tags of a file checked", printed.Text.Contains("page index 1: content that is neither tagged nor decoration: 1 of text\n") && !printed.Text.Contains("Nothing found"), printed.Text);
    }

    private static string Structure(string name, PdfDocument doc)
    {
        var dump = new StructureDump(doc.ToArray());
        Equal($"recipe {name}: the structure and the pages agree", "", string.Join("; ", dump.Problems));
        return dump.Text;
    }

    private static void AccessibilityBasics()
    {
        TrueTypeFont regular = TestData.Regular, boldFace = TestData.Bold;
        PdfImage chart = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath));
        #region accessibility-basics
        var doc = new PdfDocument { PdfUA1 = true, Language = "en" };    // before drawing
        doc.Info.Title = "Annual report 2026";
        var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(boldFace));
        var body = new TextStyle(fonts, 10);
        var bold = body with { Bold = true };

        new FlowDocument
        {
            Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body), // not read aloud
            Content = new Column(
                new TextBlock("Annual report 2026", bold with { Size = 18 }) { HeadingLevel = 1 },
                new TextBlock("Sales grew in every region.", body),
                new ImageBox(chart, 300, 150) { Alt = "Sales by region: north 40 %, south 35 %, west 25 %" },
                new TextBlock("Regions", bold) { HeadingLevel = 2 },
                new Table([
                        new TableColumn(Len.Star()) { RowHeader = true },
                        new TableColumn(Len.Star(), HAlign.Right)])
                    .SetHeader(bold, "Region", "Sales")
                    .AddRow(body, "North", "400")
                    .AddRow(body, "South", "350")),
        }.RenderTo(doc);
        #endregion
        doc.Info.CreationDate = TestData.Date;
        Check("recipe accessibility-basics", Structure("accessibility-basics", doc).StartsWith("H1'Annual report 2026' P'Sales grew in every region.' Figure"));
    }

    private static void AccessibilityCanvas()
    {
        var (doc, fonts, _) = Given();
        doc.Tagged = true;
        PdfFont font = fonts.Regular;
        #region accessibility-canvas
        PdfCanvas canvas = doc.AddPage().Canvas;
        canvas.Line(50, 60, 300, 60);                        // decoration

        canvas.Text(font, 16, 50, 50, "Invoice 1187", PdfTag.H1);
        canvas.Tag(PdfTag.P, () =>                           // the label and the value are one paragraph
        {
            canvas.Text(font, 7, 50, 70, "Amount ");
            canvas.Text(font, 10, 50, 82, "126,00 €");
        });
        canvas.Tag(PdfTag.Figure, "Share paid: three quarters", () =>
        {
            canvas.FillRect(50, 100, 150, 10);
            canvas.StrokeRect(50, 100, 200, 10);
        });
        #endregion
        Equal("recipe accessibility-canvas", "H1'Invoice 1187' P'Amount 126,00 €' Figure''[Alt Share paid: three quarters]", Structure("accessibility-canvas", doc));
    }

    private static void AccessibilityOpened()
    {
        var made = new PdfDocument { Tagged = true, Language = "en", Info = { Title = "Contract", CreationDate = TestData.Date } };
        made.AddPage().Canvas.Text(made.AddFont(TestData.Regular), 16, 50, 50, "Contract", PdfTag.H1);
        byte[] contract = made.ToArray();
        TrueTypeFont regular = TestData.Regular;
        #region accessibility-opened
        PdfDocument doc = PdfDocument.Open(contract);
        doc.Tagged = true;                                   // what is drawn from here on is tagged too
        PdfFont font = doc.AddFont(regular);

        PdfCanvas canvas = doc.Pages[0].Canvas;
        canvas.Text(font, 10, 50, 700, "Approved on 27 December 2026", PdfTag.P);
        canvas.Text(font, 8, 50, 820, "COPY");               // decoration
        #endregion
        Equal("recipe accessibility-opened", "H1'Contract' P'Approved on 27 December 2026'", Structure("accessibility-opened", doc));
    }

    private static void AccessibilityForm()
    {
        TrueTypeFont regular = TestData.Regular;
        var doc = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "Order form", CreationDate = TestData.Date } };
        PdfFont font = doc.AddFont(regular);
        #region accessibility-form
        doc.Form.FieldFont = regular;                        // PDF/UA needs every font embedded
        PdfPage page = doc.AddPage();

        page.Canvas.Tag(PdfTag.P, () =>
        {
            page.Canvas.Text(font, 10, 50, 96, "Email");
            page.AddTextField("email", 50, 100, 200, 18).Description = "Your email address";
        });
        #endregion
        Equal("recipe accessibility-form", "P'Email'(Form@Widget)", Structure("accessibility-form", doc));
    }
}
