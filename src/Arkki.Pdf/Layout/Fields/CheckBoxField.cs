namespace Arkki.Pdf.Layout;

/// <summary>
/// A check box with its label to the right of it. The value is "Yes" when checked and "Off" when not.
/// <code>new CheckBoxField("terms") { Label = new TextBlock("I accept the terms", body) }</code>
/// </summary>
/// <param name="name">The field's name in the form.</param>
/// <param name="isChecked">True when it is checked from the start.</param>
public sealed class CheckBoxField(string name, bool isChecked = false) : FieldElement(name)
{
    private readonly double _size = 12;

    /// <summary>True when the box is checked from the start.</summary>
    public bool IsChecked { get; } = isChecked;

    /// <summary>The side of the box in points; 12 by default.</summary>
    public double Size { get => _size; init => _size = Length(value, nameof(Size)); }

    /// <summary>Where the box and its label stand in their place: centred in a table cell, for example.</summary>
    public HAlign Align { get; init; }

    internal override bool HasLabelBeside => true;
    internal override double? BoxWidth => Size;
    internal override double BoxHeight => Size;
    internal override HAlign BoxAlign => Align;

    internal override PdfFormField Make(PdfPage page, double x, double y, double width) => page.AddCheckBox(Name, x, y, Size, IsChecked, ReadOnly);
}
