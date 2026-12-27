namespace Arkki.Pdf.Layout;

/// <summary>
/// A table that breaks between rows and repeats its header on every page it continues on.
/// Cells are ordinary elements, so a cell can hold wrapped text, an image or a nested layout.
/// A cell made with <see cref="ElementExtensions.SpanColumns"/> covers several columns, one made with
/// <see cref="ElementExtensions.SpanRows"/> several rows, and a <see cref="RowStyle"/> gives one row its own
/// background, rules and padding. <see cref="Footer"/> and <see cref="Opening"/> add a row to the bottom and
/// the top of each page's part, for a total carried from page to page.
/// <para>
/// A row moves to the next page whole when it does not fit. In a <see cref="FlowDocument"/>, a row taller
/// than an empty page splits between the lines of its cells and continues under the repeated header.
/// </para>
/// </summary>
public sealed partial class Table : Element
{
    private readonly List<BodyRow> _rows;
    // For each column, how many of the rows still to be added a cell from above covers.
    private readonly int[] _covered;
    private readonly int _start;
    // The cells of row _start when a split row, or a cell spanning rows, continues from the part before.
    private readonly Cell[]? _head;
    private readonly bool _headStarted;
    // What the parts of a table split over pages have in common, for the document's structure; null in the first part.
    private readonly object? _identity;
    private VAlign _verticalAlign;
    private readonly AutoWidths _auto = new();
    // For each body row, its place in the count of stripes (-1 for a group's header or closing row): shared by later parts.
    private StripeIndex _stripeIndex = new();

    private sealed class StripeIndex
    {
        public int[]? Of;
    }

    // For each column aligned on a decimal separator, the width of the widest fraction among the body rows.
    private readonly double[] _tails;

