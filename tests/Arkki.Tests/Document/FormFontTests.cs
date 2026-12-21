using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Form fields drawn in a chosen TrueType font (<see cref="PdfForm.FieldFont"/>), in new files and in fills.</summary>
internal static class FormFontTests
{
    // Letters Helvetica's WinAnsiEncoding cannot write: Polish, Czech, Lithuanian and Northern Sámi.
    private const string Name = "Łukasz Čapek Šarūnas Áŋŋá";

    public static void Run()
    {
        NewDocument();
        Flattened();
        FilledUpdate();
        DefaultUnchanged();
        Reopened();
    }

    private static void Reopened()
    {
        // Saved with a field font, opened, given the font again and a new field: the form's fonts name it once.
        PdfDocument reopened = PdfDocument.Open(Form(withFont: true).ToArray());
        reopened.Form.FieldFont = TestData.Regular;
        reopened.Pages[0].AddTextField("extra", 72, 300, 200, 18, "Žaneta");
        string text = Encoding.Latin1.GetString(reopened.ToArray());
        int dr = text.IndexOf("/DR <<", StringComparison.Ordinal);
        string fonts = text[dr..text.IndexOf(">> >>", dr, StringComparison.Ordinal)];
        Equal("the form's resources name the field font once", 1, fonts.Split("/AkFF ").Length - 1);
    }

    private static PdfDocument Form(bool withFont)
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        if (withFont) doc.Form.FieldFont = TestData.Regular;
        PdfPage page = doc.AddPage();
        page.AddTextField("name", 72, 72, 260, 18, Name);
        page.AddTextField("notes", 72, 100, 260, 40, "Žemaitė\nŌsaka", multiline: true);
        page.AddComboBox("city", 72, 150, 160, 18, ["Łódź", "Kraków"], "Łódź");
        page.AddListBox("lang", 72, 180, 160, 40, ["Čeština", "Polski"], "Polski");
        page.AddCheckBox("agree", 72, 230, 12, isChecked: true);
        return doc;
    }

    private static void NewDocument()
    {
        byte[] pdf = Form(withFont: true).ToArray();
        External.QpdfClean("form with a field font", pdf);
        string text = Encoding.Latin1.GetString(pdf);
        Check("the field font is embedded as a subset", text.Contains("/FontFile2") && text.Contains("+LiberationSans"));
        Check("created fields type in the field font", text.Contains("/DA (/AkFF 10 Tf 0 g)"));
        Check("the form's resources name the field font", text.Contains("/AkFF "));
        Equal("the value reads back", Name, PdfReader.Open(pdf).GetFormFields()[0].Value);
        string? shown = External.PopplerText(pdf);
        if (shown is not null) Check("poppler shows the letters Helvetica lacks", shown.Contains("Łukasz") && shown.Contains("Áŋŋá"), shown);
    }

    private static void Flattened()
    {
        PdfDocument doc = Form(withFont: true);
        doc.Form.Flatten();
        byte[] pdf = doc.ToArray();
        External.QpdfClean("flattened form with a field font", pdf);
        string text = PdfReader.Open(pdf).ExtractText(0);
        Check("a flattened value keeps its letters", text.Contains(Name), text);
        Check("a flattened multi-line value keeps its letters", text.Contains("Žemaitė") && text.Contains("Ōsaka"), text);
        Check("a flattened combo box keeps its letters", text.Contains("Łódź"), text);
        Check("a flattened list box keeps its letters", text.Contains("Čeština"), text);

        PdfDocument plain = Form(withFont: false);
        plain.Form.Flatten();
        string helvetica = PdfReader.Open(plain.ToArray()).ExtractText(0);
        Check("without a field font the letters Helvetica lacks are lost", !helvetica.Contains("Łukasz"), helvetica);
    }

    private static void FilledUpdate()
    {
        byte[] original = Form(withFont: false).ToArray();
        byte[] filled = PdfForm.Fill(original, form =>
        {
            form.FieldFont = TestData.Regular;
            form.SetValue("name", "Żaneta Ðorđević");
        });
        Check("a fill with a field font is an update of the file", filled.AsSpan(0, original.Length).SequenceEqual(original));
        External.QpdfClean("fill with a field font", filled);
        Equal("the filled value reads back", "Żaneta Ðorđević", PdfReader.Open(filled).GetFormFields()[0].Value);
        string added = Encoding.Latin1.GetString(filled, original.Length, filled.Length - original.Length);
        Check("the update embeds the field font", added.Contains("/FontFile2") && added.Contains("/AkFF"));
        Check("the update leaves the field's typing font as it was", !added.Contains("/DA (/AkFF"));

        PdfDocument reopened = PdfDocument.Open(filled);
        reopened.Form.Flatten();
        string text = PdfReader.Open(reopened.ToArray()).ExtractText(0);
        Check("the appearance a fill wrote shows the letters", text.Contains("Żaneta Ðorđević"), text);

        byte[] nothing = PdfForm.Fill(original, form => form.FieldFont = TestData.Regular);
        Check("a fill that sets no value returns the file itself", ReferenceEquals(nothing, original));
    }

    private static void DefaultUnchanged()
    {
        byte[] pdf = Form(withFont: false).ToArray();
        string text = Encoding.Latin1.GetString(pdf);
        Check("without a field font nothing is embedded", !text.Contains("/FontFile2") && !text.Contains("AkFF"));
        Equal("without a field font the same form saves the same bytes", Convert.ToHexString(pdf), Convert.ToHexString(Form(withFont: false).ToArray()));

        // A field font that no field draws with is not written.
        var doc = new PdfDocument();
        doc.Form.FieldFont = TestData.Regular;
        doc.AddPage().AddCheckBox("only", 72, 72, 12);
        Check("a field font that draws nothing is not embedded", !Encoding.Latin1.GetString(doc.ToArray()).Contains("AkFF"));
    }
}
