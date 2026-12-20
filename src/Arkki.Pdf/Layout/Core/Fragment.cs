namespace Arkki.Pdf.Layout;

/// <summary>A laid-out, positioned-on-demand piece of an element: knows its size and how to draw itself.</summary>
public abstract class Fragment
{
    /// <summary>Width in points.</summary>
    public double Width { get; protected init; }
    /// <summary>Height in points.</summary>
    public double Height { get; protected init; }
    /// <summary>Draws the fragment with its top-left corner at (x, y).</summary>
    public abstract void Draw(PdfCanvas canvas, double x, double y);

    /// <summary>True when the fragment draws nothing, only takes up space: an element that placed only this has not really started on the page.</summary>
    internal virtual bool IsBlank => false;
}
