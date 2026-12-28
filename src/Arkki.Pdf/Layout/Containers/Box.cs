namespace Arkki.Pdf.Layout;

/// <summary>Padding, background and border around a child, and a height the box has at least.</summary>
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
    /// <summary>Border width in points; 0.5 by default.</summary>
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

    /// <summary>
    /// The least height of the box in points, padding included; 0 (the default) for as tall as its content. Taller
    /// content makes the box taller: nothing is clipped or refused. A box whose least height does not fit in the room
    /// left moves to the next page whole; one taller than an empty page, in a <see cref="FlowDocument"/>, fills the
    /// page. When the content itself splits over pages, each part is as tall as its content.
    /// </summary>
    public double MinHeight
    {
        get => _minHeight;
        init => _minHeight = double.IsFinite(value) && value >= 0 ? value
            : throw new ArgumentOutOfRangeException(nameof(MinHeight), value, "The least height must be zero or a positive number of points.");
    }
    private readonly double _minHeight;

    /// <summary>Where the child sits in a box that <see cref="MinHeight"/> makes taller than it: at the top (the default), in the middle or at the bottom.</summary>
    public VAlign VerticalAlign { get => _verticalAlign; init => _verticalAlign = value.Checked(nameof(VerticalAlign)); }
    private readonly VAlign _verticalAlign;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        // At the top of an empty page there is no better page to wait for: the box takes what there is.
        bool emptyPage = !double.IsPositiveInfinity(page) && height >= page - 0.001;
        if (MinHeight > height + 0.001 && !emptyPage) return LayoutResult.None(this);
        LayoutResult r = Child.Layout(width - Left - Right, height - Top - Bottom, page - Top - Bottom);
        if (r.Status == LayoutStatus.None) return LayoutResult.None(this) with { Note = r.Note };
        double least = r.Status == LayoutStatus.Full ? Math.Min(MinHeight, height) : 0;
        var fragment = new BoxFragment(this, r.Fragment!, width, least) { Source = this };
        Element? rest = r.Remainder is null ? null : new Box(r.Remainder)
        {
            Left = Left, Top = Top, Right = Right, Bottom = Bottom,
            Background = Background, BorderColor = BorderColor, BorderWidth = BorderWidth, CornerRadius = CornerRadius, VerticalAlign = VerticalAlign,
        };
        return new LayoutResult(r.Status, fragment, rest) { Note = r.Note };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) =>
        [(Child, width - Left - Right, page - Top - Bottom)];

    private sealed class BoxFragment : Fragment
    {
        private readonly Box _box;
        private readonly Fragment _child;
        private readonly double _childTop;

        public BoxFragment(Box box, Fragment child, double width, double least)
        {
            _box = box; _child = child; Width = width;
            double content = child.Height + box.Top + box.Bottom;
            Height = Math.Max(content, least);
            _childTop = box.Top + box.VerticalAlign.Offset(Height - content);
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
            _child.Draw(canvas, x + (canvas.Direction == TextDirection.RightToLeft ? _box.Right : _box.Left), y + _childTop);
        }

        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            walk.Add(this, x, y, Width, Height);
            walk.Enter();
            walk.Visit(_child, x + (walk.Direction == TextDirection.RightToLeft ? _box.Right : _box.Left), y + _childTop, Width - _box.Left - _box.Right);
            walk.Leave();
        }
    }
}
