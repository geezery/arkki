namespace Arkki.Pdf.Layout;

/// <summary>
/// A form field as an element of the layout, with its label: a <see cref="TextField"/>, <see cref="CheckBoxField"/>,
/// <see cref="RadioButtonField"/>, <see cref="ComboBoxField"/>, <see cref="ListBoxField"/> or <see cref="SignatureField"/>.
/// It stands in columns, rows and tables like any other element, and the field is made on the page where the layout
/// puts it. The label and the field never part at a page break, and to a screen reader they are one paragraph.
/// <code>new TextField("email") { Label = new TextBlock("Email", body) }</code>
/// A field has one place in a document, so it cannot stand in what repeats on every page: a header, a footer or the
/// header row of a table. Drawing it a second time throws <see cref="ArgumentException"/>, as any name used twice.
/// </summary>
public abstract class FieldElement : Element
{
    private readonly TextBlock? _label;
    private readonly double? _gap;
    private readonly string? _description;

    private protected FieldElement(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
    }

    /// <summary>The field's name in the form; dots make it a path, as in "customer.email". <see cref="PdfForm.Find"/> finds the field by it once the document is rendered.</summary>
    public string Name { get; }

    /// <summary>
    /// The text that says what the field is for: beside a check box or a radio button and above any other field. It wraps
    /// in the width there is. Null (the default) for none, as in a table whose header says it.
    /// </summary>
    /// <exception cref="ArgumentException">The label is a heading.</exception>
    public TextBlock? Label
    {
        get => _label;
        init => _label = value?.HeadingLevel is null ? value
            : throw new ArgumentException("A label is read with its field, so it cannot be a heading: put the heading above the field.", nameof(Label));
    }

    /// <summary>Space between the label and the field, in points; by default 3 below a label and 5 beside one.</summary>
    public double LabelGap
    {
        get => _gap ?? (HasLabelBeside ? 5 : 3);
        init => _gap = Length(value, nameof(LabelGap), zero: true);
    }

    /// <summary>
    /// What a screen reader says for the field, and most viewers show when the pointer rests on it. Null (the default)
    /// for the text of the label. The buttons of a radio group share one description: see <see cref="RadioButtonField"/>.
    /// </summary>
    public string? Description { get => _description; init => _description = string.IsNullOrWhiteSpace(value) ? null : value; }

    /// <summary>The colour behind the field; null (the default) for none. The border is always the thin grey one of every field Arkki makes.</summary>
    public Color? Background { get; init; }

    /// <summary>True keeps the reader from changing the field.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>
    /// True for a field that must be filled: a screen reader then says "required" with its name. Nothing is drawn for it,
    /// so the label should say it too. One button of a radio group that has it makes the whole group required.
    /// </summary>
    public bool Required { get; init; }

    /// <summary>True for a small box with its label to the right, false for one with the label above.</summary>
    internal virtual bool HasLabelBeside => false;

    /// <summary>The width of the box; null for all the width there is.</summary>
    internal virtual double? BoxWidth => null;

    /// <summary>The height of the box.</summary>
    internal abstract double BoxHeight { get; }

    /// <summary>Where a box narrower than its place stands, with the label beside it.</summary>
    internal virtual HAlign BoxAlign => HAlign.Left;

    /// <summary>What the field says to a screen reader when no description is given.</summary>
    internal virtual string? DefaultDescription => _label?.Text.ReplaceLineEndings(" ");

    /// <summary>Makes the field on the page.</summary>
    internal abstract PdfFormField Make(PdfPage page, double x, double y, double width);

    /// <summary>Draws the colour behind the field.</summary>
    internal virtual void Fill(PdfCanvas canvas, double x, double y, double width) => canvas.FillRect(x, y, width, BoxHeight);

    internal override double NaturalWidth
    {
        get
        {
            double label = _label?.NaturalWidth ?? 0, box = BoxWidth ?? 0;
            return !HasLabelBeside ? Math.Max(label, box) : _label is null ? box : box + LabelGap + label;
        }
    }

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height)
    {
        // A field needs some width, also where the layout has left it none.
        double boxWidth = BoxWidth ?? Math.Max(1, width), boxHeight = BoxHeight;
        TextFragment? label = null;
        double left = 0, boxY = 0, labelX = 0, labelY = 0, total = boxHeight;
        if (HasLabelBeside)
        {
            double used = boxWidth;
            if (_label is not null)
            {
                labelX = boxWidth + LabelGap;
                double room = Math.Max(1, width - labelX), line = _label.Style.LineAdvance;
                label = Lay(_label, room);
                used = labelX + Math.Min(room, _label.NaturalWidth);
                // The box and the first line of the label share their middle.
                boxY = Math.Max(0, (line - boxHeight) / 2);
                labelY = Math.Max(0, (boxHeight - line) / 2);
                total = Math.Max(boxY + boxHeight, labelY + label.Height);
            }
            left = Math.Max(0, width - used) * BoxAlign switch { HAlign.Right => 1, HAlign.Center => 0.5, _ => 0 };
        }
        else if (_label is not null)
        {
            label = Lay(_label, width);
            boxY = label.Height + LabelGap;
            total = boxY + boxHeight;
        }
        if (total > height + 0.001) return LayoutResult.None(this);
        return LayoutResult.Full(new FieldFragment(this, label, (left, boxY, boxWidth), (left + labelX, labelY), width, total));
    }

    private static TextFragment Lay(TextBlock label, double width)
    {
        var fragment = (TextFragment)label.Layout(width, double.PositiveInfinity, double.PositiveInfinity).Fragment!;
        fragment.JoinsParagraph = true;
        return fragment;
    }

    /// <summary>A length given by the caller: finite, and above zero unless zero is allowed.</summary>
    private protected static double Length(double value, string name, bool zero = false) =>
        double.IsFinite(value) && (value > 0 || zero && value == 0) ? value
            : throw new ArgumentOutOfRangeException(name, value, zero ? "The length must be zero or a positive number of points." : "The length must be a positive number of points.");

    private protected static double CheckFontSize(double value) => Length(value, "FontSize", zero: true);

    private protected static string[] CheckOptions(IEnumerable<string> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        string[] list = [.. options];
        if (list.Contains(null)) throw new ArgumentException("An option is null.", nameof(options));
        if (list.Distinct().Count() != list.Length) throw new ArgumentException("The options repeat a value.", nameof(options));
        return list;
    }
}
