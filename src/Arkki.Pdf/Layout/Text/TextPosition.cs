namespace Arkki.Pdf.Layout;

/// <summary>Where text sits on its line: on the baseline, or smaller and raised or lowered.</summary>
public enum TextPosition
{
    /// <summary>On the baseline, at the style's size.</summary>
    Normal,
    /// <summary>Smaller and raised: the 2 of "m²", a footnote mark.</summary>
    Superscript,
    /// <summary>Smaller and lowered: the 2 of "H₂O".</summary>
    Subscript,
}
