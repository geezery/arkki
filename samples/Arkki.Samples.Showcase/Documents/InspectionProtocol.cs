using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Signing;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An inspection filled in on site: a row of radio buttons for each point, over two pages. When it is signed in its own
/// signature field, the results are locked, while the owner of the building can still write an answer.
/// </summary>
internal static class InspectionProtocol
{
    private static readonly Color Ink = Color.FromHex("#23272B"), Orange = Color.FromHex("#E4572E"), Green = Color.FromHex("#2F7D5B"), Amber = Color.FromHex("#C98A12"), Pale = Color.FromHex("#F6F3EF"), Line = Color.FromHex("#DDD6CD"), Muted = Color.FromHex("#6A6660");

    private static readonly (string Area, string[] Points)[] Areas =
    [
        ("Exits and routes", ["Exits open without a key", "Routes are free of goods", "Exit signs are lit", "Emergency lights work for one hour"]),
        ("Extinguishing", ["Extinguishers inspected within a year", "Hose reels reach every room", "Sprinkler heads are not covered", "Valves are open and sealed"]),
        ("Detection", ["Detectors tested on every floor", "Alarm heard in every room", "Connection to the emergency centre tested"]),
        ("Structures", ["Fire doors close and latch", "Seals around pipes are whole", "Smoke vents open"]),
        ("Hot work and storage", ["Hot work permits on file", "Flammables in their cabinet", "Batteries charged away from exits", "Waste containers over 8 m from the wall"]),
        ("People", ["Emergency plan is up to date", "Drill held within a year", "Staff trained to use an extinguisher"]),
    ];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Fire safety inspection", "Paloturva Pohjola");
        doc.PdfUA1 = true;
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        var kit = new FormKit(type.Sans, Ink);
        var cell = new TextStyle(type.Sans, 9.5, Ink: Ink);
        var small = new TextStyle(type.Sans, 8, Ink: Muted, LineHeight: 1.4);

        // One group for each point: what the group is read as is the point, and the header names the button.
        Element Button(string point, string group, string value) => new RadioButtonField(group, value) { Size = 13, Align = HAlign.Center, Description = point };
        Element Note(string point, string name) => new TextField(name) { FontSize = 8, Height = 15, Description = $"{point}: what was seen" };
        var table = new Table([new TableColumn(Len.Pt(24)), new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Pt(38), HAlign.Center), new TableColumn(Len.Pt(38), HAlign.Center), new TableColumn(Len.Pt(38), HAlign.Center), new TableColumn(Len.Pt(150))])
            { CellPaddingX = 5, CellPaddingY = 4, RowRule = Line, VerticalAlign = VAlign.Middle };
        var head = small with { Bold = true, Ink = Color.White };
        table.SetHeader(new RowStyle(Background: Ink), new TextBlock("", head), new TextBlock("Point", head), new TextBlock("OK", head, HAlign.Center), new TextBlock("Watch", head, HAlign.Center), new TextBlock("Fail", head, HAlign.Center), new TextBlock("Seen on site", head));
        for (int a = 0; a < Areas.Length; a++)
        {
            table.AddGroup(cell with { Bold = true, Ink = Orange }, $"{a + 1}  {Areas[a].Area}", $"{a + 1}  {Areas[a].Area}, continued", new RowStyle(Background: Pale, KeepWithNext: 1));
            for (int i = 0; i < Areas[a].Points.Length; i++)
            {
                string point = Areas[a].Points[i], id = $"{a + 1}.{i + 1}";
                table.AddRow(new TextBlock(id, small), new TextBlock(point, cell), Button(point, $"point.{id}", "ok"), Button(point, $"point.{id}", "watch"), Button(point, $"point.{id}", "fail"), Note(point, $"note.{id}"));
            }
            table.EndGroup();
        }

        new FlowDocument
        {
            Margins = Margins.Mm(16, 12, 16, 11), HeaderGap = 14, FooterGap = 8,
            Header = p => new Row { VerticalAlign = VAlign.Middle }
                .Add(Len.Star(), new TextBlock("PALOTURVA POHJOLA", new TextStyle(type.Sans, 9, Bold: true, Ink: Orange)))
                .Add(Len.Auto(), new TextBlock("Inspection PP-2027-31", small)).Padding(0, 0, 0, 6).CellFill(null),
            Footer = p => new TextBlock($"page {p.PageNumber} of {p.PageCount}", small, HAlign.Right),
            Content = new Column(
                new TextBlock("Fire safety inspection", new TextStyle(type.Sans, 25, Bold: true, Ink: Ink)) { HeadingLevel = 1 },
                new Spacer(12),
                FormKit.Beside(kit.Text("Building", "building"), kit.Text("Inspected on", "date"), kit.Choice("Use of the building", "use", ["Office", "Industry", "Shop", "School", "Housing"])),
                new Spacer(14), table,
                new Column(
                    new TextBlock("Conclusion", new TextStyle(type.Sans, 14, Bold: true, Ink: Orange)) { HeadingLevel = 2 },
                    new CheckBoxField("passed") { Label = new TextBlock("The building passes", cell with { Bold = true, Size = 11 }), Size = 18, LabelGap = 9, Description = "Tick when the building passes the inspection" },
                    kit.Text("Findings to put right", "findings", lines: 4),
                    FormKit.Beside(kit.Text("Answer of the owner", "answer", lines: 3), kit.Signature("Inspector", "inspector", 41))) { Spacing = 7 }.Space(16).KeepTogether()),
        }.RenderTo(doc);
        return doc.ToArray();
    }

    /// <summary>Filled on a tablet and signed in the form's own field: a change to a result would now show as tampering.</summary>
    public static byte[] BuildSigned()
    {
        byte[] filled = PdfForm.Fill(Build(), form =>
        {
            form.FieldFont = Faces.Sans;
            form.SetValue("building", "Varikonkatu 5, hall B");
            form.SetValue("date", "1 March 2027");
            form.SetValue("use", "Industry");
            for (int a = 0; a < Areas.Length; a++)
                for (int i = 0; i < Areas[a].Points.Length; i++) form.SetValue($"point.{a + 1}.{i + 1}", (a, i) switch { (0, 1) => "fail", (1, 2) or (4, 2) => "watch", _ => "ok" });
            form.SetValue("note.1.2", "Pallets in front of exit 3");
            form.SetValue("note.2.3", "Shelf top 30 cm from a head");
            form.SetValue("note.5.3", "Forklift charger beside exit 1");
            form.SetValue("findings", "Clear exit 3 today and mark the floor. Lower the top shelf in aisle 4 within two weeks. Plan a place for the forklift charger; checked again on 1 June.");
        });
        using RSA key = RSA.Create(3072);
        var request = new CertificateRequest("CN=Tarja Niskanen, O=Paloturva Pohjola, C=FI", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 certificate = request.CreateSelfSigned(Typeset.Today.AddYears(-1), Typeset.Today.AddYears(2));
        string[] open = ["answer"];
        return PdfSigner.Sign(filled, certificate, new PdfSignatureOptions
        {
            FieldName = "inspector", SigningTime = Typeset.Today, Reason = "Inspection done", FieldLock = PdfFieldLock.AllExcept(open),
            Appearance = new PdfSignatureAppearance { Border = false, Text = "Tarja Niskanen\n1 March 2027, 11:00", Font = Faces.Bytes("IBMPlexSans-Regular.ttf"), FontSize = 9, Image = Pictures.Pen(240, 96, Color.FromHex("#22409A")) },
        });
    }
}
