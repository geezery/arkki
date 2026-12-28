namespace Arkki.Pdf.Reading;

// What a reader hands out besides pages, plain text and form fields: the document information, attachments, bookmarks,
// and text with positions.
public sealed partial class PdfReader
{
    /// <summary>The document information: title, author and the rest, as the file states them.</summary>
    public PdfInfo Info
    {
        get
        {
            var info = new PdfInfo();
            if (Resolve(_trailer.Get("Info")) is not PdfDict d) return info;
            string? Text(string key) => Resolve(d.Get(key)) is PdfString str ? Internal.PdfSerializer.DecodeText(str.Bytes) : null;
            info.Title = Text("Title"); info.Author = Text("Author"); info.Subject = Text("Subject");
            info.Keywords = Text("Keywords"); info.Creator = Text("Creator"); info.Producer = Text("Producer");
            info.CreationDate = ParseDate(Text("CreationDate"));
            info.ModificationDate = ParseDate(Text("ModDate"));
            return info;
        }
    }

    /// <summary>The natural language the catalog declares, such as "fi-FI"; null when none.</summary>
    public string? Language => Resolve(Catalog?.Get("Lang")) is PdfString s ? Internal.PdfSerializer.DecodeText(s.Bytes) : null;

    /// <summary>Parses a PDF date (D:YYYYMMDDHHmmSSOHH'mm'); null when absent or malformed.</summary>
    internal static DateTimeOffset? ParseDate(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string t = text.StartsWith("D:", StringComparison.Ordinal) ? text[2..] : text;
        int Part(int at, int len, int fallback) => t.Length >= at + len && int.TryParse(t.AsSpan(at, len), out int v) ? v : fallback;
        try
        {
            int year = Part(0, 4, -1);
            if (year < 1) return null;
            var offset = TimeSpan.Zero;
            if (t.Length > 14 && t[14] is '+' or '-')
            {
                int oh = Part(15, 2, 0), om = t.Length >= 20 ? Part(18, 2, 0) : 0;
                offset = new TimeSpan(oh, om, 0) * (t[14] == '-' ? -1 : 1);
            }
            return new DateTimeOffset(year, Part(4, 2, 1), Part(6, 2, 1), Part(8, 2, 0), Part(10, 2, 0), Part(12, 2, 0), offset);
        }
        catch (ArgumentException) { return null; }
    }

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
    /// What of a page (zero-based) could not be read: characters whose font does not say what they are, which text
    /// extraction gives as U+FFFD, content that could not be decoded, and pictures in a coding Arkki does not read.
    /// </summary>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does, or goes over a limit of <see cref="PdfReaderOptions"/>.</exception>
    public PdfReadReport GetReadReport(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        return new PdfReadReport(Issues(pageIndex));
    }

    /// <summary>What of the whole document could not be read; see <see cref="GetReadReport(int)"/>.</summary>
    /// <exception cref="InvalidDataException">A page holds more text than any real page does, or goes over a limit of <see cref="PdfReaderOptions"/>.</exception>
    public PdfReadReport GetReadReport() => new([.. Enumerable.Range(0, PageCount).SelectMany(Issues)]);

    private List<PdfReadIssue> Issues(int pageIndex)
    {
        var text = new TextExtractor(this);
        text.Extract(_pages[pageIndex]);
        var issues = new List<PdfReadIssue>();
        foreach (var why in text.Unreadable.GroupBy(m => m, StringComparer.Ordinal))
            issues.Add(new PdfReadIssue { Kind = PdfReadIssueKind.UnreadableContent, PageIndex = pageIndex, Count = why.Count(), Detail = why.Key });
        foreach (var (font, count) in text.Unknown)
            issues.Add(new PdfReadIssue { Kind = PdfReadIssueKind.UnknownCharacters, PageIndex = pageIndex, Count = count, FontName = font.Length == 0 ? null : font });
        foreach (var why in text.UnreadableImages.GroupBy(m => m.Value, StringComparer.Ordinal))
            issues.Add(new PdfReadIssue { Kind = PdfReadIssueKind.UnreadableImage, PageIndex = pageIndex, Count = why.Count(), Detail = why.Key });
        return issues;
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
