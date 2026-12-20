namespace Arkki.Pdf;

/// <summary>Which line of the text a <see cref="PdfCanvas"/> text call's y coordinate gives.</summary>
public enum TextAnchor
{
    /// <summary>The baseline, the line the letters sit on.</summary>
    Baseline,
    /// <summary>The top of the font's ascent above the baseline, so y is the top edge of a line of text.</summary>
    Top,
}
