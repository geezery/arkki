namespace Arkki.Pdf.Layout;

/// <content>What a layout report asks of a table; rendering uses none of it.</content>
public sealed partial class Table
{
    /// <summary>
    /// The height body row <paramref name="row"/> takes in a table <paramref name="width"/> wide, on pages that leave
    /// <paramref name="bodyPage"/> for rows; null for a row joined to others by a cell spanning rows.
    /// </summary>
    internal double? RowHeight(int row, double width, double bodyPage) =>
        Array.Exists(CellsOf(row), cell => cell.Rows > 1) ? null
        : FitRow(CellsOf(row), StyleOf(row), ColumnWidths(width), double.PositiveInfinity, bodyPage, 0, AlignOf(row))?.Height;

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page)
    {
        double[] widths = ColumnWidths(width);
        IEnumerable<(Element, double, double)> Cells(Cell[] cells, RowStyle style, double room)
        {
            double height = room - (style.PaddingTop ?? CellPaddingY) - (style.PaddingBottom ?? CellPaddingY);
            foreach (Cell cell in cells)
                yield return (cell.Content, widths.AsSpan(cell.Column, cell.Columns).ToArray().Sum() - 2 * CellPaddingX, height);
        }

        double rest = page;
        if (Header is not null)
        {
            Cell[] cells = Place(Header, null, exact: false);
            foreach (var cell in Cells(cells, EffectiveHeaderStyle, page)) yield return cell;
            rest -= FixedRow(Header, EffectiveHeaderStyle, widths, page, 0, decimals: false)?.Height ?? 0;
        }
        if (_start < _rows.Count)
            foreach (var cell in Cells(CellsOf(_start), StyleOf(_start), rest)) yield return cell;
    }

    private sealed partial class TableFragment
    {
        internal override void Walk(LayoutWalk walk, double x, double y)
        {
            walk.Add(this, x, y, Width, Height);
            // Fixed and smallest widths that add up to more than the table's reach past its right edge.
            double reach = 0;
            foreach (RowLayout row in _rows)
                if (row.Cells is [.., var last]) reach = Math.Max(reach, last.X + last.Width);
            walk.Overflow(this, x, y, Width, reach);
            bool mirrored = walk.Direction == TextDirection.RightToLeft;
            walk.Enter();
            foreach (RowLayout row in _rows)
                foreach (PlacedCell cell in row.Cells)
                    if (cell.Fragment is { } content)
                        walk.Visit(content, x + (mirrored ? Width - cell.X - cell.Width : cell.X) + _t.CellPaddingX, y + row.Y + cell.Dy, cell.Width - 2 * _t.CellPaddingX);
            walk.Leave();
        }
    }
}
