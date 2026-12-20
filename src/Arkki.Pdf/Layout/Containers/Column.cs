namespace Arkki.Pdf.Layout;

/// <summary>
/// Stacks children vertically. Splits between (and inside) children at page breaks. Between two children it
/// leaves the largest of <see cref="Spacing"/>, the space below the upper child and the space above the lower one
/// (<see cref="TextBlock.SpaceAfter"/>, <see cref="TextBlock.SpaceBefore"/>), not their sum.
/// In a <see cref="FlowDocument"/>, children kept with the next one that cannot share even an empty page with it
/// stay where they are and the next child starts the following page.
/// </summary>
public sealed class Column : Element
{
    /// <summary>A column of the given children, top to bottom.</summary>
    public Column(params Element[] children) => Children = [.. children];
    /// <summary>A column of the given children, top to bottom.</summary>
    public Column(IEnumerable<Element> children) => Children = [.. children];

    /// <summary>The children, top to bottom.</summary>
    public List<Element> Children { get; }
    /// <summary>Vertical space between children, in points.</summary>
    public double Spacing { get; init; }

    /// <summary>Adds a child at the bottom.</summary>
    public Column Add(Element child) { Children.Add(child); return this; }

    // The first child's space above and the last child's space below pass to the column, so they meet
    // the column's own neighbours instead of adding to them.
    internal override double SpaceAbove => Children.Count > 0 ? Children[0].SpaceAbove : 0;
    internal override double SpaceBelow => Children.Count > 0 ? Children[^1].SpaceBelow : 0;

    private readonly record struct Placed(Fragment Fragment, double Y, int Index);

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        // At the top of an empty page there is no better page to wait for.
        bool emptyPage = !double.IsPositiveInfinity(page) && height >= page - 0.001;
        var placed = new List<Placed>();
        double y = 0;
        for (int i = 0; i < Children.Count; i++)
        {
            double gap = placed.Count > 0 ? Gap(Children[placed[^1].Index], Children[i]) : 0;
            LayoutResult r = Children[i].Layout(width, height - y - gap, page);
            if (r.Status == LayoutStatus.Full)
            {
                if (r.Fragment is not null) { placed.Add(new(r.Fragment, y + gap, i)); y += gap + r.Fragment.Height; }
                continue;
            }

            // Child i ends this page. What of it is left, and the children after it, go on the next one.
            Element? head = r.Remainder;
            int after = i + 1;
            bool started = r.Status == LayoutStatus.Partial && r.Fragment is { IsBlank: false };
            Element? keptHead = null;
            int keptAfter = 0;
            bool pulled = false;
            if (!started)
            {
                List<Placed> left = emptyPage ? [.. placed] : placed;
                pulled = PullKept(left, width, page, out keptHead, out keptAfter);
                // On an empty page, pulling everything along would leave the page empty and change nothing on
                // the next one: the kept children stay and only keeping them with the next one is given up.
                if (pulled && emptyPage && left.TrueForAll(p => p.Fragment.IsBlank)) pulled = false;
                else placed = left;
            }
            if (pulled)
            {
                // Nothing of child i with content fitted, so the children kept with it leave this page too;
                // white space it placed is dropped and the child starts whole on the next page.
                head = keptHead;
                after = keptAfter;
            }
            else if (r.Status == LayoutStatus.Partial && r.Fragment is not null)
            {
                placed.Add(new(r.Fragment, y + gap, i));
            }
            y = placed.Count > 0 ? placed[^1].Y + placed[^1].Fragment.Height : 0;

            if (placed.Count == 0) return LayoutResult.None(this);
            var rest = new List<Element>(Children.Count - after + 1);
            if (head is not null) rest.Add(head);
            rest.AddRange(Children.Skip(after));
            // After a page break as the last child nothing of this column is left for the next page.
            Element? remainder = rest.Count == 0 ? null : new Column(rest) { Spacing = Spacing };
            return new LayoutResult(LayoutStatus.Partial, new StackFragment(placed, width, y), remainder);
        }
        return LayoutResult.Full(new StackFragment(placed, width, y));
    }

    private double Gap(Element above, Element below) => Math.Max(Spacing, Math.Max(above.SpaceBelow, below.SpaceAbove));

    /// <summary>
    /// Takes the children kept with the next one off the bottom of <paramref name="placed"/>, with the white space
    /// between and after them. The nearest one that can split keeps its start on this page and sends at least its
    /// last line on; then the children above it stay. One that cannot split moves whole, taking the one kept with it.
    /// </summary>
    /// <param name="placed">What fitted on this page; shortened in place.</param>
    /// <param name="width">The column's width.</param>
    /// <param name="page">The height an empty page offers the column.</param>
    /// <param name="head">The rest of a kept child that split, to start the next page; null when none split.</param>
    /// <param name="after">The index of the first child that follows <paramref name="head"/> on the next page.</param>
    /// <returns>False when no kept child ends the page.</returns>
    private bool PullKept(List<Placed> placed, double width, double page, out Element? head, out int after)
    {
        head = null;
        after = 0;
        int first = -1;
        for (int k = placed.Count - 1; k >= 0; k--)
        {
            if (Children[placed[k].Index] is KeepWithNext) first = k;
            else if (!placed[k].Fragment.IsBlank) break;
        }
        if (first < 0) return false;

        for (int k = placed.Count - 1; k >= first; k--)
        {
            if (Children[placed[k].Index] is not KeepWithNext keep) continue;
            // A hair less than it took leaves out its last line, or the last part of whatever it holds.
            LayoutResult s = keep.Layout(width, placed[k].Fragment.Height - 0.01, page);
            if (s.Status == LayoutStatus.Partial && s.Fragment is { IsBlank: false } && s.Remainder is not null)
            {
                head = s.Remainder;
                after = placed[k].Index + 1;
                placed[k] = placed[k] with { Fragment = s.Fragment };
                placed.RemoveRange(k + 1, placed.Count - k - 1);
                return true;
            }
        }
        after = placed[first].Index;
        placed.RemoveRange(first, placed.Count - first);
        return true;
    }

    private sealed class StackFragment : Fragment
    {
        private readonly List<Placed> _items;

        public StackFragment(List<Placed> items, double width, double height)
        {
            _items = items; Width = width; Height = height;
        }

        internal override bool IsBlank => _items.TrueForAll(p => p.Fragment.IsBlank);

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            foreach (Placed p in _items) p.Fragment.Draw(canvas, x, y + p.Y);
        }
    }
}
