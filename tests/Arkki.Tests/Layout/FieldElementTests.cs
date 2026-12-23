using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Form fields as elements of the layout: the fields they make, where they land, that a label stays with its field, and how the two are read.</summary>
internal static class FieldElementTests
{
    public static void Run()
    {
        EveryKind();
        Places();
        PageBreaks();
        Labels();
        Read();
        Report();
        Refused();
    }

    private static PdfDocument New(out TextStyle body)
    {
        PdfDocument doc = TaggedPdfTests.New(out body);
        doc.Form.FieldFont = TestData.Regular;
        return doc;
    }

    private static void EveryKind()
    {
        PdfDocument doc = New(out TextStyle style);
        TextStyle body = style;
        TextBlock Label(string text) => new(text, body);
        new FlowDocument
        {
            Content = new Column(
                new TextField("customer.name", "Maija") { Label = Label("Name"), MaxLength = 30, ReadOnly = true },
                new TextField("notes") { Label = Label("Notes"), Lines = 3, Background = Color.White },
                new CheckBoxField("terms", isChecked: true) { Label = Label("I accept"), Background = Color.White },
                new RadioButtonField("plan", "basic") { Label = Label("Basic"), Description = "Your plan", Background = Color.White },
                new RadioButtonField("plan", "pro", selected: true) { Label = Label("Pro") },
                new ComboBoxField("country", ["Finland", "Sweden"], "Norway") { Label = Label("Country"), Editable = true },
                new ListBoxField("days", ["Mon", "Tue", "Wed"]) { Label = Label("Days"), MultiSelect = true, Values = ["Mon", "Wed"] },
                new SignatureField("buyer") { Label = Label("Signature") }) { Spacing = 6 },
        }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("fields of the layout", pdf);
        Dictionary<string, PdfFormField> fields = PdfReader.Open(pdf).GetFormFields().ToDictionary(f => f.Name);
        Equal("every field is in the form", "buyer,country,customer.name,days,notes,plan,terms", string.Join(",", fields.Keys.Order(StringComparer.Ordinal)));
        Check("text", fields["customer.name"] is { Kind: PdfFieldKind.Text, Value: "Maija", ReadOnly: true });
        Check("check box", fields["terms"] is { Kind: PdfFieldKind.CheckBox, IsChecked: true, ReadOnly: false });
        Check("radio group", fields["plan"] is { Kind: PdfFieldKind.RadioButton, Value: "pro" } plan && plan.Options.SequenceEqual(["basic", "pro"]));
        Check("combo box, with text of its own", fields["country"] is { IsComboBox: true, IsEditable: true, Value: "Norway" });
        Check("list box", fields["days"] is { IsMultiSelect: true, IsComboBox: false } days && days.Values.SequenceEqual(["Mon", "Wed"]));
        Check("signature field", fields["buyer"].Kind == PdfFieldKind.Signature);
        Equal("the label is the description", "Name", fields["customer.name"].Description);
        Equal("a button's label is not the group's description", "Your plan", fields["plan"].Description);
        Equal("the form knows them too", "Maija", doc.Form.Find("customer.name")?.Value);
    }

