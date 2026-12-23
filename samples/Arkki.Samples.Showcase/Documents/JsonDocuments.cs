using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Documents that are only JSON: one file says what the document looks like and another what it says. This code knows neither.
/// It is what a system needs whose users edit their own templates: fonts and pictures by name, a check, and the data.
/// </summary>
internal static class JsonDocuments
{
    public static byte[] Build(string name, string title, string language = "en") => Build(title, Faces.Bytes(name + ".json"), Faces.Bytes(name + ".data.json"), language);

    public static byte[] Build(string title, byte[] template, byte[] data, string language = "en")
    {
        PdfDocument doc = Typeset.Document(title, "Arkki", language);
        // What a reader types into a form field is shown in this font; a document without fields does not get it.
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        // How numbers are written in a template that does not say so itself with "numbers".
        TemplateResources resources = new TemplateResources { Numbers = NumberStyle.English }
            .AddFont("sans", type.Sans).AddFont("serif", type.Serif).AddFont("display", type.Display).AddFont("condensed", type.Condensed).AddFont("mono", type.Mono)
            .AddImage("picture", Pictures.Studio(300, 600, Color.FromHex("#B5452C"), Color.FromHex("#6E2417"), 0.35, 0.3));
        DocumentTemplate parsed = DocumentTemplate.Parse(template);
        parsed.Validate(resources);
        parsed.Bind(resources, TemplateData.Parse(data)).RenderTo(doc);
        return doc.ToArray();
    }
}
