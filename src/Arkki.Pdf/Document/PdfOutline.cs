using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>The outline (bookmarks) viewers show beside the pages.</summary>
public sealed class PdfOutline
{
    private readonly List<PdfBookmark> _items = [];

    /// <summary>The top-level bookmarks.</summary>
    public IReadOnlyList<PdfBookmark> Items => _items;

    /// <summary>True when the file an outline came from asked viewers to show the bookmark panel.</summary>
    private bool _sourceShowsOnOpen;

    /// <summary>
    /// True when viewers should show the bookmark panel when the document opens: always for bookmarks made here, and
    /// for an opened file's own bookmarks only when that file asked for it.
    /// </summary>
    internal bool ShowsOnOpen => _sourceShowsOnOpen || _items.Any(i => i.Source is null);

    /// <summary>Takes over the outline of a file whose pages were all imported, in order, as <paramref name="pages"/>.</summary>
    internal void Import(PdfReader reader, IReadOnlyList<PdfPage> pages)
    {
        IReadOnlyList<PdfBookmarkInfo> bookmarks = reader.GetBookmarks();
        foreach (PdfBookmarkInfo info in bookmarks) _items.Add(PdfBookmark.Import(reader, info, pages));
        _sourceShowsOnOpen = bookmarks.Count > 0 && reader.OpensWithOutline;
    }

    /// <summary>Adds a top-level bookmark to <paramref name="page"/>, <paramref name="top"/> points from its top.</summary>
    public PdfBookmark Add(string title, PdfPage page, double top = 0)
    {
        ArgumentNullException.ThrowIfNull(page);
        var b = new PdfBookmark(title, page, top);
        _items.Add(b);
        return b;
    }
}
