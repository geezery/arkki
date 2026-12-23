using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Form fields as elements of the layout: a label with its field under it, or a box to tick with its text beside it. Each field is
/// made where the layout puts it, and in a tagged document the two are one paragraph to a screen reader.
/// </summary>
internal sealed class FormKit(FontFamily font, Color ink)
{
    /// <summary>A single line, or several when the field is taller than one.</summary>
    public Element Text(string label, string name, string value = "", double height = 20, bool readOnly = false, int maxLength = 0, string? description = null) =>
        Field(label, height, description, (page, x, y, w) => page.AddTextField(name, x, y, w, height, value, multiline: height > 30, readOnly: readOnly, maxLength: maxLength), readOnly);

    /// <summary>A drop-down list; an editable one also takes what is not on it.</summary>
    public Element Choice(string label, string name, string[] options, string? value = null, bool editable = false, string? description = null) =>
        Field(label, 20, description, (page, x, y, w) => page.AddComboBox(name, x, y, w, 20, options, value, editable: editable));

    public Element List(string label, string name, double height, string[] options, string? value = null, bool several = false, string? description = null) =>
        Field(label, height, description, (page, x, y, w) => page.AddListBox(name, x, y, w, height, options, value, multiSelect: several));

    public Element Signature(string label, string name, double height = 44, string? description = null) =>
        Field(label, height, description, (page, x, y, w) => page.AddSignatureField(name, x, y, w, height));

    public Element Check(string text, string name, bool on = false, string? description = null) =>
        Mark(text, description, (page, x, y) => page.AddCheckBox(name, x, y, 12, on));

    public Element Radio(string text, string group, string value, bool on = false, string? description = null) =>
        Mark(text, description, (page, x, y) => page.AddRadioButton(group, value, x, y, 12, on));

    public Element Field(string label, double height, string? description, Func<PdfPage, double, double, double, PdfFormField> make, bool shaded = false) => new Custom(height + 14, (c, x, y, w) =>
    {
        c.BeginTag(PdfTag.P);
        c.SetFillColor(ink);
        c.Text(font.Bold, 8, x, y + 8, label);
        // The field draws its border; the white under it is decoration.
        c.BeginArtifact();
        c.SetFillColor(shaded ? Color.FromHex("#EEF0F2") : Color.White);
        c.FillRect(x, y + 12, w, height);
        c.EndArtifact();
        make(c.Page, x, y + 12, w).Description = description ?? label;
        c.EndTag();
    });

    public Element Mark(string text, string? description, Func<PdfPage, double, double, PdfFormField> make) => new Custom(16, (c, x, y, _) =>
    {
        c.BeginTag(PdfTag.P);
        make(c.Page, x, y + 1).Description = description ?? text;
        c.SetFillColor(ink);
        c.Text(font.Regular, 9.5, x + 17, y + 10.5, text);
        c.EndTag();
    });

    /// <summary>Elements side by side, equally wide.</summary>
    public static Row Beside(params Element[] elements)
    {
        var row = new Row { Spacing = 14 };
        foreach (Element e in elements) row.Add(Len.Star(), e);
        return row;
    }
}
