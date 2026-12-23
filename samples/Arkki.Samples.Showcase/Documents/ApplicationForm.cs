using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A form to fill in on the screen, and with a screen reader: text, a drop-down list, a list of several choices, radio
/// buttons, check boxes, a signature field. The layout places the labels, and each field is made where its label ends up. PDF/UA-1.
/// </summary>
internal static class ApplicationForm
{
    private static readonly Color Ink = Color.FromHex("#1D2B36"), Blue = Color.FromHex("#0F5C8C"), Pale = Color.FromHex("#EAF3F8"), Muted = Color.FromHex("#566773");

    public static byte[] Build() => Document().ToArray();

    /// <summary>The form as someone sends it in: filled by an incremental update.</summary>
    public static byte[] BuildFilled() => PdfForm.Fill(Build(), form =>
    {
        form.FieldFont = Faces.Sans;
        form.SetValue("name", "Oluwaseun Mäkinen");
        form.SetValue("email", "seun.makinen@example.fi");
        form.SetValue("phone", "+358 40 555 0199");
        form.SetValue("programme", "Marine engineering, MSc");
        form.SetValue("start", "autumn");
        form.SetValues("languages", ["Finnish", "English", "Yoruba"]);
        form.SetChecked("housing", true);
        form.SetChecked("truth", true);
        form.SetValue("why", "I have worked on ships for six years and have seen how much fuel a hull wastes. I want to learn how to design one that does not.");
    });

    private static PdfDocument Document()
    {
        PdfDocument doc = Typeset.Document("Application for admission 2027", "Kaleva University of Technology");
        doc.PdfUA1 = true;
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        var label = new TextStyle(type.Sans, 8.5, Bold: true, Ink: Ink);
        var small = new TextStyle(type.Sans, 8, Ink: Muted, LineHeight: 1.4);

        // The label, and under it a box with the field in it: one paragraph to a screen reader.
        Element Field(string text, double height, string description, Func<PdfPage, double, double, double, PdfFormField> make) => new Custom(height + 16, (c, x, y, w) =>
        {
            c.BeginTag(PdfTag.P);
            c.SetFillColor(Ink);
            c.Text(type.Sans.Bold, 8.5, x, y + 9, text);
            // The field draws its border; the white under it is decoration.
            c.BeginArtifact();
            c.SetFillColor(Color.White);
            c.FillRect(x, y + 14, w, height);
            c.EndArtifact();
            make(c.Page, x, y + 14, w).Description = description;
            c.EndTag();
        });
        Element Mark(string text, string description, Func<PdfPage, double, double, PdfFormField> make) => new Custom(17, (c, x, y, _) =>
        {
            c.BeginTag(PdfTag.P);
            make(c.Page, x, y + 1).Description = description;
            c.SetFillColor(Ink);
            c.Text(type.Sans.Regular, 9.5, x + 18, y + 11, text);
            c.EndTag();
        });
        Element Section(string number, string title, params Element[] content) => new Column(
            new Row { Spacing = 10, VerticalAlign = VAlign.Middle }
                .Add(Len.Pt(22), new TextBlock(number, new TextStyle(type.Sans, 11, Bold: true, Ink: Color.White), HAlign.Center).Padding(0, 4, 0, 4).Background(Blue, 11))
                .Add(Len.Star(), new TextBlock(title, new TextStyle(type.Sans, 13, Bold: true, Ink: Blue)) { HeadingLevel = 2 }),
            new Column(content) { Spacing = 9 }.Space(9)).Padding(16, 13, 16, 14).Background(Pale, 7).Space(0, 10).KeepTogether();
        Element Pair(Element a, Element b) => new Row { Spacing = 16 }.Add(Len.Star(), a).Add(Len.Star(), b);

        PdfFormField Radio(PdfPage p, string value, double x, double y) => p.AddRadioButton("start", value, x, y, 12, selected: value == "autumn");
        new FlowDocument
        {
            Margins = Margins.Mm(17, 0, 17, 9),
            PageBackground = (c, p) =>
            {
                if (!p.IsFirst) return;
                c.SetFillColor(Blue);
                c.FillRect(0, 0, c.Page.Width, 96);
                c.SetOpacity(0.16);
                for (int i = 0; i < 7; i++) Shapes.Ring(c, c.Page.Width, 96, 170 - i * 22, 160 - i * 22, 0.75, 1.0, Color.White);
                c.SetOpacity(1);
            },
            Footer = p => new TextBlock($"Kaleva University of Technology  \u00B7  Form A-12  \u00B7  page {p.PageNumber} of {p.PageCount}", small, HAlign.Center),
            Content = new Column(
                new Spacer(30),
                new TextBlock("Application for admission", new TextStyle(type.Sans, 24, Bold: true, Ink: Color.White)) { HeadingLevel = 1 },
                new TextBlock("Academic year 2027. Fill in on the screen, sign, and send to admissions@kaleva.example by 31 March.", new TextStyle(type.Sans, 9.5, Ink: Pale)) { SpaceBefore = 3 },
                new Spacer(27),
                Section("1", "Applicant",
                    Field("Full name", 21, "Your full name, as in your passport", (p, x, y, w) => p.AddTextField("name", x, y, w, 21, fontSize: 11)),
                    Pair(Field("Email", 21, "Your email address", (p, x, y, w) => p.AddTextField("email", x, y, w, 21)), Field("Phone", 21, "Your phone number with the country code", (p, x, y, w) => p.AddTextField("phone", x, y, w, 21, maxLength: 20)))),
                Section("2", "Studies",
                    new Row { Spacing = 16 }
                        .Add(Len.Star(), new Column(
                            Field("Programme", 21, "The programme you apply to", (p, x, y, w) => p.AddComboBox("programme", x, y, w, 21, ["Marine engineering, MSc", "Industrial design, MSc", "Water systems, MSc", "Acoustics, MSc"])),
                            new TextBlock("Start of studies", label),
                            Mark("Autumn, 30 August 2027", "Start in the autumn", (p, x, y) => Radio(p, "autumn", x, y)),
                            Mark("Spring, 10 January 2028", "Start in the spring", (p, x, y) => Radio(p, "spring", x, y))) { Spacing = 7 })
                        .Add(Len.Star(), Field("Languages you speak (choose several)", 78, "Languages you speak; you can choose several", (p, x, y, w) => p.AddListBox("languages", x, y, w, 78, ["Finnish", "Swedish", "English", "German", "Yoruba"], multiSelect: true))),
                    Mark("I need student housing", "Tick if you need student housing", (p, x, y) => p.AddCheckBox("housing", x, y, 12)),
                    Mark("I apply for a scholarship", "Tick if you apply for a scholarship", (p, x, y) => p.AddCheckBox("scholarship", x, y, 12))),
                Section("3", "Why this programme?",
                    Field("In your own words, at most 600 characters", 84, "Why you want to study in this programme, at most 600 characters", (p, x, y, w) => p.AddTextField("why", x, y, w, 84, multiline: true, maxLength: 600))),
                Section("4", "Declaration",
                    Mark("What I have written is true, and I may be asked for proof of it.", "Tick to declare that what you have written is true", (p, x, y) => p.AddCheckBox("truth", x, y, 12)),
                    Pair(Field("Signature", 44, "Your signature", (p, x, y, w) => p.AddSignatureField("signature", x, y, w, 44)), new TextBlock("We keep your application for two years and use it only to decide on your admission. You may ask to see, correct or erase it at any time.", small) { SpaceBefore = 14 }))),
        }.RenderTo(doc);
        return doc;
    }
}
