using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A form to fill in on the screen, and with a screen reader: text, a drop-down list, a list of several choices, radio
/// buttons, check boxes, a signature field. The fields are elements of the layout like any other. PDF/UA-1.
/// </summary>
internal static class ApplicationForm
{
    private static readonly Color Ink = Color.FromHex("#1D2B36"), Blue = Color.FromHex("#0F5C8C"), Pale = Color.FromHex("#EAF3F8"), Muted = Color.FromHex("#566773");

    public static byte[] Build() => Document().ToArray();

    /// <summary>The form as someone sends it in: filled by an incremental update.</summary>
    public static byte[] BuildFilled() => PdfForm.Fill(Build(), form =>
    {
        form.FieldFont = Faces.Sans;
        form.AllowBreakingPdfA = false; // an archived form stays one: a fill that would end that is refused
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
        var kit = new FormKit(type.Sans, Ink);
        var small = new TextStyle(type.Sans, 8, Ink: Muted, LineHeight: 1.4);

        Element Section(string number, string title, params Element[] content) => new Column(
            new Row { Spacing = 10, VerticalAlign = VAlign.Middle }
                .Add(Len.Pt(22), new TextBlock(number, new TextStyle(type.Sans, 11, Bold: true, Ink: Color.White), HAlign.Center).Padding(0, 4, 0, 4).Background(Blue, 11))
                .Add(Len.Star(), new TextBlock(title, new TextStyle(type.Sans, 13, Bold: true, Ink: Blue)) { HeadingLevel = 2 }),
            new Column(content) { Spacing = 9 }.Space(9)).Padding(16, 13, 16, 14).Background(Pale, 7).Space(0, 10).KeepTogether();
        Element Pair(Element a, Element b) => new Row { Spacing = 16 }.Add(Len.Star(), a).Add(Len.Star(), b);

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
                    kit.Text("Full name", "name", description: "Your full name, as in your passport"),
                    Pair(kit.Text("Email", "email", description: "Your email address"), kit.Text("Phone", "phone", maxLength: 20, description: "Your phone number with the country code"))),
                Section("2", "Studies",
                    new Row { Spacing = 16 }
                        .Add(Len.Star(), new Column(
                            kit.Choice("Programme", "programme", ["Marine engineering, MSc", "Industrial design, MSc", "Water systems, MSc", "Acoustics, MSc"], description: "The programme you apply to"),
                            new TextBlock("Start of studies", label),
                            kit.Radio("Autumn, 30 August 2027", "start", "autumn", "Start of studies", on: true),
                            kit.Radio("Spring, 10 January 2028", "start", "spring", "Start of studies")) { Spacing = 7 })
                        .Add(Len.Star(), kit.List("Languages you speak (choose several)", "languages", ["Finnish", "Swedish", "English", "German", "Yoruba"], description: "Languages you speak; you can choose several")),
                    kit.Check("I need student housing", "housing", description: "Tick if you need student housing"),
                    kit.Check("I apply for a scholarship", "scholarship", description: "Tick if you apply for a scholarship")),
                Section("3", "Why this programme?",
                    kit.Text("In your own words, at most 600 characters", "why", lines: 7, maxLength: 600, description: "Why you want to study in this programme, at most 600 characters")),
                Section("4", "Declaration",
                    kit.Check("What I have written is true, and I may be asked for proof of it.", "truth", description: "Tick to declare that what you have written is true"),
                    Pair(kit.Signature("Signature", "signature", description: "Your signature"), new TextBlock("We keep your application for two years and use it only to decide on your admission. You may ask to see, correct or erase it at any time.", small) { SpaceBefore = 14 }))),
        }.RenderTo(doc);
        return doc;
    }
}