    /// <summary>A table with the given columns; add rows with <see cref="AddRow(Element[])"/>.</summary>
    public Table(IReadOnlyList<TableColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Contains(null!)) throw new ArgumentException("A column is null.", nameof(columns));
        Columns = columns;
        _rows = [];
        _covered = new int[columns.Count];
        _tails = new double[columns.Count * 2]; // the widest fraction of each column, then the widest rest
    }

    /// <summary>The rest of <paramref name="source"/> from row <paramref name="start"/> on, for the next page.</summary>
    private Table(Table source, int start, Cell[]? head, bool headStarted, object identity)
    {
        Columns = source.Columns; Header = source.Header; HeaderStyle = source.HeaderStyle;
        _rows = source._rows; _covered = source._covered; _start = start; _head = head; _headStarted = headStarted; _identity = identity;
        CellPaddingX = source.CellPaddingX; CellPaddingY = source.CellPaddingY;
        HeaderBackground = source.HeaderBackground; HeaderRule = source.HeaderRule;
        Summary = source.Summary;
        RowRule = source.RowRule; RuleWidth = source.RuleWidth;
        _verticalAlign = source._verticalAlign;
        _auto = source._auto;
        _tails = source._tails;
        Stripes = source.Stripes;
        _stripeIndex = source._stripeIndex;
        Footer = source.Footer; FooterStyle = source.FooterStyle;
        Opening = source.Opening; OpeningStyle = source.OpeningStyle;
    }

    /// <summary>The columns, left to right.</summary>
    public IReadOnlyList<TableColumn> Columns { get; }
    /// <summary>The header cells, repeated at the top of every page; null for none.</summary>
    public Element[]? Header { get; set; }

    /// <summary>
    /// The header row's style. A background or a rule below that it leaves unset comes from
    /// <see cref="HeaderBackground"/> and <see cref="HeaderRule"/>.
    /// </summary>
    public RowStyle? HeaderStyle { get; set; }
    /// <summary>Space left and right inside each cell, in points; 3 by default.</summary>
    public double CellPaddingX { get; set; } = 3;
    /// <summary>Space above and below inside each cell, in points; 2.5 by default.</summary>
    public double CellPaddingY { get; set; } = 2.5;
    /// <summary>Fill behind the header row; null for none.</summary>
    public Color? HeaderBackground { get; set; }
    /// <summary>Colour of the line under the header; null for none.</summary>
    public Color? HeaderRule { get; set; }

    /// <summary>A rule under every row that has no <see cref="RowStyle"/> of its own.</summary>
    public Color? RowRule { get; set; }
    /// <summary>
    /// Backgrounds that alternate over the body rows; null (the default) for none. Rows are counted by their place in
    /// the table, not on the page, so a row keeps its colour wherever a page breaks; counting starts again after each
    /// group's header, so every group opens with <see cref="RowStripes.First"/>. The header, footer and opening rows and a
    /// group's header and closing rows are not counted and not striped. A row's own <see cref="RowStyle.Background"/>
    /// and a cell's <see cref="CellFill"/> are drawn over the stripe, and such a row still counts. A cell spanning rows
    /// takes the stripe of its first row over its whole height.
    /// </summary>
    public RowStripes? Stripes { get; set; }

    /// <summary>
    /// A caption above the table, such as "Table 2. Sales by region": it is drawn on the table's first page, and in a
    /// tagged document it is the table's caption, which a screen reader says on entering the table. Null (the default)
    /// for none.
    /// </summary>
    public TextBlock? Caption { get; set; }

    /// <summary>The space between the <see cref="Caption"/> and the table in points, 4 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not a number.</exception>
    public double CaptionGap
    {
        get => _captionGap;
        set => _captionGap = value >= 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(CaptionGap), value, "A gap is zero or more points.");
    }
    private double _captionGap = 4;

    /// <summary>
    /// What the table is about and how it is laid out, for someone who cannot glance over it: "Sales by region, a row
    /// for each quarter and a total at the end". It is not drawn; a tagged document tells it to a screen reader. Null
    /// (the default) for none.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Width of the rule under each row in points, 0.4 by default; the header's rule is twice as wide. A row with a
    /// <see cref="RowStyle"/> of its own uses that style's width.
    /// </summary>
    public double RuleWidth { get; set; } = 0.4;
    /// <summary>Number of body rows.</summary>
    public int RowCount => _rows.Count;
    /// <summary>The body rows not yet placed on an earlier page, each with the style it was added with.</summary>
    internal IEnumerable<(Element[] Cells, RowStyle? Style)> Rows => _rows.Skip(_start).Select(r => (r.Cells.Select(Wrap).ToArray(), r.Style));

    /// <summary>A cell as an element again, with the span and fill wrappers it was added with.</summary>
    private static Element Wrap(Cell cell)
    {
        Element e = cell.Content is DecimalCell d ? d.Original : cell.Content;
        if (cell.Space is { } space) e = new Spaced(e, space.Before, space.After);
        if (cell.Fill is { } fill) e = new CellFill(e, fill.Background, fill.Border, fill.BorderWidth);
        if (cell.Columns > 1) e = new ColumnSpan(e, cell.Columns);
        return cell.Rows > 1 ? new RowSpan(e, cell.Rows) : e;
    }

    /// <summary>
    /// Where a cell shorter than its row sits in it: at the top (the default), in the middle or at the bottom.
    /// A row's <see cref="RowStyle.VerticalAlign"/> overrides it. The parts of a row split across pages hang
    /// from the top.
    /// </summary>
    public VAlign VerticalAlign { get => _verticalAlign; set => _verticalAlign = value.Checked(nameof(VerticalAlign)); }

    /// <summary>
    /// Builds a row for the bottom of each page's part of the table, such as a total carried forward; null,
    /// or a null result, for none. It is called more than once for a part, first before the part's rows are
    /// known: the height of what it returns may depend on <see cref="TablePart.IsLast"/> but not on
    /// <see cref="TablePart.RowsThrough"/>. The cells cover the columns from the left, like a header's.
    /// </summary>
    public Func<TablePart, Element[]?>? Footer { get; set; }

    /// <summary>The style of the <see cref="Footer"/> row; null for the style of an ordinary row.</summary>
    public RowStyle? FooterStyle { get; set; }

    /// <summary>
    /// Builds a row for the top of each page's part of the table, under the header, such as a total brought
    /// forward; null, or a null result, for none. It is called more than once for a part, first before the
    /// part's rows are known: the height of what it returns may depend on <see cref="TablePart.RowsBefore"/>
    /// but not on <see cref="TablePart.RowsThrough"/> or <see cref="TablePart.IsLast"/>.
    /// </summary>
    public Func<TablePart, Element[]?>? Opening { get; set; }

    /// <summary>The style of the <see cref="Opening"/> row; null for the style of an ordinary row.</summary>
    public RowStyle? OpeningStyle { get; set; }

    /// <summary>
    /// Adds a row. Its cells must cover every column exactly once, counting spans; columns that a cell
    /// spanning rows covers from above are left out.
    /// </summary>
    public Table AddRow(params Element[] cells) => AddRow(null, cells);

    /// <summary>Adds a row with its own style.</summary>
    public Table AddRow(RowStyle? style, params Element[] cells)
    {
        Cell[] placed = Place(cells, _covered, exact: true);
        bool spans = false;
        for (int c = 0; c < _covered.Length; c++) if (_covered[c] > 0) _covered[c]--;
        foreach (Cell cell in placed)
        {
            if (cell.Rows == 1) continue;
            spans = true;
            for (int c = cell.Column; c < cell.Column + cell.Columns; c++) _covered[c] = cell.Rows - 1;
        }
        Decimals(placed, register: true);
        _rows.Add(new BodyRow(placed, style, spans) { Group = _openGroup });
        return this;
    }

    /// <summary>Adds a row of text cells, each aligned according to its column.</summary>
    public Table AddRow(TextStyle style, params string[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var elements = new Element[cells.Length];
        int column = 0;
        for (int i = 0; i < cells.Length; i++, column++)
        {
            while (column < _covered.Length && _covered[column] > 0) column++;
            elements[i] = new TextBlock(cells[i], style, column < Columns.Count ? Columns[column].Align : HAlign.Left);
        }
        return AddRow(elements);
    }

    /// <summary>Sets the header row, repeated on every page.</summary>
    public Table SetHeader(params Element[] cells)
    {
        Place(cells, null, exact: true);
        Header = cells;
        return this;
    }

    /// <summary>Sets the header row with a row style.</summary>
    public Table SetHeader(RowStyle style, params Element[] cells)
    {
        SetHeader(cells);
        HeaderStyle = style;
        return this;
    }

    /// <summary>Sets a header row of text cells in one style.</summary>
    public Table SetHeader(TextStyle style, params string[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Length > Columns.Count) throw new ArgumentException($"Expected at most {Columns.Count} header cells, got {cells.Length}.", nameof(cells));
        Header = new Element[cells.Length];
        for (int i = 0; i < cells.Length; i++) Header[i] = new TextBlock(cells[i], style, Columns[i].Align);
        return this;
    }

    private RowStyle EffectiveHeaderStyle =>
        HeaderStyle is { } style
            ? style with { Background = style.Background ?? HeaderBackground, RuleBelow = style.RuleBelow ?? HeaderRule }
            : new RowStyle(Background: HeaderBackground, RuleBelow: HeaderRule, RuleWidth: RuleWidth * 2);

    private RowStyle EffectiveStyle(RowStyle? style) => style ?? new RowStyle(RuleBelow: RowRule, RuleWidth: RuleWidth);

    /// <summary>One cell of a row: what it holds, the columns and rows it covers, its own fill, and the space wrapper it came with, which a cell has no use for.</summary>
    private readonly record struct Cell(Element Content, int Column, int Columns, int Rows, CellFill? Fill, Spaced? Space)
    {
        /// <summary>For the rest of a cell that spans rows and began in a row above: that row's index. Null for a cell of its own row.</summary>
        public int? From { get; init; }
    }

    /// <summary>One body row; <paramref name="Spans"/> is true when a cell of it reaches into the rows below.</summary>
    private sealed record BodyRow(Cell[] Cells, RowStyle? Style, bool Spans)
    {
        /// <summary>The group the row belongs to (<see cref="AddGroup(RowStyle, Element[], Element[])"/>), or null.</summary>
        public RowGroup? Group { get; init; }
        /// <summary>True for the row that starts a group: it stays on the page of the row after it.</summary>
        public bool IsGroupHeader { get; init; }
        /// <summary>True for a group's closing row: it stays on the page of the row before it.</summary>
        public bool IsGroupFooter { get; init; }
    }

    /// <summary>Aligns the single-column text cells of columns with a decimal separator on it.</summary>
    private void Decimals(Cell[] cells, bool register)
    {
        for (int i = 0; i < cells.Length; i++)
            if (cells[i].Columns == 1 && Columns[cells[i].Column].DecimalSeparator is { } separator)
                cells[i] = cells[i] with { Content = DecimalCell.For(cells[i].Content, separator, _tails, cells[i].Column, register) };
    }

    /// <summary>
    /// Gives each cell its columns, left to right, passing the columns that <paramref name="covered"/> says a
    /// cell from above still covers. A header or footer row (<paramref name="exact"/> false) may leave columns
    /// at the right empty; a body row must cover them all.
    /// </summary>
    private Cell[] Place(Element[] cells, int[]? covered, bool exact)
    {
        ArgumentNullException.ThrowIfNull(cells);
        int count = Columns.Count, free = count, asked = 0;
        if (covered is not null)
            foreach (int rows in covered) if (rows > 0) free--;
        var placed = new Cell[cells.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] is null) throw new ArgumentException($"Cell {i} is null; pass an element, such as new Spacer(0) for an empty cell.", nameof(cells));
            placed[i] = Unwrap(cells[i], covered is not null);
            asked += placed[i].Columns;
        }
        if (asked > free || (exact && asked != free))
        {
            throw new ArgumentException(free == count
                ? $"Expected cells covering {count} columns, got {asked}."
                : $"Expected cells covering {free} columns, got {asked}: cells spanning rows from above cover {count - free} of the {count} columns.", nameof(cells));
        }

        int column = 0;
        for (int i = 0; i < placed.Length; i++)
        {
            while (covered is not null && column < count && covered[column] > 0) column++;
            for (int c = column; c < column + placed[i].Columns; c++)
            {
                if (c >= count || (covered is not null && covered[c] > 0))
                    throw new ArgumentException($"Cell {i} spans columns across one that a cell spanning rows covers from above; span the free columns on one side of it.", nameof(cells));
            }
            placed[i] = placed[i] with { Column = column };
            column += placed[i].Columns;
        }
        return placed;
    }

    /// <summary>Takes the span, fill and space wrappers off a cell, in whatever order they were put on; the outermost of a kind counts.</summary>
    private static Cell Unwrap(Element cell, bool rowSpans)
    {
        int columns = 0, rows = 0;
        CellFill? fill = null;
        Spaced? space = null;
        while (true)
        {
            if (cell is ColumnSpan c) { if (columns == 0) columns = c.Columns; cell = c.Content; }
            else if (cell is RowSpan r) { if (rows == 0) rows = r.Rows; cell = r.Content; }
            else if (cell is CellFill f) { fill ??= f; cell = f.Content; }
            else if (cell is Spaced s) { space ??= s; cell = s.Child; }
            else break;
        }
        return new Cell(cell, 0, Math.Max(columns, 1), rowSpans ? Math.Max(rows, 1) : 1, fill, space);
    }
}
