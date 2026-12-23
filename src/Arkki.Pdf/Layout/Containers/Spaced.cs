namespace Arkki.Pdf.Layout;

/// <summary>
/// Space above and below any element when a <see cref="Column"/> stacks it with others. The space behaves as
/// <see cref="TextBlock.SpaceBefore"/> and <see cref="TextBlock.SpaceAfter"/> do: two neighbours' spaces do not add
/// up, the larger one is used, and none is left at the top or the bottom of a column or a page. It takes the place of
/// the space the element itself asks for. Elsewhere, in a table cell say, it lays out as its child.
/// Create one with <see cref="ElementExtensions.Space"/>.
/// </summary>
public sealed class Spaced : Element
{
    /// <summary>Wraps <paramref name="child"/> with <paramref name="before"/> points of space above it and <paramref name="after"/> below.</summary>
    public Spaced(Element child, double before, double after = 0)
    {
        ArgumentNullException.ThrowIfNull(child);
        Child = child;
        Before = Check(before, nameof(before));
        After = Check(after, nameof(after));
    }

    /// <summary>The element with the space around it.</summary>
    public Element Child { get; }
    /// <summary>Space above the element, in points.</summary>
    public double Before { get; }
    /// <summary>Space below the element, in points.</summary>
    public double After { get; }

    internal override double SpaceAbove => Before;
    internal override double SpaceBelow => After;
    internal override Element Unspaced => Child.Unspaced;
    internal override double NaturalWidth => Child.NaturalWidth;

    private static double Check(double value, string name) =>
        double.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "The space must be zero or a positive number of points.");

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = Child.Layout(width, height, page);
        if (r.Status == LayoutStatus.None) return LayoutResult.None(this) with { Note = r.Note };
        // The rest starts the next page, where no space is left above it.
        return r.Remainder is null ? r : r with { Remainder = new Spaced(r.Remainder, 0, After) };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(Child, width, page)];
}
