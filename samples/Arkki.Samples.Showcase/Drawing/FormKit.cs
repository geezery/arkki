using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>The house style of the forms: the fields of the layout with their labels in one look, on white.</summary>
internal sealed class FormKit(FontFamily font, Color ink)
{
    private readonly TextStyle _label = new(font, 8, Bold: true, Ink: ink), _mark = new(font, 9.5, Ink: ink);

    /// <summary>A single line, or as many as are asked for.</summary>
    public Element Text(string label, string name, string value = "", int lines = 1, bool readOnly = false, int maxLength = 0, string? description = null, bool required = false) =>
        new TextField(name, value) { Label = new TextBlock(label, _label), Lines = lines, ReadOnly = readOnly, Required = required, MaxLength = maxLength, Description = description, Background = readOnly ? Color.FromHex("#EEF0F2") : Color.White };

    /// <summary>A drop-down list; an editable one also takes what is not on it.</summary>
    public Element Choice(string label, string name, string[] options, string? value = null, bool editable = false, string? description = null) =>
        new ComboBoxField(name, options, value) { Label = new TextBlock(label, _label), Editable = editable, Description = description, Background = Color.White };

    /// <summary>A list of which several can be chosen.</summary>
    public Element List(string label, string name, string[] options, string[]? chosen = null, string? description = null) =>
        new ListBoxField(name, options) { Label = new TextBlock(label, _label), MultiSelect = true, Values = chosen ?? [], FontSize = 9.5, Height = options.Length * 12 + 4, Description = description, Background = Color.White };

    public Element Signature(string label, string name, double height = 44, string? description = null) =>
        new SignatureField(name) { Label = new TextBlock(label, _label), Height = height, Description = description, Background = Color.White };

    public Element Check(string text, string name, bool on = false, string? description = null) =>
        new CheckBoxField(name, on) { Label = new TextBlock(text, _mark), Description = description, Background = Color.White };

    /// <summary>One button of a group; <paramref name="question"/> is what the whole group is read as.</summary>
    public Element Radio(string text, string group, string value, string question, bool on = false) =>
        new RadioButtonField(group, value, on) { Label = new TextBlock(text, _mark), Description = question, Background = Color.White };

    /// <summary>Elements side by side, equally wide.</summary>
    public static Row Beside(params Element[] elements)
    {
        var row = new Row { Spacing = 14 };
        foreach (Element e in elements) row.Add(Len.Star(), e);
        return row;
    }
}
