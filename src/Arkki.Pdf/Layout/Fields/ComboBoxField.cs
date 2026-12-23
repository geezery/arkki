namespace Arkki.Pdf.Layout;

/// <summary>
/// A drop-down list, as wide as its place, with its label above.
/// <code>new ComboBoxField("country", ["Finland", "Sweden"], "Finland") { Label = new TextBlock("Country", body) }</code>
/// </summary>
/// <param name="name">The field's name in the form.</param>
/// <param name="options">What can be chosen, each once.</param>
/// <param name="value">The option chosen from the start; null for none.</param>
public sealed class ComboBoxField(string name, IEnumerable<string> options, string? value = null) : FieldElement(name)
{
    private readonly double _fontSize = 10;
    private readonly double? _height;

    /// <summary>What can be chosen.</summary>
    public IReadOnlyList<string> Options { get; } = CheckOptions(options);

    /// <summary>The option chosen from the start; null for none.</summary>
    public string? Value { get; } = value;

    /// <summary>True lets the reader also type text that is not an option; <see cref="Value"/> can then be such text too.</summary>
    public bool Editable { get; init; }

    /// <summary>The size of the text in it, in points; 10 by default, and 0 sizes the text to the field.</summary>
    public double FontSize { get => _fontSize; init => _fontSize = CheckFontSize(value); }

    /// <summary>The height of the field without its label, in points; by default twice the font size.</summary>
    public double Height { get => _height ?? (_fontSize > 0 ? _fontSize : 10) * 2; init => _height = Length(value, nameof(Height)); }

    internal override double BoxHeight => Height;

    internal override PdfFormField Make(PdfPage page, double x, double y, double width) =>
        page.AddComboBox(Name, x, y, width, Height, Options, Value, FontSize, Editable, ReadOnly);
}
