namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    /// <summary>What <see cref="LayBand"/> placed, and where the table goes on.</summary>
    private sealed class Band
    {
        /// <summary>The rows placed, with <see cref="RowLayout.Y"/> counted from the band's top.</summary>
        public List<RowLayout> Rows { get; } = [];
        public double Height { get; set; }
        /// <summary>The row the next part starts with.</summary>
        public int Next { get; set; }
        /// <summary>That row's cells when something of it, or of a cell spanning into it, is already placed; null when it starts fresh.</summary>
        public Cell[]? Head { get; set; }
        /// <summary>True when the row the next part starts with has started in this one.</summary>
        public bool HeadStarted { get; set; }
        /// <summary>For a row that split: which of its cells the break fell in, and where.</summary>
        public BreakNote? Cell { get; set; }
    }

    /// <summary>A cell spanning rows whose last row is still to come.</summary>
    private sealed class OpenSpan(Cell cell, int row, int index, int last, double width, double top, VAlign align)
    {
        public Cell Cell { get; } = cell;
        /// <summary>The row the cell starts in, and its place among that row's cells.</summary>
        public int Row { get; } = row;
        public int Index { get; } = index;
        public int Last { get; } = last;
        public double Width { get; } = width;
        /// <summary>The padding above the cell's content: its first row's.</summary>
        public double Top { get; } = top;
        public VAlign Align { get; } = align;
        public LayoutResult Result { get; set; }
    }

    /// <summary>
    /// Lays out the rows from <paramref name="first"/> up to <paramref name="end"/>, which cells spanning rows
    /// join into one band. Without <paramref name="split"/> the band is placed whole or not at all (null).
    /// With it, the band is taller than a page and breaks where the room ends: rows that fit stay whole, the
    /// row at the break splits between the lines of its cells, and so does a cell that spans across the break.
    /// Null then means nothing of the band could start.
    /// </summary>
    private Band? LayBand(int first, int end, double[] widths, double available, double bodyPage, int group, bool split)
    {
        var band = new Band();
        var tops = new double[end - first];
        var open = new List<OpenSpan>();
        double y = 0, bottomAbove = 0;
        for (int r = first; r < end; r++)
        {
            Cell[] cells = CellsOf(r);
            RowStyle style = StyleOf(r);
            VAlign align = AlignOf(r);
            double top = style.PaddingTop ?? CellPaddingY, bottom = style.PaddingBottom ?? CellPaddingY;
            double rest = available - y;
            tops[r - first] = y;

            var placed = new PlacedCell[cells.Length];
            var results = new LayoutResult[cells.Length];
            bool whole = true;
            double content = 0, x = 0;
            int column = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                for (; column < cells[i].Column; column++) x += widths[column];
                double cellWidth = 0;
                for (int e = column + cells[i].Columns; column < e; column++) cellWidth += widths[column];
                placed[i] = new PlacedCell(null, x, cellWidth, top, 0, cells[i].Fill);
                x += cellWidth;
                int lastRow = Math.Min(r + cells[i].Rows, end) - 1;
                if (lastRow > r)
                {
                    open.Add(new OpenSpan(cells[i], r, i, lastRow, cellWidth, top, align));
                    continue;
                }
                results[i] = cells[i].Content.Layout(cellWidth - 2 * CellPaddingX, rest - top - bottom, bodyPage - top - bottom);
                if (results[i].Status == LayoutStatus.Full) content = Math.Max(content, results[i].Fragment!.Height);
                else whole = false;
            }

            // A cell from a row above that ends here gets the room it spans, and stretches this row when it needs more.
            double height = Math.Max(content + top + bottom, style.MinHeight);
            foreach (OpenSpan span in open)
            {
                if (span.Last != r) continue;
                double spanTop = tops[span.Row - first];
                span.Result = span.Cell.Content.Layout(span.Width - 2 * CellPaddingX, available - spanTop - span.Top - bottom, bodyPage - span.Top - bottom);
                if (span.Result.Status == LayoutStatus.Full) height = Math.Max(height, spanTop + span.Top + span.Result.Fragment!.Height + bottom - y);
                else whole = false;
            }

            bool fits = y + height <= available + 0.001;
            if (whole && !fits && split && r == first)
            {
                // Only the row's minimum height is in the way. An empty page is the most there is: use it all.
                if (available < bodyPage - 0.001) return null;
                height = Math.Max(rest, content + top + bottom);
                fits = true;
            }
            if (whole && fits)
            {
                for (int i = 0; i < placed.Length; i++)
                    if (results[i].Fragment is { } fragment) placed[i] = Settle(placed[i] with { Fragment = fragment }, height, top, bottom, align);
                band.Rows.Add(new RowLayout(style, height, placed, group) { Y = y, BandStart = first, Stripe = StripeOf(r), Source = cells, Row = r, Shared = split || HasHead(r) });
                for (int s = open.Count - 1; s >= 0; s--)
                {
                    if (open[s].Last != r) continue;
                    Close(band, open[s], first, y + height - tops[open[s].Row - first], bottom, open[s].Align);
                    open.RemoveAt(s);
                }
                y += height;
                bottomAbove = bottom;
                continue;
            }
            if (!split) return null;
            return Break(band, first, r, cells, style, placed, results, whole, open, tops, y, available, bodyPage, bottom, bottomAbove, group);
        }
        band.Height = y;
        band.Next = end;
        return band;
    }

    /// <summary>Puts a cell spanning rows into its first row: <paramref name="extent"/> is the height of the rows it covers on this page.</summary>
    private static void Close(Band band, OpenSpan span, int first, double extent, double bottom, VAlign align)
    {
        PlacedCell[] cells = band.Rows[span.Row - first].Cells;
        PlacedCell cell = cells[span.Index];
        if (span.Result.Fragment is { } fragment && (span.Result.Status == LayoutStatus.Full || span.Result.Started))
            cell = cell with { Fragment = fragment };
        cells[span.Index] = Settle(cell, extent, span.Top, bottom, align);
    }

    /// <summary>
    /// Ends this page's part of a band at row <paramref name="r"/>, which does not fit whole. The row is
    /// shown as far as its cells get when one of them, or a cell spanning into it, places something; otherwise
    /// the part ends above it. Whatever is left becomes the first row of the next part.
    /// </summary>
    private Band? Break(Band band, int first, int r, Cell[] cells, RowStyle style, PlacedCell[] placed, LayoutResult[] results,
        bool whole, List<OpenSpan> open, double[] tops, double y, double available, double bodyPage, double bottom, double bottomAbove, int group)
    {
        double top = style.PaddingTop ?? CellPaddingY;
        // The reach of what the row shows on this page, from the row's top.
        double reach = 0;
        // A row that is whole but too tall for what is left starts the next page instead.
        bool shown = false;
        if (!whole)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (results[i].Fragment is not { } fragment || !(results[i].Status == LayoutStatus.Full || results[i].Started)) continue;
                shown |= !fragment.IsBlank;
                reach = Math.Max(reach, top + fragment.Height + bottom);
            }
            foreach (OpenSpan span in open)
            {
                double spanTop = tops[span.Row - first];
                span.Result = span.Cell.Content.Layout(span.Width - 2 * CellPaddingX, available - spanTop - span.Top - bottom, bodyPage - span.Top - bottom);
                if (!span.Result.Started) continue;
                double below = spanTop + span.Top + span.Result.Fragment!.Height + bottom - y;
                // A cell from above only shows the row when its text reaches into it.
                shown |= span.Row == r || below > 0.001;
                reach = Math.Max(reach, below);
            }
        }

        var head = new List<Cell>(cells.Length + open.Count);
        if (shown)
        {
            reach = Math.Min(reach, available - y);
            for (int i = 0; i < placed.Length; i++)
            {
                if (cells[i].Rows > 1 && open.Exists(s => s.Row == r && s.Index == i)) continue;
                bool done = results[i].Status == LayoutStatus.Full, started = done || results[i].Started;
                // The first cell that split tells how, or else the first one that waits.
                if (!done && (band.Cell is null || (started && band.Cell.Kind != PageBreakKind.Split)))
                    band.Cell = new BreakNote(started ? PageBreakKind.Split : PageBreakKind.MovedWhole, this, i, cells.Length, Math.Max(0, available - y - top - bottom))
                        { Element = cells[i].Content, Width = placed[i].Width - 2 * CellPaddingX, Page = bodyPage - top - bottom, Inner = results[i].Note };
                placed[i] = (started ? placed[i] with { Fragment = results[i].Fragment } : placed[i]) with { Height = reach };
                head.Add(cells[i] with { Content = done ? new Spacer(0) : results[i].Remainder ?? (started ? new Spacer(0) : cells[i].Content), Rows = 1 });
            }
            band.Rows.Add(new RowLayout(style, reach, placed, group) { Y = y, BandStart = first, Stripe = StripeOf(r), Source = cells, Row = r, Shared = true });
            foreach (OpenSpan span in open)
            {
                bool done = span.Result.Status == LayoutStatus.Full, started = done || span.Result.Started;
                Close(band, span, first, y + reach - tops[span.Row - first], bottom, VAlign.Top);
                if (!done && span.Result.Started && band.Cell is not { Kind: PageBreakKind.Split })
                    band.Cell = new BreakNote(PageBreakKind.Split, this, span.Index, band.Rows[span.Row - first].Cells.Length, Math.Max(0, available - tops[span.Row - first] - span.Top - bottom))
                        { Element = span.Cell.Content, Width = span.Width - 2 * CellPaddingX, Page = bodyPage - span.Top - bottom, Inner = span.Result.Note };
                head.Add(span.Cell with { Content = done ? new Spacer(0) : span.Result.Remainder ?? (started ? new Spacer(0) : span.Cell.Content), Rows = span.Last - r + 1, From = span.Cell.From ?? span.Row });
            }
        }
        else
        {
            if (r == first) return null;
            head.AddRange(cells);
            foreach (OpenSpan span in open)
            {
                if (span.Row == r) continue;
                // The cell ends, for this page, with the row above the break.
                double spanTop = tops[span.Row - first];
                span.Result = span.Cell.Content.Layout(span.Width - 2 * CellPaddingX, y - spanTop - span.Top - bottomAbove, bodyPage - span.Top - bottomAbove);
                bool done = span.Result.Status == LayoutStatus.Full, started = done || span.Result.Started;
                Close(band, span, first, y - spanTop, bottomAbove, VAlign.Top);
                head.Add(span.Cell with { Content = done ? new Spacer(0) : span.Result.Remainder ?? (started ? new Spacer(0) : span.Cell.Content), Rows = span.Last - r + 1, From = span.Cell.From ?? span.Row });
            }
        }

        head.Sort((a, b) => a.Column.CompareTo(b.Column));
        band.Height = shown ? y + reach : y;
        band.Next = r;
        band.Head = [.. head];
        band.HeadStarted = shown;
        return band;
    }
}
