namespace Arkki.Pdf.Layout;

/// <summary>How a <see cref="ListBlock"/> marks its items.</summary>
public enum ListMarker
{
    /// <summary>A bullet (•).</summary>
    Bullet,
    /// <summary>An en dash (–).</summary>
    Dash,
    /// <summary>1. 2. 3.</summary>
    Number,
    /// <summary>a) b) c)</summary>
    LowerLetter,
    /// <summary>No marker; the indent stays.</summary>
    None,
}
