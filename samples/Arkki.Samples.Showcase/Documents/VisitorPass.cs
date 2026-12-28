using Arkki.Pdf;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A card where everything has its exact place, drawn on the canvas and with each field at a point: how to put a form on a
/// drawing or on ready-made paper. For a form that flows, the fields of the layout are less work (see <see cref="ApplicationForm"/>).
/// </summary>
internal static class VisitorPass
{
    private static readonly Color Ink = Color.FromHex("#14213D"), Sun = Color.FromHex("#FCA311"), Muted = Color.FromHex("#5B6478");

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Visitor pass", "Kaivopuisto Works");
        doc.PdfUA1 = true;
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        PdfPage page = doc.AddPage(Unit.Mm(148), Unit.Mm(105));
        PdfCanvas c = page.Canvas;
        double w = page.Width, h = page.Height;

        c.SetFillColor(Ink);
        c.FillRect(0, 0, 118, h);
        c.SetFillColor(Sun);
        c.FillRect(118, 0, 5, h);
        c.Tag(PdfTag.H1, () =>
        {
            c.TextRotated(type.Display.Regular, 46, 74, h - 24, 90, "Visitor");
            // Rings behind the word: decoration in the middle of a heading.
            c.BeginArtifact();
            c.SetOpacity(0.25);
            for (int i = 0; i < 4; i++) Shapes.Ring(c, 0, 0, 112 - i * 20, 105 - i * 20, 0.25, 0.5, Sun);
            c.SetOpacity(1);
            c.EndArtifact();
        });
        c.SetFillColor(Color.White);
        c.Tag(PdfTag.P, () => c.TextRotated(type.Sans.Regular, 9, 96, h - 26, 90, "Kaivopuisto Works, gate 2"));

        const double Left = 142;
        double right = w - 22, middle = (Left + right) / 2;
        void Field(double x, double y, string label, string description, Func<double, double, PdfFormField> make) => c.Tag(PdfTag.P, () =>
        {
            c.SetFillColor(Muted);
            c.Text(type.Sans.Bold, 7, x, y, label);
            make(x, y + 4).Description = description;
        });
        void Mark(double x, double y, string text, string description, Func<double, double, PdfFormField> make) => c.Tag(PdfTag.P, () =>
        {
            make(x, y).Description = description;
            c.SetFillColor(Ink);
            c.Text(type.Sans.Regular, 8.5, x + 15, y + 9, text);
        });

        // The pass is worth nothing without a name: a screen reader says that the field must be filled.
        Field(Left, 30, "NAME (REQUIRED)", "Name of the visitor", (x, y) => { PdfFormField visitor = page.AddTextField("visitor", x, y, right - Left, 22, fontSize: 12); visitor.Required = true; return visitor; });
        Field(Left, 68, "COMPANY", "Company of the visitor", (x, y) => page.AddTextField("company", x, y, middle - Left - 6, 18));
        Field(middle + 6, 68, "HOST", "Whom the visitor comes to see", (x, y) => page.AddComboBox("host", x, y, right - middle - 6, 18, ["Reception", "Workshop", "Design office"], "Reception", editable: true));
        Field(Left, 104, "MAY ENTER", "Areas the visitor may enter; you can choose several", (x, y) => page.AddListBox("areas", x, y, middle - Left - 6, 54, ["Office", "Workshop", "Store", "Yard"], multiSelect: true));
        doc.Form.SetValues("areas", ["Office"]);
        c.SetFillColor(Muted);
        c.Text(type.Sans.Bold, 7, middle + 6, 104, "BADGE", PdfTag.P);
        Mark(middle + 6, 110, "Escorted", "Kind of badge", (x, y) => page.AddRadioButton("badge", "escorted", x, y, 11, "Escorted", selected: true));
        Mark(middle + 6, 127, "On their own", "Kind of badge", (x, y) => page.AddRadioButton("badge", "free", x, y, 11, "On their own"));
        Mark(middle + 6, 148, "Has seen the safety film", "Tick when the visitor has seen the safety film", (x, y) => page.AddCheckBox("film", x, y, 11));
        c.SetStrokeColor(Sun);
        c.Artifact(() => c.Line(Left, 184, right, 184));
        Field(Left, 200, "SIGNATURE", "Signature of the visitor", (x, y) => page.AddSignatureField("signature", x, y, right - Left, 46));
        c.Text(type.Sans.Regular, 7, Left, h - 18, "Wear the pass where it can be seen and give it back at the gate.", PdfTag.P);
        return doc.ToArray();
    }
}
