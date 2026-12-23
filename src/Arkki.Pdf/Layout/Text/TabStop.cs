namespace Arkki.Pdf.Layout;

/// <summary>
/// A place a tab character in a paragraph moves to (<see cref="TextBlock.TabStops"/>). A table of contents line
/// is text, a tab and a page number, with a right-aligned stop at the right edge and dots as the leader:
/// <c>new TextBlock("Terms of delivery\t12", body) { TabStops = [new TabStop(double.MaxValue, TabAlign.Right, ".")] }</c>.
/// </summary>
public sealed class TabStop
{
    /// <summary>A stop at <paramref name="position"/>.</summary>
    /// <param name="position">Distance from the paragraph's left edge in points. A stop past the right edge sits at the edge.</param>
    /// <param name="align">Whether the text after the tab starts or ends at the stop.</param>
    /// <param name="leader">Text repeated to fill the gap the tab leaves, such as "." for a row of dots; null leaves it empty.</param>
    public TabStop(double position, TabAlign align = TabAlign.Left, string? leader = null)
    {
        if (double.IsNaN(position) || position < 0) throw new ArgumentOutOfRangeException(nameof(position), position, "A tab stop is at zero or more points from the left edge.");
        if (!Enum.IsDefined(align)) throw new ArgumentOutOfRangeException(nameof(align), align, "Not a tab alignment.");
        if (leader is not null && (leader.Length == 0 || leader.AsSpan().IndexOfAny('\t', '\n') >= 0))
            throw new ArgumentException("A leader is one or more characters without tabs or line breaks; pass null for no leader.", nameof(leader));
        Position = position; Align = align; Leader = leader;
    }

    /// <summary>Distance from the paragraph's left edge in points.</summary>
    public double Position { get; }
    /// <summary>Whether the text after the tab starts or ends at the stop.</summary>
    public TabAlign Align { get; }
    /// <summary>Text repeated to fill the gap, or null.</summary>
    public string? Leader { get; }
}
