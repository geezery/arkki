using Arkki.Pdf.Barcodes;

namespace Arkki.Pdf.Layout;

/// <summary>
/// The JSON form of each element. For every element its reader and its writer stand next to each other in
/// one of this class's files, so a new property is one line in each of two neighbouring methods and a new
/// element is those two methods and a line in each of the two lists below.
/// </summary>
internal static partial class TemplateCodec
{
    private static readonly (string, HAlign)[] Aligns =
        [("left", HAlign.Left), ("center", HAlign.Center), ("right", HAlign.Right), ("justify", HAlign.Justify)];

    private static readonly (string, TextDirection)[] Directions = [("leftToRight", TextDirection.LeftToRight), ("rightToLeft", TextDirection.RightToLeft)];
    private static readonly (string, TextDirection)[] AllDirections = [("auto", TextDirection.Auto), .. Directions];

    private static readonly (string, TextPosition)[] Positions =
        [("normal", TextPosition.Normal), ("superscript", TextPosition.Superscript), ("subscript", TextPosition.Subscript)];

    private static readonly (string, TabAlign)[] TabAligns = [("left", TabAlign.Left), ("right", TabAlign.Right)];

    private static readonly (string, VAlign)[] VAligns = [("top", VAlign.Top), ("middle", VAlign.Middle), ("bottom", VAlign.Bottom)];

    private static readonly (string, ListMarker)[] Markers =
        [("bullet", ListMarker.Bullet), ("dash", ListMarker.Dash), ("number", ListMarker.Number), ("lowerLetter", ListMarker.LowerLetter), ("none", ListMarker.None)];

    private static readonly (string, QrErrorCorrection)[] QrLevels =
        [("L", QrErrorCorrection.L), ("M", QrErrorCorrection.M), ("Q", QrErrorCorrection.Q), ("H", QrErrorCorrection.H)];

    private const string Types = "text, column, row, box, keepTogether, keepWithNext, directed, list, table, columnSpan, rowSpan, cellFill, spacer, rule, pageBreak, image, barcode, part, textField, checkBox, radioButton, comboBox, listBox, signatureField";

    /// <summary>
    /// Reads the element a JSON object describes. Null when the object has a <c>"when"</c> whose value is
    /// absent from the data: the element is not part of this document.
    /// </summary>
    public static Element? Read(TemplateNode n, TemplateScope s)
    {
        s.Enter(n);
        try
        {
            if (n.String("when") is { } when && !s.IsPresent(n, when)) return null;
            string type = n.RequiredString("type");
            Element element = type switch
            {
                "text" => ReadText(n, s),
                "column" => ReadColumn(n, s),
                "row" => ReadRow(n, s),
                "box" => ReadBox(n, s),
                "keepTogether" => new KeepTogether(ReadChild(n, "child", s)),
                "directed" => new Directed(ReadChild(n, "child", s), n.Choice("direction", TextDirection.RightToLeft, Directions)),
                "keepWithNext" => new KeepWithNext(ReadChild(n, "child", s)),
                "list" => ReadList(n, s),
                "table" => ReadTable(n, s),
                "columnSpan" => ReadColumnSpan(n, s),
                "rowSpan" => new RowSpan(ReadChild(n, "content", s), n.Int("rows", 1, 1, 1000)),
                "cellFill" => ReadCellFill(n, s),
                "spacer" => new Spacer(n.RequiredLength("height")),
                "rule" => ReadRule(n),
                "pageBreak" => new PageBreak(),
                "image" => ReadImage(n, s),
                "barcode" => ReadBarcode(n, s),
                "part" => ReadPart(n, s),
                "textField" => ReadTextField(n, s),
                "checkBox" => ReadCheckBox(n, s),
                "radioButton" => ReadRadioButton(n, s),
                "comboBox" => ReadComboBox(n, s),
                "listBox" => ReadListBox(n, s),
                "signatureField" => ReadSignatureField(n, s),
                _ => throw n.Error("type", $"must be one of: {Types}."),
            };
            // A text has the two of its own; around anything else they are a wrapper, and one left out stays the element's own.
            if (type != "text" && (n.Has("spaceBefore") || n.Has("spaceAfter")))
                element = new Spaced(element, n.Length("spaceBefore", element.SpaceAbove), n.Length("spaceAfter", element.SpaceBelow));
            n.Done();
            return element;
        }
        catch (ArgumentException e)
        {
            // An element refused what the template gave it; its message says what it wanted.
            throw n.Error(e.Message, e);
        }
        finally
        {
            s.Leave();
        }
    }

    /// <summary>
    /// Reads the element under a key where exactly one is needed, such as a box's child or a table cell.
    /// One that its <c>"when"</c> leaves out is replaced by nothing at all, of no height.
    /// </summary>
    private static Element ReadChild(TemplateNode owner, string key, TemplateScope s) => ReadOne(owner.Required(key), s);

    /// <summary>Reads an element where exactly one is needed.</summary>
    public static Element ReadOne(TemplateNode n, TemplateScope s) => Read(n, s) ?? new Spacer(0);

