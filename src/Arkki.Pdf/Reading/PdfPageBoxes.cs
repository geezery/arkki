namespace Arkki.Pdf.Reading;

/// <summary>
/// The boxes of a page, which say what each part of a sheet is for: a printer cuts at the trim box, a viewer shows the
/// crop box. They are in PDF user space, y up, before the page's rotation. A box the file leaves out has the value the
/// standard gives it (ISO 32000-2, 14.11.2), and every box is cut to the media box.
/// </summary>
public sealed class PdfPageBoxes
{
    private readonly double _canvasLeft, _canvasTop;

    internal PdfPageBoxes(double[]? media, double[]? crop, double[]? bleed, double[]? trim, double[]? art, double[] canvas, int rotation)
    {
        // US Letter is what the reader takes for a page without a media box, which the standard requires.
        MediaBox = Rectangle(media) ?? new PdfRectangle(0, 0, 612, 792);
        CropBox = Within(crop, MediaBox);
        BleedBox = Within(bleed, CropBox);
        TrimBox = Within(trim, CropBox);
        ArtBox = Within(art, CropBox);
        Rotation = rotation;
        (_canvasLeft, _canvasTop) = (Math.Min(canvas[0], canvas[2]), Math.Max(canvas[1], canvas[3]));
    }

    /// <summary>The whole sheet the page is printed on.</summary>
    public PdfRectangle MediaBox { get; }

    /// <summary>The visible page: what a viewer shows and the canvas covers. The media box when the file gives none.</summary>
    public PdfRectangle CropBox { get; }

    /// <summary>What a printer needs, with the bleed that is cut away. The crop box when the file gives none.</summary>
    public PdfRectangle BleedBox { get; }

    /// <summary>The finished page after cutting. The crop box when the file gives none.</summary>
    public PdfRectangle TrimBox { get; }

    /// <summary>The page's meaningful content, as its maker states it. The crop box when the file gives none.</summary>
    public PdfRectangle ArtBox { get; }

    /// <summary>How viewers turn the page, clockwise: 0, 90, 180 or 270 degrees. The boxes are of the page before that.</summary>
    public int Rotation { get; }

    /// <summary>
    /// A rectangle of this page, such as <see cref="TrimBox"/>, in the page's canvas coordinates. What lies outside the
    /// visible page gets coordinates below zero or beyond its size.
    /// </summary>
    public PdfBox ToCanvas(PdfRectangle rectangle) =>
        PdfBox.FromCorners(rectangle.Left - _canvasLeft, _canvasTop - rectangle.Top, rectangle.Right - _canvasLeft, _canvasTop - rectangle.Bottom);

    private static PdfRectangle? Rectangle(double[]? box)
    {
        if (box is null || !box.All(double.IsFinite)) return null;
        var r = new PdfRectangle(Math.Min(box[0], box[2]), Math.Min(box[1], box[3]), Math.Max(box[0], box[2]), Math.Max(box[1], box[3]));
        return r.Width > 0 && r.Height > 0 ? r : null;
    }

    /// <summary>The box cut to the media box; the default when there is none, or none of it lies on the sheet.</summary>
    private PdfRectangle Within(double[]? box, PdfRectangle otherwise)
    {
        if (Rectangle(box) is not { } r) return otherwise;
        var cut = new PdfRectangle(Math.Max(r.Left, MediaBox.Left), Math.Max(r.Bottom, MediaBox.Bottom), Math.Min(r.Right, MediaBox.Right), Math.Min(r.Top, MediaBox.Top));
        return cut.Width > 0 && cut.Height > 0 ? cut : otherwise;
    }
}
