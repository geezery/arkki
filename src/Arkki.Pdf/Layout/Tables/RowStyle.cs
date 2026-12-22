namespace Arkki.Pdf.Layout;

/// <summary>
/// How one table row looks: a background, rules above and below it, its own vertical padding
/// (the table's <see cref="Table.CellPaddingY"/> otherwise) and a minimum height.
/// <paramref name="KeepWithNext"/> keeps the row on the same page as that many following rows.
/// </summary>
/// <param name="Background">The fill behind the row; null for none.</param>
/// <param name="RuleAbove">The colour of a line along the top of the row; null for none.</param>
/// <param name="RuleBelow">The colour of a line along the bottom of the row; null for none.</param>
/// <param name="RuleWidth">The width of those lines in points.</param>
/// <param name="PaddingTop">The space above the cells' content in points; null for the table's <see cref="Table.CellPaddingY"/>.</param>
/// <param name="PaddingBottom">The space below the cells' content in points; null for the table's <see cref="Table.CellPaddingY"/>.</param>
/// <param name="MinHeight">The least height of the row in points.</param>
/// <param name="KeepWithNext">How many of the rows after this one it stays on one page with.</param>
public sealed record RowStyle(
    Color? Background = null,
    Color? RuleAbove = null,
    Color? RuleBelow = null,
    double RuleWidth = 0.5,
    double? PaddingTop = null,
    double? PaddingBottom = null,
    double MinHeight = 0,
    int KeepWithNext = 0)
{
    private readonly VAlign? _verticalAlign;

    /// <summary>Where cells shorter than the row sit in it; null (the default) uses the table's <see cref="Table.VerticalAlign"/>.</summary>
    public VAlign? VerticalAlign { get => _verticalAlign; init => _verticalAlign = value?.Checked(nameof(VerticalAlign)); }
}
