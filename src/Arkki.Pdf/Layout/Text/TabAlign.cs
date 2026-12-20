namespace Arkki.Pdf.Layout;

/// <summary>Which edge of the text after a tab sits at the <see cref="TabStop"/>.</summary>
public enum TabAlign
{
    /// <summary>The text starts at the stop.</summary>
    Left,
    /// <summary>The text ends at the stop: a page number in a table of contents, an amount.</summary>
    Right,
}
