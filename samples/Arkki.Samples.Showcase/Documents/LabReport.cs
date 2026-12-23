using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A laboratory report whose results are drawn on their reference ranges. The same report comes in two more forms: encrypted for the
/// patient, and redacted for research, with the person removed from the file and not only covered.
/// </summary>
internal static class LabReport
{
    /// <summary>The password that opens the encrypted report.</summary>
    public const string Password = "K4-lumi-882";

    private const string Patient = "Eero Nieminen", PatientId = "131052-308T";
    private static readonly Color Ink = Color.FromHex("#1F2933"), Blue = Color.FromHex("#0B4F6C"), Ok = Color.FromHex("#2E8B6F"), Alert = Color.FromHex("#C8442F"), Zone = Color.FromHex("#BFE3D6"),
        Muted = Color.FromHex("#627180"), Line = Color.FromHex("#DCE3E8"), Pale = Color.FromHex("#F2F6F8");

    private sealed record Result(string Test, string Unit, double Value, double Low, double High, string Format = "0.0", int Power = 0);

    private static readonly (string Panel, Result[] Results)[] Panels =
    [
        ("Blood count", [new("Haemoglobin", "g/l", 128, 134, 167, "0"), new("White cells", "x 10|/l", 6.4, 3.4, 8.2, Power: 9), new("Platelets", "x 10|/l", 244, 150, 360, "0", 9), new("Mean cell volume", "fl", 81, 82, 98, "0")]),
        ("Iron", [new("Ferritin", "µg/l", 11, 28, 370, "0"), new("Transferrin receptor", "mg/l", 5.9, 2.2, 5.0)]),
        ("Metabolism", [new("Glucose, fasting", "mmol/l", 5.4, 4.0, 6.0), new("HbA1c", "mmol/mol", 38, 20, 42, "0"), new("LDL cholesterol", "mmol/l", 3.4, 0, 3.0), new("Creatinine", "µmol/l", 84, 60, 100, "0"), new("ALT", "U/l", 27, 10, 50, "0")]),
    ];

    public static byte[] Build() => Document().ToArray();

    /// <summary>AES-256: a password opens it, and the reader may print but not change it.</summary>
    public static byte[] BuildEncrypted()
    {
        PdfDocument doc = Document();
        doc.Encryption = new PdfEncryption(Password, "laboratory-owner", PdfPermissions.Print | PdfPermissions.PrintHighQuality | PdfPermissions.ExtractForAccessibility) { EncryptMetadata = true };
        return doc.ToArray();
    }

    /// <summary>The report without the person: found by their texts, and the barcode by its place.</summary>
    public static byte[] BuildRedacted() => PdfRedactor.Redact(Build(), plan =>
    {
        plan.KeepDocumentInfo = false;
        plan.Text(Patient, Ink);
        plan.Text(PatientId, Ink);
        plan.Text("Koivukuja 7, 20100 Turku", Ink);
        plan.Area(0, 432, 88, 104, 46, Ink);
    }).Pdf;

