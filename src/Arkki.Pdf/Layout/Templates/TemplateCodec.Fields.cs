namespace Arkki.Pdf.Layout;

/// <content>Form fields and their labels.</content>
internal static partial class TemplateCodec
{
    // {"type": "textField", "name": "customer.email", "label": "Email", "labelStyle": "small", "value": "{{email}}", "lines": 1, "maxLength": 80}
    private static TextField ReadTextField(TemplateNode n, TemplateScope s)
    {
        int lines = n.Int("lines", 1, 1, 1000);
        double fontSize = n.Length("fontSize", 10);
        return new TextField(FieldName(n, s), n.Child("value") is { } value ? s.Expand(value) : "")
        {
            Lines = lines, FontSize = fontSize, MaxLength = n.Int("maxLength", 0, 0, 1_000_000),
            Height = n.Length("height") ?? new TextField("x") { Lines = lines, FontSize = fontSize }.Height,
            Label = Label(n, s), LabelGap = n.Length("labelGap", 3), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
        };
    }

    // {"type": "checkBox", "name": "terms", "checked": "{{accepted}}", "label": "I accept the terms", "labelStyle": "body"}
    private static CheckBoxField ReadCheckBox(TemplateNode n, TemplateScope s) =>
        new(FieldName(n, s), n.Child("checked") is { IsString: true } given ? s.Expand(given) is not ("" or "false" or "Off") : n.Bool("checked", false))
        {
            Size = n.Length("size", 12), Align = n.Choice("align", HAlign.Left, Aligns),
            Label = Label(n, s), LabelGap = n.Length("labelGap", 5), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
        };

    // {"type": "radioButton", "name": "delivery", "value": "post", "selected": "{{delivery}}", "description": "Delivery", "label": "By post", "labelStyle": "body"}
    private static RadioButtonField ReadRadioButton(TemplateNode n, TemplateScope s)
    {
        TemplateNode given = n.Required("value");
        string value = s.Expand(given);
        if (s.Check && value != given.Text) value = "x";
        if (!PdfPage.IsRadioValue(value)) throw given.Error("a radio button's value is made of ASCII letters, digits, '.', '_' and '-', and is not \"Off\".");
        // The text is the value the data has for the group: the button that has the same one is chosen.
        bool selected = n.Child("selected") is { IsString: true } chosen ? s.Expand(chosen) == value : n.Bool("selected", false);
        return new RadioButtonField(FieldName(n, s, value), value, selected)
        {
            Size = n.Length("size", 12), Align = n.Choice("align", HAlign.Left, Aligns),
            Label = Label(n, s), LabelGap = n.Length("labelGap", 5), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
        };
    }

    // {"type": "comboBox", "name": "country", "options": ["Finland", {"repeat": "countries", "item": "{{name}}"}], "value": "{{country}}"}
    private static ComboBoxField ReadComboBox(TemplateNode n, TemplateScope s)
    {
        var (options, all) = Options(n, s);
        bool editable = n.Bool("editable", false);
        string? value = null;
        if (n.Child("value") is { } given && s.Expand(given) is { Length: > 0 } text)
        {
            if (all && !editable) CheckOption(given, text, options, s);
            value = text;
        }
        double fontSize = n.Length("fontSize", 10);
        return new ComboBoxField(FieldName(n, s), options, value)
        {
            Editable = editable, FontSize = fontSize, Height = n.Length("height") ?? new ComboBoxField("x", []) { FontSize = fontSize }.Height,
            Label = Label(n, s), LabelGap = n.Length("labelGap", 3), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
        };
    }

    // {"type": "listBox", "name": "days", "options": ["Mon", "Tue"], "multiSelect": true, "values": ["Mon", {"repeat": "chosen", "item": "{{day}}"}]}
    private static ListBoxField ReadListBox(TemplateNode n, TemplateScope s)
    {
        var (options, all) = Options(n, s);
        bool several = n.Bool("multiSelect", false);
        var values = new List<string>();
        s.Each(n, "values", given =>
        {
            s.Count(given);
            // An empty text chooses nothing, so one placeholder can stand for "none".
            if (s.Expand(given) is not { Length: > 0 } text) return;
            if (all) CheckOption(given, text, options, s);
            if (values.Count > 0 && !several) throw given.Error("several values need \"multiSelect\": true.");
            values.Add(text);
        });
        double fontSize = n.Length("fontSize", 10);
        return new ListBoxField(FieldName(n, s), options)
        {
            Values = values, MultiSelect = several, FontSize = fontSize, Height = n.Length("height") ?? new ListBoxField("x", options) { FontSize = fontSize }.Height,
            Label = Label(n, s), LabelGap = n.Length("labelGap", 3), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
        };
    }

    // {"type": "signatureField", "name": "buyer", "height": "20mm", "label": "Signature of the buyer", "labelStyle": "small"}
    private static SignatureField ReadSignatureField(TemplateNode n, TemplateScope s) => new(FieldName(n, s))
    {
        Height = n.Length("height", 44),
        Label = Label(n, s), LabelGap = n.Length("labelGap", 3), Description = Description(n, s), Background = n.Color("background"), ReadOnly = n.Bool("readOnly", false), Required = n.Bool("required", false),
    };

