using System.Globalization;

namespace Arkki.Pdf.Layout;

/// <summary>
/// An element that is wider than the room it had (<see cref="PageReport.Overflows"/>): a table or a row whose fixed and
/// smallest widths add up to more than its own width, a letter wider than its column, or a number in a decimal column
/// that had to wrap (<see cref="IsWrapped"/>). Layout never fails for these; what does not fit reaches past the right edge.
/// </summary>
public sealed class LayoutOverflow
{
    internal LayoutOverflow(string element, PageArea area, double x, double y, double room, double excess, bool isWrapped)
    {
        Element = element; Area = area; X = x; Y = y; Room = room; Excess = excess; IsWrapped = isWrapped;
    }

    /// <summary>The element, named by its kind and the start of its text.</summary>
    public string Element { get; }

    /// <summary>Whether it stands in the page's content, its header or its footer.</summary>
    public PageArea Area { get; }

    /// <summary>The distance from the page's left edge to the element's, in points.</summary>
    public double X { get; }

    /// <summary>The distance from the page's top edge to the element's, in points.</summary>
    public double Y { get; }

    /// <summary>The width it had, in points.</summary>
    public double Room { get; }

    /// <summary>How much more than <see cref="Room"/> it takes, in points.</summary>
    public double Excess { get; }

    /// <summary>
    /// True for a cell of a column with a <see cref="TableColumn.DecimalSeparator"/> that was wrapped for want of
    /// width: nothing reaches past the edge, but the number is broken over lines and off the column's separator. Make
    /// the column wider, or automatic (<see cref="Len.Auto"/>).
    /// </summary>
    public bool IsWrapped { get; }

    /// <summary>The overflow as one line of text.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{(IsWrapped ? "wrapped" : "too wide")} at ({X:0.#}, {Y:0.#}): {Element} needs {Room + Excess:0.#} pt, {Room:0.#} pt were there ({Excess:0.#} pt over)");
}
