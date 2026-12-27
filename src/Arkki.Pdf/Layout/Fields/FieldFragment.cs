namespace Arkki.Pdf.Layout;

/// <summary>A form field and its label where the layout put them: drawing it makes the field on the page.</summary>
internal sealed class FieldFragment : Fragment
{
    private readonly FieldElement _field;
    private readonly TextFragment? _label;
    private readonly (double X, double Y, double Width) _box;
    private readonly (double X, double Y) _text;

    public FieldFragment(FieldElement field, TextFragment? label, (double X, double Y, double Width) box, (double X, double Y) text, double width, double height)
    {
        _field = field; _label = label; _box = box; _text = text;
        Width = width; Height = height;
    }

    public override void Draw(PdfCanvas canvas, double x, double y)
    {
        bool mirrored = canvas.Direction == TextDirection.RightToLeft;
        double labelX = LabelX(mirrored);
        // One paragraph to a reader: in the order seen, so a tick comes before its text and a label before its box.
        StructureElement? paragraph = canvas.Enter("P");
        if (!_field.HasLabelBeside) _label?.Draw(canvas, x + labelX, y + _text.Y);
        double left = x + (mirrored ? Width - _box.X - _box.Width : _box.X), top = y + _box.Y;
        if (_field.Background is { } color)
        {
            canvas.BeginArtifact();
            canvas.SetFillColor(color);
            _field.Fill(canvas, left, top, _box.Width);
            canvas.EndArtifact();
        }
        PdfFormField made = _field.Make(canvas.Page, left, top, _box.Width);
        if ((_field.Description ?? _field.DefaultDescription) is { } description) made.Description = description;
        if (_field.Required) made.Required = true;
        // The buttons of a group share the group's description: each is told apart by its own label.
        if (_field is RadioButtonField && _field.Label?.Text is { Length: > 0 } own && canvas.IsTagged && canvas.Page.Annotations[^1].Element is { } button)
            button.Alt ??= own.ReplaceLineEndings(" ");
        if (_field.HasLabelBeside) _label?.Draw(canvas, x + labelX, y + _text.Y);
        canvas.Leave(paragraph);
    }

    // From right to left, the label and the box change sides.
    private double LabelX(bool mirrored) => mirrored && _label is not null ? Width - _text.X - _label.Width : _text.X;

    internal override void Walk(LayoutWalk walk, double x, double y)
    {
        walk.Add(this, x, y, Width, Height);
        walk.Overflow(this, x, y, Width, _box.X + _box.Width);
        if (_label is null) return;
        walk.Enter();
        walk.Visit(_label, x + LabelX(walk.Direction == TextDirection.RightToLeft), y + _text.Y, _label.Width);
        walk.Leave();
    }
}
