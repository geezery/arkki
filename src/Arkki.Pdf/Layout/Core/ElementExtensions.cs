namespace Arkki.Pdf.Layout;

/// <summary>Chainable modifiers: wrap an element instead of nesting builder lambdas.</summary>
public static class ElementExtensions
{
    /// <summary>Adds the same space, in points, on all four sides.</summary>
    public static Box Padding(this Element e, double all) => new(e) { Left = all, Top = all, Right = all, Bottom = all };

    /// <summary>Adds space, in points, on each side.</summary>
    public static Box Padding(this Element e, double left, double top, double right, double bottom) =>
        new(e) { Left = left, Top = top, Right = right, Bottom = bottom };

    /// <summary>Puts a fill behind the element.</summary>
    public static Box Background(this Element e, Color color) => new(e) { Background = color };

    /// <summary>Puts a fill with rounded corners behind the element; <paramref name="cornerRadius"/> is in points.</summary>
    public static Box Background(this Element e, Color color, double cornerRadius) => new(e) { Background = color, CornerRadius = cornerRadius };

    /// <summary>Draws a border around the element.</summary>
    public static Box Border(this Element e, Color color, double width = 0.5) => new(e) { BorderColor = color, BorderWidth = width };

    /// <summary>Draws a border with rounded corners around the element; <paramref name="cornerRadius"/> is in points.</summary>
    public static Box Border(this Element e, Color color, double width, double cornerRadius) =>
        new(e) { BorderColor = color, BorderWidth = width, CornerRadius = cornerRadius };

    /// <summary>
    /// Makes the box around the element at least <paramref name="points"/> tall, with the element at the top, in the
    /// middle or at the bottom of it (<see cref="Box.MinHeight"/>).
    /// </summary>
    public static Box MinHeight(this Element e, double points, VAlign align = VAlign.Top) => new(e) { MinHeight = points, VerticalAlign = align };

    /// <summary>
    /// Leaves space, in points, above and below the element where a <see cref="Column"/> stacks it with others. Two
    /// neighbours' spaces do not add up: the larger one is used, and none is left at the top or bottom of a page.
    /// </summary>
    public static Spaced Space(this Element e, double before, double after = 0) => new(e, before, after);

    /// <summary>
    /// Sets the element and everything in it from right to left, as Arabic and Hebrew documents are, or from left to right
    /// inside such a one (see <see cref="Directed"/>).
    /// </summary>
    public static Directed Direction(this Element e, TextDirection direction) => new(e, direction);

    /// <summary>Keeps the element on one page: moved to the next page whole rather than split.</summary>
    public static KeepTogether KeepTogether(this Element e) => new(e);

    /// <summary>Keeps the element on the same page as the start of the next element in a column.</summary>
    public static KeepWithNext KeepWithNext(this Element e) => new(e);

    /// <summary>Makes a table cell cover <paramref name="columns"/> adjacent columns.</summary>
    public static ColumnSpan SpanColumns(this Element e, int columns) => new(e, columns);

    /// <summary>Makes a table cell cover <paramref name="rows"/> rows: its own and the ones below it, which then leave its columns out.</summary>
    public static RowSpan SpanRows(this Element e, int rows) => new(e, rows);

    /// <summary>Gives a table cell its own background and border over the whole cell, the row's full height.</summary>
    public static CellFill CellFill(this Element e, Color? background, Color? border = null, double borderWidth = 0.5) =>
        new(e, background, border, borderWidth);
}
