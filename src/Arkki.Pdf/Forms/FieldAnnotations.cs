using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

internal sealed class TextFieldAnnotation(PdfPage page, string name, double x, double y, double width, double height, string value,
    double fontSize, bool multiline, bool readOnly, int maxLength) : FieldAnnotation(page, name, x, y, width, height)
{
    public string Value { get; set; } = value;

    public override IEnumerable<string>? ShownText => [Value];

    public override int Write(SaveContext ctx, int pageId)
    {
        int ap = FieldAppearance.Text(ctx, Width, Height, Value, fontSize, multiline, FieldFrame.Created);
        int flags = (readOnly ? 1 : 0) | (Required ? 2 : 0) | (multiline ? 1 << 12 : 0);
        var b = new ByteBuf(256);
        var (parent, partial) = ctx.FieldPlace(Name);
        b.Ascii("<< /Type /Annot /Subtype /Widget /FT /Tx /T ");
        WriteName(b, partial, parent, Description);
        b.Ascii(" /V ");
        PdfSerializer.WriteString(b, PdfSerializer.TextBytes(Value), hex: true);
        b.Ascii(" /DA (/").Ascii(ctx.FieldFont is null ? "Helv" : AppearanceFont.ResourceName).Sp().Num(fontSize).Ascii(" Tf 0 g) /F 4 /Ff ").Int(flags);
        if (maxLength > 0) b.Ascii(" /MaxLen ").Int(maxLength);
        b.Ascii(" /MK << /BC [").Ascii(FieldAppearance.BorderColor).Ascii("] >> /P ").Int(pageId).Ascii(" 0 R ");
        Rect(b, ctx).Ascii(" /AP << /N ").Int(ap).Ascii(" 0 R >> >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        ctx.AddField(id, parent);
        return id;
    }

    public override int WriteFlattened(SaveContext ctx) =>
        FieldAppearance.Text(ctx, Width, Height, Value, fontSize, multiline, FieldFrame.Created);
}

internal sealed class CheckBoxAnnotation(PdfPage page, string name, double x, double y, double size, bool isChecked, bool readOnly)
    : FieldAnnotation(page, name, x, y, size, size)
{
    public bool Checked { get; set; } = isChecked;

    public override int Write(SaveContext ctx, int pageId)
    {
        int on = FieldAppearance.Check(ctx, Width, Height, true, FieldFrame.Created), off = FieldAppearance.Check(ctx, Width, Height, false, FieldFrame.Created);
        string state = Checked ? "Yes" : "Off";
        var b = new ByteBuf(256);
        var (parent, partial) = ctx.FieldPlace(Name);
        b.Ascii("<< /Type /Annot /Subtype /Widget /FT /Btn /T ");
        WriteName(b, partial, parent, Description);
        b.Ascii(" /V /").Ascii(state).Ascii(" /AS /").Ascii(state).Ascii(" /F 4 /Ff ").Int((readOnly ? 1 : 0) | (Required ? 2 : 0))
            .Ascii(ctx.EmbedsAll ? " /MK << /BC [" : " /DA (/ZaDb 0 Tf 0 g) /MK << /BC [").Ascii(FieldAppearance.BorderColor).Ascii("] /CA (4) >> /P ").Int(pageId).Ascii(" 0 R ");
        Rect(b, ctx).Ascii(" /AP << /N << /Yes ").Int(on).Ascii(" 0 R /Off ").Int(off).Ascii(" 0 R >> >> >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        ctx.AddField(id, parent);
        return id;
    }

    public override int WriteFlattened(SaveContext ctx) => FieldAppearance.Check(ctx, Width, Height, Checked, FieldFrame.Created);
}

/// <summary>An empty signature field: a framed box waiting for a signature.</summary>
internal sealed class SignatureFieldAnnotation(PdfPage page, string name, double x, double y, double width, double height)
    : FieldAnnotation(page, name, x, y, width, height)
{
    public override int Write(SaveContext ctx, int pageId)
    {
        int ap = FieldAppearance.Empty(ctx, Width, Height, FieldFrame.Created);
        var (parent, partial) = ctx.FieldPlace(Name);
        var b = new ByteBuf(256);
        b.Ascii("<< /Type /Annot /Subtype /Widget /FT /Sig /T ");
        WriteName(b, partial, parent, Description);
        b.Ascii(Required ? " /F 4 /Ff 2 /MK << /BC [" : " /F 4 /MK << /BC [").Ascii(FieldAppearance.BorderColor).Ascii("] >> /P ").Int(pageId).Ascii(" 0 R ");
        Rect(b, ctx).Ascii(" /AP << /N ").Int(ap).Ascii(" 0 R >> >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        ctx.AddField(id, parent);
        ctx.HasSignatureFields = true;
        return id;
    }

    public override int WriteFlattened(SaveContext ctx) => FieldAppearance.Empty(ctx, Width, Height, FieldFrame.Created);
}

/// <summary>
/// A radio group created in this document: one field whose buttons (its widgets) can lie on any pages. The field is
/// written once every page has written its buttons, so it lists only the buttons of pages still in the document.
/// </summary>
internal sealed class RadioGroup(string name)
{
    public string Name { get; } = name;
    /// <summary>The export value of the chosen button, or "Off".</summary>
    public string Value { get; set; } = "Off";
    public bool ReadOnly { get; set; }
    public bool Required { get; set; }
    public string? Description { get; set; }
    /// <summary>Set when the form flattens the group: its buttons are then drawn into their pages.</summary>
    public bool Flattened { get; set; }
    public List<string> Options { get; } = [];
}

internal sealed class RadioButtonAnnotation(PdfPage page, RadioGroup group, string value, double x, double y, double size)
    : FieldAnnotation(page, group.Name, x, y, size, size)
{
    public override string? Description { get => group.Description; set => group.Description = value; }

    public override int Write(SaveContext ctx, int pageId)
    {
        int parent = ctx.RadioParent(group);
        int on = FieldAppearance.Radio(ctx, Width, Height, true), off = FieldAppearance.Radio(ctx, Width, Height, false);
        var b = new ByteBuf(256);
        b.Ascii("<< /Type /Annot /Subtype /Widget /Parent ").Int(parent).Ascii(" 0 R /AS /").Ascii(group.Value == value ? value : "Off")
            .Ascii(" /F 4 /MK << /BC [").Ascii(FieldAppearance.BorderColor).Ascii("] /CA (l) >> /P ").Int(pageId).Ascii(" 0 R ");
        Rect(b, ctx).Ascii(" /AP << /N << /").Ascii(value).Ascii(" ").Int(on).Ascii(" 0 R /Off ").Int(off).Ascii(" 0 R >> >> >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        ctx.RadioKids(group).Add((id, value));
        return id;
    }

    public override bool IsFlattened => group.Flattened;

    public override int WriteFlattened(SaveContext ctx) => FieldAppearance.Radio(ctx, Width, Height, group.Value == value);

    /// <summary>Writes the group's field once its buttons are written.</summary>
    public static void WriteGroup(SaveContext ctx, RadioGroup group, int id, List<(int Id, string Value)> kids)
    {
        // Radio (bit 16) and NoToggleToOff (bit 15): one button of the group stays chosen.
        int flags = (1 << 15) | (1 << 14) | (group.ReadOnly ? 1 : 0) | (group.Required ? 2 : 0);
        string value = kids.Any(k => k.Value == group.Value) ? group.Value : "Off";
        var (parent, partial) = ctx.FieldPlace(group.Name);
        var b = new ByteBuf(256);
        b.Ascii("<< /FT /Btn /T ");
        WriteName(b, partial, parent, group.Description);
        b.Ascii(" /Ff ").Int(flags).Ascii(" /V /").Ascii(value).Ascii(ctx.EmbedsAll ? " /Kids [" : " /DA (/ZaDb 0 Tf 0 g) /Kids [");
        foreach (var (kid, _) in kids) b.Int(kid).Ascii(" 0 R ");
        b.Ascii("] >>");
        ctx.Writer.WriteObject(id, b);
    }
}

/// <summary>A combo box (a drop-down list) or a list box created in this document.</summary>
internal sealed class ChoiceFieldAnnotation(PdfPage page, string name, double x, double y, double width, double height,
    IReadOnlyList<string> options, double fontSize, bool combo, bool editable, bool multiSelect, bool readOnly)
    : FieldAnnotation(page, name, x, y, width, height)
{
    /// <summary>The chosen values: options, or for an editable combo box any text.</summary>
    public IReadOnlyList<string> Selected { get; set; } = [];

    public override IEnumerable<string>? ShownText => combo ? Selected : options;

    public override int WriteFlattened(SaveContext ctx) => Appearance(ctx, Indices());

    private List<int> Indices() => Selected.Select(s => IndexOf(options, s)).Where(i => i >= 0).Order().ToList();

    private int Appearance(SaveContext ctx, List<int> indices) => combo
        ? FieldAppearance.Text(ctx, Width, Height, Selected.FirstOrDefault() ?? "", fontSize, multiline: false, FieldFrame.Created)
        : FieldAppearance.List(ctx, Width, Height, options, indices, fontSize, FieldFrame.Created);

    public override int Write(SaveContext ctx, int pageId)
    {
        List<int> indices = Indices();
        int ap = Appearance(ctx, indices);
        // Combo is bit 18, Edit bit 19, MultiSelect bit 22.
        int flags = (readOnly ? 1 : 0) | (Required ? 2 : 0) | (combo ? 1 << 17 : 0) | (combo && editable ? 1 << 18 : 0) | (multiSelect ? 1 << 21 : 0);
        var b = new ByteBuf(256 + options.Count * 24);
        var (parent, partial) = ctx.FieldPlace(Name);
        b.Ascii("<< /Type /Annot /Subtype /Widget /FT /Ch /T ");
        WriteName(b, partial, parent, Description);
        b.Ascii(" /Ff ").Int(flags).Ascii(" /Opt [");
        foreach (string o in options) Str(b, o).Sp();
        b.Ascii("]");
        if (Selected.Count == 1) Str(b.Ascii(" /V "), Selected[0]);
        else if (Selected.Count > 1)
        {
            b.Ascii(" /V [");
            foreach (string s in Selected) Str(b, s).Sp();
            b.Ascii("]");
        }
        if (!combo && indices.Count > 0)
        {
            b.Ascii(" /I [");
            foreach (int i in indices) b.Int(i).Sp();
            b.Ascii("]");
        }
        b.Ascii(" /DA (/").Ascii(ctx.FieldFont is null ? "Helv" : AppearanceFont.ResourceName).Sp().Num(fontSize).Ascii(" Tf 0 g) /F 4 /MK << /BC [").Ascii(FieldAppearance.BorderColor).Ascii("] >> /P ").Int(pageId).Ascii(" 0 R ");
        Rect(b, ctx).Ascii(" /AP << /N ").Int(ap).Ascii(" 0 R >> >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        ctx.AddField(id, parent);
        return id;
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }

    private static ByteBuf Str(ByteBuf b, string s)
    {
        PdfSerializer.WriteString(b, PdfSerializer.TextBytes(s), hex: true);
        return b;
    }
}
