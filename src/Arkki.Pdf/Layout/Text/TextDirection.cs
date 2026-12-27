namespace Arkki.Pdf.Layout;

/// <summary>Which way text runs, and with it which side of a page or a table its content starts from.</summary>
public enum TextDirection
{
    /// <summary>
    /// As the content around it; where nothing says, each paragraph runs the way of its first letter: from right to
    /// left when that is Hebrew or Arabic, and else from left to right.
    /// </summary>
    Auto,
    /// <summary>From left to right, as in English.</summary>
    LeftToRight,
    /// <summary>From right to left, as in Arabic and Hebrew.</summary>
    RightToLeft,
}
