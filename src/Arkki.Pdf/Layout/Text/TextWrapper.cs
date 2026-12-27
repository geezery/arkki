using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>One wrapped line: its pieces, and whether it ends a paragraph (a '\n' or the end of the text).</summary>
internal sealed record WrappedLine(List<TextPiece> Pieces, bool EndsParagraph)
{
    /// <summary>True when a tab positioned part of the line; such a line is set from the left edge and never stretched.</summary>
    public bool HasTab { get; init; }

    /// <summary>How many kept spaces end the line where it wrapped: they hang, so aligning the line does not count them.</summary>
    public int HangingSpaces { get; init; }

    /// <summary>The width of <see cref="HangingSpaces"/>.</summary>
    public double HangingWidth { get; init; }

    /// <summary>True when the line broke inside a word, which goes on at the start of the next line.</summary>
    public bool SplitsWord { get; init; }

    /// <summary>True when the line ends in a hyphen that was added where the word broke.</summary>
    public bool AddedHyphen { get; init; }
}

/// <summary>The lines of a whole block of text, which its parts on several pages share.</summary>
internal sealed class WrappedLines : List<WrappedLine>
{
    // Made when it is first asked for: most text is measured and never drawn in a direction of its own.
    private Dictionary<TextDirection, LineLevels?[]?>? _levels;

    /// <summary>The directions of the lines' characters, worked out once; see <see cref="LineLevels.Of"/>.</summary>
    public LineLevels?[]? LevelsFor(TextDirection direction)
    {
        _levels ??= [];
        if (!_levels.TryGetValue(direction, out LineLevels?[]? known)) _levels.Add(direction, known = LineLevels.Of(this, direction));
        return known;
    }
}

internal static class TextWrapper
{
    internal const char SoftHyphen = '\u00AD';
    private const double Epsilon = 0.001;

