namespace Arkki.Pdf.Layout;

/// <summary>
/// Makes the bookmarks of a document from its headings as they are drawn: each under the nearest heading above it of a
/// lower level, at the page and the place where it stands.
/// </summary>
internal sealed class HeadingBookmarks(PdfDocument document, int deepest)
{
    private readonly PdfBookmark?[] _open = new PdfBookmark?[7];

    public void Add(int level, string title, PdfPage page, double top)
    {
        string name = title.ReplaceLineEndings(" ").Trim();
        if (level > deepest || name.Length == 0) return;
        PdfBookmark? above = null;
        for (int l = level - 1; l >= 1 && above is null; l--) above = _open[l];
        _open[level] = above is null ? document.Outline.Add(name, page, Math.Max(0, top)) : above.Add(name, page, Math.Max(0, top));
        Array.Clear(_open, level + 1, _open.Length - level - 1);
    }
}
