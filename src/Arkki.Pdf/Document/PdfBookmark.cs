using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>A bookmark of the document outline: a title that opens a page, with bookmarks of its own under it.</summary>
public sealed class PdfBookmark
{
    private readonly List<PdfBookmark> _children = [];

    internal PdfBookmark(string title, PdfPage? page, double top)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title; Page = page; Top = top;
    }

    /// <summary>The text shown in the viewer's bookmark panel.</summary>
    public string Title { get; }
    /// <summary>The page the bookmark opens; null for a heading that only groups others.</summary>
    public PdfPage? Page { get; }

    /// <summary>Points from the top of the page that the bookmark scrolls to.</summary>
    public double Top { get; }

    /// <summary>True to show the bookmark's children when the document opens.</summary>
    public bool Open { get; set; }

    /// <summary>Nested bookmarks.</summary>
    public IReadOnlyList<PdfBookmark> Children => _children;

    /// <summary>Adds a bookmark under this one.</summary>
    public PdfBookmark Add(string title, PdfPage page, double top = 0)
    {
        ArgumentNullException.ThrowIfNull(page);
        var b = new PdfBookmark(title, page, top);
        _children.Add(b);
        return b;
    }

    /// <summary>The bookmark of an opened file this one was made from, and that file; null for a bookmark made here.</summary>
    internal PdfBookmarkInfo? Source { get; private init; }
    internal PdfReader? SourceReader { get; private init; }

    /// <summary>A bookmark of an opened file, with the bookmarks under it, pointing at the pages that were imported from it.</summary>
    internal static PdfBookmark Import(PdfReader reader, PdfBookmarkInfo info, IReadOnlyList<PdfPage> pages)
    {
        PdfPage? page = info.PageIndex is int i && i < pages.Count ? pages[i] : null;
        var b = new PdfBookmark(info.Title, page, info.Top) { Open = info.IsOpen, Source = info, SourceReader = reader };
        foreach (PdfBookmarkInfo child in info.Children) b._children.Add(Import(reader, child, pages));
        return b;
    }
}
