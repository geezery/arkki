namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    // A table's place in the structure of a tagged document. A row or a cell that goes on over a page break is one
    // element: it is known by the table and the row and column it began in.
    private sealed partial class TableFragment
    {
        private StructureElement? EnterRow(PdfCanvas canvas, RowLayout row) =>
            canvas.Enter("TR", Identity is not null && row is { Shared: true, Row: { } index } ? (Identity, index) : null, groups: true);

        private StructureElement? EnterCell(PdfCanvas canvas, RowLayout row, Cell cell, StructureElement table)
        {
            // Looked at once for a table: most have no groups, and a long one has a great many cells.
            table.State ??= _t._rows.Exists(r => r.IsGroupHeader) ? new Heads() : Plain;
            Heads? named = table.State as Heads;
            BodyRow? body = row.Row is { } at ? _t._rows[at] : null;
            // The first cell of a group's header heads the rows of the group.
            bool groupHead = named is not null && body is { IsGroupHeader: true } && cell.Column == row.Source[0].Column;
            bool rowHead = !row.IsHeader && !groupHead && _t.Columns[cell.Column].RowHeader;
            bool heads = row.IsHeader || rowHead || groupHead;
            StructureElement? element = canvas.Enter(heads ? "TH" : "TD", IdentityOf(row, cell.Column, cell.From), groups: true);
            if (element is null) return null;
            if (named is not null && element.Headers is null && !element.IsNamed) Name(named, element, row, cell, body, groupHead, rowHead);
            if (element.Attributes is not null) return element;
            int rows = row.Row is { } index ? Math.Min(cell.Rows, _t._rows.Count - index) : 1;
            // A group's header heads its own row by its place; the rows of its group name it as theirs.
            string attributes = (row.IsHeader ? " /Scope /Column" : rowHead || groupHead ? " /Scope /Row" : "")
                + (cell.Columns > 1 ? $" /ColSpan {cell.Columns}" : "") + (rows > 1 ? $" /RowSpan {rows}" : "");
            if (attributes.Length > 0) element.Attributes = "/O /Table" + attributes;
            return element;
        }

        /// <summary>
        /// In a table with groups a cell's headers cannot be told by its row and its column alone: the row "Customer A"
        /// heads every row down to the next group, and no further. So each cell names its headers: those of its columns,
        /// the one of its row, and the one of its group. The header cells get ids for that.
        /// </summary>
        private void Name(Heads named, StructureElement element, RowLayout row, Cell cell, BodyRow? body, bool groupHead, bool rowHead)
        {
            if (row.IsHeader)
            {
                element.IsNamed = true;
                for (int c = cell.Column; c < cell.Column + cell.Columns; c++) named.Columns[c] = element;
                return;
            }
            if (groupHead)
            {
                element.IsNamed = true;
                named.Groups[body!.Group!] = element;
                return;
            }
            var headers = new List<StructureElement>();
            for (int c = cell.Column; c < cell.Column + cell.Columns; c++)
                if (named.Columns.TryGetValue(c, out StructureElement? column) && !headers.Contains(column)) headers.Add(column);
            if (rowHead && row.Row is { } own) (element.IsNamed, named.Rows[own]) = (true, element);
            else if (row.Row is { } index && named.Rows.TryGetValue(index, out StructureElement? ofRow)) headers.Add(ofRow);
            if (body?.Group is { } group && named.Groups.TryGetValue(group, out StructureElement? ofGroup)) headers.Add(ofGroup);
            element.Headers = headers;
        }

        /// <summary>Stands for a table without groups, whose headers are told by rows and columns.</summary>
        private static readonly object Plain = new();

        /// <summary>The header cells of a table with groups, by what they head.</summary>
        private sealed class Heads
        {
            public Dictionary<int, StructureElement> Columns { get; } = [];
            public Dictionary<int, StructureElement> Rows { get; } = [];
            public Dictionary<object, StructureElement> Groups { get; } = [];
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
                // In a table whose cells name their headers, the empty one does too: a validator asks it of every cell.
                if (empty.Headers is null && empty.Parent?.Parent?.State is Heads named)
                {
                    var headers = new List<StructureElement>();
                    for (int c = end; c < _t.Columns.Count; c++)
                        if (named.Columns.TryGetValue(c, out StructureElement? column) && !headers.Contains(column)) headers.Add(column);
                    if (row.Row is { } inGroup && _t._rows[inGroup].Group is { } group && named.Groups.TryGetValue(group, out StructureElement? ofGroup)) headers.Add(ofGroup);
                    empty.Headers = headers;
                }
                canvas.EndTag();
            }
            canvas.EndTag();
        }

        private object? IdentityOf(RowLayout row, int column, int? from) =>
            Identity is not null && row is { Shared: true, Row: { } index } ? (Identity, from ?? index, column) : null;
    }
}
