namespace Arkki.Pdf.Layout;

/// <summary>
/// Stacks children vertically. Splits between (and inside) children at page breaks. Between two children it
/// leaves the largest of <see cref="Spacing"/>, the space below the upper child and the space above the lower one
/// (<see cref="ElementExtensions.Space"/>, <see cref="TextBlock.SpaceAfter"/>, <see cref="TextBlock.SpaceBefore"/>), not their sum.
/// In a <see cref="FlowDocument"/>, children kept with the next one that cannot share even an empty page with it
/// stay where they are and the next child starts the following page.
/// </summary>
public sealed class Column : Element
{
    // A column made by a page break reads its children from the column it continues: one child of its own
    // first (the rest of the child the break fell in), then the parent's list from an index on. Copying the
    // list for every page made a long column cost its length times its pages.
    private List<Element>? _own;
    private readonly List<Element>? _shared;
    private readonly int _from;
    private readonly Element? _head;

    /// <summary>A column of the given children, top to bottom.</summary>
    public Column(params Element[] children) => _own = [.. children];
    /// <summary>A column of the given children, top to bottom.</summary>
    public Column(IEnumerable<Element> children) => _own = [.. children];

    private Column(List<Element> shared, int from, Element? head) { _shared = shared; _from = from; _head = head; }

    /// <summary>The children, top to bottom.</summary>
    public List<Element> Children => _own ??= [.. Enumerable.Range(0, Count).Select(At)];

    /// <summary>True for the column a <see cref="ListBlock"/> lays its items out in, so that a report calls it a list.</summary>
    internal bool IsList => List is not null;

    /// <summary>For the column a <see cref="ListBlock"/> lays its items out in: how it marks them.</summary>
    internal ListMarker? List { get; init; }

    // What the parts of a list split over pages have in common, for the document's structure; null for one that is whole.
    private object? _identity;

    internal int Count => _own?.Count ?? (_head is null ? 0 : 1) + _shared!.Count - _from;

    private Element At(int index) =>
        _own is not null ? _own[index]
        : _head is null ? _shared![_from + index]
        : index == 0 ? _head : _shared![_from + index - 1];

    /// <summary>What goes on the next page: <paramref name="head"/>, if any, and then this column's children from <paramref name="after"/> on; null when that is nothing.</summary>
    private Column? Rest(Element? head, int after, object? identity)
    {
        if (head is null && after >= Count) return null;
        // The child of its own is not in the shared list, so a rest that starts with it is copied.
        if (_own is null && _head is not null && after == 0)
        {
            List<Element> copy = head is null ? [] : [head];
            copy.AddRange(Children);
            return new Column(copy) { Spacing = Spacing, List = List, _identity = identity };
        }
        return _own is not null
            ? new Column(_own, after, head) { Spacing = Spacing, List = List, _identity = identity }
            : new Column(_shared!, _from + after - (_head is null ? 0 : 1), head) { Spacing = Spacing, List = List, _identity = identity };
    }
    /// <summary>Vertical space between children, in points.</summary>
    public double Spacing { get; init; }

    /// <summary>Adds a child at the bottom.</summary>
    public Column Add(Element child) { Children.Add(child); return this; }

    internal override double NaturalWidth
    {
        get
        {
            double widest = 0;
            for (int i = 0; i < Count; i++) widest = Math.Max(widest, At(i).NaturalWidth);
            return widest;
        }
    }

    // The first child's space above and the last child's space below pass to the column, so they meet
    // the column's own neighbours instead of adding to them.
    internal override double SpaceAbove => Count > 0 ? At(0).SpaceAbove : 0;
    internal override double SpaceBelow => Count > 0 ? At(Count - 1).SpaceBelow : 0;

