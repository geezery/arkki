using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Documents that are only JSON: one file says what the document looks like and another what it says. This code knows neither.
/// It is what a system needs whose users edit their own templates: fonts and pictures by name, a check, and the data.
/// </summary>
internal static class JsonDocuments
{
    public static byte[] Build(string name, string title) => Build(title, Faces.Bytes(name + ".json"), Faces.Bytes(name + ".data.json"));

    public static byte[] Build(string title, byte[] template, byte[] data)
    {
        PdfDocument doc = Typeset.Document(title, "Arkki");
        var type = new Typeset(doc);
        TemplateResources resources = new TemplateResources()
            .AddFont("sans", type.Sans).AddFont("serif", type.Serif).AddFont("display", type.Display).AddFont("condensed", type.Condensed).AddFont("mono", type.Mono)
            .AddImage("picture", Pictures.Studio(300, 600, Color.FromHex("#B5452C"), Color.FromHex("#6E2417"), 0.35, 0.3));
        DocumentTemplate parsed = DocumentTemplate.Parse(template);
        parsed.Validate(resources);
        parsed.Bind(resources, TemplateData.Parse(data)).RenderTo(doc);
        return doc.ToArray();
    }
}