    private static void Places()
    {
        PdfDocument doc = New(out TextStyle body);
        double line = body.LineAdvance;
        PdfPage page = doc.AddPage(300, 500);
        PdfCanvas c = page.Canvas;
        // The box the last field got.
        (double, double, double, double) Box()
        {
            var (x1, y1, x2, y2) = page.Annotations[^1].PdfRect;
            return (Math.Round(x1, 2), Math.Round(page.Height - y2, 2), Math.Round(x2 - x1, 2), Math.Round(y2 - y1, 2));
        }

        Equal("a bare field takes its own height", 20.0, new TextField("bare").DrawOn(c, 10, 10, 200));
        Equal("and the width there is", (10, 10, 200, 20), Box());
        Equal("a label stands above", Math.Round(line + 3 + 20, 6), Math.Round(new TextField("above") { Label = new TextBlock("Above", body) }.DrawOn(c, 10, 50, 200), 6));
        Equal("and the field below it", (10, Math.Round(50 + line + 3, 2), 200, 20), Box());
        new TextField("gap") { Label = new TextBlock("Two\nlines", body), LabelGap = 7, Height = 15 }.DrawOn(c, 10, 100, 80);
        Equal("under all its lines, with the gap asked for", (10, Math.Round(100 + 2 * line + 7, 2), 80, 15), Box());

        Equal("a check box is as tall as the taller of box and line", Math.Round(Math.Max(12, line), 6),
            Math.Round(new CheckBoxField("tick") { Label = new TextBlock("Tick", body) }.DrawOn(c, 10, 200, 200), 6));
        TextStyle large = body with { Size = 30 };
        new CheckBoxField("large") { Label = new TextBlock("Tick", large) }.DrawOn(c, 10, 220, 200);
        Equal("the box stands at the middle of the first line", Math.Round(220 + (large.LineAdvance - 12) / 2, 2), Box().Item2);
        new CheckBoxField("centre") { Align = HAlign.Center }.DrawOn(c, 100, 280, 50);
        Equal("a bare box can stand in the middle", (119, 280, 12, 12), Box());
        new RadioButtonField("right", "a") { Align = HAlign.Right, Size = 10, Label = new TextBlock("Tick", body) }.DrawOn(c, 100, 300, 150);
        Equal("and with its label at the right", Math.Round(250 - 15 - new TextBlock("Tick", body).NaturalWidth, 2), Box().Item1);

        Equal("lines give a height", 52.0, Math.Round(new TextField("a") { Lines = 4 }.Height, 6));
        Equal("the font size too", 16.0, new ComboBoxField("a", ["x"]) { FontSize = 8 }.Height);
        Equal("a list shows its options", 39.5, new ListBoxField("a", ["x", "y", "z"]).Height);
        Equal("a size of zero counts as ten", 20.0, new TextField("a") { FontSize = 0 }.Height);

        // In an automatic column a tick is as wide as itself and its label.
        new Row().Add(Len.Star(), new Spacer(1)).Add(Len.Auto(), new CheckBoxField("auto") { Label = new TextBlock("Accept", body) }).DrawOn(c, 0, 330, 300);
        Equal("an automatic column fits it", Math.Round(300 - new TextBlock("Accept", body).NaturalWidth - 17, 2), Box().Item1);
    }

