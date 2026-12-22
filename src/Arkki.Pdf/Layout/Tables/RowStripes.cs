namespace Arkki.Pdf.Layout;

/// <summary>
/// Two backgrounds that alternate over a table's body rows (<see cref="Table.Stripes"/>): the first, second, third
/// row and so on take <paramref name="First"/>, <paramref name="Second"/>, <paramref name="First"/>. Either may be null
/// for no fill, as in <c>new RowStripes(First: null, Second: Color.Gray(0.95))</c>.
/// </summary>
/// <param name="First">The background of the first body row and every second one after it; null for none.</param>
/// <param name="Second">The background of the second body row and every second one after it; null for none.</param>
public sealed record RowStripes(Color? First, Color? Second);
