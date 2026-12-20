namespace Arkki.Pdf.Reading;

/// <summary>A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it.</summary>
public sealed class PdfBookmarkInfo
{
    internal PdfBookmarkInfo(string title, int? pageIndex, double top, bool isOpen, IReadOnlyList<PdfBookmarkInfo> children)
    {
        Title = title; PageIndex = pageIndex; Top = top; IsOpen = isOpen; Children = children;
    }

    /// <summary>The text shown in the viewer's bookmark panel.</summary>
    public string Title { get; }

    /// <summary>
    /// The zero-based page the bookmark opens; null for a heading that only groups others, and for a bookmark that
    /// does something else, such as opening a web address.
    /// </summary>
    public int? PageIndex { get; }

    /// <summary>Points from the top of the page that the bookmark scrolls to; 0 when it names no position.</summary>
    public double Top { get; }

    /// <summary>True when the bookmark's children show when the document opens.</summary>
    public bool IsOpen { get; }

    /// <summary>Nested bookmarks.</summary>
    public IReadOnlyList<PdfBookmarkInfo> Children { get; }

    /// <summary>The outline item as the file has it, for carrying its colour, style and action to a saved copy.</summary>
    internal PdfDict? Item { get; init; }

    /// <summary>The destination as an explicit array ([page /XYZ left top zoom] and its kin), a named one looked up.</summary>
    internal PdfArray? Destination { get; init; }
}
