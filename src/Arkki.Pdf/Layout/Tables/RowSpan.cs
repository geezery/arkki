namespace Arkki.Pdf.Layout;

/// <summary>
/// A table cell that covers several rows: its own and the ones below it. The rows below leave the cell's
/// columns out, and the rows a cell joins stay on one page. Create one with
/// <see cref="ElementExtensions.SpanRows"/>; outside a table it lays out as its content.
/// </summary>
public sealed class RowSpan : Element
{
    /// <summary>A cell covering <paramref name="rows"/> rows.</summary>
    public RowSpan(Element content, int rows)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        Content = content;
        Rows = rows;
    }

    /// <summary>The cell's content.</summary>
    public Element Content { get; }

    internal override double NaturalWidth => Content.NaturalWidth;
    /// <summary>How many rows the cell covers.</summary>
    public int Rows { get; }

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Content.Layout(width, height);

    internal override LayoutResult Layout(double width, double height, double page) => Content.Layout(width, height, page);

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(Content, width, page)];
}
