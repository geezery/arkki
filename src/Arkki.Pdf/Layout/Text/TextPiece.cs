namespace Arkki.Pdf.Layout;

/// <summary>
/// A stretch of one line that is drawn in one go: text in one style, one font and one link, or the gap a tab
/// leaves. The font is the style's own, or a fallback family's for characters the style's font lacks.
/// </summary>
internal sealed record TextPiece(string Text, TextStyle Style, PdfFont Font, TextLink? Link)
{
    /// <summary>For a tab: the width of the gap in points. Not a number for text.</summary>
    public double Gap { get; init; } = double.NaN;
    /// <summary>For a tab: the text repeated across the gap, or null.</summary>
    public string? Leader { get; init; }

    public bool IsTab => !double.IsNaN(Gap);

    /// <summary>True when drawing needs the piece's width even if it is alone on its line.</summary>
    public bool IsDecorated => Style.Underline || Style.Strikethrough || Link is not null;

    public double Width => IsTab ? Gap : Measure(Text);

    /// <summary>Width of <paramref name="text"/> set as this piece is.</summary>
    public double Measure(ReadOnlySpan<char> text) => TextRuns.Width(Font, Style, text);

    /// <summary>True when the width of a letter depends on its neighbours: with kerning or ligatures, and in Arabic always.</summary>
    public bool IsShaped => Style.Shaped || Fonts.BidiText.Needed(Text);

    /// <summary>True when text set this way can be drawn as part of this piece.</summary>
    public bool Continues(TextStyle style, PdfFont font, TextLink? link) =>
        !IsTab && Style == style && ReferenceEquals(Font, font) && Equals(Link, link);
}
