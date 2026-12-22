using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Finds text across the runs and lines of a page. The page is laid out as one text in reading order, and again column
/// by column (see <see cref="TextLines"/>); each is folded as the options ask, white space to one space, and searched
/// letter by letter. What both find is reported once.
/// </summary>
internal sealed class TextSearch
{
    // Between texts that do not continue each other. It is not a character, so no page or query has it.
    private const char Apart = '\uFFFF';

    private readonly PdfTextSearchOptions _options;
    private readonly string _query;

    public TextSearch(string text, PdfTextSearchOptions? options)
    {
        ArgumentNullException.ThrowIfNull(text);
        _options = options ?? new PdfTextSearchOptions();
        _query = Fold(text, []).Trim(' ');
        if (_query.Length == 0) throw new ArgumentException("Give a text to look for: this one is empty or only white space.", nameof(text));
    }

    public List<PdfTextMatch> Find(int pageIndex, IReadOnlyList<PdfTextRun> runs)
    {
        var lines = new TextLines(runs);
        var found = new SortedDictionary<(int Run, int Char, int EndRun, int EndChar), PdfTextMatch>();
        var page = new PageText();
        for (int i = 0; i < lines.Lines.Count; i++)
        {
            TextLines.Line line = lines.Lines[i];
            if (i > 0) page.Break(lines.GoesOn(i - 1) ? '\n' : Apart);
            page.Add(line, 0, line.Runs.Count);
        }
        Search(page, pageIndex, found);

        var columns = new PageText();
        foreach (List<TextLines.Piece> block in lines.Blocks())
        {
            for (int i = 0; i < block.Count; i++)
            {
                columns.Break(i == 0 ? Apart : '\n');
                columns.Add(block[i].Line, block[i].From, block[i].To);
            }
        }
        Search(columns, pageIndex, found);
        return [.. found.Values];
    }

    private void Search(PageText page, int pageIndex, SortedDictionary<(int, int, int, int), PdfTextMatch> found)
    {
        var origins = new List<int>();
        string text = Fold(page.Text, origins);
        for (int at = text.IndexOf(_query, StringComparison.Ordinal); at >= 0;)
        {
            int end = at + _query.Length;
            // A letter whose accent follows as a character of its own is another letter: "a" is not in "ä".
            bool splitsLetter = _options.IgnoreCharacterForms && end < text.Length && UnicodeFolding.CombiningClass(CodePointAt(text, end)) != 0;
            if (splitsLetter || (_options.WholeWords && !(IsBoundary(text, at) && IsBoundary(text, end))))
            {
                at = text.IndexOf(_query, at + 1, StringComparison.Ordinal);
                continue;
            }
            page.Report(origins[at], origins[end - 1], pageIndex, found);
            at = text.IndexOf(_query, end, StringComparison.Ordinal);
        }
    }

    /// <summary>The text as it is compared; <paramref name="origins"/> gets the index each of its characters came from.</summary>
    private string Fold(string text, List<int> origins)
    {
        var from = new List<int>();
        string s = text;
        if (_options.IgnoreCharacterForms) s = UnicodeFolding.Decompose(text, from);
        // Case is mapped one character to one, by Unicode's simple mapping, so indexes stay true.
        if (_options.IgnoreCase) s = s.ToUpperInvariant();
        var folded = new StringBuilder(s.Length);
        bool afterSpace = false;
        for (int i = 0; i < s.Length; i++)
        {
            bool white = char.IsWhiteSpace(s[i]);
            if (white && afterSpace) continue;
            folded.Append(white ? ' ' : s[i]);
            afterSpace = white;
            origins.Add(_options.IgnoreCharacterForms ? from[i] : i);
        }
        return folded.ToString();
    }

    /// <summary>True when no word runs across this place in the text.</summary>
    private static bool IsBoundary(string text, int at)
    {
        if (at <= 0 || at >= text.Length) return true;
        int before = at >= 2 && char.IsLowSurrogate(text[at - 1]) && char.IsHighSurrogate(text[at - 2]) ? at - 2 : at - 1;
        return !(IsWord(text, before) && IsWord(text, at));
    }

    private static bool IsWord(string text, int at) => CharUnicodeInfo.GetUnicodeCategory(text, at) is
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter
        or UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber
        or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation;

    private static int CodePointAt(string text, int at) =>
        char.IsHighSurrogate(text[at]) && at + 1 < text.Length && char.IsLowSurrogate(text[at + 1]) ? char.ConvertToUtf32(text[at], text[at + 1]) : text[at];

    /// <summary>Lines of runs as one text, remembering which run and line each character came from.</summary>
    private sealed class PageText
    {
        private readonly StringBuilder _text = new();
        private string? _done;

        /// <summary>
        /// The text so far, made once: a matched character is then found at once, where a builder of many chunks
        /// walks them for each one.
        /// </summary>
        public string Text => _done ??= _text.ToString();
        // For each stretch of the text that is a run: where it starts, the run, its number in reading order, and its line's.
        private readonly List<(int Start, PdfTextRun Run, int Number, int Line)> _runs = [];
        private int _line = -1;

        public void Break(char with) { _done = null; _text.Append(with); }

        public void Add(TextLines.Line line, int from, int to)
        {
            _done = null;
            _line++;
            for (int i = from; i < to; i++)
            {
                if (i > from && TextLines.SpaceBefore(line, i)) _text.Append(' ');
                _runs.Add((_text.Length, line.Runs[i].Run, line.First + i, _line));
                // The mark that keeps texts apart must not come from the page.
                _text.Append(line.Runs[i].Run.Text.Replace(Apart, '\uFFFD'));
            }
        }

        /// <summary>Makes the match from its first to its last character, unless it was found already.</summary>
        public void Report(int first, int last, int pageIndex, SortedDictionary<(int, int, int, int), PdfTextMatch> found)
        {
            // A character outside the basic plane is two; the match's last one is given by its first half.
            string text = Text;
            if (char.IsHighSurrogate(text[last]) && last + 1 < text.Length && char.IsLowSurrogate(text[last + 1])) last++;
            int from = At(first), to = At(last);
            var key = (_runs[from].Number, first - _runs[from].Start, _runs[to].Number, last - _runs[to].Start);
            if (found.ContainsKey(key)) return;
            var boxes = new List<PdfBox>();
            for (int i = from, line = -1; i <= to; i++)
            {
                var (start, run, _, itsLine) = _runs[i];
                int a = Math.Max(0, first - start), b = Math.Min(run.Text.Length, last + 1 - start);
                if (b <= a) continue;
                PdfBox box = a == 0 && b == run.Text.Length ? run.Box : run.Slice(a, b - a).Box;
                if (itsLine == line) boxes[^1] = boxes[^1].Union(box);
                else boxes.Add(box);
                line = itsLine;
            }
            found.Add(key, new PdfTextMatch(pageIndex, text.Substring(first, last + 1 - first), boxes));
        }

        /// <summary>The run a character lies in: a match starts and ends with a visible character, so there is one.</summary>
        private int At(int index)
        {
            int low = 0, high = _runs.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (_runs[middle].Start <= index) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }
}