    /// <summary>Writes an element as a JSON object, or refuses one that is code and not data.</summary>
    public static void Write(Element element, TemplateOutput w)
    {
        switch (element)
        {
            case TextBlock e: WriteText(e, w); break;
            case Spaced e: WriteSpaced(e, w); break;
            case Column e: WriteColumn(e, w); break;
            case Row e: WriteRow(e, w); break;
            case Box e: WriteBox(e, w); break;
            case KeepTogether e: w.Begin("keepTogether"); w.Element("child", e.Child); w.End(); break;
            case Directed e: w.Begin("directed"); w.Choice("direction", e.Direction, TextDirection.Auto, Directions); w.Element("child", e.Child); w.End(); break;
            case KeepWithNext e: w.Begin("keepWithNext"); w.Element("child", e.Child); w.End(); break;
            case ListBlock e: WriteList(e, w); break;
            case Table e: WriteTable(e, w); break;
            case ColumnSpan e: WriteColumnSpan(e, w); break;
            case RowSpan e: w.Begin("rowSpan"); w.Int("rows", e.Rows, 1); w.Element("content", e.Content); w.End(); break;
            case CellFill e: WriteCellFill(e, w); break;
            case Spacer e: w.Begin("spacer"); w.Number("height", e.Height); w.End(); break;
            case Rule e: WriteRule(e, w); break;
            case PageBreak: w.Begin("pageBreak"); w.End(); break;
            case ImageBox e: WriteImage(e, w); break;
            case BarcodeBox e: WriteBarcode(e, w); break;
            case FieldElement e: WriteField(e, w); break;
            case Custom:
                throw new NotSupportedException("A Custom element draws with code, which a template cannot store. Build the tree without it to write a template.");
            default:
                throw new NotSupportedException($"{element.GetType().Name} is not an element a template can store.");
        }
    }

    // The space is two keys of the element it is around, as it was read.
    private static void WriteSpaced(Spaced e, TemplateOutput w)
    {
        Element child = e.Child;
        while (child is Spaced inner) child = inner.Child;
        if (child is TextBlock text) { WriteText(text.WithSpace(e.Before, e.After), w); return; }
        w.SpaceNext(e.Before == child.SpaceAbove ? null : e.Before, e.After == child.SpaceBelow ? null : e.After);
        Write(child, w);
    }

    // ---- text styles ----

    /// <summary>The style under a key: the name of one, or an object that defines one. Null when the key is absent.</summary>
    private static TextStyle? Style(TemplateNode owner, string key, TemplateScope s) => owner.Child(key) is { } v ? ReadStyle(v, s) : null;

    private static TextStyle RequiredStyle(TemplateNode owner, string key, TemplateScope s) => ReadStyle(owner.Required(key), s);

    /// <summary>
    /// Reads a style: a name, or an object that starts from a <c>"font"</c> or from a <c>"base"</c> style
    /// and changes what it names.
    /// </summary>
    public static TextStyle ReadStyle(TemplateNode v, TemplateScope s)
    {
        if (v.IsString) return NamedStyle(v, s);
        TextStyle? based = v.Child("base") is { } b ? NamedStyle(b, s) : null;
        FontFamily? family = null;
        if (v.Child("font") is { } font)
        {
            // "@heading" is a role: the theme says which of the application's fonts plays it.
            string name = font.Text;
            if (name.StartsWith('@'))
                name = font.Theme is not null && font.Theme.TryGetFont(name[1..], out string themed) ? themed
                    : throw font.Error($"no font role is named '{Shorten(name[1..])}'; {font.Theme?.DescribeFonts() ?? "there is no theme"}.");
            if (!s.Resources.Fonts.TryGet(name, out family))
                throw font.Error($"no font is named '{Shorten(name)}'; {s.Resources.Fonts.Describe()}.");
        }
        try
        {
            TextStyle style = based is null
                ? new TextStyle(family ?? throw v.Error("a style needs a \"font\" or a \"base\" style."))
                : family is null ? based : based with { Family = family };
            style = style with
            {
                Size = v.Length("size", style.Size),
                Bold = v.Bool("bold", style.Bold),
                Italic = v.Bool("italic", style.Italic),
                Ink = v.Color("ink") ?? style.Ink,
                LineHeight = v.Number("lineHeight", style.LineHeight, 0, 100),
                Underline = v.Bool("underline", style.Underline),
                Strikethrough = v.Bool("strikethrough", style.Strikethrough),
                Position = v.Choice("position", style.Position, Positions),
                Kerning = v.Bool("kerning", style.Kerning),
                Ligatures = v.Bool("ligatures", style.Ligatures),
            };
            v.Done();
            return style;
        }
        catch (ArgumentException e)
        {
            throw v.Error(e.Message, e);
        }
    }

    private static TextStyle NamedStyle(TemplateNode name, TemplateScope s) =>
        s.TryGetStyle(name.Text, out TextStyle? style) ? style
            : throw name.Error($"no style is named '{Shorten(name.Text)}'; define it under \"styles\" above its first use, or have the application supply it ({s.Resources.Styles.Describe()}).");

    /// <summary>Writes the definition of a style: its font by name and whatever differs from a plain style in that font.</summary>
    public static void WriteStyle(TextStyle style, TemplateOutput w)
    {
        var plain = new TextStyle(style.Family);
        w.Json.WriteStartObject();
        w.Font("font", style.Family);
        w.Number("size", style.Size);
        w.Bool("bold", style.Bold, plain.Bold);
        w.Bool("italic", style.Italic, plain.Italic);
        w.Color("ink", style.Ink);
        w.Number("lineHeight", style.LineHeight, plain.LineHeight);
        w.Bool("underline", style.Underline, plain.Underline);
        w.Bool("strikethrough", style.Strikethrough, plain.Strikethrough);
        w.Choice("position", style.Position, plain.Position, Positions);
        w.Bool("kerning", style.Kerning, plain.Kerning);
        w.Bool("ligatures", style.Ligatures, plain.Ligatures);
        w.End();
    }

    // A wrong name is echoed so it can be found, but a megabyte of it is not.
    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "…";
}
