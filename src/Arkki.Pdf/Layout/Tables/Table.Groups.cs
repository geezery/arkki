namespace Arkki.Pdf.Layout;

public sealed partial class Table
{
    private RowGroup? _openGroup;

    /// <summary>A group of rows: where its header row is, and what is repeated when the group goes on over a page.</summary>
    private sealed class RowGroup(int headerRow, Cell[] continued, RowStyle? style)
    {
        public int HeaderRow { get; } = headerRow;
        public Cell[] Continued { get; } = continued;
        public RowStyle? Style { get; } = style;
    }

    /// <summary>
    /// Starts a group of rows, such as one customer's lines in a report, with a header row that names it. The rows
    /// added after it belong to the group until <see cref="EndGroup()"/> or the next group starts.
    /// <para>The header row never stands alone at the bottom of a page: it moves to the next page with the group's
    /// first row. When the group goes on over a page break, the next page repeats <paramref name="continued"/> (the
    /// header itself when null), such as "Customer A (continued)", under the table's header and its
    /// <see cref="Opening"/> row. A group ended with <see cref="EndGroup(RowStyle, Element[])"/> keeps its closing
    /// row, such as a subtotal, on the page of its last row.</para>
    /// <para>The header and the closing row cover the columns from the left like the table's header, and may leave
    /// columns at the right empty; span one cell over all of them with <see cref="ElementExtensions.SpanColumns"/>.
    /// Both count as body rows in <see cref="TablePart"/>.</para>
    /// </summary>
    /// <param name="style">The header row's style, also used for the repeated header; null for an ordinary row's.</param>
    /// <param name="header">The cells of the group's header row.</param>
    /// <param name="continued">The cells repeated at the top of a page the group goes on to; null repeats <paramref name="header"/>.</param>
    /// <exception cref="InvalidOperationException">A cell spanning rows still covers rows to come: a group starts after it ends.</exception>
    public Table AddGroup(RowStyle? style, Element[] header, Element[]? continued = null)
    {
        RefuseOpenSpans("A group");
        Cell[] cells = Place(header, null, exact: false);
        Cell[] repeated = continued is null ? cells : Place(continued, null, exact: false);
        Decimals(cells, register: false);
        if (!ReferenceEquals(repeated, cells)) Decimals(repeated, register: false);
        var group = new RowGroup(_rows.Count, repeated, style);
        _rows.Add(new BodyRow(cells, style, false) { Group = group, IsGroupHeader = true });
        _openGroup = group;
        return this;
    }

    /// <summary>
    /// Starts a group of rows whose header is one line of text across the whole table; <paramref name="continued"/>,
    /// when given, is repeated instead on the pages the group goes on to. See <see cref="AddGroup(RowStyle, Element[], Element[])"/>.
    /// </summary>
    public Table AddGroup(TextStyle style, string header, string? continued = null, RowStyle? rowStyle = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(header);
        Element Line(string text) => Columns.Count == 1 ? new TextBlock(text, style) : new TextBlock(text, style).SpanColumns(Columns.Count);
        return AddGroup(rowStyle, [Line(header)], continued is null ? null : [Line(continued)]);
    }

    /// <summary>Ends the group of rows started last, with no closing row. Rows added after it belong to no group.</summary>
    public Table EndGroup()
    {
        _openGroup = null;
        return this;
    }

    /// <summary>
    /// Ends the group of rows started last with a closing row, such as the group's subtotal, which stays on the page
    /// of the group's last row. Its cells cover the columns from the left and may leave columns at the right empty.
    /// </summary>
    /// <exception cref="InvalidOperationException">No group is open, or a cell spanning rows still covers rows to come.</exception>
    public Table EndGroup(RowStyle? style, params Element[] footer)
    {
        if (_openGroup is null) throw new InvalidOperationException("No group is open: start one with AddGroup before ending it.");
        RefuseOpenSpans("A group's closing row");
        Cell[] cells = Place(footer, null, exact: false);
        Decimals(cells, register: true);
        _rows.Add(new BodyRow(cells, style, false) { Group = _openGroup, IsGroupFooter = true });
        _openGroup = null;
        return this;
    }

    /// <summary>Ends the group of rows started last with a closing row of text cells, each aligned as its column says.</summary>
    /// <exception cref="ArgumentException">There are more cells than the table has columns.</exception>
    /// <exception cref="InvalidOperationException">No group is open, or a cell spanning rows still covers rows to come.</exception>
    public Table EndGroup(TextStyle style, params string[] cells)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Length > Columns.Count) throw new ArgumentException($"Expected at most {Columns.Count} cells, got {cells.Length}.", nameof(cells));
        var elements = new Element[cells.Length];
        for (int i = 0; i < cells.Length; i++) elements[i] = new TextBlock(cells[i] ?? throw new ArgumentException($"Cell {i} is null.", nameof(cells)), style, Columns[i].Align);
        return EndGroup(null, elements);
    }

    private void RefuseOpenSpans(string what)
    {
        if (_covered.Any(rows => rows > 0))
            throw new InvalidOperationException($"{what} cannot come while a cell spanning rows still covers rows to come; add those rows first.");
    }

    /// <summary>How many of the rows after <paramref name="row"/> it stays on one page with.</summary>
    private int KeepCount(int row)
    {
        int keep = _rows[row].Style?.KeepWithNext ?? 0;
        if (_rows[row].IsGroupHeader || (row + 1 < _rows.Count && _rows[row + 1].IsGroupFooter)) keep = Math.Max(keep, 1);
        return keep;
    }

    /// <summary>The group a part starting at body row <paramref name="row"/> continues, or null when it starts none.</summary>
    private RowGroup? ContinuedGroup(int row) =>
        row < _rows.Count && _rows[row].Group is { } g && (g.HeaderRow < row || (g.HeaderRow == row && _headStarted)) ? g : null;

    /// <summary>Each body row with the group it starts, belongs to or ends, for writing a table out as a template.</summary>
    internal IEnumerable<(Element[] Cells, RowStyle? Style, bool IsHeader, bool IsFooter, bool EndsGroup, Element[]? Continued)> RowsWithGroups()
    {
        for (int i = _start; i < _rows.Count; i++)
        {
            BodyRow r = _rows[i];
            Element[] cells = [.. r.Cells.Select(Wrap)];
            Element[]? continued = r.IsGroupHeader && !ReferenceEquals(r.Group!.Continued, r.Cells) ? [.. r.Group.Continued.Select(Wrap)] : null;
            bool ends = r.Group is not null && (i + 1 == _rows.Count || _rows[i + 1].Group != r.Group);
            yield return (cells, r.Style, r.IsGroupHeader, r.IsGroupFooter, ends, continued);
        }
    }
}
