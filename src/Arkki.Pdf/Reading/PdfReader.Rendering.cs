namespace Arkki.Pdf.Reading;

// A page as a picture.
public sealed partial class PdfReader
{
    /// <summary>
    /// Draws a page (zero-based) as a picture, turned the way it is shown. It is made for ordinary documents, such as
    /// invoices, reports, forms and scans, from any program. What could not be drawn as the file has it is listed in
    /// <see cref="PdfPageImage.Issues"/>. The same file gives the same pixels on every machine.
    /// </summary>
    /// <param name="pageIndex">The page, counted from zero.</param>
    /// <param name="options">The size, the background and more; null for the whole page on white at 96 pixels to the inch.</param>
    /// <exception cref="ArgumentException"><see cref="PdfRenderOptions.Area"/> has no size or lies outside the page.</exception>
    /// <param name="cancellationToken">Stops the drawing: a service that draws files from strangers gives each page a time it may take.</param>
    /// <exception cref="InvalidDataException">The picture would have more pixels than <see cref="PdfRenderOptions.MaxPixels"/>, the page asks for more work or memory than any real page does, or it goes over a limit of <see cref="PdfReaderOptions"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public PdfPageImage RenderPage(int pageIndex, PdfRenderOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        cancellationToken.ThrowIfCancellationRequested();
        return Rendering.PagePicture.Draw(this, pageIndex, options ?? new PdfRenderOptions(), cancellationToken);
    }
}
