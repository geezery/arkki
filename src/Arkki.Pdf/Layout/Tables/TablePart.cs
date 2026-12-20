namespace Arkki.Pdf.Layout;

/// <summary>
/// One page's part of a table, as <see cref="Table.Footer"/> and <see cref="Table.Opening"/> see it. A row
/// counts from the part it starts on, so a total carried forward at the bottom of a part is the sum of the
/// first <paramref name="RowsThrough"/> rows, and the total brought forward at the top of the next part is
/// the sum of its first <paramref name="RowsBefore"/> rows: the same number.
/// </summary>
/// <param name="RowsBefore">How many body rows started on the parts before this one.</param>
/// <param name="RowsThrough">How many body rows have started by the end of this part.</param>
/// <param name="IsLast">True on the part that ends the table.</param>
public readonly record struct TablePart(int RowsBefore, int RowsThrough, bool IsLast)
{
    /// <summary>True on the part that starts the table.</summary>
    public bool IsFirst => RowsBefore == 0;
}
