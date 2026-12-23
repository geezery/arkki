namespace Arkki.Pdf.Layout;

/// <summary>
/// A list box that shows its options, as wide as its place, with its label above.
/// <code>new ListBoxField("days", ["Mon", "Tue", "Wed"]) { Label = new TextBlock("Days", body), MultiSelect = true, Values = ["Mon", "Wed"] }</code>
/// </summary>
/// <param name="name">The field's name in the form.</param>
/// <param name="options">What can be chosen, each once.</param>
public sealed class ListBoxField(string name, IEnumerable<string> options) : FieldElement(name)
{
    private readonly double _fontSize = 10;
    private readonly double? _height;
    private readonly IReadOnlyList<string> _values = [];

    /// <summary>What can be chosen.</summary>
    public IReadOnlyList<string> Options { get; } = CheckOptions(options);

    /// <summary>The options chosen from the start; none by default. Several need <see cref="MultiSelect"/>.</summary>
    public IReadOnlyList<string> Values
    {
        get => _values;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Values));
            _values = [.. value];
        }
    }

    /// <summary>True lets the reader choose several options.</summary>
    public bool MultiSelect { get; init; }

    /// <summary>The size of the text in it, in points; 10 by default, also for 0.</summary>
    public double FontSize { get => _fontSize; init => _fontSize = CheckFontSize(value); }

    /// <summary>The height of the field without its label, in points; by default what shows every option. In a lower one the reader scrolls.</summary>
    public double Height
    {
        get => _height ?? Math.Max(1, Options.Count) * (_fontSize > 0 ? _fontSize : 10) * 1.25 + 2;
        init => _height = Length(value, nameof(Height));
    }

    internal override double BoxHeight => Height;

    internal override PdfFormField Make(PdfPage page, double x, double y, double width)
    {
        PdfFormField field = page.AddListBox(Name, x, y, width, Height, Options, null, FontSize, MultiSelect, ReadOnly);
        if (_values.Count > 0) page.Document.Form.SetValues(Name, _values);
        return field;
    }
}
