namespace Arkki.Pdf.Reading;

/// <summary>
/// A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the
/// visible page (its crop box), y down, before the page's rotation. Its numbers can be handed straight to
/// <see cref="PdfCanvas"/>, or to a method such as <see cref="PdfPage.AddSignatureField"/>, on the same page.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct PdfBox(double X, double Y, double Width, double Height)
{
    /// <summary>The right edge.</summary>
    public double Right => X + Width;

    /// <summary>The bottom edge.</summary>
    public double Bottom => Y + Height;

    /// <summary>The smallest box around two.</summary>
    internal PdfBox Union(PdfBox other) => FromCorners(Math.Min(X, other.X), Math.Min(Y, other.Y), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    /// <summary>The box between two opposite corners, in any order.</summary>
    internal static PdfBox FromCorners(double x0, double y0, double x1, double y1) =>
        new(Math.Min(x0, x1), Math.Min(y0, y1), Math.Abs(x1 - x0), Math.Abs(y1 - y0));
}
