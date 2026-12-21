namespace Arkki.Pdf.Layout;

/// <summary>
/// Keeps its child on the same page as the start of the next element with content in a
/// <see cref="Column"/>, so a heading never ends a page alone. White space between them, such as a
/// <see cref="Spacer"/>, moves along. When the child can split, at least its last line stays with
/// the next element and the rest may remain on the page before. Elsewhere it lays out as its child.
/// </summary>
public sealed class KeepWithNext(Element child) : Element
{
    /// <summary>The element kept with the one after it.</summary>
    public Element Child { get; } = child;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = Child.Layout(width, height, page);
        // What continues on the next page still keeps with the next element.
        if (r.Status == LayoutStatus.None) return LayoutResult.None(this) with { Note = r.Note };
        return r.Remainder is null ? r : r with { Remainder = new KeepWithNext(r.Remainder) };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(Child, width, page)];

    internal override double NaturalWidth => Child.NaturalWidth;

    internal override double SpaceAbove => Child.SpaceAbove;
    internal override double SpaceBelow => Child.SpaceBelow;
}
