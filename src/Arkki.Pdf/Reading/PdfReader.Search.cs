namespace Arkki.Pdf.Reading;

// Text in reading order: lines, the text of a part of a page, and search across runs and lines.
public sealed partial class PdfReader
{
    /// <summary>
    /// Finds every place a text is written in the document, page by page and from the top of each page down. The text
    /// is found also when the page draws it in several pieces or wraps it onto the next line: white space in
    /// <paramref name="text"/> matches any white space, a line break and the gap between two pieces included, and
    /// white space at its ends is ignored. Text that wraps inside a column is found as well as text across the page.
    /// <para>A text is not found across two pages, nor when a word in it is divided with a hyphen at the end of a
    /// line. A page whose content cannot be decoded holds no text.</para>
    /// </summary>
    /// <param name="text">What to look for.</param>
    /// <param name="options">How letters are compared; null compares them exactly.</param>
    /// <returns>The matches; none overlaps another that reads the same way.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty or only white space.</exception>
    /// <exception cref="InvalidDataException">A page holds more text than any real page does, or is damaged.</exception>
    public IReadOnlyList<PdfTextMatch> SearchText(string text, PdfTextSearchOptions? options = null)
    {
        var search = new TextSearch(text, options);
        var found = new List<PdfTextMatch>();
        for (int i = 0; i < PageCount; i++) found.AddRange(search.Find(i, ExtractTextRuns(i)));
        return found;
    }

    /// <summary>Finds every place a text is written on one page (zero-based), as <see cref="SearchText(string, PdfTextSearchOptions?)"/> does.</summary>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty or only white space.</exception>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does, or is damaged.</exception>
    public IReadOnlyList<PdfTextMatch> SearchText(int pageIndex, string text, PdfTextSearchOptions? options = null) =>
        new TextSearch(text, options).Find(pageIndex, ExtractTextRuns(pageIndex));

    /// <summary>
    /// The text of a page (zero-based) as lines in reading order, from top to bottom, whatever order the file draws it
    /// in. Text on one baseline is one line, read from left to right.
    /// <para>Columns are not told apart: two columns of prose side by side give lines that run across both, as a label
    /// and its amount on an invoice should. To read one column, ask for its part of the page with
    /// <see cref="ExtractText(int, PdfBox)"/>, or take <see cref="PdfTextLine.Runs"/>, whose boxes tell the columns
    /// apart. Text written in another direction than most of the page, such as a watermark, comes last.</para>
    /// </summary>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does, or is damaged.</exception>
    public IReadOnlyList<PdfTextLine> GetTextLines(int pageIndex) => new TextLines(ExtractTextRuns(pageIndex)).ToPublic();

    /// <summary>
    /// The text inside a rectangle of a page (zero-based), in lines from top to bottom separated by line breaks: one
    /// box of a form, one column of a page. A character belongs to it when its middle lies inside. Empty when there
    /// is no text there.
    /// </summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="area">The rectangle, in the page's canvas coordinates (see <see cref="PdfBox"/>).</param>
    /// <exception cref="ArgumentException">The rectangle's width or height is negative, or a number is not finite.</exception>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does, or is damaged.</exception>
    public string ExtractText(int pageIndex, PdfBox area)
    {
        if (!double.IsFinite(area.X + area.Y + area.Width + area.Height) || area.Width < 0 || area.Height < 0)
            throw new ArgumentException($"{area} is not a rectangle: give finite numbers, and a width and a height that are not negative.", nameof(area));
        var inside = new List<PdfTextRun>();
        foreach (PdfTextRun run in ExtractTextRuns(pageIndex))
        {
            bool Inside(int i)
            {
                var (x, y) = run.CenterOf(i);
                return x >= area.X && x <= area.Right && y >= area.Y && y <= area.Bottom;
            }
            // The stretches of the run that lie inside, without the spaces at their ends.
            for (int i = 0; i < run.Text.Length; i++)
            {
                if (char.IsWhiteSpace(run.Text[i]) || !Inside(i)) continue;
                int end = i + 1, last = end;
                while (end < run.Text.Length && Inside(end)) if (!char.IsWhiteSpace(run.Text[end++])) last = end;
                inside.Add(i == 0 && last == run.Text.Length ? run : run.Slice(i, last - i));
                i = end;
            }
        }
        return string.Join('\n', new TextLines(inside).ToPublic().Select(l => l.Text));
    }
}
