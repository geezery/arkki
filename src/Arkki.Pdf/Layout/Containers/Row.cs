namespace Arkki.Pdf.Layout;

/// <summary>
/// Lays children side by side. A row does not split across pages: when it does not fit it moves to the next
/// page whole. Only a row taller than an empty page breaks, in a <see cref="FlowDocument"/>, and then each
/// cell continues on the next page.
/// </summary>
public sealed class Row : Element
{
    private readonly List<(Len Width, Element Child)> _cells = [];
    private readonly VAlign _verticalAlign;

    /// <summary>Horizontal space between cells, in points.</summary>
    public double Spacing { get; init; }

    /// <summary>Where a cell shorter than the row sits in it: at the top (the default), in the middle or at the bottom.</summary>
    public VAlign VerticalAlign { get => _verticalAlign; init => _verticalAlign = value.Checked(nameof(VerticalAlign)); }
    internal override double NaturalWidth
    {
        get
        {
            double sum = Spacing * Math.Max(0, _cells.Count - 1);
            foreach (var (len, child) in _cells)
                sum += len.IsAuto || len.IsStar ? Math.Clamp(child.NaturalWidth, len.Min, Math.Max(len.Min, len.Max)) : len.Value;
            return sum;
        }
    }

    /// <summary>The cells and their widths, left to right.</summary>
    internal IReadOnlyList<(Len Width, Element Child)> Cells => _cells;

    /// <summary>Adds a cell of the given width: points, millimetres, the width of its content (<see cref="Len.Auto"/>) or a share of what is left (<see cref="Len.Star"/>).</summary>
    public Row Add(Len width, Element child) { _cells.Add((width, child)); return this; }

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        double[] widths = Widths(width);
        var placed = new List<(Fragment, double, double)>(_cells.Count);
        double x = 0, rowHeight = 0;
        for (int i = 0; i < _cells.Count; i++)
        {
            LayoutResult r = _cells[i].Child.Layout(widths[i], height, page);
            if (r.Status != LayoutStatus.Full) return Break(widths, width, height, page);
            placed.Add((r.Fragment!, x, widths[i]));
            rowHeight = Math.Max(rowHeight, r.Fragment!.Height);
            x += widths[i] + Spacing;
        }
        return LayoutResult.Full(new RowFragment(placed, width, rowHeight, VerticalAlign) { Source = this });
    }

    private double[] Widths(double width) =>
        Len.Resolve(_cells.Select(c => c.Width).ToList(), width - Spacing * Math.Max(0, _cells.Count - 1), i => _cells[i].Child.NaturalWidth);

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page)
    {
        double[] widths = Widths(width);
        return _cells.Select((c, i) => (c.Child, widths[i], page));
    }

    /// <summary>The row does not fit: it waits for the next page, unless it is taller than a page and has to break here.</summary>
    private LayoutResult Break(double[] widths, double width, double height, double page)
    {
        if (double.IsPositiveInfinity(page)) return LayoutResult.None(this);
        if (height < page - 0.001)
        {
            bool fits = true;
            for (int i = 0; i < _cells.Count && fits; i++) fits = _cells[i].Child.Layout(widths[i], page, page).Status == LayoutStatus.Full;
            if (fits) return LayoutResult.None(this);
        }

        var placed = new List<(Fragment, double, double)>(_cells.Count);
        var rest = new Row { Spacing = Spacing, VerticalAlign = VerticalAlign };
        double x = 0, rowHeight = 0;
        bool started = false;
        BreakNote? cell = null;
        for (int i = 0; i < _cells.Count; i++)
        {
            LayoutResult r = _cells[i].Child.Layout(widths[i], height, page);
            if (r.Status == LayoutStatus.Full || r.Started)
            {
                placed.Add((r.Fragment!, x, widths[i]));
                rowHeight = Math.Max(rowHeight, r.Fragment!.Height);
                started |= !r.Fragment.IsBlank;
            }
            // The first cell that split tells how, or else the first one that waits.
            if (r.Status != LayoutStatus.Full && (cell is null || (r.Started && cell.Kind != PageBreakKind.Split)))
                cell = new BreakNote(r.Started ? PageBreakKind.Split : PageBreakKind.MovedWhole, this, i, _cells.Count, height)
                    { Element = _cells[i].Child, Width = widths[i], Page = page, Inner = r.Note };
            // A cell that is done leaves an empty one behind, so the others keep their places. One that started and has
            // nothing left is done too: a page break, which would otherwise break every page after this one as well.
            rest.Add(_cells[i].Width, r.Status == LayoutStatus.Full ? new Spacer(0) : r.Remainder ?? (r.Started ? new Spacer(0) : _cells[i].Child));
            x += widths[i] + Spacing;
        }
        // The parts of a broken row hang from its top, each where its text continues.
        return started
            ? new LayoutResult(LayoutStatus.Partial, new RowFragment(placed, width, rowHeight, VAlign.Top) { Source = this }, rest)
                { Note = new BreakNote(PageBreakKind.KeepGivenUp, this, 0, 1, height) { Element = this, Width = width, Page = page, Inner = cell } }
            : LayoutResult.None(this);
    }

    private sealed class RowFragment : Fragment
    {
        private readonly List<(Fragment Fragment, double X, double Width)> _items;
        private readonly VAlign _align;

        public RowFragment(List<(Fragment, double, double)> items, double width, double height, VAlign align)
        {
            _items = items; Width = width; Height = height; _align = align;
        }

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            foreach (var (fragment, dx, width) in _items) fragment.Draw(canvas, x + (canvas.Direction == TextDirection.RightToLeft ? Width - dx - width : dx), y + _align.Offset(Height - fragment.Height));
        }

        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            walk.Add(this, x, y, Width, Height);
            // Fixed and smallest widths that add up to more than the row's reach past its right edge.
            if (_items.Count > 0) walk.Overflow(this, x, y, Width, _items[^1].X + _items[^1].Width);
            walk.Enter();
            foreach (var (fragment, dx, width) in _items) walk.Visit(fragment, x + (walk.Direction == TextDirection.RightToLeft ? Width - dx - width : dx), y + _align.Offset(Height - fragment.Height), width);
            walk.Leave();
        }
    }
}
