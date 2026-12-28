namespace Arkki.Pdf.Layout;

/// <summary>
/// Horizontal alignment. <see cref="Justify"/> applies to text: every wrapped line is stretched to the full width
/// by widening its spaces, except the last line of a paragraph; boxes treat it as <see cref="Left"/>.
/// </summary>
public enum HAlign
{
    /// <summary>Flush left.</summary>
    Left,
    /// <summary>Centred.</summary>
    Center,
    /// <summary>Flush right.</summary>
    Right,
    /// <summary>Both edges flush; the last line of a paragraph flush left, or right when it runs from right to left.</summary>
    Justify,
}

internal static class HAlignExtensions
{
    /// <summary>The alignment as it looks in content set from right to left, where a line starts at the right.</summary>
    public static HAlign Mirrored(this HAlign align) => align switch { HAlign.Left => HAlign.Right, HAlign.Right => HAlign.Left, _ => align };

    /// <summary>The space left of something <paramref name="width"/> wide in <paramref name="room"/>.</summary>
    public static double Before(this HAlign align, double room, double width, TextDirection direction) =>
        (direction == TextDirection.RightToLeft && align != HAlign.Center ? align == HAlign.Right ? HAlign.Left : HAlign.Right : align) switch
        {
            HAlign.Right => room - width,
            HAlign.Center => (room - width) / 2,
            _ => 0,
        };
}
