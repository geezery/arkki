using Arkki.Pdf;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// What a screen reader is given beyond what a validator checks: the state of a box that is no longer a field, and an
/// invoice whose buyer is one block and whose rows are headed by what was sold.
/// </summary>
internal static class ReadAloudTests
{
    public static void Run()
    {
        Links();
        Lists();
        FlattenedBoxes();
        Invoice();
        RequiredFields();
    }

    private static void Links()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Footer = _ => new TextBlock([new TextSpan("example.com", body) { Link = new Uri("https://example.com/") }]),
            Content = new TextBlock([new TextSpan("Pay ", body), new TextSpan("here", body) { Link = new Uri("https://pay.example/1187"), LinkDescription = "Pay invoice 1187" },
                new TextSpan(" or read ", body), new TextSpan("the terms", body) { Link = new Uri("https://example.com/terms") }]),
        }.RenderTo(doc);
        StructureDump d = TaggedPdfTests.Read("links read aloud", doc);
        string?[] names = [.. Of(d, "Link").Select(l => Text(d, l, "Alt")).Order(StringComparer.Ordinal)];
        // The link with a description is named by it; the one whose words say enough has no other name; the footer's,
        // which has no words in the tree at all, is named by what its annotation says of it.
        Equal("links: a description is the link's name, and a link without words has one too", 3, names.Length);
        Check("links: the names", names[0] is null && names.Contains("Pay invoice 1187") && names.Count(n => n is { Length: > 0 }) == 2, string.Join('|', names));
        // The annotation and the element say the same of a link.
        string contents = string.Join('|', Enumerable.Range(0, d.Reader.PageCount).SelectMany(p => d.Reader.GetAnnotations(p)).Where(a => a.Kind == PdfAnnotationKind.Link).Select(a => a.Contents).Order(StringComparer.Ordinal));
        Check("links: the annotation says what the element says", names.Where(n => n is not null).All(n => contents.Contains(n!, StringComparison.Ordinal)), contents);
    }

    private static void Lists()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument { Content = new Column(new ListBlock(body, ListMarker.None).Add("one").Add("two"), new ListBlock(body, ListMarker.Dash).Add("three"), new ListBlock(body, ListMarker.Number).Add("four")) }.RenderTo(doc);
        var d = new StructureDump(doc.ToArray());
        Equal("lists: one without markers says so", "None|Disc|Decimal", string.Join('|', Of(d, "L").Select(l => ((d.Reader.Resolve(l.Get("A")) as PdfDict)?.Get("ListNumbering") as PdfName)?.Encoded)));
    }

    /// <summary>A field that must be filled says so in its flags, which is where a screen reader looks; nothing else changes.</summary>
    private static void RequiredFields()
    {
        byte[] Form(bool required)
        {
            PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
            PdfPage page = doc.AddPage();
            page.Canvas.Tag(PdfTag.P, () =>
            {
                page.AddTextField("name", 40, 40, 200, 18).Required = required;
                page.AddTextField("notes", 40, 70, 200, 50, multiline: true).Required = required;
                page.AddCheckBox("agree", 40, 130, 12).Required = required;
                page.AddRadioButton("way", "post", 40, 150, 12, selected: true).Required = required;
                page.AddRadioButton("way", "courier", 60, 150, 12);
                page.AddComboBox("land", 40, 170, 120, 18, ["Suomi", "Norge"]).Required = required;
                page.AddSignatureField("sign", 40, 200, 200, 40).Required = required;
            });
            foreach (PdfFormField f in doc.Form.Fields) f.Description = f.Name;
            new FlowDocument { Content = new Column(new TextField("layout") { Label = new TextBlock("Layout", body), Required = required }, new CheckBoxField("box") { Label = new TextBlock("Box", body) }) }.RenderTo(doc);
            return doc.ToArray();
        }
        byte[] plain = Form(false), marked = Form(true);
        PdfReader read = PdfReader.Open(marked);
        Equal("required: every field that was marked says so, and no other", "agree,land,layout,name,notes,sign,way", string.Join(',', read.GetFormFields().Where(f => f.Required).Select(f => f.Name).Order(StringComparer.Ordinal)));
        Check("required: none by default", PdfReader.Open(plain).GetFormFields().All(f => !f.Required));
        // The flags of a text field: 2, and 4098 with the multiline bit; of a radio group 49154.
        string text = System.Text.Encoding.Latin1.GetString(marked);
        Check("required: the flags are written", text.Contains("/Ff 2 ") && text.Contains("/Ff 4098") && text.Contains("/Ff 49154"), "");
        Throws<InvalidOperationException>("required: a field of an opened file keeps what it has", () => PdfDocument.Open(marked).Form["name"].Required = false);
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "textField", "name": "who", "label": "Name", "labelStyle": "s", "required": true } }""");
        Check("required: a template says it and writes it back", ((TextField)template.Bind(new TemplateResources().AddFont("sans", new FontFamily(new PdfDocument().AddFont(TestData.Regular), new PdfDocument().AddFont(TestData.Bold))), new TemplateData()).Content).Required
            && template.ToJson().Contains("\"required\": true", StringComparison.Ordinal));
    }

    private static IEnumerable<PdfDict> Of(StructureDump d, string type) => d.Elements.Where(e => e.Get("S") is PdfName { Encoded: var s } && s == type);

    private static string? Text(StructureDump d, PdfDict element, string key) => d.Reader.Resolve(element.Get(key)) is PdfString s ? PdfSerializer.DecodeText(s.Bytes) : null;

    private static void FlattenedBoxes()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Content = new Column(
                new CheckBoxField("yes", true) { Label = new TextBlock("Accepted", body), Description = "Accepted" },
                new CheckBoxField("no") { Label = new TextBlock("Wants a copy", body), Description = "Wants a copy" },
                new TextField("name", "Ada") { Label = new TextBlock("Name", body), Description = "Name" }),
        }.RenderTo(doc);
        PdfDocument flat = PdfDocument.Open(doc.ToArray());
        flat.Form.Flatten();
        var d = new StructureDump(flat.ToArray());
        // A box that is no longer a field is a tick or nothing: the element says which, in a character every reader knows.
        Equal("flattened: a ticked box, an empty one, and a text that reads itself", "\u2611|\u2610|", string.Join('|', Of(d, "Form").Select(f => Text(d, f, "ActualText"))));
    }

    private static void Invoice()
    {
        var options = new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Accessible = true };
        var d = new StructureDump(InvoicePdf.Render(Invoices.Full(), options).ToArray());
        string text = d.Reader.ExtractText(0);
        Check("invoice: the test knows the buyer", text.Contains("Mallitilaaja Oy Ab") && text.Contains("Satamakatu 4 B 17"), text);
        // The buyer's name and address are one paragraph, as they are one thing; before, each line was its own.
        Check("invoice: the buyer is one block", d.Text.Contains("Mallitilaaja Oy Ab Satamakatu 4 B 17", StringComparison.Ordinal), d.Text);
        // Each row of the invoice is named by what was sold.
        Check("invoice: a row is headed by its product", d.Text.Contains($"TH(P'{Invoices.Full().Lines[0].Name}'", StringComparison.Ordinal), d.Text);
    }
}
