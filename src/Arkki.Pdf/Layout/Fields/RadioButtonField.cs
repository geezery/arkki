namespace Arkki.Pdf.Layout;

/// <summary>
/// One button of a radio group, with its label to the right of it. The buttons with the same group name are one field, of which
/// the reader chooses one; they can stand anywhere in the document.
/// <code>
/// new Column(
///     new RadioButtonField("delivery", "post", selected: true) { Label = new TextBlock("By post", body), Description = "Delivery" },
///     new RadioButtonField("delivery", "pickup") { Label = new TextBlock("I pick it up", body) })
/// </code>
/// The group has one <see cref="FieldElement.Description"/>, the question its buttons answer. Give it on one of them; a
/// label is never taken for it, because it tells of one button only.
/// </summary>
/// <param name="group">The group's name in the form.</param>
/// <param name="value">The group's value when this button is chosen: ASCII letters, digits, '.', '_' and '-', not "Off", and not one the group already has.</param>
/// <param name="selected">True when this button is chosen from the start.</param>
public sealed class RadioButtonField(string group, string value, bool selected = false) : FieldElement(group)
{
    private readonly double _size = 12;

    /// <summary>The group's value when this button is chosen.</summary>
    public string Value { get; } = !string.IsNullOrEmpty(value) ? value : throw new ArgumentException("A radio button needs a value.", nameof(value));

    /// <summary>True when the button is chosen from the start.</summary>
    public bool Selected { get; } = selected;

    /// <summary>The width of the button in points; 12 by default.</summary>
    public double Size { get => _size; init => _size = Length(value, nameof(Size)); }

    /// <summary>Where the button and its label stand in their place: centred in a table cell, for example.</summary>
    public HAlign Align { get; init; }

    internal override bool HasLabelBeside => true;
    internal override double? BoxWidth => Size;
    internal override double BoxHeight => Size;
    internal override HAlign BoxAlign => Align;
    internal override string? DefaultDescription => null;

    internal override void Fill(PdfCanvas canvas, double x, double y, double width) => canvas.FillEllipse(x + 0.5, y + 0.5, Math.Max(0, Size - 1), Math.Max(0, Size - 1));

    // The buttons of a group share the group's description: each is told apart by its own label.
    internal override PdfFormField Make(PdfPage page, double x, double y, double width) =>
        page.AddRadio(Name, Value, x, y, Size, Label?.Text is { Length: > 0 } own ? own.ReplaceLineEndings(" ") : null, Selected, ReadOnly);
}
