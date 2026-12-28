using Arkki.Pdf.Rendering;

namespace Arkki.Pdf.Reading;

/// <summary>A page as a picture, made by <see cref="PdfReader.RenderPage"/>.</summary>
public sealed class PdfPageImage
{
    private const int MostJpegSide = 65_535;

    private readonly byte[] _pixels;

    internal PdfPageImage(byte[] pixels, int width, int height, double dpi, IReadOnlyList<PdfRenderIssue> issues) =>
        (_pixels, Width, Height, Dpi, Issues) = (pixels, width, height, dpi, issues);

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