    private static void PageBreaks()
    {
        PdfDocument doc = New(out TextStyle body);
        new FlowDocument
        {
            PageWidth = 200, PageHeight = 100, Margins = new Margins(0, 0, 0, 0),
            Content = new Column(new TextBlock("First", body), new Spacer(90 - 2 * body.LineAdvance), new TextField("late") { Label = new TextBlock("Late", body) }),
        }.RenderTo(doc);
        PdfReader reader = PdfReader.Open(doc.ToArray());
        Check("a label never stays behind without its field", doc.Pages.Count == 2 && !reader.ExtractText(0).Contains("Late") && reader.ExtractText(1).Contains("Late")
            && doc.Pages[0].Annotations.Count == 0 && doc.Pages[1].Annotations.Count == 1);

        PdfDocument rows = New(out body);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(80))]);
        table.SetHeader(body, "Item", "Pieces");
        for (int i = 0; i < 60; i++) table.AddRow(new TextBlock($"Item {i}", body), new TextField($"pieces.{i}") { Description = $"Pieces of item {i}" });
        new FlowDocument { Content = table }.RenderTo(rows);
        Check("fields in a table go over the pages", rows.Pages.Count > 1 && PdfReader.Open(rows.ToArray()).GetFormFields().Count == 60);

        var measured = new PdfDocument();
        var flow = new FlowDocument { Content = new Column(new TextField("a"), new CheckBoxField("b")) };
        flow.Measure();
        flow.Diagnose();
        flow.RenderTo(measured);
        Equal("measuring makes no fields", 2, measured.Form.Fields.Count);
    }

    private static void Labels()
    {
        PdfDocument doc = New(out TextStyle body);
        var label = new TextBlock("A label that is much too long to stand on one line beside its box and so goes on below", body);
        double height = new CheckBoxField("long") { Label = label }.DrawOn(doc.AddPage(200, 300).Canvas, 0, 0, 120);
        Check("a long label wraps beside the box", height >= 4 * body.LineAdvance - 0.001);
        IReadOnlyList<PdfTextRun> runs = PdfReader.Open(doc.ToArray()).ExtractTextRuns(0);
        Check("and every line starts beside it", runs.Count >= 4 && runs.All(r => r.X >= 17 - 0.01), string.Join(" ", runs.Select(r => r.X)));
        Equal("a label of two lines is one description", "Two lines", Described("Two\nlines"));
        Equal("a description of its own wins", "More", Described("Label", "More"));
    }

    private static string? Described(string label, string? description = null)
    {
        PdfDocument doc = New(out TextStyle body);
        new TextField("a") { Label = new TextBlock(label, body), Description = description }.DrawOn(doc.AddPage().Canvas, 0, 0, 200);
        return doc.Form.Find("a")!.Description;
    }

    private static void Read()
    {
        PdfDocument doc = New(out TextStyle body);
        doc.PdfUA1 = true;
        TextStyle bold = body with { Bold = true };
        new FlowDocument
        {
            Content = new Column(
                new TextBlock("Order", bold) { HeadingLevel = 1 },
                new TextField("email") { Label = new TextBlock([new TextSpan("Email", bold), new TextSpan(" (work)", body)]), Background = Color.White },
                new CheckBoxField("terms") { Label = new TextBlock("I accept", body) },
                new TextField("bare") { Description = "Anything else" }),
        }.RenderTo(doc);
        Equal("a field and its label are one paragraph, in the order seen", "H1'Order' P'Email (work)'(Form@Widget) P(Form@Widget)'I accept' P(Form@Widget)", TaggedPdfTests.Read("fields and labels", doc).Text);

        PdfDocument running = New(out body);
        TextStyle style = body;
        new FlowDocument { Header = _ => new TextField("search") { Label = new TextBlock("Search", style) }, Content = new TextBlock("Body", body) }.RenderTo(running);
        Check("a field in the header of one page is still read", TaggedPdfTests.Read("a field in a header", running).Text.Contains("Form@Widget"));

        PdfDocument mute = New(out body);
        mute.PdfUA1 = true;
        new RadioButtonField("plan", "a") { Label = new TextBlock("A", body) }.DrawOn(mute.AddPage().Canvas, 10, 10, 100);
        Throws<InvalidOperationException>("PDF/UA asks for the question of a radio group", () => mute.ToArray());
    }

    private static void Report()
    {
        New(out TextStyle body);
        PageReport page = new FlowDocument
        {
            Content = new Column(new TextField("customer.email") { Label = new TextBlock("Email", body) }, new Row().Add(Len.Pt(6), new CheckBoxField("narrow"))),
        }.Diagnose().Pages[0];
        Check("a report names the field and shows its label", page.Elements.Any(e => e.Element.Contains("field \"customer.email\"")) && page.Elements.Any(e => e.Element.Contains("text \"Email\"")));
        Check("and tells of a box wider than its place", page.Overflows.Any(o => o.Element.Contains("narrow")));
    }

    private static void Refused()
    {
        PdfDocument doc = New(out TextStyle body);
        PdfCanvas c = doc.AddPage().Canvas;
        Throws<ArgumentException>("a field needs a name", () => _ = new TextField(""));
        Throws<ArgumentNullException>("a value is not null", () => _ = new TextField("a", null!));
        Throws<ArgumentException>("a button needs a value", () => _ = new RadioButtonField("a", ""));
        Throws<ArgumentException>("a label is no heading", () => _ = new TextField("a") { Label = new TextBlock("A", body) { HeadingLevel = 2 } });
        Throws<ArgumentException>("options come once", () => _ = new ComboBoxField("a", ["x", "x"]));
        Throws<ArgumentNullException>("options are needed", () => _ = new ListBoxField("a", null!));
        Throws<ArgumentException>("an option is not null", () => _ = new ListBoxField("a", [null!]));
        foreach (double bad in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            Throws<ArgumentOutOfRangeException>($"a height of {bad}", () => _ = new TextField("a") { Height = bad });
            Throws<ArgumentOutOfRangeException>($"a size of {bad}", () => _ = new CheckBoxField("a") { Size = bad });
        }
        Throws<ArgumentOutOfRangeException>("a gap below zero", () => _ = new TextField("a") { LabelGap = -1 });
        Throws<ArgumentOutOfRangeException>("no lines", () => _ = new TextField("a") { Lines = 0 });
        Throws<ArgumentOutOfRangeException>("a font size below zero", () => _ = new ComboBoxField("a", []) { FontSize = -1 });
        Throws<ArgumentOutOfRangeException>("a limit below zero", () => _ = new TextField("a") { MaxLength = -1 });
        Throws<ArgumentException>("a choice that is no option", () => new ComboBoxField("choice", ["x"], "y").DrawOn(c, 0, 0, 100));
        var once = new TextField("once");
        once.DrawOn(c, 0, 0, 100);
        Throws<ArgumentException>("a field has one place", () => once.DrawOn(c, 0, 50, 100));
        Throws<NotSupportedException>("a template cannot hold a field", () => DocumentTemplate.From(new FlowDocument { Content = new TextField("t") }, new TemplateResources()));
    }
}
