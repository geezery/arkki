using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Form fields: created here, read back, filled in this and other producers' files.</summary>
internal static class FormTests
{
    /// <summary>What a viewer wraps while it is typed is wrapped in the appearance too, which is what prints.</summary>
    private static void MultilineWraps()
    {
        static string Wrap(string value, double width) => string.Join("|", FieldLines.Wrap(value, width, t => t.Length));
        Equal("wrap: at spaces", "one two|three|four", Wrap("one two three four", 8));
        Equal("wrap: a line that fits keeps its spaces", "a  b |c", Wrap("a  b \nc", 5));
        Equal("wrap: the space at the edge is not a character of the next line", "abcd|ef", Wrap("abcd ef", 4));
        Equal("wrap: a word wider than the field is divided", "abc|def|g h", Wrap("abcdefg h", 3));
        Equal("wrap: empty lines stay", "a||b", Wrap("a\r\n\nb", 3));
        Equal("wrap: a pair of surrogates stays together", "\U0001F600|\U0001F600", Wrap("\U0001F600\U0001F600", 1));
        Equal("wrap: no room at all still ends", "a|b", Wrap("ab", 0));
        string huge = new('x', 3_000_000);
        long start = Environment.TickCount64;
        Check("wrap: a value of millions of characters", string.Concat(FieldLines.Wrap(huge, 80, t => t.Length)) == huge && Environment.TickCount64 - start < 20_000);

        const string text = "A sentence that is much too long for one line of the field it was typed into, so the end of it was cut away.";
        foreach (bool own in new[] { false, true })
        {
            var doc = new PdfDocument();
            if (own) doc.Form.FieldFont = TestData.Regular;
            doc.AddPage().AddTextField("notes", 72, 100, 200, 80, text, multiline: true);
            byte[] pdf = doc.ToArray();
            Equal("a wrapped value reads back whole", text, PdfReader.Open(pdf).GetFormFields()[0].Value);
            PdfDocument flat = PdfDocument.Open(pdf);
            flat.Form.Flatten();
            PdfReader page = PdfReader.Open(flat.ToArray());
            var runs = page.ExtractTextRuns(0);
            // The file has no widths for Helvetica, which is not embedded, so the reader only guesses them.
            double Width(PdfTextRun r) => own ? r.Width : Helvetica.Width(r.Text, r.FontSize);
            Check("every line of a long value stands inside the field", runs.Count > 2 && runs.All(r => r.X >= 72 && r.X + Width(r) <= 272), string.Join("|", runs.Select(r => FormattableString.Invariant($"{r.X:0.#}+{Width(r):0.#} {r.Text}"))));
        }
    }

