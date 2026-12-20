namespace Arkki.Pdf;

/// <summary>How the corner where two stroked segments of a path meet is drawn.</summary>
public enum LineJoin
{
    /// <summary>The outer edges continue until they meet in a point. The default.</summary>
    Miter,
    /// <summary>A circle around the corner point: a rounded corner.</summary>
    Round,
    /// <summary>The corner is cut off straight.</summary>
    Bevel,
}
