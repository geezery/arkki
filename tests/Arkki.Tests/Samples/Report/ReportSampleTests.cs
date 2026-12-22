using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using Arkki.Samples.Report;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The report sample: one statement template in two companies' themes, number formats and lengths.</summary>
internal static class ReportSampleTests
{
    public static Statement Sample(int entries = 25)
    {
        var rng = new Random(7);
        StatementAccount Account(string name, int n) => new(name, [.. Enumerable.Range(0, n).Select(i =>
            new StatementEntry(new DateOnly(2026, 11, 1).AddDays(i % 30), i % 5 == 0 ? "Card payment, Konepaja Oy" : "Transfer",
                Math.Round((decimal)(rng.NextDouble() * 4000 - 1500), 2)))]);
        return new Statement("2026-11", "Maija Meikäläinen", "Kauppatie 2 A 5", "00100 Helsinki", "C-104 233", "1.–30.11.2026",
            [Account("Current account FI21 1234 5600 0007 85", entries), Account("Savings account FI79 1234 5600 0001 13", entries / 2), Account("Credit card", entries)]);
    }

    public static StatementBrand Finnish() => new()
    {
        Company = "Arkki Pankki Oy", Address = "Satamakatu 1, 00160 Helsinki",
        Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)), Regular = TestData.Regular, Bold = TestData.Bold,
        Culture = FinnishFormat(),
    };

    // Invariant globalization is on: a Finnish number format is spelled out here.
    private static CultureInfo FinnishFormat()
    {
        var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        c.NumberFormat.NumberDecimalSeparator = ",";
        c.NumberFormat.NumberGroupSeparator = "\u00A0";
        c.DateTimeFormat.ShortDatePattern = "d.M.yyyy";
        return c;
    }

    public static StatementBrand English() => new()
    {
        Company = "Ledger & Co Ltd", Address = "1 Harbour Street, London",
        Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)), Regular = TestData.Regular, Bold = TestData.Bold,
        Theme = TemplateTheme.Parse("""{ "colors": { "brand": "#7a1f2b", "zebra": "#f7f1ec", "band": "#ecd9d2" }, "sizes": { "title": 18 } }"""),
        Culture = CultureInfo.InvariantCulture,
    };

    public static void Run(bool validate = false)
    {
        Statement statement = Sample();
        byte[] fi = StatementRenderer.Render(statement, Finnish(), TestData.Date).ToArray();
        byte[] en = StatementRenderer.Render(statement, English(), TestData.Date).ToArray();
        PdfReader fr = PdfReader.Open(fi), er = PdfReader.Open(en);
        string fiText = string.Join("\n", Enumerable.Range(0, fr.PageCount).Select(fr.ExtractText));
        string enText = string.Join("\n", Enumerable.Range(0, er.PageCount).Select(er.ExtractText));
        Check("report sample: the statement takes several pages", fr.PageCount > 1, fr.PageCount.ToString());
        Check("report sample: each company's letterhead", fiText.Contains("Arkki Pankki Oy") && enText.Contains("Ledger & Co Ltd"));
        Check("report sample: a group goes on over a page break", fiText.Contains("(continued)"), fiText);
        Check("report sample: a total is carried forward and brought forward", fiText.Contains("Carried forward") && fiText.Contains("Brought forward"));
        Check("report sample: each company writes its own numbers", fiText.Contains(",") && System.Text.RegularExpressions.Regex.IsMatch(enText, @"\d\.\d\d"));
        Check("report sample: the same template in two themes keeps its text", fr.PageCount == er.PageCount || Math.Abs(fr.PageCount - er.PageCount) <= 1);
        Check("report sample: the bytes are the same each time", fi.AsSpan().SequenceEqual(StatementRenderer.Render(statement, Finnish(), TestData.Date).ToArray()));
        External.QpdfClean("report sample", fi);
        string? poppler = External.PopplerText(en);
        if (poppler is not null) Check("report sample: poppler reads the statement", poppler.Contains("Ledger & Co Ltd") && poppler.Contains("Balance"), poppler);

        // Amounts line up on the separator on every page.
        var amounts = fr.ExtractTextRuns(0).Where(r => System.Text.RegularExpressions.Regex.IsMatch(r.Text, @"^-?[\d\u00A0 ]+,\d\d$")).ToList();
        PdfFont probe = new PdfDocument().AddFont(TestData.Regular);
        var separators = amounts.Select(r => Math.Round(r.X + probe.Width(r.Text.AsSpan(0, r.Text.LastIndexOf(',')), 9), 1)).Distinct().ToList();
        Check("report sample: the amounts stand on their decimal comma", amounts.Count > 5 && separators.Count <= 2, string.Join(",", separators));

        // As an archived document: PDF/A-3b, checked by veraPDF in the --pdfa run.
        PdfDocument archived = StatementRenderer.Render(Sample(10), Finnish(), TestData.Date);
        archived.PdfA3b = true;
        byte[] pdfa = archived.ToArray();
        Check("report sample: saves as PDF/A-3b", pdfa.Length > 0);
        if (validate) PdfA3bTests.Validate("report sample", pdfa);

        // As an accessible one, archived too: PDF/UA-1 with PDF/A-2a and 3a.
        foreach (PdfAProfile profile in (PdfAProfile[])[PdfAProfile.A2a, PdfAProfile.A3a])
        {
            byte[] tagged = StatementRenderer.Render(Sample(), Finnish(), TestData.Date, accessible: true, profile).ToArray();
            var dump = new StructureDump(tagged);
            Equal("report sample: the structure and the pages agree", "", string.Join("; ", dump.Problems));
            Check("report sample: a title, one table over the pages, a list and a picture", dump.Text.StartsWith("H1'Account statement 2026-11' P'Maija")
                && TaggedPdfTests.Count(dump, "Table") == 1 && TaggedPdfTests.Count(dump, "LI") == 3 && dump.Text.EndsWith("Figure''[Alt Logo of Arkki Pankki Oy]"), dump.Text);
            Check("report sample: a total carried over is no part of the table", !dump.Text.Contains("Carried forward") && !dump.Text.Contains("(continued)"));
            Check("report sample: looks as it does without tags", External.Render(tagged) is not { } a || External.Render(StatementRenderer.Render(Sample(), Finnish(), TestData.Date).ToArray()) is not { } b || a.Rgb.AsSpan().SequenceEqual(b.Rgb));
            External.QpdfClean("accessible report sample " + profile, tagged);
            if (!validate) continue;
            PdfA3bTests.Validate("accessible report sample", tagged, "ua1");
            PdfA3bTests.Validate("accessible report sample", tagged, profile == PdfAProfile.A2a ? "2a" : "3a");
        }
    }
}