    public static void Run()
    {
        // Create a form.
        var doc = new PdfDocument();
        PdfPage page = doc.AddPage();
        page.AddTextField("customer.name", 72, 72, 200, 18, "Matti Meikäläinen");
        page.AddTextField("customer.email", 72, 100, 200, 18);
        page.AddTextField("notes", 72, 130, 300, 60, "Rivi 1\nRivi 2", fontSize: 9, multiline: true);
        page.AddCheckBox("agree", 72, 200, 12, isChecked: true);
        page.AddCheckBox("newsletter", 72, 220, 12);
        Throws<ArgumentException>("field names are unique", () => page.AddTextField("agree", 0, 0, 10, 10));
        byte[] pdf = doc.ToArray();
        External.QpdfClean("new form", pdf);

        IReadOnlyList<PdfFormField> fields = PdfReader.Open(pdf).GetFormFields();
        Equal("all fields read back", "customer.name,customer.email,notes,agree,newsletter", string.Join(",", fields.Select(f => f.Name)));
        Equal("text value reads back", "Matti Meikäläinen", fields[0].Value);
        Equal("multiline value reads back", "Rivi 1\nRivi 2", fields[2].Value);
        Check("checked box reads back", fields[3].IsChecked && fields[3].Kind == PdfFieldKind.CheckBox);
        Check("unchecked box reads back", !fields[4].IsChecked);
        string? py = External.PyPdf(pdf, "print(sorted((k, str(v.get('/V'))) for k, v in pypdf.PdfReader(sys.argv[1]).get_fields().items()))");
        if (py is not null) Check("pypdf reads the fields", py.Contains("('agree', '/Yes')") && py.Contains("('customer.name', 'Matti Meikäläinen')"), py);
        string? shown = External.PopplerText(pdf);
        if (shown is not null) Check("the value shows on the page", shown.Contains("Matti Meikäläinen"), shown);

        MultilineWraps();

        // Fill it: values and appearances change, the rest stays.
        PdfDocument fill = PdfDocument.Open(pdf);
        fill.Form.SetValue("customer.email", "matti@example.com");
        fill.Form.SetChecked("newsletter", true);
        fill.Form.SetChecked("agree", false);
        Throws<KeyNotFoundException>("unknown field", () => fill.Form.SetValue("nope", "x"));
        Throws<InvalidOperationException>("a text field is not a check box", () => fill.Form.SetChecked("notes", true));
        byte[] filled = fill.ToArray();
        External.QpdfClean("filled form", filled);
        var after = PdfReader.Open(filled).GetFormFields().ToDictionary(f => f.Name);
        Equal("filled text", "matti@example.com", after["customer.email"].Value);
        Check("filled check box", after["newsletter"].IsChecked && !after["agree"].IsChecked);
        Equal("untouched field keeps its value", "Matti Meikäläinen", after["customer.name"].Value);
        string? filledText = External.PopplerText(filled);
        if (filledText is not null) Check("the filled value shows on the page", filledText.Contains("matti@example.com"), filledText);

        // A form written by another producer (pypdf): a merged field, a check box and a field under a parent.
        PdfReader other = PdfReader.Open(TestData.Pdf("form-pypdf"));
        var otherFields = other.GetFormFields().ToDictionary(f => f.Name);
        Check("other producer's fields by full name", otherFields.ContainsKey("name") && otherFields.ContainsKey("agree") && otherFields.ContainsKey("customer.email"),
            string.Join(",", otherFields.Keys));
        Equal("other producer's value", "Old name", otherFields["name"].Value);
        Equal("check box export value comes from its appearance", "Yes", otherFields["agree"].Options.FirstOrDefault());
        PdfDocument theirs = PdfDocument.Open(TestData.Pdf("form-pypdf"));
        theirs.Form.SetValue("name", "Uusi nimi");
        theirs.Form.SetValue("customer.email", "a@b.fi");
        theirs.Form.SetChecked("agree", true);
        byte[] theirsFilled = theirs.ToArray();
        External.QpdfClean("filled pypdf form", theirsFilled);
        var back = PdfReader.Open(theirsFilled).GetFormFields().ToDictionary(f => f.Name);
        Equal("pypdf form: text filled", "Uusi nimi", back["name"].Value);
        Equal("pypdf form: child field filled", "a@b.fi", back["customer.email"].Value);
        Check("pypdf form: check box on", back["agree"].IsChecked);
        string? pyBack = External.PyPdf(theirsFilled, "f = pypdf.PdfReader(sys.argv[1]).get_fields()\nprint(f['name'].get('/V'), f['customer.email'].get('/V'), f['agree'].get('/V'))");
        if (pyBack is not null) Check("pypdf reads the values we filled", pyBack.Contains("Uusi nimi a@b.fi /Yes"), pyBack);
        string? theirText = External.PopplerText(theirsFilled);
        if (theirText is not null) Check("filled pypdf field shows", theirText.Contains("Uusi nimi"), theirText);

        var reportLabForm = PdfDocument.Open(TestData.Pdf("reportlab-form"));
        reportLabForm.Form.SetValue("customer", "Updated");
        byte[] reportLabFilled = reportLabForm.ToArray();
        External.QpdfClean("filled ReportLab form", reportLabFilled);
        var reportLabFields = PdfReader.Open(reportLabFilled).GetFormFields().ToDictionary(f => f.Name);
        Equal("ReportLab form: changed value survives save", "Updated", reportLabFields["customer"].Value);
        Equal("ReportLab form: untouched value survives save", "A-123", reportLabFields["reference"].Value);
        string? reportLabPy = External.PyPdf(reportLabFilled,
            "f = pypdf.PdfReader(sys.argv[1]).get_fields()\nprint(f['customer'].get('/V'), f['reference'].get('/V'))");
        if (reportLabPy is not null) Check("pypdf reads the changed and untouched ReportLab values", reportLabPy.Trim() == "Updated A-123", reportLabPy);

        // A stamp and a form on the same imported page.
        PdfDocument both = PdfDocument.Open(TestData.Pdf("form-pypdf"));
        both.Pages[0].AddTextField("added", 300, 300, 100, 18, "lisätty");
        both.Pages[0].Canvas.Line(0, 0, 50, 50);
        byte[] bothPdf = both.ToArray();
        External.QpdfClean("form plus added field and stamp", bothPdf);
        Equal("added field joins the imported form", 4, PdfReader.Open(bothPdf).GetFormFields().Count);
    }
}
