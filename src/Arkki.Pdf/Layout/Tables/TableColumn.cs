namespace Arkki.Pdf.Layout;

/// <summary>A table column.</summary>
/// <param name="Width">Fixed (<see cref="Len.Pt"/>, <see cref="Len.Mm"/>), a share of what is left (<see cref="Len.Star"/>), or the width of the content (<see cref="Len.Auto"/>).</param>
/// <param name="Align">How text added to the column as strings is aligned.</param>
public sealed record TableColumn(Len Width, HAlign Align = HAlign.Left)
{
    private readonly char? _decimal;

    /// <summary>
    /// True when the column's cells name their rows, such as a list of products: in a tagged document
    /// (<see cref="PdfDocument.Tagged"/>) a screen reader then says the cell with the others of its row. It changes
    /// nothing in how the table looks. False by default.
    /// </summary>
    public bool RowHeader { get; init; }

    /// <summary>
    /// Lines the numbers of the column up on this character, such as ',' or '.', the way a decimal tab does: the
    /// separators of every row stand one above the other, and a number without one ends where the separators are.
    /// Applies to the body rows, the <see cref="Table.Footer"/> and the <see cref="Table.Opening"/> rows, for cells
    /// that are one line of text in one style (a <see cref="TextBlock"/> of one span, as
    /// <see cref="Table.AddRow(TextStyle, string[])"/> makes them); the header and other cells keep
    /// <see cref="Align"/>. The column's numbers end where the widest fraction of the body rows needs them to, at the
    /// right edge. Null (the default) aligns as <see cref="Align"/> says.
    /// </summary>
    public char? DecimalSeparator
    {
        get => _decimal;
        init => _decimal = value is null || !char.IsControl(value.Value) && !char.IsWhiteSpace(value.Value) && !char.IsSurrogate(value.Value) ? value
            : throw new ArgumentException("The decimal separator is a visible character such as ',' or '.'.", nameof(DecimalSeparator));
    }
}
