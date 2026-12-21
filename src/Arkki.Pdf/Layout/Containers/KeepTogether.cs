namespace Arkki.Pdf.Layout;

/// <summary>
/// Keeps its child on one page: it either fits completely or moves to the next page. A child taller than an
/// empty page cannot be kept whole, so in a <see cref="FlowDocument"/> it breaks where it can instead.
/// </summary>
public sealed class KeepTogether(Element child) : Element
{
    /// <summary>The element kept on one page.</summary>
    internal Element Child => child;

    internal override double NaturalWidth => child.NaturalWidth;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = child.Layout(width, height, page);
        if (r.Status == LayoutStatus.Full) return r;
        if (double.IsPositiveInfinity(page)) return LayoutResult.None(this);
        // With less room than an empty page has, the child waits for the next page when it fits there whole.
        if (height < page - 0.001 && child.Layout(width, page, page).Status == LayoutStatus.Full)
            return LayoutResult.None(this);
        // It is taller than a page: the last resort is to let it break. What is left flows on freely.
        if (!r.Started) return LayoutResult.None(this) with { Note = r.Status == LayoutStatus.None ? r.Note : null };
        return r with { Note = new BreakNote(PageBreakKind.KeepGivenUp, this, 0, 1, height) { Element = this, Width = width, Page = page, Inner = r.Note } };
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(child, width, page)];

    internal override double SpaceAbove => child.SpaceAbove;
    internal override double SpaceBelow => child.SpaceBelow;
}
