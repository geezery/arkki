using System.Text;
using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Turns text as it is seen, from left to right, back into the order it is read in, when Hebrew or Arabic is in it. A page
/// does not say which way a line runs, so its punctuation and the letters of the page tell.
/// </summary>
internal static class ReadingOrder
{
    private enum Kind { Neutral, Number, ToRight, ToLeft }

    /// <summary>True for a vowel sign or another mark of Hebrew or Arabic, which is drawn before its letter when read from the left.</summary>
    public static bool IsRightToLeftMark(string text)
    {
        foreach (Rune r in text.EnumerateRunes())
            if (r.Value is < 0x590 or > 0xFFFF || !IsBlock(r.Value) || UnicodeRanges.BidiClassOf(r.Value) != BidiClass.NSM) return false;
        return text.Length > 0;
    }

    private static bool IsBlock(int c) => c is <= 0x8FF or >= 0xFB1D and <= 0xFDFF or >= 0xFE70 and <= 0xFEFC;

    private static Kind KindOf(string text)
    {
        var kind = Kind.Neutral;
        foreach (Rune r in text.EnumerateRunes())
        {
            Kind own = UnicodeRanges.BidiClassOf(r.Value) switch
            {
                BidiClass.R or BidiClass.AL => Kind.ToLeft,
                BidiClass.L => Kind.ToRight,
                BidiClass.EN or BidiClass.AN => Kind.Number,
                BidiClass.NSM when IsBlock(r.Value) && r.Value >= 0x590 => Kind.ToLeft,
                _ => Kind.Neutral,
            };
            if (own > kind) kind = own;
        }
        return kind;
    }

