namespace Arkki.Pdf;

/// <summary>How the ends of a stroked line, and of each dash, are drawn.</summary>
public enum LineCap
{
    /// <summary>The line stops square at its end point. The default.</summary>
    Butt,
    /// <summary>A half circle around the end point, half the line width in radius.</summary>
    Round,
    /// <summary>The line continues square for half its width past the end point.</summary>
    Square,
}