    private static PdfDocument Document()
    {
        PdfDocument doc = Typeset.Document("Laboratory report 27-004418", "Auralab");
        var type = new Typeset(doc);
        var cell = new TextStyle(type.Sans, 9, Ink: Ink);
        var small = new TextStyle(type.Sans, 7.5, Ink: Muted, LineHeight: 1.4);
        var head = small with { Bold = true, Ink = Blue };

        var table = new Table([new TableColumn(Len.Star(1.1)) { RowHeader = true }, new TableColumn(Len.Pt(52), HAlign.Right), new TableColumn(Len.Pt(62)), new TableColumn(Len.Pt(150)), new TableColumn(Len.Pt(70), HAlign.Right)])
            { HeaderRule = Blue, CellPaddingX = 6, CellPaddingY = 5.5, RowRule = Line, VerticalAlign = VAlign.Middle };
        table.SetHeader(head, "Test", "Result", "Unit", "Within the reference range", "Range");
        foreach (var (panel, results) in Panels)
        {
            table.AddGroup(cell with { Bold = true, Ink = Blue }, panel, panel + " (continued)", new RowStyle(Background: Pale, KeepWithNext: 1));
            foreach (Result r in results)
            {
                bool high = r.Value > r.High, low = r.Value < r.Low;
                string N(double v) => v.ToString(r.Format, System.Globalization.CultureInfo.InvariantCulture);
                string[] unit = r.Unit.Split('|');
                Element units = unit.Length == 1 ? new TextBlock(r.Unit, cell with { Ink = Muted })
                    : new TextBlock([new TextSpan(unit[0], cell with { Ink = Muted }), new TextSpan($"{r.Power}", cell with { Ink = Muted, Position = TextPosition.Superscript }), new TextSpan(unit[1], cell with { Ink = Muted })]);
                table.AddRow(new TextBlock(r.Test, cell), new TextBlock(N(r.Value) + (high ? " \u2191" : low ? " \u2193" : ""), cell with { Bold = true, Ink = high || low ? Alert : Ink }, HAlign.Right), units,
                    Bar(r, high || low), new TextBlock(r.Low == 0 ? $"under {N(r.High)}" : $"{N(r.Low)} \u2013 {N(r.High)}", cell with { Ink = Muted }, HAlign.Right));
            }
            table.EndGroup();
        }

        Element Fact(string name, string value) => new Column(new TextBlock(name, small), new TextBlock(value, cell with { Bold = true }));
        new FlowDocument
        {
            Margins = Margins.Mm(18, 14, 18, 14), HeaderGap = 16, FooterGap = 10,
            // The letterhead is content on the first page: a screen reader passes over headers.
            Header = p => p.IsFirst ? null : new TextBlock("Laboratory report 27-004418", small, HAlign.Right),
            Footer = p => new TextBlock($"Accredited laboratory T412 (ISO 15189)  \u00B7  page {p.PageNumber} of {p.PageCount}", small, HAlign.Center),
            Content = new Column(
                new Row { VerticalAlign = VAlign.Middle }
                .Add(Len.Star(), new Row { Spacing = 8, VerticalAlign = VAlign.Middle }
                    .Add(Len.Pt(24), new Custom(24, (c, x, y, _) => { c.SetFillColor(Blue); c.FillEllipse(x, y, 24, 24); c.SetFillColor(Color.White); c.FillRoundedRect(x + 9.5, y + 5, 5, 14, 2); c.FillRoundedRect(x + 5, y + 9.5, 14, 5, 2); }))
                    .Add(Len.Star(), new TextBlock("Auralab", new TextStyle(type.Sans, 17, Bold: true, Ink: Blue))))
                .Add(Len.Star(), new Column(new TextBlock("Laboratory report 27-004418", small, HAlign.Right) { HeadingLevel = 1 }, new TextBlock("Tuomaanpuistikko 2, 20100 Turku", small, HAlign.Right))).Space(0, 16),
                new Row { Spacing = 18 }
                    .Add(Len.Star(1.5), new Column(Fact("Patient", Patient), Fact("Address", "Koivukuja 7, 20100 Turku")) { Spacing = 7 })
                    .Add(Len.Star(), new Column(Fact("Identity code", PatientId), Fact("Sample taken", "24 February 2027, 7:50")) { Spacing = 7 })
                    .Add(Len.Star(), new Column(new BarcodeBox(new Arkki.Pdf.Barcodes.Code128(), "27004418", 100, 26, HAlign.Right) { Alt = "Barcode of the sample" }, new TextBlock("27004418", small, HAlign.Right)) { Spacing = 3 })
                    .Padding(14).Border(Line, 0.8, 6),
                new Spacer(16), table,
                new Column(
                    new TextBlock("Comment", cell with { Bold = true, Ink = Blue }) { HeadingLevel = 2 },
                    new TextBlock("Low ferritin and a raised transferrin receptor point to iron deficiency, which also explains the slightly low haemoglobin and the small red cells. A control of the blood count and ferritin is recommended in three months.", new TextStyle(type.Serif, 10.5, Ink: Ink, LineHeight: 1.45)) { SpaceBefore = 3 },
                    new TextBlock("Hanna Vuori, specialist in clinical chemistry", small) { SpaceBefore = 6 }).Padding(14).Background(Pale, 6).Space(18).KeepTogether(),
                new Row { Spacing = 26 }
                    .Add(Len.Star(), new Column(new TextBlock("Ferritin, five years", cell with { Bold = true }) { HeadingLevel = 2, SpaceAfter = 5 }, Charts.Lines(type.Sans, 104, "Ferritin: 64 in 2023, 52, 39, 22, and 11 in 2027", ["2023", "2024", "2025", "2026", "2027"], [("µg/l", Alert, [64, 52, 39, 22, 11])], 80)))
                    .Add(Len.Star(), new Column(new TextBlock("Haemoglobin, five years", cell with { Bold = true }) { HeadingLevel = 2, SpaceAfter = 5 }, Charts.Lines(type.Sans, 104, "Haemoglobin: 149 in 2023, 147, 143, 137, and 128 in 2027", ["2023", "2024", "2025", "2026", "2027"], [("g/l", Blue, [149, 147, 143, 137, 128])], 160, min: 120)))
                    .Space(20).KeepTogether()),
        }.RenderTo(doc);
        return doc;
    }

    private static Custom Bar(Result r, bool alert) => new(12, (c, x, y, w) =>
    {
        // The range takes the middle half of the bar; a value further out is held at the end.
        double Place(double v) => x + w * Math.Clamp(0.25 + 0.5 * (v - r.Low) / (r.High - r.Low), 0.02, 0.98);
        double from = r.Low == 0 ? x : Place(r.Low), to = Place(r.High), at = Place(r.Value);
        c.SetFillColor(Line);
        c.FillRoundedRect(x, y + 4, w, 4, 2);
        c.SetFillColor(Zone);
        c.FillRoundedRect(from, y + 4, to - from, 4, 2);
        c.SetFillColor(Color.White);
        c.FillEllipse(at - 5, y + 1, 10, 10);
        c.SetFillColor(alert ? Alert : Ok);
        c.FillEllipse(at - 3.8, y + 2.2, 7.6, 7.6);
    });
}
