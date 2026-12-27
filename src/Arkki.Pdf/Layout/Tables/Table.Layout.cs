namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        // The caption stands above the first part of the table, and takes its room from the rows.
        Fragment? caption = null;
        double above = 0;
        if (Caption is not null && _identity is null)
        {
            LayoutResult laid = Caption.Layout(width, height);
            if (laid.Status != LayoutStatus.Full) return LayoutResult.None(this);
            (caption, above) = (laid.Fragment, laid.Fragment!.Height + CaptionGap);
            height -= above;
        }
        double[] widths = ColumnWidths(width);
        var rows = new List<RowLayout>();
        double y = 0;
        int group = 0;

        if (Header is not null)
        {
            RowLayout? header = FixedRow(Header, EffectiveHeaderStyle, widths, height, group++, decimals: false);
            if (header is null) return LayoutResult.None(this);
            (header.IsHeader, header.IsRepeat) = (true, _identity is not null);
            rows.Add(header);
            y = header.Height;
        }

        // The rows of this part are not known yet: the opening and the footer are measured with a stand-in
        // and built again at the end with the real numbers.
        int before = _start + (_headStarted ? 1 : 0);
        var probe = new TablePart(before, before, false);
        int openingAt = -1;
        if (Opening?.Invoke(probe) is { } openingCells)
        {
            RowLayout? opening = FixedRow(openingCells, EffectiveStyle(OpeningStyle), widths, height - y, group++);
            if (opening is null) return LayoutResult.None(this);
            opening.Y = y;
            opening.IsRepeat = _identity is not null;
            openingAt = rows.Count;
            rows.Add(opening);
            y += opening.Height;
        }
        // A group that goes on from the page before is named again at the top of this part.
        if (ContinuedGroup(_start) is { } continuing)
        {
            RowLayout? named = FitRow(continuing.Continued, EffectiveStyle(continuing.Style), widths, height - y, double.PositiveInfinity, group++,
                continuing.Style?.VerticalAlign ?? VerticalAlign);
            if (named is null) return LayoutResult.None(this);
            (named.Y, named.IsRepeat) = (y, true);
            rows.Add(named);
            y += named.Height;
        }
        int fixedRows = rows.Count;
        double top = y;

        // The footer of the last part may differ in height from the others: none after a total carried forward, say.
        double footMore = 0, footLast = 0;
        if (Footer is not null &&
            (!FooterHeight(probe, widths, height, out footMore) || !FooterHeight(new TablePart(before, _rows.Count, true), widths, height, out footLast)))
            return LayoutResult.None(this);

        double bodyPage = page - top - footMore;    // what an empty page leaves for rows
        double room = height - footMore;            // where the rows end while more parts follow
        bool asLast = false, mustBreak = false, mustSplit = false;
        (int Rows, double Y, int Index) mark = default, lastBand = default;
        int index = _start;
        while (index < _rows.Count)
        {
            int end = BandEnd(index);
            double bandHeight;
            if (end == index + 1 && !HasSpans(index))
            {
                RowLayout? row = FitRow(CellsOf(index), StyleOf(index), widths, room - y, bodyPage, group, AlignOf(index));
                if (row is not null)
                {
                    row.Stripe = StripeOf(index);
                    lastBand = (rows.Count, y, index);
                    row.Y = y;
                    row.BandStart = index;
                    (row.Row, row.Shared) = (index, HasHead(index));
                    rows.Add(row);
                    bandHeight = row.Height;
                }
                else bandHeight = -1;
            }
            else if (LayBand(index, end, widths, room - y, bodyPage, group, split: false) is { } band)
            {
                lastBand = (rows.Count, y, index);
                foreach (RowLayout row in band.Rows) { row.Y += y; rows.Add(row); }
                bandHeight = band.Height;
            }
            else bandHeight = -1;

            if (bandHeight < 0)
            {
                // With a lower footer on the last part, what is left may still fit when this part is the last.
                if (asLast || footLast >= footMore) break;
                asLast = true;
                mark = (rows.Count, y, index);
                room = height - footLast;
                continue;
            }
            y += bandHeight;
            index = end;
            group++;
        }

        if (index < _rows.Count && asLast)
        {
            // It did not: back to where the rows ended with the other footer.
            rows.RemoveRange(mark.Rows, rows.Count - mark.Rows);
            (y, index) = (mark.Y, mark.Index);
            room = height - footMore;
        }
        else if (index == _rows.Count && !asLast && rows.Count > fixedRows && y > height - footLast + 0.001)
        {
            // Every row fits, but not with the taller footer of the last part: the last rows move on to it,
            // or split when they are all there is.
            rows.RemoveRange(lastBand.Rows, rows.Count - lastBand.Rows);
            (y, index) = (lastBand.Y, lastBand.Index);
            mustBreak = rows.Count > fixedRows;
            mustSplit = !mustBreak;
            if (mustSplit) room = height - footLast;
        }

        Cell[]? head = null;
        bool headStarted = false, keptBack = false;
        int keepGivenUp = -1;
        BreakNote? splitCell = null;
        double roomAtBreak = room - y;
        if (index < _rows.Count)
        {
            int end = BandEnd(index);
            double rest = room - y;
            // Rows that fit on an empty page move to the next one whole. Rows taller than that never will:
            // they split here, between the lines of their cells.
            bool tooTall = mustSplit || (!mustBreak && !double.IsPositiveInfinity(page) &&
                (rest >= bodyPage - 0.001 || LayBand(index, end, widths, bodyPage, bodyPage, 0, split: false) is null));
            if (tooTall && LayBand(index, end, widths, rest, bodyPage, group, split: true) is { } band)
            {
                foreach (RowLayout row in band.Rows) { row.Y += y; rows.Add(row); }
                y += band.Height;
                group++;
                index = band.Next;
                head = band.Head;
                headStarted = band.HeadStarted;
                splitCell = band.Cell;
            }
            else
            {
                // Rows that keep with the next ones move to the next page together with them, whole bands at a time.
                int keep = index;
                for (int j = index - 1; j >= _start; j--)
                    if (j < keep && j + KeepCount(j) >= keep) keep = rows[fixedRows + (j - _start)].BandStart;
                // On an empty page that would move every row and leave the same problem for the next page:
                // the rows stay, and keeping them with the next ones is given up.
                bool emptyPage = !double.IsPositiveInfinity(page) && height >= page - 0.001;
                if (keep < index && !(keep == _start && emptyPage))
                {
                    rows.RemoveRange(fixedRows + (keep - _start), index - keep);
                    index = keep;
                    keptBack = true;
                    y = rows.Count > 0 ? rows[^1].Y + rows[^1].Height : 0;
                }
                else if (keep < index) keepGivenUp = keep;
            }
        }

        if (rows.Count == fixedRows && index < _rows.Count) return LayoutResult.None(this);

        bool last = index == _rows.Count;
        var part = new TablePart(before, index + (headStarted ? 1 : 0), last);
        if (openingAt >= 0 && Opening!(part) is { } cells &&
            FixedRow(cells, EffectiveStyle(OpeningStyle), widths, height, rows[openingAt].Group) is { } real)
        {
            (real.Y, real.IsRepeat) = (rows[openingAt].Y, _identity is not null);
            rows[openingAt] = real;
        }
        if (Footer?.Invoke(part) is { } footCells && FixedRow(footCells, EffectiveStyle(FooterStyle), widths, height, group) is { } foot)
        {
            (foot.Y, foot.IsRepeat) = (y, !last);
            rows.Add(foot);
            y += foot.Height;
        }

        object? identity = last ? _identity : _identity ?? new object();
        var fragment = new TableFragment(this, rows, width, y + above) { Source = this, Identity = identity, CaptionPart = caption, Body = y };
        if (last) return LayoutResult.Full(fragment);
        var next = new Table(this, index, head, headStarted, identity!);
        PageBreakKind kind = head is not null ? PageBreakKind.KeepGivenUp : keptBack ? PageBreakKind.KeptWithNext : PageBreakKind.MovedWhole;
        var note = new BreakNote(kind, this, index, _rows.Count, Math.Max(0, roomAtBreak)) { Width = width, Page = bodyPage, Inner = splitCell };
        if (keepGivenUp >= 0) note = new BreakNote(PageBreakKind.KeepGivenUp, this, keepGivenUp, _rows.Count, note.RoomLeft) { WithNext = true, Inner = note };
        return new LayoutResult(LayoutStatus.Partial, fragment, next) { Note = note };
    }

    /// <summary>
    /// The columns' widths for a table <paramref name="width"/> wide. Automatic columns are measured once over every
    /// row and the header, so the widths stay the same on every page the table takes.
    /// </summary>
    private double[] ColumnWidths(double width)
    {
        if (!Columns.Any(c => c.Width.IsAuto)) return Len.Resolve(Columns.Select(c => c.Width).ToList(), width);
        AutoWidths cache = _auto;
        if (cache.Width == width && cache.Rows == _rows.Count && cache.Padding == CellPaddingX && ReferenceEquals(cache.Header, Header)
            && cache.Widths is { } known) return known;
        double[] natural = NaturalColumns(c => c.Width.IsAuto);
        double[] widths = Len.Resolve(Columns.Select(c => c.Width).ToList(), width, i => natural[i]);
        (cache.Width, cache.Rows, cache.Padding, cache.Header, cache.Widths) = (width, _rows.Count, CellPaddingX, Header, widths);
        return widths;
    }

    /// <summary>
    /// The table as wide as its content wants, for an automatic column or cell it sits in: fixed columns at their width,
    /// the others at their widest cell, held between their limits.
    /// </summary>
    internal override double NaturalWidth
    {
        get
        {
            double[] natural = NaturalColumns(_ => true);
            double sum = 0;
            for (int i = 0; i < Columns.Count; i++)
            {
                Len w = Columns[i].Width;
                sum += w.IsStar || w.IsAuto ? Math.Clamp(natural[i], w.Min, Math.Max(w.Min, w.Max)) : w.Value;
            }
            return sum;
        }
    }

    /// <summary>The widest content of each column <paramref name="which"/> picks, padding included; zero for the others.</summary>
    private double[] NaturalColumns(Func<TableColumn, bool> which)
    {
        var natural = new double[Columns.Count];
        void Measure(Cell cell)
        {
            if (cell.Columns != 1 || !which(Columns[cell.Column])) return;
            natural[cell.Column] = Math.Max(natural[cell.Column], cell.Content.NaturalWidth + 2 * CellPaddingX);
        }
        void MeasureRow(Element[]? cells)
        {
            if (cells is null) return;
            Cell[] placed = Place(cells, null, exact: false);
            Decimals(placed, register: false);
            foreach (Cell cell in placed) Measure(cell);
        }
        MeasureRow(Header);
        foreach (BodyRow row in _rows)
        {
            foreach (Cell cell in row.Cells) Measure(cell);
            if (row.IsGroupHeader && !ReferenceEquals(row.Group!.Continued, row.Cells)) foreach (Cell cell in row.Group.Continued) Measure(cell);
        }
        // A total carried forward is often wider than the amounts it adds up: the rows between pages count too, as the
        // functions give them for a part in the middle of the table and for its last part.
        MeasureRow(Footer?.Invoke(new TablePart(0, _rows.Count, false)));
        MeasureRow(Footer?.Invoke(new TablePart(0, _rows.Count, true)));
        MeasureRow(Opening?.Invoke(new TablePart(_rows.Count, _rows.Count, false)));
        return natural;
    }

    /// <summary>The automatic column widths last worked out, shared by the parts of a table on later pages.</summary>
    private sealed class AutoWidths
    {
        public double Width = double.NaN, Padding = double.NaN;
        public int Rows = -1;
        public Element[]? Header;
        public double[]? Widths;
    }

    /// <summary>The stripe colour of body row <paramref name="row"/>; null when the table has no stripes or the row is not counted.</summary>
    private Color? StripeOf(int row)
    {
        if (Stripes is not { } stripes) return null;
        int[]? of = _stripeIndex.Of;
        if (of is null || of.Length != _rows.Count)
        {
            of = new int[_rows.Count];
            int n = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].IsGroupHeader) n = 0;
                of[i] = _rows[i].IsGroupHeader || _rows[i].IsGroupFooter ? -1 : n++;
            }
            _stripeIndex.Of = of;
        }
        return of[row] < 0 ? null : of[row] % 2 == 0 ? stripes.First : stripes.Second;
    }

    private bool HasHead(int row) => row == _start && _head is not null;

    private Cell[] CellsOf(int row) => HasHead(row) ? _head! : _rows[row].Cells;

    private RowStyle StyleOf(int row) => EffectiveStyle(_rows[row].Style);

    private bool HasSpans(int row) => _rows[row].Spans || HasHead(row);

    // What continues from the page before hangs from the top of its row, where the text goes on.
    private VAlign AlignOf(int row) => HasHead(row) ? VAlign.Top : _rows[row].Style?.VerticalAlign ?? VerticalAlign;

    /// <summary>The row after the last one that cells spanning rows join to <paramref name="first"/>: such rows stay on one page.</summary>
    private int BandEnd(int first)
    {
        int end = first + 1;
        for (int row = first; row < end; row++)
        {
            if (!HasSpans(row)) continue;
            foreach (Cell cell in CellsOf(row)) end = Math.Max(end, Math.Min(row + cell.Rows, _rows.Count));
        }
        return end;
    }

    private bool FooterHeight(TablePart part, double[] widths, double height, out double footer)
    {
        footer = 0;
        if (Footer!(part) is not { } cells) return true;
        if (FixedRow(cells, EffectiveStyle(FooterStyle), widths, height, 0) is not { } row) return false;
        footer = row.Height;
        return true;
    }

    /// <summary>A header, opening or footer row: laid out whole, with no cells spanning rows.</summary>
    private RowLayout? FixedRow(Element[] cells, RowStyle style, double[] widths, double available, int group, bool decimals = true)
    {
        Cell[] placed = Place(cells, null, exact: false);
        if (decimals) Decimals(placed, register: false);
        return FitRow(placed, style, widths, available, double.PositiveInfinity, group, style.VerticalAlign ?? VerticalAlign);
    }

    /// <summary>Lays out one row that no cell joins to another; null when it does not fit whole.</summary>
    private RowLayout? FitRow(Cell[] cells, RowStyle style, double[] widths, double available, double bodyPage, int group, VAlign align)
    {
        double top = style.PaddingTop ?? CellPaddingY, bottom = style.PaddingBottom ?? CellPaddingY;
        var placed = new PlacedCell[cells.Length];
        double rowHeight = 0, x = 0;
        int column = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            for (; column < cells[i].Column; column++) x += widths[column];
            double cellWidth = 0;
            for (int end = column + cells[i].Columns; column < end; column++) cellWidth += widths[column];
            LayoutResult r = cells[i].Content.Layout(cellWidth - 2 * CellPaddingX, available - top - bottom, bodyPage - top - bottom);
            if (r.Status != LayoutStatus.Full) return null;
            placed[i] = new PlacedCell(r.Fragment, x, cellWidth, top, 0, cells[i].Fill);
            x += cellWidth;
            rowHeight = Math.Max(rowHeight, r.Fragment!.Height);
        }
        double height = Math.Max(rowHeight + top + bottom, style.MinHeight);
        if (height > available + 0.001) return null;
        for (int i = 0; i < placed.Length; i++) placed[i] = Settle(placed[i], height, top, bottom, align);
        return new RowLayout(style, height, placed, group) { Source = cells };
    }

    /// <summary>Gives a laid-out cell its box height, and its place in the box when it is shorter.</summary>
    private static PlacedCell Settle(PlacedCell cell, double height, double top, double bottom, VAlign align) =>
        align == VAlign.Top || cell.Fragment is null
            ? cell with { Height = height }
            : cell with { Height = height, Dy = top + align.Offset(height - top - bottom - cell.Fragment.Height) };

    /// <summary>A laid-out row: where it is in its table part, and the cells that start in it.</summary>
    private sealed class RowLayout(RowStyle style, double height, PlacedCell[] cells, int group)
    {
        public RowStyle Style { get; } = style;
        public double Y { get; set; }
        public double Height { get; } = height;
        public PlacedCell[] Cells { get; } = cells;
        /// <summary>Rows joined by cells spanning rows share a number, and are drawn in layers together.</summary>
        public int Group { get; } = group;
        /// <summary>The index of the first body row of this row's band.</summary>
        public int BandStart { get; set; }
        /// <summary>The cells as they were laid out, in the order of <see cref="Cells"/>.</summary>
        public required Cell[] Source { get; init; }
        /// <summary>The index of a body row; null for a row that the table adds: its header, footer and what it repeats.</summary>
        public int? Row { get; set; }
        /// <summary>True when a part of the row, or of a cell that began in it, may be on another page.</summary>
        public bool Shared { get; set; }
        /// <summary>True for a row that belongs to the page and not to the table: a header said again, a total carried over.</summary>
        public bool IsRepeat { get; set; }
        /// <summary>True for the table's header row.</summary>
        public bool IsHeader { get; set; }
        /// <summary>The row's stripe (<see cref="Table.Stripes"/>), drawn under its own background; null for none.</summary>
        public Color? Stripe { get; set; }
    }

    /// <summary>
    /// A cell in its row: <paramref name="X"/> from the table's left edge, the content <paramref name="Dy"/>
    /// below the row's top, and a box <paramref name="Height"/> tall, which reaches over the rows the cell
    /// spans. <paramref name="Fragment"/> is null when nothing of the cell is on this page.
    /// </summary>
    private readonly record struct PlacedCell(Fragment? Fragment, double X, double Width, double Dy, double Height, CellFill? Fill);
}
