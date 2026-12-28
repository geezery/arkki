namespace Arkki.Pdf.Layout;

/// <summary>
/// An element, with everything in it, that is set from right to left (or from left to right inside one that is not). From
/// right to left everything takes the side it has in an Arabic or Hebrew document: the first column of a table and the
/// first item of a row stand at the right, list markers stand right of their text, and
/// <see cref="HAlign.Left"/> and <see cref="Box.Left"/> mean the side where a line starts, which is the right one. Paragraphs
/// run from right to left unless they say otherwise (<see cref="TextBlock.Direction"/>). Sizes, page breaks and pictures
/// stay as they are. Create one with <see cref="ElementExtensions.Direction"/>, or set a whole document with
/// <see cref="FlowDocument.Direction"/>.
/// </summary>
public sealed class Directed : Element
{
    /// <summary>Sets <paramref name="child"/> in the direction, which cannot be <see cref="TextDirection.Auto"/>.</summary>
    public Directed(Element child, TextDirection direction)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (direction is not (TextDirection.LeftToRight or TextDirection.RightToLeft))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Give the direction: LeftToRight or RightToLeft.");
        Child = child;
        Direction = direction;
    }

    /// <summary>The element that is set in the direction.</summary>
    public Element Child { get; }
    /// <summary>The direction.</summary>
    public TextDirection Direction { get; }

    internal override double SpaceAbove => Child.SpaceAbove;
    internal override double SpaceBelow => Child.SpaceBelow;
    internal override Element Unspaced => Child.Unspaced;
    internal override double NaturalWidth => Child.NaturalWidth;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = Child.Layout(width, height, page);
        if (r.Status == LayoutStatus.None) return LayoutResult.None(this) with { Note = r.Note };
        return r with
        {
            Fragment = r.Fragment is null ? null : new DirectedFragment(r.Fragment, Direction),
            Remainder = r.Remainder is null ? null : new Directed(r.Remainder, Direction),
        };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(Child, width, page)];

    private sealed class DirectedFragment : Fragment
    {
        private readonly Fragment _child;
        private readonly TextDirection _direction;

        public DirectedFragment(Fragment child, TextDirection direction)
        {
            _child = child; _direction = direction;
            Width = child.Width;
            Height = child.Height;
        }

        internal override bool IsBlank => _child.IsBlank;

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            TextDirection outer = canvas.Direction;
            canvas.Direction = _direction;
            try { _child.Draw(canvas, x, y); }
            finally { canvas.Direction = outer; }
        }

        // The wrapper is no element of its own to a reader of the report, as the space around an element is not.
        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            TextDirection outer = walk.Direction;
            walk.Direction = _direction;
            _child.Walk(walk, x, y);
            walk.Direction = outer;
        }
    }
}
