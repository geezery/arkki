namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    private sealed partial class TableFragment : Fragment
    {
        private readonly Table _t;
        private readonly List<RowLayout> _rows;

        public TableFragment(Table table, List<RowLayout> rows, double width, double height)
        {
            _t = table; _rows = rows; Width = width; Height = height;
        }

        /// <summary>What this part has in common with the table's parts on other pages; null for a table on one page.</summary>
        public object? Identity { get; init; }

        /// <summary>The table's caption, on its first part, and the height of the rows under it.</summary>
        public Fragment? CaptionPart { get; init; }
        public double Body { get; init; }

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            bool mirrored = canvas.Direction == TextDirection.RightToLeft;
            // Where a cell stands from the table's left edge: from right to left, the first column is the rightmost.
            double At(PlacedCell cell) => mirrored ? Width - cell.X - cell.Width : cell.X;
            StructureElement? table = canvas.Enter("Table", Identity, groups: true);
            if (table is { Attributes: null } && !string.IsNullOrWhiteSpace(_t.Summary))
            {
                var summary = new Internal.ByteBuf(64);
                Internal.PdfSerializer.WriteString(summary.Ascii("/O /Table /Summary "), Internal.PdfSerializer.TextBytes(_t.Summary), hex: true);
                table.Attributes = System.Text.Encoding.Latin1.GetString(summary.Span);
            }
            if (CaptionPart is { } caption)
            {
                // The caption is the table's first part, to the eye and to a reader.
                StructureElement? tagged = canvas.Enter("Caption");
                caption.Draw(canvas, x, y);
                if (tagged is not null) canvas.EndTag();
                y += Height - Body;
            }
            // Rows joined by a cell spanning rows are drawn in layers, so that a lower row's background does
            // not cover the cell. A row on its own is a group of one: background, cells, rules.
            for (int first = 0, end; first < _rows.Count; first = end)
            {
                end = first + 1;
                while (end < _rows.Count && _rows[end].Group == _rows[first].Group) end++;

                for (int r = first; r < end; r++)
                {
                    if ((_rows[r].Style.Background ?? _rows[r].Stripe) is not { } bg) continue;
                    canvas.SetFillColor(bg);
                    if (_t.Stripes is null || end - first == 1) canvas.FillRect(x, y + _rows[r].Y, Width, _rows[r].Height);
                    else Across(canvas, x, y, r, first, At);
                }
                // With stripes, a cell spanning rows keeps the background of its first row over its whole height, as a
                // rule between the rows stops at it; the rows below leave it out (above). Without stripes nothing changes.
                for (int r = first; r < end && end - first > 1 && _t.Stripes is not null; r++)
                {
                    if ((_rows[r].Style.Background ?? _rows[r].Stripe) is not { } own) continue;
                    foreach (PlacedCell cell in _rows[r].Cells)
                    {
                        if (cell.Height <= _rows[r].Height + 0.001 || cell.Fill?.Background is not null) continue;
                        canvas.SetFillColor(own);
                        canvas.FillRect(x + At(cell), y + _rows[r].Y, cell.Width, cell.Height);
                    }
                }
                for (int r = first; r < end; r++)
                {
                    double top = y + _rows[r].Y;
                    foreach (PlacedCell cell in _rows[r].Cells)
                    {
                        if (cell.Fill is not { } fill) continue;
                        if (fill.Background is { } cellBg)
                        {
                            canvas.SetFillColor(cellBg);
                            canvas.FillRect(x + At(cell), top, cell.Width, cell.Height);
                        }
                        if (fill.Border is { } border)
                        {
                            canvas.SetStrokeColor(border);
                            canvas.SetLineWidth(fill.BorderWidth);
                            canvas.StrokeRect(x + At(cell), top, cell.Width, cell.Height);
                        }
                    }
                }
                for (int r = first; r < end; r++)
                {
                    double top = y + _rows[r].Y;
                    PlacedCell[] cells = _rows[r].Cells;
                    if (_rows[r].IsRepeat) canvas.BeginArtifactOf(PdfCanvas.RepeatArtifact);
                    StructureElement? row = EnterRow(canvas, _rows[r]);
                    for (int c = 0; c < cells.Length; c++)
                    {
                        StructureElement? tag = row is null ? null : EnterCell(canvas, _rows[r], _rows[r].Source[c], table!);
                        cells[c].Fragment?.Draw(canvas, x + At(cells[c]) + _t.CellPaddingX, top + cells[c].Dy);
                        canvas.Leave(tag);
                    }
                    if (row is not null) LeaveRow(canvas, _rows[r]);
                    if (_rows[r].IsRepeat) canvas.EndArtifact();
                }
                for (int r = first; r < end; r++)
                {
                    double top = y + _rows[r].Y;
                    RowStyle s = _rows[r].Style;
                    if (s.RuleAbove is { } above) Rule(canvas, above, s.RuleWidth, x, top, first, end, _rows[r].Y, At);
                    if (s.RuleBelow is { } below) Rule(canvas, below, s.RuleWidth, x, top + _rows[r].Height, first, end, _rows[r].Y + _rows[r].Height, At);
                }
            }
            canvas.Leave(table);
        }

        /// <summary>Fills row <paramref name="r"/>'s background across the table, leaving out cells of rows above it that span into it.</summary>
        private void Across(PdfCanvas canvas, double x, double y, int r, int first, Func<PlacedCell, double> at)
        {
            var crossing = new List<(double From, double To)>();
            for (int q = first; q < r; q++)
                foreach (PlacedCell cell in _rows[q].Cells)
                    if (_rows[q].Y + cell.Height > _rows[r].Y + 0.001) crossing.Add((at(cell), at(cell) + cell.Width));
            crossing.Sort((a, b) => a.From.CompareTo(b.From));
            double from = 0, top = y + _rows[r].Y, height = _rows[r].Height;
            foreach ((double gapFrom, double gapTo) in crossing)
            {
                if (gapFrom > from + 0.001) canvas.FillRect(x + from, top, gapFrom - from, height);
                from = Math.Max(from, gapTo);
            }
            if (from < Width - 0.001) canvas.FillRect(x + from, top, Width - from, height);
        }

        /// <summary>
        /// Draws a row's rule across the table, leaving out the cells of rows <paramref name="first"/> to
        /// <paramref name="end"/> that span across it: <paramref name="at"/> is the rule's place in the fragment.
        /// </summary>
        private void Rule(PdfCanvas canvas, Color color, double width, double x, double y, int first, int end, double at, Func<PlacedCell, double> left)
        {
            canvas.SetStrokeColor(color);
            canvas.SetLineWidth(width);
            if (end - first == 1)
            {
                canvas.Line(x, y, x + Width, y);
                return;
            }

            var crossing = new List<(double From, double To)>();
            for (int r = first; r < end; r++)
                foreach (PlacedCell cell in _rows[r].Cells)
                    if (_rows[r].Y < at - 0.001 && _rows[r].Y + cell.Height > at + 0.001) crossing.Add((left(cell), left(cell) + cell.Width));
            crossing.Sort((a, b) => a.From.CompareTo(b.From));
            double from = 0;
            foreach ((double gapFrom, double gapTo) in crossing)
            {
                if (gapFrom > from + 0.001) canvas.Line(x + from, y, x + gapFrom, y);
                from = Math.Max(from, gapTo);
            }
            if (from < Width - 0.001) canvas.Line(x + from, y, x + Width, y);
        }
    }
}
