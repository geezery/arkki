namespace Arkki.Pdf.Layout;

/// <summary>
/// How one table row looks: a background, rules above and below it, its own vertical padding
/// (the table's <see cref="Table.CellPaddingY"/> otherwise) and a minimum height.
/// <paramref name="KeepWithNext"/> keeps the row on the same page as that many following rows.
/// </summary>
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
