namespace Arkki.Pdf.Reading;

// What a reader hands out besides pages, text and form fields: attachments, bookmarks, and text with positions.
public sealed partial class PdfReader
{
    /// <summary>
    /// The files embedded in the document, in the order the file lists them: each with its name, description, MIME
    /// type and relationship to the document. An attachment's bytes are read when its
    /// <see cref="PdfAttachment.Data"/> is first asked for.
    /// </summary>
    /// <exception cref="InvalidDataException">The list of attachments is damaged.</exception>
    public IReadOnlyList<PdfAttachment> GetAttachments() => AttachmentReader.Read(this);

    /// <summary>
    /// The document's outline: the top-level bookmarks, each with its title, the page it opens and the bookmarks
    /// under it. Empty when the document has none.
    /// </summary>
    /// <exception cref="InvalidDataException">The outline is damaged.</exception>
    public IReadOnlyList<PdfBookmarkInfo> GetBookmarks() => new OutlineReader(this).Read();

    /// <summary>True when the file asks viewers to show the bookmark panel when it opens.</summary>
    internal bool OpensWithOutline => Resolve(Catalog?.Get("PageMode")) is PdfName { Encoded: "UseOutlines" };

    /// <summary>
    /// The text of a page (zero-based) as runs with the boxes they cover, in drawing order. A run is text written in
    /// one go on one line: a word or a line of a paragraph, a table cell. The boxes are in the coordinates the page's
    /// canvas draws in (see <see cref="PdfTextRun"/>), so text that is turned, or drawn on a page whose visible area
    /// does not start at the sheet's corner, still gets the box it shows in.
    /// </summary>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does.</exception>
    public IReadOnlyList<PdfTextRun> ExtractTextRuns(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        return new TextExtractor(this).ExtractRuns(_pages[pageIndex]);
    }

    /// <summary>
    /// Finds every place <paramref name="text"/> is written on a page (zero-based) and returns each as a run holding
    /// just the found text and its box: for putting a signature field next to "Signature:", say. The text is looked
    /// for inside each run of <see cref="ExtractTextRuns"/>, so it is found when it lies on one line; letters are
    /// compared one by one, with or without regard to case.
    /// <para>Use this for a short label that is written in one go. For text that the page may draw in several pieces or
    /// wrap onto the next line, for a whole document, or for whole words, use
    /// <see cref="SearchText(int, string, PdfTextSearchOptions?)"/>.</para>
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty.</exception>
    public IReadOnlyList<PdfTextRun> FindText(int pageIndex, string text, bool ignoreCase = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        var found = new List<PdfTextRun>();
        StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (PdfTextRun run in ExtractTextRuns(pageIndex))
        {
            for (int at = run.Text.IndexOf(text, comparison); at >= 0; at = run.Text.IndexOf(text, at + text.Length, comparison))
                found.Add(run.Slice(at, text.Length));
        }
        return found;
    }
}
