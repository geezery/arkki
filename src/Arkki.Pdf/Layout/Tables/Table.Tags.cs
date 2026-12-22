namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    // A table's place in the structure of a tagged document. A row or a cell that goes on over a page break is one
    // element: it is known by the table and the row and column it began in.
    private sealed partial class TableFragment
    {
        private StructureElement? EnterRow(PdfCanvas canvas, RowLayout row) =>
            canvas.Enter("TR", Identity is not null && row is { Shared: true, Row: { } index } ? (Identity, index) : null, groups: true);

        private StructureElement? EnterCell(PdfCanvas canvas, RowLayout row, Cell cell)
        {
            bool heads = row.IsHeader || _t.Columns[cell.Column].RowHeader;
            StructureElement? element = canvas.Enter(heads ? "TH" : "TD", IdentityOf(row, cell.Column, cell.From), groups: true);
            if (element is not { Attributes: null }) return element;
            int rows = row.Row is { } index ? Math.Min(cell.Rows, _t._rows.Count - index) : 1;
            string attributes = (heads ? row.IsHeader ? " /Scope /Column" : " /Scope /Row" : "")
                + (cell.Columns > 1 ? $" /ColSpan {cell.Columns}" : "") + (rows > 1 ? $" /RowSpan {rows}" : "");
            if (attributes.Length > 0) element.Attributes = "/O /Table" + attributes;
            return element;
        }

        /// <summary>
        /// Closes a row. One that left columns at the right empty, as a header, a total or a group's row may, gets an
        /// empty cell over them: a reader counts on every row being as wide as the table.
        /// </summary>
        private void LeaveRow(PdfCanvas canvas, RowLayout row)
        {
            bool mayBeShort = row.Row is not { } index || _t._rows[index].IsGroupHeader || _t._rows[index].IsGroupFooter;
            int end = row.Source.Length == 0 ? 0 : row.Source[^1].Column + row.Source[^1].Columns, missing = _t.Columns.Count - end;
            if (mayBeShort && missing > 0)
            {
                StructureElement empty = canvas.Enter("TD", IdentityOf(row, end, null), groups: true)!;
                if (missing > 1) empty.Attributes = $"/O /Table /ColSpan {missing}";
                canvas.EndTag();
            }
            canvas.EndTag();
        }

        private object? IdentityOf(RowLayout row, int column, int? from) =>
            Identity is not null && row is { Shared: true, Row: { } index } ? (Identity, from ?? index, column) : null;
    }
}