    private readonly record struct Placed(Fragment Fragment, double Y, int Index);

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        // At the top of an empty page there is no better page to wait for.
        bool emptyPage = !double.IsPositiveInfinity(page) && height >= page - 0.001;
        var placed = new List<Placed>();
        double y = 0;
        int count = Count;
        for (int i = 0; i < count; i++)
        {
            Element child = At(i);
            double gap = placed.Count > 0 ? Gap(At(placed[^1].Index), child) : 0;
            LayoutResult r = child.Layout(width, height - y - gap, page);
            if (r.Status == LayoutStatus.Full)
            {
                if (r.Fragment is not null) { placed.Add(new(r.Fragment, y + gap, i)); y += gap + r.Fragment.Height; }
                continue;
            }

            // Child i ends this page. What of it is left, and the children after it, go on the next one.
            double roomLeft = Math.Max(0, height - y - gap);
            Element? head = r.Remainder;
            int after = i + 1;
            bool started = r.Status == LayoutStatus.Partial && r.Fragment is { IsBlank: false };
            Element? keptHead = null;
            int keptAfter = 0;
            bool pulled = false;
            int givenUp = -1;
            BreakNote? keptNote = null;
            if (!started)
            {
                List<Placed> left = emptyPage ? [.. placed] : placed;
                pulled = PullKept(left, width, page, out keptHead, out keptAfter, out keptNote);
                // On an empty page, pulling everything along would leave the page empty and change nothing on
                // the next one: the kept children stay and only keeping them with the next one is given up.
                if (pulled && emptyPage && left.TrueForAll(p => p.Fragment.IsBlank)) (pulled, givenUp) = (false, keptAfter);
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

            if (placed.Count == 0) return LayoutResult.None(this) with { Note = r.Status == LayoutStatus.None ? r.Note : null };
            object? identity = IsList ? _identity ?? new object() : null;
            // After a page break as the last child nothing of this column is left for the next page.
            Column? rest = Rest(head, after, identity);
            BreakNote? note = null;
            if (rest is not null)
            {
                int at = pulled ? (head is not null ? after - 1 : after) : i;
                PageBreakKind kind = pulled ? PageBreakKind.KeptWithNext : child.Unspaced is PageBreak ? PageBreakKind.ForcedBreak
                    : started ? PageBreakKind.Split : PageBreakKind.MovedWhole;
                note = new BreakNote(kind, this, at, count, roomLeft) { Element = At(at), Width = width, Page = page, Inner = pulled ? keptNote : r.Note };
                // The child above was to stay with this one, and a page has no room for both.
                if (givenUp >= 0) note = new BreakNote(PageBreakKind.KeepGivenUp, this, givenUp, count, roomLeft) { Element = At(givenUp), WithNext = true, Inner = note };
            }
            return new LayoutResult(LayoutStatus.Partial, new StackFragment(placed, width, y) { Source = this, List = List, Identity = identity }, rest) { Note = note };
        }
        return LayoutResult.Full(new StackFragment(placed, width, y) { Source = this, List = List, Identity = _identity });
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page)
    {
        for (int i = 0; i < Count; i++) yield return (At(i), width, page);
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
    /// <param name="note">Why a kept child split where it did; null when none split.</param>
    /// <returns>False when no kept child ends the page.</returns>
    private bool PullKept(List<Placed> placed, double width, double page, out Element? head, out int after, out BreakNote? note)
    {
        head = null;
        note = null;
        after = 0;
        int first = -1;
        for (int k = placed.Count - 1; k >= 0; k--)
        {
            if (At(placed[k].Index).Unspaced is KeepWithNext) first = k;
            else if (!placed[k].Fragment.IsBlank) break;
        }
        if (first < 0) return false;

        for (int k = placed.Count - 1; k >= first; k--)
        {
            Element keep = At(placed[k].Index);
            if (keep.Unspaced is not KeepWithNext) continue;
            // A hair less than it took leaves out its last line, or the last part of whatever it holds.
            LayoutResult s = keep.Layout(width, placed[k].Fragment.Height - 0.01, page);
            if (s.Status == LayoutStatus.Partial && s.Fragment is { IsBlank: false } && s.Remainder is not null)
            {
                head = s.Remainder;
                note = s.Note;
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

        /// <summary>For a list: how it marks its items, and what this part has in common with the parts on other pages.</summary>
        public ListMarker? List { get; init; }
        public object? Identity { get; init; }

        internal override bool IsBlank => _items.TrueForAll(p => p.Fragment.IsBlank);

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            StructureElement? list = List is null ? null : canvas.Enter("L", Identity, groups: true);
            if (list is not null) list.Attributes = "/O /List /ListNumbering /" + ListBlock.Numbering(List!.Value);
            foreach (Placed p in _items) p.Fragment.Draw(canvas, x, y + p.Y);
            canvas.Leave(list);
        }

        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            walk.Add(this, x, y, Width, Height);
            walk.Enter();
            foreach (Placed p in _items) walk.Visit(p.Fragment, x, y + p.Y, Width);
            walk.Leave();
        }
    }
}