    /// <summary>
    /// Greedy line breaking at spaces. A word that does not fit is hyphenated at a soft hyphen or a point the
    /// <paramref name="hyphenator"/> gives; a word longer than the line with no such point is broken by character.
    /// A line is a list of pieces, each in one style and font; adjacent text set the same way is one piece.
    /// Runs of spaces collapse to one, and '\n' starts a new line. With <paramref name="tabs"/> a tab character
    /// moves to the next stop; without them it is a character like any other, as it always was. With
    /// <paramref name="keepSpaces"/> no space collapses, and those a line wraps after stay at its end.
    /// </summary>
    public static WrappedLines Wrap(IReadOnlyList<TextSpan> spans, double width, IHyphenator? hyphenator = null, IReadOnlyList<TabStop>? tabs = null, bool keepSpaces = false)
    {
        if (OneLine(spans, width, tabs is { Count: > 0 }, keepSpaces) is { } whole) return whole;
        var lines = new WrappedLines();
        var line = new List<TextPiece>();
        double lineWidth = 0;
        var word = new List<TextPiece>();
        double wordWidth = 0;
        int wordLength = 0;
        var softBreaks = new List<int>(); // positions in the word (soft hyphens removed) where it may break
        TextSpan? space = null; // the span of the space waiting before the next word
        var chars = new StringBuilder();
        TextSpan? charsSpan = null;
        var runs = new List<(string Text, PdfFont Font)>();
        bool hasTab = false;
        int openTab = -1;      // index in the line of a right-aligned tab whose gap is not known yet
        double openStop = 0;
        int hanging = 0;       // kept spaces since the last word on the line, and their width
        double hangingWidth = 0;
        bool full = false;     // a kept space did not fit: whatever follows goes on the next line

        void CloseTab()
        {
            if (openTab < 0) return;
            // What follows a right-aligned tab ends at the stop; text too long for that starts where the tab was.
            double gap = Math.Max(0, openStop - lineWidth);
            line[openTab] = line[openTab] with { Gap = gap };
            lineWidth += gap;
            openTab = -1;
        }

        void NewLine(bool endsParagraph, bool splitsWord = false, bool addedHyphen = false)
        {
            CloseTab();
            lines.Add(new WrappedLine(line, endsParagraph)
            {
                HasTab = hasTab, HangingSpaces = endsParagraph ? 0 : hanging, HangingWidth = endsParagraph ? 0 : hangingWidth,
                SplitsWord = splitsWord, AddedHyphen = addedHyphen,
            });
            line = [];
            lineWidth = 0;
            hasTab = false;
            EndSpaces();
            full = false;
        }

        void EndSpaces() => (hanging, hangingWidth) = (0, 0);

        // A kept space takes its place at once; one that would pass the right edge fills the line instead.
        void KeepSpace(TextSpan span)
        {
            PdfFont font = TextRuns.FontFor(span.Style, ' ');
            double w = TextRuns.Width(font, span.Style, " ");
            if (full || lineWidth + w > width + Epsilon) { full = line.Count > 0; return; }
            Append(line, " ", span.Style, font, span.Target);
            lineWidth += w;
            hanging++;
            hangingWidth += w;
        }

        void EndChars()
        {
            if (chars.Length == 0) return;
            string text = chars.ToString();
            chars.Clear();
            TextStyle style = charsSpan!.Style;
            runs.Clear();
            TextRuns.Split(style, text, runs);
            foreach (var (part, font) in runs)
            {
                Append(word, part, style, font, charsSpan.Target);
                wordWidth += TextRuns.Width(font, style, part);
            }
        }

        void EndWord()
        {
            EndChars();
            if (word.Count == 0) { softBreaks.Clear(); return; }
            // Kerning and ligatures reach across the parts a word was collected in, so the whole is measured again.
            if (word.Exists(p => p.IsShaped)) wordWidth = Measure(word);
            List<int>? breaks = null;
            while (true)
            {
                PdfFont? spaceFont = space is not null && line.Count > 0 ? TextRuns.FontFor(space.Style, ' ') : null;
                double spaceWidth = spaceFont is not null ? TextRuns.Width(spaceFont, space!.Style, " ") : 0;
                if (!full && lineWidth + spaceWidth + wordWidth <= width + Epsilon)
                {
                    EndSpaces();
                    if (spaceWidth > 0) Append(line, " ", space!.Style, spaceFont!, space.Target);
                    foreach (TextPiece piece in word) Append(line, piece.Text, piece.Style, piece.Font, piece.Link);
                    lineWidth += spaceWidth + wordWidth;
                    break;
                }
                breaks ??= BreakPoints(word, softBreaks, hyphenator);
                if (!full && TrySplit(word, breaks, width - lineWidth - spaceWidth, out var head, out var tail, out int at, out bool hyphen))
                {
                    EndSpaces();
                    if (spaceWidth > 0) Append(line, " ", space!.Style, spaceFont!, space.Target);
                    foreach (TextPiece piece in head) Append(line, piece.Text, piece.Style, piece.Font, piece.Link);
                    NewLine(endsParagraph: false, splitsWord: true, addedHyphen: hyphen);
                    word = tail;
                    wordWidth = Measure(tail);
                    breaks = breaks.Where(b => b > at).Select(b => b - at).ToList();
                    space = null;
                    continue;
                }
                if (line.Count > 0) { NewLine(endsParagraph: false); continue; }
                BreakLongWord();
                break;
            }
            word = [];
            wordWidth = 0;
            wordLength = 0;
            softBreaks.Clear();
            space = null;
        }

        void BreakLongWord()
        {
            // Hard-break an over-long word, character by character, across its pieces.
            foreach (TextPiece piece in word)
            {
                bool shaped = piece.IsShaped;
                foreach (char c in piece.Text)
                {
                    string s = c.ToString();
                    double alone = piece.Measure(s), w = alone;
                    // In a shaped style a character's width depends on its neighbour: measure what it adds.
                    if (shaped && line.Count > 0 && line[^1].Continues(piece.Style, piece.Font, piece.Link))
                        w = piece.Measure(line[^1].Text + s) - line[^1].Width;
                    if (line.Count > 0 && lineWidth + w > width + Epsilon) { NewLine(endsParagraph: false, splitsWord: true); w = alone; }
                    Append(line, s, piece.Style, piece.Font, piece.Link);
                    lineWidth += w;
                }
            }
        }

        // Moves to the next tab stop; false when no stop lies to the right, and the tab is a space.
        bool Tab(TextSpan span)
        {
            CloseTab();
            TabStop? stop = null;
            double position = 0;
            foreach (TabStop candidate in tabs!)
            {
                position = Math.Min(candidate.Position, width);
                if (position > lineWidth + Epsilon) { stop = candidate; break; }
            }
            if (stop is null) return false;
            PdfFont font = TextRuns.FontFor(span.Style, stop.Leader is null ? ' ' : stop.Leader[0]);
            bool right = stop.Align == TabAlign.Right;
            line.Add(new TextPiece("", span.Style, font, span.Target) { Gap = right ? 0 : position - lineWidth, Leader = stop.Leader });
            hasTab = true;
            EndSpaces();
            if (right) { openTab = line.Count - 1; openStop = position; }
            else lineWidth = position;
            return true;
        }

        bool tabbed = tabs is { Count: > 0 };
        foreach (TextSpan span in spans)
        {
            foreach (char c in span.Text)
            {
                if (c == '\n')
                {
                    EndWord();
                    NewLine(endsParagraph: true);
                    space = null;
                }
                else if (c == ' ')
                {
                    EndWord();
                    if (keepSpaces) KeepSpace(span);
                    else if (line.Count > 0) space ??= span;
                }
                else if (c == '\t' && tabbed)
                {
                    EndWord();
                    if (Tab(span)) space = null;
                    else if (keepSpaces) KeepSpace(span);
                    else if (line.Count > 0) space ??= span;
                }
                else if (c == SoftHyphen)
                {
                    if (wordLength > 0 && !softBreaks.Contains(wordLength)) softBreaks.Add(wordLength);
                }
                else
                {
                    if (charsSpan is null || (!ReferenceEquals(charsSpan, span) && (charsSpan.Style != span.Style || !Equals(charsSpan.Target, span.Target)))) { EndChars(); charsSpan = span; }
                    chars.Append(c);
                    wordLength++;
                }
            }
            EndChars();
        }
        EndWord();
        NewLine(endsParagraph: true);
        return lines;
    }