    /// <summary>
    /// Cuts a run of glyphs, given as they are seen from left to right, where the direction may change: words of one
    /// direction, numbers, and the punctuation between, whose place depends on the whole line. Hebrew and Arabic is put in
    /// the order it is read. <paramref name="starts"/> says where each glyph's text starts, for a glyph may stand for several letters.
    /// </summary>
    public static IEnumerable<PdfTextRun> Split(PdfTextRun run, IReadOnlyList<int>? starts = null)
    {
        // Without glyphs to go by, a character is one: the two halves of one outside the first plane stay together.
        if (starts is null && run.Text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') >= 0) starts = Characters(run.Text)[..^1];
        int count = starts?.Count ?? run.Text.Length;
        int Start(int g) => g >= count ? run.Text.Length : starts?[g] ?? g;
        var kinds = new Kind[count];
        for (int g = 0; g < count; g++) kinds[g] = KindOf(run.Text[Start(g)..Start(g + 1)]);
        // A plus or a minus seen right before a number is its sign. Text from right to left sets a sign of its own at the
        // number's other side, so one that stands here was written with the number in a stretch that runs to the right.
        for (int g = 0; g + 1 < count; g++)
            if (kinds[g] == Kind.Neutral && kinds[g + 1] == Kind.Number && (g == 0 || kinds[g - 1] != Kind.Number)
                && Start(g + 1) - Start(g) == 1 && UnicodeRanges.BidiClassOf(run.Text[Start(g)]) == BidiClass.ES) kinds[g] = Kind.Number;
        // A pair of brackets around words that run to the right, or around a number, is a part of them, "Model (new)" as
        // much as "Model new": the bracket at the end would else be taken for punctuation of the line and set at its other side.
        List<(int Closing, int Glyph)>? open = null;
        int[] toRight = new int[count + 1], toLeft = new int[count + 1], numbers = new int[count + 1];
        for (int g = 0; g < count; g++)
        {
            (toRight[g + 1], toLeft[g + 1], numbers[g + 1]) = (toRight[g] + (kinds[g] == Kind.ToRight ? 1 : 0), toLeft[g] + (kinds[g] == Kind.ToLeft ? 1 : 0), numbers[g] + (kinds[g] == Kind.Number ? 1 : 0));
            if (kinds[g] != Kind.Neutral || Start(g + 1) - Start(g) != 1) continue;
            char c = run.Text[Start(g)];
            if (UnicodeRanges.ClosingOf(c) is not 0 and int closing) (open ??= []).Add((closing, g));
            else if (open is not null && UnicodeRanges.IsClosing(c))
                for (int k = open.Count - 1; k >= Math.Max(0, open.Count - 64); k--)
                {
                    if (open[k].Closing != c) continue;
                    int from = open[k].Glyph;
                    if (toLeft[g] == toLeft[from] && (toRight[g] > toRight[from] || numbers[g] > numbers[from]))
                        kinds[from] = kinds[g] = toRight[g] > toRight[from] ? Kind.ToRight : Kind.Number;
                    open.RemoveRange(k, open.Count - k);
                    break;
                }
        }
        // What stands between two of a kind is of that kind: the spaces of a sentence, the point of an amount.
        int floor = 0, top = -1; // the stretch that the walk back below has made to run to the right already
        for (int g = 0, last = -1; g < count; g++)
        {
            if (kinds[g] == Kind.Neutral) continue;
            bool joins = last >= 0 && (kinds[last] == kinds[g] ? kinds[g] != Kind.Number || g - last <= 2 && !char.IsWhiteSpace(run.Text[Start(g - 1)])
                // Numbers in a text that runs to the right are a part of it.
                : kinds[last] != Kind.ToLeft && kinds[g] != Kind.ToLeft);
            if (joins)
            {
                if (kinds[last] != kinds[g])
                {
                    int k = g;
                    while (k >= 0 && kinds[k] is Kind.ToRight or Kind.Number)
                    {
                        // Walked before: letters and numbers by turns would have each number walk back over all before it.
                        if (k == top) k = floor - 1;
                        else kinds[k--] = Kind.ToRight;
                    }
                    (floor, top) = (k + 1, g);
                }
                for (int k = last + 1; k < g; k++) kinds[k] = kinds[g];
            }
            last = g;
        }
        for (int first = 0, end; first < count; first = end)
        {
            end = first + 1;
            while (end < count && kinds[end] == kinds[first]) end++;
            int from = first, to = end;
            while (from < to && string.IsNullOrWhiteSpace(run.Text[Start(from)..Start(from + 1)])) from++;
            while (to > from && string.IsNullOrWhiteSpace(run.Text[Start(to - 1)..Start(to)])) to--;
            if (to == from) continue;
            if (kinds[first] == Kind.ToLeft) yield return run.Reversed([.. Enumerable.Range(from, to - from).Select(Start), Start(to)]);
            else yield return from == 0 && to == count ? run : run.Slice(Start(from), Start(to) - Start(from));
        }
    }

    /// <summary>
    /// The angles at which Hebrew and Arabic letters outnumber the others of the page. This decides for a line that has both
    /// and does not tell its direction: a line with many English words still runs from right to left on a Hebrew page.
    /// </summary>
    public static HashSet<int> LeansLeft(IReadOnlyList<PdfTextRun> runs)
    {
        if (!runs.Any(r => BidiText.Needed(r.Text))) return [];
        var balance = new Dictionary<int, long>();
        foreach (PdfTextRun run in runs)
        {
            Kind kind = KindOf(run.Text);
            int angle = TextLines.AngleOf(run);
            balance[angle] = balance.GetValueOrDefault(angle) + (kind == Kind.ToLeft ? run.Text.Length : kind == Kind.ToRight ? -run.Text.Length : 0);
        }
        return [.. balance.Where(b => b.Value > 0).Select(b => b.Key)];
    }

    /// <summary>
    /// The order in which runs seen side by side are read, each with whether a space or a tab is seen before it, and the
    /// level of each run; null when that is from left to right. <paramref name="between"/> gives what lies between a run and
    /// the one before it: a space, a tab or nothing, and <paramref name="turned"/> says which runs have their text in the
    /// order it is read (<see cref="PdfTextRun.Turned"/>); the others have it as it is seen.
    /// </summary>
    public static (List<(int Index, bool Space)> Order, byte[] Levels)? Of(IReadOnlyList<string> runs, Func<int, char?> between, bool leansLeft, Func<int, bool>? turned = null)
    {
        if (!runs.Any(r => BidiText.Needed(r))) return null;
        int count = runs.Count;
        var kinds = new Kind[count];
        bool toLeft = false, toRight = false;
        int first = -1, last = -1; // the outermost runs of letters
        for (int i = 0; i < count; i++)
        {
            Kind kind = kinds[i] = KindOf(runs[i]);
            toLeft |= kind == Kind.ToLeft;
            toRight |= kind == Kind.ToRight;
            if (kind is Kind.ToLeft or Kind.ToRight) (first, last) = (first < 0 ? i : first, i);
        }
        // Where the sentence ends tells which way it runs; without a sign of that its letters do, or those of the page.
        // A line with words from right to left at both its ends runs that way whatever is between them: a long address
        // of a web page in an Arabic sentence does not turn the sentence around.
        // A run that has been turned to the order it is read in has its last character at the left.
        bool leftTurned = turned?.Invoke(0) ?? false, rightTurned = turned?.Invoke(count - 1) ?? false;
        bool endsAtLeft = Ends(leftTurned ? runs[0][^1] : runs[0][0]), endsAtRight = Ends(rightTurned ? runs[^1][0] : runs[^1][^1]);
        bool outside = first >= 0 && first != last && kinds[first] == Kind.ToLeft && kinds[last] == Kind.ToLeft;
        int level = endsAtLeft != endsAtRight ? endsAtLeft ? 1 : 0 : toLeft && (leansLeft || !toRight || outside) ? 1 : 0;

        // The rules that give text its directions are applied to the line as nearly as it was written as can be told:
        // a line that runs to the left is gone through from its right end. Its words are then in their order, and only
        // what runs to the right inside it, an English name of several words, stands backwards, to be turned below.
        // The rules are not the same in both directions: a number is set by the letters before it, and a pair of
        // brackets by what is before the pair.
        bool fromRight = level == 1;
        var line = new StringBuilder(count);
        var places = new int[count];
        var pieces = new List<int>(2 * count); // the run each character of the line stands for, -1 for a gap
        var open = new List<char>();
        for (int k = 0; k < count; k++)
        {
            int i = fromRight ? count - 1 - k : k;
            Kind kind = kinds[i];
            if (k > 0 && between(fromRight ? i + 1 : i) is { } gap)
            {
                // Digits a space apart are the groups of one number, 1 250.00 or +358 9 555, which a no-break space keeps together.
                line.Append(gap == ' ' && kind == Kind.Number && kinds[fromRight ? i + 1 : i - 1] == Kind.Number ? '\u00A0' : gap);
                pieces.Add(-1);
            }
            places[i] = line.Length;
            if (kind == Kind.Neutral)
            {
                // Punctuation stands for itself, sign by sign as it is seen: a bracket among other signs still finds its pair.
                string signs = runs[i];
                bool backwards = fromRight != (turned?.Invoke(i) ?? false);
                for (int c = 0; c < signs.Length; c++)
                {
                    char sign = signs[backwards ? signs.Length - 1 - c : c];
                    pieces.Add(i);
                    line.Append(char.IsSurrogate(sign) ? ' ' : Bracket(sign, open));
                }
                continue;
            }
            pieces.Add(i);
            // One character of its kind stands for a whole run of letters or digits.
            line.Append(kind switch
            {
                Kind.ToLeft => IsArabic(runs[i]) ? 'ا' : 'א',
                Kind.ToRight => 'a',
                _ => NumberFor(runs, kinds, i, between, fromRight),
            });
        }
        byte[] all = BidiText.Levels(line.ToString(), level);
        var levels = new byte[count];
        for (int i = 0; i < levels.Length; i++) levels[i] = all[places[i]];
        // Putting text in the order it is seen turns stretches around by their levels. Of a line gone through from the
        // left that gives the order it is read in, for doing it twice turns everything back; of one gone through from the
        // right it gives the order it is seen in, from the left, and that backwards has only the inner stretches turned.
        int[] seen = BidiText.VisualOrder([.. all]);
        if (fromRight) Array.Reverse(seen);
        var order = new List<(int, bool)>(count);
        var done = new bool[count];
        bool space = false;
        foreach (int at in seen)
        {
            if (pieces[at] < 0) { space = true; continue; }
            if (done[pieces[at]]) continue; // a run of several signs is read where its first one is
            done[pieces[at]] = true;
            order.Add((pieces[at], space && order.Count > 0));
            space = false;
        }
        return (order, levels);
    }

    /// <summary>
    /// A bracket as the rules need it: the one that opens for the first of a pair and the one that closes for the second.
    /// On the page a pair is seen as ( and ) from the left, whichever way its text runs, and a run that has been turned to
    /// the order it is read in has them the other way round; the first one met tells which.
    /// </summary>
    private static char Bracket(char c, List<char> open)
    {
        int other = UnicodeRanges.MirrorOf(c);
        if (other == c || other > 0xFFFF || UnicodeRanges.ClosingOf(c) == 0 && !UnicodeRanges.IsClosing(c)) return c;
        bool closes = open.Count > 0 && open[^1] == other;
        if (closes) open.RemoveAt(open.Count - 1);
        else open.Add(c);
        return UnicodeRanges.IsClosing(c) == closes ? c : (char)other;
    }

    private static bool IsArabic(string text)
    {
        foreach (Rune r in text.EnumerateRunes()) if (UnicodeRanges.BidiClassOf(r.Value) == BidiClass.AL) return true;
        return false;
    }

    /// <summary>
    /// The character that stands for a number. One in Arabic digits is set as Arabic numbers are, and so is one in other
    /// digits that follows Arabic letters: its signs do not stay with it as those of a number in a Hebrew or an English
    /// sentence do, so that 15% after an Arabic word is seen as %15 and 10-20 as 20-10. A number seen right beside a word
    /// that runs to the right is read with it as it stands, "Model 15" and "12 kg": the first is how such a name is
    /// written, and the second is seen that way only when its writer saw to it. In a line gone through from the right the
    /// letters a number follows come before it, and the rules see them; in one gone through from the left they are
    /// looked for here.
    /// </summary>
    private static char NumberFor(IReadOnlyList<string> runs, Kind[] kinds, int at, Func<int, char?> between, bool fromRight)
    {
        const char European = '1', Arabic = '\u0661', Letter = 'a';
        foreach (Rune r in runs[at].EnumerateRunes()) if (UnicodeRanges.BidiClassOf(r.Value) == BidiClass.AN) return Arabic;
        if (fromRight)
            return at > 0 && kinds[at - 1] == Kind.ToRight && between(at) is null or ' '
                || at + 1 < runs.Count && kinds[at + 1] == Kind.ToRight && between(at + 1) is null or ' ' ? Letter : European;
        for (int i = at - 1; i >= 0; i--)
        {
            if (kinds[i] == Kind.ToRight) return European;
            if (kinds[i] == Kind.ToLeft) break;
        }
        for (int i = at + 1; i < runs.Count; i++)
            if (kinds[i] is Kind.ToLeft or Kind.ToRight) return kinds[i] == Kind.ToLeft && IsArabic(runs[i]) ? Arabic : European;
        return European;
    }

    private static bool Ends(char c) => c is '.' or ',' or ':' or ';' or '!' or '?' or '\u060C' or '\u061B' or '\u061F' or '\u06D4';

    /// <summary>
    /// A line's runs, from left to right, cut and turned as <see cref="Split"/> does, with punctuation that belongs to text
    /// from right to left turned too. A line without such text stays as it is.
    /// </summary>
    public static List<TextLines.Placed> Resolve(List<TextLines.Placed> line, Func<PdfTextRun, int, TextLines.Placed> place, Func<TextLines.Placed, TextLines.Placed, char?> between, bool leansLeft)
    {
        if (!line.Exists(r => BidiText.Needed(r.Run.Text))) return line;
        List<TextLines.Placed> cut = [.. line.SelectMany(r => BidiText.Needed(r.Run.Text) ? [r] : Split(r.Run).Select(s => place(s, r.Order)))];
        if (Of([.. cut.Select(r => r.Run.Text)], i => between(cut[i - 1], cut[i]), leansLeft, i => cut[i].Run.Turned) is not var (_, levels)) return cut;
        for (int i = 0; i < cut.Count; i++)
            if ((levels[i] & 1) == 1 && KindOf(cut[i].Run.Text) == Kind.Neutral)
                cut[i] = cut[i] with { Run = cut[i].Run.Reversed(Characters(cut[i].Run.Text)) };
        return cut;
    }

    /// <summary>Where each character of a text starts, and where the last ends: one that takes two units of UTF-16 is one.</summary>
    private static int[] Characters(string text)
    {
        var starts = new List<int>(text.Length + 1);
        for (int i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1) starts.Add(i);
        starts.Add(text.Length);
        return [.. starts];
    }

    /// <summary>Brackets are drawn mirrored in text that runs from right to left; as text they are what was written.</summary>
    public static string Unmirrored(string text)
    {
        if (text.Length != 1 || UnicodeRanges.MirrorOf(text[0]) is var other && other == text[0]) return text;
        return char.ConvertFromUtf32(UnicodeRanges.MirrorOf(text[0]));
    }

    /// <summary>The text of a page from its runs in the order they were drawn: a new line starts where the baseline moves.</summary>
    public static string Text(List<PdfTextRun> runs)
    {
        var text = new StringBuilder();
        HashSet<int> leansLeft = LeansLeft(runs);
        for (int first = 0, end; first < runs.Count; first = end)
        {
            end = first + 1;
            while (end < runs.Count && OnOneLine(runs[end - 1], runs[end])) end++;
            foreach (TextLines.Line line in new TextLines(runs.GetRange(first, end - first), leansLeft).Lines)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(TextLines.TextOf(line));
            }
        }
        return text.ToString();
    }

    private static bool OnOneLine(PdfTextRun a, PdfTextRun b)
    {
        var (dx, dy) = a.Direction;
        var (x0, y0, _, _) = a.Baseline;
        var (x1, y1, _, _) = b.Baseline;
        return Math.Abs((x1 - x0) * dy - (y1 - y0) * dx) <= 0.5 * Math.Max(a.FontSize, b.FontSize);
    }
}
