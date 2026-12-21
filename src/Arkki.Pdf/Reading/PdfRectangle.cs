namespace Arkki.Pdf.Reading;

/// <summary>
/// A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's
/// media box places, usually its bottom-left corner. <see cref="PdfPageBoxes.ToCanvas"/> converts it to the canvas's
/// coordinates.
/// </summary>
/// <param name="Left">The left edge.</param>
/// <param name="Bottom">The bottom edge.</param>
/// <param name="Right">The right edge.</param>
/// <param name="Top">The top edge.</param>
public readonly record struct PdfRectangle(double Left, double Bottom, double Right, double Top)
{
    /// <summary>The width.</summary>
    public double Width => Right - Left;

    /// <summary>The height.</summary>
    public double Height => Top - Bottom;
}