    /// <summary>
    /// The commonest text there is, as the cell of a table has it: one span in one font that fits on one line as it
    /// stands. It is the line the loop above would make, word by word, without the words; null when anything in the
    /// text needs that loop, or the line is so nearly full that the loop has to say.
    /// </summary>
    private static WrappedLines? OneLine(IReadOnlyList<TextSpan> spans, double width, bool tabbed, bool keepSpaces)
    {
        if (spans.Count != 1 || keepSpaces) return null;
        TextSpan span = spans[0];
        string text = span.Text;
        // Spaces at the ends are dropped and several in a row are one, which the loop does.
        if (text.Length == 0 || text[0] == ' ' || text[^1] == ' ') return null;
        int spaces = 0;
        for (int i = 1; i < text.Length; i++)
        {
            char c = text[i];
            if (c == ' ') { if (text[i - 1] == ' ') return null; spaces++; }
            else if (c is '\n' or SoftHyphen || c == '\t' && tabbed) return null;
        }
        if (text[0] is '\n' or SoftHyphen || text[0] == '\t' && tabbed || Fonts.BidiText.Needed(text)) return null;
        TextStyle style = span.Style;
        PdfFont font = style.Font;
        if (style.Family.Fallbacks.Count > 0)
        {
            // Every character, the spaces too, in the one font: each is chosen by itself, as the loop chooses them.
            font = TextRuns.FontFor(style, char.IsSurrogate(text[0]) ? char.ConvertToUtf32(text, 0) : text[0]);
            foreach (Rune r in text.EnumerateRunes())
                if (!ReferenceEquals(TextRuns.FontFor(style, r.Value), font)) return null;
        }
        // The loop adds up the widths of the words; with kerning that is not the width of the whole where a pair
        // reaches over a space. No pair moves a letter half its size, so a line with that much room is not in doubt.
        double room = style.Shaped ? spaces * 0.5 * style.InkSize + 0.01 : 0.01;
        if (!(TextRuns.Width(font, style, text) + room <= width)) return null;
        return [new WrappedLine([new TextPiece(text, style, font, span.Target)], true)];
    }

    private static List<int> BreakPoints(List<TextPiece> word, List<int> softBreaks, IHyphenator? hyphenator)
    {
        string text = string.Concat(word.Select(p => p.Text));
        IEnumerable<int> points = softBreaks.Count > 0 || hyphenator is null
            ? softBreaks
            : hyphenator.BreakPoints(text) ?? [];
        // A compound's own hyphen ("work-order") is always a break point.
        var own = Enumerable.Range(1, Math.Max(0, text.Length - 1)).Where(i => text[i - 1] == '-' && char.IsLetterOrDigit(text[i]) && i > 1);
        return points.Concat(own).Where(p => p > 0 && p < text.Length).Distinct().Order().ToList();
    }

    /// <summary>Splits the word at the last break point whose head plus a hyphen fits in <paramref name="room"/>.</summary>
    private static bool TrySplit(List<TextPiece> word, List<int> breaks, double room,
        out List<TextPiece> head, out List<TextPiece> tail, out int at, out bool hyphen)
    {
        for (int i = breaks.Count - 1; i >= 0; i--)
        {
            (head, tail) = SplitAt(word, breaks[i]);
            TextPiece last = head[^1];
            // After the word's own hyphen, no second one. The hyphen is set as the letter before it, in a font that has one.
            hyphen = !last.Text.EndsWith('-');
            if (hyphen)
                Append(head, "-", last.Style, last.Font.Face.HasGlyph('-') ? last.Font : TextRuns.FontFor(last.Style, '-'), last.Link);
            if (Measure(head) <= room + Epsilon) { at = breaks[i]; return true; }
        }
        head = tail = [];
        at = 0;
        hyphen = false;
        return false;
    }

    private static (List<TextPiece> Head, List<TextPiece> Tail) SplitAt(List<TextPiece> word, int index)
    {
        var head = new List<TextPiece>();
        var tail = new List<TextPiece>();
        int seen = 0;
        foreach (TextPiece piece in word)
        {
            int cut = Math.Clamp(index - seen, 0, piece.Text.Length);
            if (cut > 0) head.Add(piece with { Text = piece.Text[..cut] });
            if (cut < piece.Text.Length) tail.Add(piece with { Text = piece.Text[cut..] });
            seen += piece.Text.Length;
        }
        return (head, tail);
    }

    private static double Measure(List<TextPiece> pieces) => pieces.Sum(p => p.Width);

    private static void Append(List<TextPiece> pieces, string text, TextStyle style, PdfFont font, TextLink? link)
    {
        if (pieces.Count > 0 && pieces[^1].Continues(style, font, link)) pieces[^1] = pieces[^1] with { Text = pieces[^1].Text + text };
        else pieces.Add(new TextPiece(text, style, font, link));
    }
}
