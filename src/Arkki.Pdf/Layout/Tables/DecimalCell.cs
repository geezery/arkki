namespace Arkki.Pdf.Layout;

/// <summary>
/// A one-line text cell of a column aligned on a decimal separator (<see cref="TableColumn.DecimalSeparator"/>): set
/// right-aligned, short of the cell's right edge by the room the widest fraction in the column needs and its own
/// fraction does not, so the separators line up.
/// </summary>
internal sealed class DecimalCell : Element
{
    private readonly TextBlock _right;
    private readonly double[] _tails;
    private readonly int _column;
    private readonly double _tail;

    private DecimalCell(TextBlock original, TextBlock right, double[] tails, int column, double tail)
    {
        Original = original; _right = right; _tails = tails; _column = column; _tail = tail;
    }

    /// <summary>The cell as it was given, for templates and for <see cref="Table"/>'s row list.</summary>
    public TextBlock Original { get; }

    /// <summary>
    /// The cell aligned on <paramref name="separator"/> when it is one line of text in one style; otherwise the
    /// content unchanged. With <paramref name="register"/> its fraction counts towards the column's widest one.
    /// </summary>
    public static Element For(Element content, char separator, double[] tails, int column, bool register)
    {
        if (content is not TextBlock { Spans.Count: 1 } block || block.Text.Contains('\n')) return content;
        string text = block.Text;
        int at = text.LastIndexOf(separator);
        double tail = at < 0 ? 0 : TextRuns.Width(block.Style, text[at..]);
        if (register)
        {
            tails[column] = Math.Max(tails[column], tail);
            int whole = tails.Length / 2 + column;
            tails[whole] = Math.Max(tails[whole], TextRuns.Width(block.Style, at < 0 ? text : text[..at]));
        }
        return new DecimalCell(block, block.WithAlign(HAlign.Right), tails, column, tail);
    }

    private double Inset => Math.Max(0, _tails[_column] - _tail);

    /// <summary>
    /// How much wider than the column's numbers together the cell is, when the text has <paramref name="width"/>: how far they
    /// move to stand at the other side of the column.
    /// </summary>
    internal double Slack(double width) => Math.Max(0, width + Inset - _tails[_column] - _tails[_tails.Length / 2 + _column]);

    internal override double NaturalWidth => _right.NaturalWidth + Inset;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page) =>
        Named(_right.Layout(Math.Max(0, width - Inset), height, page));

    // The text's fragment is told that it is this cell's, so that a report can say when the number had to wrap.
    private LayoutResult Named(LayoutResult r)
    {
        if (r.Fragment is { } fragment) fragment.Source = this;
        return r;
    }

    /// <summary>The width the number takes on one line, in points.</summary>
    internal double OneLine => _right.NaturalWidth;

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(_right, Math.Max(0, width - Inset), page)];
}
