namespace Arkki.Pdf.Layout;

/// <summary>Padding, background and border around a child.</summary>
public sealed class Box : Element
{
    /// <summary>Wraps <paramref name="child"/> in a box with no padding, fill or border.</summary>
    public Box(Element child) => Child = child;

    /// <summary>The boxed element.</summary>
    public Element Child { get; }

    internal override double NaturalWidth => Child.NaturalWidth + Left + Right;
    /// <summary>Space left of the child, in points.</summary>
    public double Left { get; init; }
    /// <summary>Space above the child, in points.</summary>
    public double Top { get; init; }
    /// <summary>Space right of the child, in points.</summary>
    public double Right { get; init; }
    /// <summary>Space below the child, in points.</summary>
    public double Bottom { get; init; }
    /// <summary>Fill behind the box, padding included; null for none.</summary>
    public Color? Background { get; init; }
    /// <summary>Colour of the border around the box; null for none.</summary>
    public Color? BorderColor { get; init; }
    /// <summary>Border width in points.</summary>
    public double BorderWidth { get; init; } = 0.5;

    /// <summary>
    /// Radius of the rounded corners of the background and the border, in points; 0 (the default) gives square
    /// corners. It is at most half the box's shorter side. The child is not clipped to the corners.
    /// </summary>
    public double CornerRadius
    {
        get => _cornerRadius;
        init => _cornerRadius = double.IsFinite(value) && value >= 0 ? value
            : throw new ArgumentOutOfRangeException(nameof(CornerRadius), value, "The corner radius must be zero or a positive number of points.");
    }
    private readonly double _cornerRadius;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = Child.Layout(width - Left - Right, height - Top - Bottom, page - Top - Bottom);
        if (r.Status == LayoutStatus.None) return LayoutResult.None(this) with { Note = r.Note };
        var fragment = new BoxFragment(this, r.Fragment!, width) { Source = this };
        Element? rest = r.Remainder is null ? null : new Box(r.Remainder)
        {
            Left = Left, Top = Top, Right = Right, Bottom = Bottom,
            Background = Background, BorderColor = BorderColor, BorderWidth = BorderWidth, CornerRadius = CornerRadius,
        };
        return new LayoutResult(r.Status, fragment, rest) { Note = r.Note };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) =>
        [(Child, width - Left - Right, page - Top - Bottom)];

    private sealed class BoxFragment : Fragment
    {
        private readonly Box _box;
        private readonly Fragment _child;

        public BoxFragment(Box box, Fragment child, double width)
        {
            _box = box; _child = child; Width = width;
            Height = child.Height + box.Top + box.Bottom;
        }

        internal override bool IsBlank => _box.Background is null && _box.BorderColor is null && _child.IsBlank;

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            if (_box.Background is { } bg)
            {
                canvas.SetFillColor(bg);
                if (_box.CornerRadius > 0) canvas.FillRoundedRect(x, y, Width, Height, _box.CornerRadius);
                else canvas.FillRect(x, y, Width, Height);
            }
            if (_box.BorderColor is { } border)
            {
                canvas.SetStrokeColor(border);
                canvas.SetLineWidth(_box.BorderWidth);
                if (_box.CornerRadius > 0) canvas.StrokeRoundedRect(x, y, Width, Height, _box.CornerRadius);
                else canvas.StrokeRect(x, y, Width, Height);
            }
            _child.Draw(canvas, x + _box.Left, y + _box.Top);
        }

        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            walk.Add(this, x, y, Width, Height);
            walk.Enter();
            walk.Visit(_child, x + _box.Left, y + _box.Top, Width - _box.Left - _box.Right);
            walk.Leave();
        }
    }
}
