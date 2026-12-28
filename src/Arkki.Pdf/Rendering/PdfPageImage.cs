using Arkki.Pdf.Rendering;

namespace Arkki.Pdf.Reading;

/// <summary>A page as a picture, made by <see cref="PdfReader.RenderPage"/>.</summary>
public sealed class PdfPageImage
{
    private const int MostJpegSide = 65_535;

    private readonly byte[] _pixels;

    /// <summary>The part of the page the picture shows, in the page's own coordinates, and the page's turn: together they say where a pixel is on the page.</summary>
    private readonly PdfBox _area;
    private readonly int _turn;

    internal PdfPageImage(byte[] pixels, int width, int height, double dpi, IReadOnlyList<PdfRenderIssue> issues, PdfBox area, int turn) =>
        (_pixels, Width, Height, Dpi, Issues, _area, _turn) = (pixels, width, height, dpi, issues, area, turn);

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>How many pixels an inch of the page takes.</summary>
    public double Dpi { get; }

    /// <summary>The pixels row by row from the top, each as red, green, blue and opacity. The colours are not multiplied by the opacity.</summary>
    public ReadOnlyMemory<byte> Pixels => _pixels;

    /// <summary>What is not in the picture as the file has it: letters of another font, pictures and content that could not be drawn.</summary>
    public IReadOnlyList<PdfRenderIssue> Issues { get; }

    /// <summary>True when everything on the page was drawn, though perhaps with letters of another font; false when the picture lacks something or simplifies it.</summary>
    public bool IsComplete => Issues.All(i => i.Kind == PdfRenderIssueKind.FontReplaced);

    /// <summary>
    /// Compares the picture with another, pixel by pixel: one of the same page made by an earlier version of a program, or of
    /// another file. It answers the question of a test that holds a document's looks, "did anything move?", and says where.
    /// Pictures of different sizes can be compared: what only one of them has counts as different.
    /// </summary>
    /// <param name="other">The picture to compare with, at the same resolution.</param>
    /// <param name="tolerance">
    /// How far a pixel's red, green, blue or opacity may be from the other's, from 0 to 255, and still be the same. 0 unless set:
    /// Arkki draws the same pixels on every machine, so its own pictures need none. A picture that went through JPEG needs some.
    /// </param>
    /// <returns>How many pixels differ and where on the page they are.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tolerance"/> is not from 0 to 255.</exception>
    public PdfImageDifference Compare(PdfPageImage other, int tolerance = 0)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tolerance, 255);
        return PdfImageDifference.Between(this, other, tolerance);
    }

    internal byte[] Data => _pixels;

    /// <summary>The place on the page of a box of pixels, in the coordinates the page's canvas draws in.</summary>
    internal PdfBox OnPage(int left, int top, int right, int bottom)
    {
        bool sideways = _turn is 90 or 270;
        double across = (sideways ? _area.Height : _area.Width) / Width, down = (sideways ? _area.Width : _area.Height) / Height;
        double x0 = left * across, x1 = right * across, y0 = top * down, y1 = bottom * down;
        // The picture is turned the way the page is shown; the canvas is not.
        PdfBox box = _turn switch
        {
            90 => PdfBox.FromCorners(y0, _area.Height - x0, y1, _area.Height - x1),
            180 => PdfBox.FromCorners(_area.Width - x0, _area.Height - y0, _area.Width - x1, _area.Height - y1),
            270 => PdfBox.FromCorners(_area.Width - y0, x0, _area.Width - y1, x1),
            _ => PdfBox.FromCorners(x0, y0, x1, y1),
        };
        return box with { X = box.X + _area.X, Y = box.Y + _area.Y };
    }

    /// <summary>The picture as a PNG file, which keeps every pixel as it is.</summary>
    public byte[] ToPng() => PngWriter.Write(_pixels, Width, Height, Dpi);

    /// <summary>The picture as a JPEG file, which is smaller for pages with photographs. Transparent parts become white.</summary>
    /// <param name="quality">From 1, the smallest file, to 100, the best picture.</param>
    /// <exception cref="InvalidOperationException">The picture is wider or higher than the 65 535 pixels a JPEG file can have.</exception>
    public byte[] ToJpeg(int quality = 90)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, 100);
        if (Width > MostJpegSide || Height > MostJpegSide) throw new InvalidOperationException("A JPEG file has at most 65 535 pixels across and down. Use ToPng, or a lower resolution.");
        return JpegWriter.Write(_pixels, Width, Height, Dpi, quality);
    }
}
