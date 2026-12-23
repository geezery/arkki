namespace Arkki.Pdf.Layout;

/// <summary>
/// A text field the reader types in, as wide as its place, with its label above.
/// <code>new TextField("notes") { Label = new TextBlock("Notes", body), Lines = 4 }</code>
/// </summary>
/// <param name="name">The field's name in the form.</param>
/// <param name="value">The text in it from the start.</param>
public sealed class TextField(string name, string value = "") : FieldElement(name)
{
    private readonly double _fontSize = 10;
    private readonly double? _height;
    private readonly int _lines = 1, _maxLength;

    /// <summary>The text in the field from the start.</summary>
    public string Value { get; } = value ?? throw new ArgumentNullException(nameof(value));

    /// <summary>How many lines the field shows; with more than one (the default) the reader can also type several and long lines wrap.</summary>
    public int Lines { get => _lines; init => _lines = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(Lines), value, "A field shows at least one line."); }

    /// <summary>The size of the text typed in it, in points; 10 by default, and 0 sizes the text to the field.</summary>
    public double FontSize { get => _fontSize; init => _fontSize = CheckFontSize(value); }

    /// <summary>The most characters it takes; 0 (the default) for no limit.</summary>
    public int MaxLength { get => _maxLength; init => _maxLength = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(MaxLength), value, "The limit is zero or more characters."); }

    /// <summary>The height of the field without its label, in points; by default what its lines need.</summary>
    public double Height
    {
        get
        {
            double size = _fontSize > 0 ? _fontSize : 10;
            return _height ?? (_lines == 1 ? size * 2 : _lines * size * 1.15 + 6);
        }
        init => _height = Length(value, nameof(Height));
    }

    internal override double BoxHeight => Height;

    internal override PdfFormField Make(PdfPage page, double x, double y, double width) =>
        page.AddTextField(Name, x, y, width, Height, Value, FontSize, multiline: Lines > 1, ReadOnly, MaxLength);
}