    /// <summary>The field's name, taken into the form being bound: a name that would only fail when the field is drawn is found here.</summary>
    private static string FieldName(TemplateNode n, TemplateScope s, string? button = null)
    {
        TemplateNode given = n.Required("name");
        string name = s.Expand(given);
        // In a check a placeholder is empty, so the name is not known.
        if (s.Check && name != given.Text) name = "x";
        s.AddField(given, name, button);
        return name;
    }

    // "label": "Email" with a "labelStyle", or a whole text element: {"type": "text", "spans": […]}
    private static TextBlock? Label(TemplateNode n, TemplateScope s)
    {
        TextStyle? style = Style(n, "labelStyle", s);
        if (n.Child("label") is not { } label) return style is null ? null : throw n.Error("labelStyle", "goes with a \"label\".");
        if (label.IsString)
        {
            string text = s.Expand(label);
            if (style is null) throw label.Error("a label written as a text needs a \"labelStyle\".");
            return text.Length == 0 ? null : new TextBlock(text, style);
        }
        if (style is not null) throw n.Error("labelStyle", "goes with a label written as a text; an element has a \"style\" of its own.");
        return Read(label, s) switch
        {
            null => null,
            TextBlock { HeadingLevel: not null } => throw label.Error("a label is read with its field, so it cannot be a \"heading\"."),
            TextBlock text => text,
            _ => throw label.Error("a label is a text, or an element of the type \"text\"."),
        };
    }

    private static string? Description(TemplateNode n, TemplateScope s) => n.Child("description") is { } given ? s.Expand(given) : null;

    /// <summary>The options, and whether they are all known: in a check, one with a placeholder is not.</summary>
    private static (string[] Options, bool All) Options(TemplateNode n, TemplateScope s)
    {
        // A form writes all of a field's options with it, and looks through them for each value.
        const int maxOptions = 5000;
        var options = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool all = true;
        s.Each(n, "options", given =>
        {
            s.Count(given);
            if (options.Count == maxOptions) throw given.Error($"a field has at most {maxOptions} options.");
            string text = s.Expand(given);
            if (s.Check && text != given.Text) { all = false; return; }
            if (!seen.Add(text)) throw given.Error($"the option '{Shorten(text)}' is there already.");
            options.Add(text);
        }, required: true);
        return ([.. options], all);
    }

    private static void CheckOption(TemplateNode given, string value, string[] options, TemplateScope s)
    {
        if (s.Check && value != given.Text) return;
        if (Array.IndexOf(options, value) < 0) throw given.Error($"'{Shorten(value)}' is not one of the options.");
    }

    // ---- writing ----

    private static void WriteField(FieldElement field, TemplateOutput w)
    {
        switch (field)
        {
            case TextField e:
                BeginField("textField", e, w);
                if (e.Value.Length > 0) w.Text("value", e.Value);
                w.Int("lines", e.Lines, 1);
                w.Number("fontSize", e.FontSize, 10);
                w.Int("maxLength", e.MaxLength, 0);
                w.Number("height", e.Height, new TextField("x") { Lines = e.Lines, FontSize = e.FontSize }.Height);
                break;
            case CheckBoxField e:
                BeginField("checkBox", e, w);
                w.Bool("checked", e.IsChecked, false);
                w.Number("size", e.Size, 12);
                w.Choice("align", e.Align, HAlign.Left, Aligns);
                break;
            case RadioButtonField e:
                BeginField("radioButton", e, w);
                w.Text("value", e.Value);
                w.Bool("selected", e.Selected, false);
                w.Number("size", e.Size, 12);
                w.Choice("align", e.Align, HAlign.Left, Aligns);
                break;
            case ComboBoxField e:
                BeginField("comboBox", e, w);
                Texts("options", e.Options, w);
                if (e.Value is { Length: > 0 } value) w.Text("value", value);
                w.Bool("editable", e.Editable, false);
                w.Number("fontSize", e.FontSize, 10);
                w.Number("height", e.Height, new ComboBoxField("x", []) { FontSize = e.FontSize }.Height);
                break;
            case ListBoxField e:
                BeginField("listBox", e, w);
                Texts("options", e.Options, w);
                if (e.Values.Count > 0) Texts("values", e.Values, w);
                w.Bool("multiSelect", e.MultiSelect, false);
                w.Number("fontSize", e.FontSize, 10);
                w.Number("height", e.Height, new ListBoxField("x", e.Options) { FontSize = e.FontSize }.Height);
                break;
            case SignatureField e:
                BeginField("signatureField", e, w);
                w.Number("height", e.Height, 44);
                break;
            default:
                throw new NotSupportedException($"{field.GetType().Name} is not a field a template can store.");
        }
        w.End();
    }

    private static void BeginField(string type, FieldElement e, TemplateOutput w)
    {
        w.Begin(type);
        w.Text("name", e.Name);
        if (e.Label is { } label) w.Element("label", label);
        w.Number("labelGap", e.LabelGap, e.HasLabelBeside ? 5 : 3);
        if (e.Description is { } description) w.Text("description", description);
        w.Color("background", e.Background);
        w.Bool("readOnly", e.ReadOnly, false);
        w.Bool("required", e.Required, false);
    }

    private static void Texts(string key, IReadOnlyList<string> texts, TemplateOutput w)
    {
        w.Json.WriteStartArray(key);
        foreach (string text in texts) w.Text(text);
        w.Json.WriteEndArray();
    }
}
