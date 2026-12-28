using System.Text;
using static Arkki.Pdf.Fonts.BidiClass;

namespace Arkki.Pdf.Fonts;

/// <summary>
/// The Unicode Bidirectional Algorithm (UAX #9) for one paragraph: gives each character its level, even for text that runs
/// from left to right and odd for text that runs from right to left. The rules' names are the standard's.
/// </summary>
internal static class BidiText
{
    private const int MaxDepth = 125;

    /// <summary>
    /// True when the text has something that runs from right to left, or a character that steers directions and is not seen,
    /// so that plain left-to-right setting would be wrong.
    /// </summary>
    public static bool Needed(ReadOnlySpan<char> text)
    {
        if (!text.ContainsAnyExceptInRange('\0', '\u058F')) return false; // nearly always, and quick to tell
        foreach (char c in text)
        {
            if (c < 0x590) continue;
            if (c is '\u200E' or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069') return true;
            if (c is >= '\u2010' and < '\u2066') continue; // general punctuation, the commonest beyond Latin
            if (!char.IsSurrogate(c))
            {
                if (UnicodeRanges.BidiClassOf(c) is R or AL or AN) return true;
                continue;
            }
            foreach (Rune r in text.EnumerateRunes())
                if (r.Value > 0xFFFF && UnicodeRanges.BidiClassOf(r.Value) is R or AL or AN) return true;
            // Each pair was looked at once above; what is left is in the basic plane.
            foreach (char d in text)
                if (d >= 0x590 && !char.IsSurrogate(d) && (d is '\u200E' or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' || UnicodeRanges.BidiClassOf(d) is R or AL or AN)) return true;
            return false;
        }
        return false;
    }

    /// <summary>The level of a paragraph that does not say its direction: that of its first letter (P2, P3), 0 when it has none.</summary>
    public static int BaseLevel(ReadOnlySpan<char> text)
    {
        int isolates = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            switch (UnicodeRanges.BidiClassOf(r.Value))
            {
                case LRI or RLI or FSI: isolates++; break;
                case PDI: if (isolates > 0) isolates--; break;
                case B: return 0;
                case L when isolates == 0: return 0;
                case R or AL when isolates == 0: return 1;
            }
        }
        return 0;
    }

    /// <summary>
    /// The level of every UTF-16 unit of a paragraph. White space at the end of the paragraph and before a tab has the
    /// paragraph's level (L1); at the end of a line the caller sees to it, since only it knows where lines end.
    /// </summary>
    public static byte[] Levels(ReadOnlySpan<char> text, int baseLevel)
    {
        var points = new List<int>(text.Length);
        foreach (Rune r in text.EnumerateRunes()) points.Add(r.Value);
        byte[] byPoint = Levels(points, baseLevel);
        if (points.Count == text.Length) return byPoint;
        var levels = new byte[text.Length];
        int at = 0, n = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            // A lone surrogate comes as U+FFFD but takes one unit.
            int units = r.Value == 0xFFFD ? 1 : r.Utf16SequenceLength;
            for (int k = 0; k < units; k++) levels[at++] = byPoint[n];
            n++;
        }
        return levels;
    }

    internal static byte[] Levels(List<int> points, int baseLevel)
    {
        int n = points.Count;
        var original = new BidiClass[n];
        for (int i = 0; i < n; i++) original[i] = UnicodeRanges.BidiClassOf(points[i]);
        var classes = (BidiClass[])original.Clone();
        var levels = new byte[n];
        int[] matching = Isolates(original);
        Explicit(original, classes, levels, matching, baseLevel);
        // The rules ask for the neighbours' levels as they were before any sequence was resolved.
        var given = (byte[])levels.Clone();
        foreach (List<int> sequence in Sequences(original, given, matching))
            Resolve(points, original, classes, given, levels, matching, sequence, baseLevel);

        // L1, and characters the rules leave out (X9) go with what is before them.
        for (int i = 0; i < n; i++)
            if (Removed(original[i])) levels[i] = i > 0 ? levels[i - 1] : (byte)baseLevel;
        bool trailing = true;
        for (int i = n - 1; i >= 0; i--)
        {
            if (original[i] is B or S) { levels[i] = (byte)baseLevel; trailing = true; }
            else if (original[i] is WS or LRI or RLI or FSI or PDI || Removed(original[i])) { if (trailing) levels[i] = (byte)baseLevel; }
            else trailing = false;
        }
        return levels;
    }

    /// <summary>
    /// The order in which runs are set from left to right (L2): <paramref name="levels"/> has one level a run, in the order
    /// of the text, and the result has the runs' numbers.
    /// </summary>
    public static int[] VisualOrder(IReadOnlyList<int> levels)
    {
        int[] order = [.. Enumerable.Range(0, levels.Count)];
        if (levels.Count == 0) return order;
        int highest = levels.Max(), lowestOdd = levels.Where(l => (l & 1) == 1).DefaultIfEmpty(int.MaxValue).Min();
        for (int level = highest; level >= lowestOdd; level--)
        {
            for (int i = 0; i < order.Length; i++)
            {
                if (levels[order[i]] < level) continue;
                int start = i;
                while (i < order.Length && levels[order[i]] >= level) i++;
                Array.Reverse(order, start, i - start);
            }
        }
        return order;
    }

    private static bool Removed(BidiClass c) => c is RLE or LRE or RLO or LRO or PDF or BN;

    /// <summary>BD9: for an isolate initiator the index of the PDI that ends it, and the other way round; -1 for none.</summary>
    private static int[] Isolates(BidiClass[] classes)
    {
        var matching = new int[classes.Length];
        Array.Fill(matching, -1);
        var open = new Stack<int>();
        for (int i = 0; i < classes.Length; i++)
        {
            if (classes[i] is LRI or RLI or FSI) open.Push(i);
            else if (classes[i] == PDI && open.TryPop(out int start)) (matching[i], matching[start]) = (start, i);
        }
        return matching;
    }

    /// <summary>X1 to X8: embeddings, overrides and isolates.</summary>
    private static void Explicit(BidiClass[] original, BidiClass[] classes, byte[] levels, int[] matching, int baseLevel)
    {
        var stack = new Stack<(byte Level, BidiClass Override, bool Isolate)>();
        stack.Push(((byte)baseLevel, ON, false));
        int overflowIsolates = 0, overflowEmbeddings = 0, validIsolates = 0;
        for (int i = 0; i < original.Length; i++)
        {
            BidiClass c = original[i];
            (byte level, BidiClass over, _) = stack.Peek();
            switch (c)
            {
                case RLE or LRE or RLO or LRO or RLI or LRI or FSI:
                {
                    bool isolate = c is RLI or LRI or FSI;
                    levels[i] = level;
                    if (isolate && over != ON) classes[i] = over;
                    // Which way a first strong isolate runs is looked for only where it can count: one that opens
                    // too deep is passed over, and thousands of them would each look through the rest of the text.
                    bool counts = overflowIsolates == 0 && overflowEmbeddings == 0 && level < MaxDepth;
                    bool right = c is RLE or RLO or RLI || c == FSI && counts && StartsRight(original, i + 1, matching[i] < 0 ? original.Length : matching[i]);
                    int next = right ? (level + 1) | 1 : (level + 2) & ~1;
                    if (next <= MaxDepth && overflowIsolates == 0 && overflowEmbeddings == 0)
                    {
                        if (isolate) validIsolates++;
                        stack.Push(((byte)next, c switch { RLO => R, LRO => L, _ => ON }, isolate));
                    }
                    else if (isolate) overflowIsolates++;
                    else if (overflowIsolates == 0) overflowEmbeddings++;
                    break;
                }
                case PDI:
                    if (overflowIsolates > 0) overflowIsolates--;
                    else if (validIsolates > 0)
                    {
                        overflowEmbeddings = 0;
                        while (!stack.Peek().Isolate) stack.Pop();
                        stack.Pop();
                        validIsolates--;
                    }
                    levels[i] = stack.Peek().Level;
                    if (stack.Peek().Override != ON) classes[i] = stack.Peek().Override;
                    break;
                case PDF:
                    if (overflowIsolates == 0)
                    {
                        if (overflowEmbeddings > 0) overflowEmbeddings--;
                        else if (!stack.Peek().Isolate && stack.Count >= 2) stack.Pop();
                    }
                    levels[i] = level;
                    break;
                case B: levels[i] = (byte)baseLevel; break;
                case BN: levels[i] = level; break;
                default:
                    levels[i] = level;
                    if (over != ON) classes[i] = over;
                    break;
            }
        }
    }

    private static bool StartsRight(BidiClass[] classes, int from, int to)
    {
        int depth = 0;
        for (int i = from; i < to; i++)
        {
            if (classes[i] is LRI or RLI or FSI) depth++;
            else if (classes[i] == PDI) { if (depth > 0) depth--; }
            else if (depth == 0 && classes[i] == L) return false;
            else if (depth == 0 && classes[i] is R or AL) return true;
        }
        return false;
    }

    /// <summary>X10: runs of one level, joined over isolates, as lists of the characters' indices.</summary>
    private static List<List<int>> Sequences(BidiClass[] original, byte[] levels, int[] matching)
    {
        var runs = new List<List<int>>();
        var runOf = new Dictionary<int, int>(); // the first character of a run -> the run
        List<int>? run = null;
        for (int i = 0; i < original.Length; i++)
        {
            if (Removed(original[i])) continue;
            if (run is null || levels[run[^1]] != levels[i])
            {
                run = [];
                runOf[i] = runs.Count;
                runs.Add(run);
            }
            run.Add(i);
        }
        var result = new List<List<int>>();
        foreach (List<int> first in runs)
        {
            if (original[first[0]] == PDI && matching[first[0]] >= 0) continue; // the sequence of its initiator has it
            List<int> sequence = first;
            for (List<int> last = first; original[last[^1]] is LRI or RLI or FSI && matching[last[^1]] is >= 0 and int end && runOf.TryGetValue(end, out int next);)
            {
                last = runs[next];
                if (ReferenceEquals(sequence, first)) sequence = [.. first];
                sequence.AddRange(last);
            }
            result.Add(sequence);
        }
        return result;
    }

    private static void Resolve(List<int> points, BidiClass[] original, BidiClass[] all, byte[] given, byte[] levels, int[] matching, List<int> at, int baseLevel)
    {
        int n = at.Count, level = given[at[0]];
        // The levels on either side decide the directions the sequence stands between.
        int before = at[0] - 1, after = at[^1] + 1;
        while (before >= 0 && Removed(original[before])) before--;
        while (after < original.Length && Removed(original[after])) after++;
        bool open = original[at[^1]] is LRI or RLI or FSI && matching[at[^1]] < 0;
        BidiClass start = Direction(Math.Max(level, before < 0 ? baseLevel : given[before]));
        BidiClass end = Direction(Math.Max(level, after >= original.Length || open ? baseLevel : given[after]));
        var c = new BidiClass[n];
        for (int i = 0; i < n; i++) c[i] = all[at[i]];

        Weak(c, start);
        Brackets(points, original, c, at, start, level);

        // N1, N2: neutrals between two of one direction take it, and the others the sequence's own.
        for (int i = 0; i < n; i++)
        {
            if (!Neutral(c[i])) continue;
            int from = i;
            while (i < n && Neutral(c[i])) i++;
            BidiClass left = from == 0 ? start : Strong(c[from - 1]), right = i == n ? end : Strong(c[i]);
            Array.Fill(c, left == right ? left : Direction(level), from, i - from);
        }
        // I1, I2
        for (int i = 0; i < n; i++)
            levels[at[i]] = (byte)(level + ((level & 1) == 0 ? c[i] switch { R => 1, AN or EN => 2, _ => 0 } : c[i] == R ? 0 : 1));
    }

    private static BidiClass Direction(int level) => (level & 1) == 1 ? R : L;
    private static bool Neutral(BidiClass c) => c is B or S or WS or ON or LRI or RLI or FSI or PDI;
    /// <summary>Numbers count as right-to-left where neutrals ask their neighbours.</summary>
    private static BidiClass Strong(BidiClass c) => c == L ? L : R;

    /// <summary>W1 to W7: marks, numbers and what stands in and around them.</summary>
    private static void Weak(BidiClass[] c, BidiClass start)
    {
        int n = c.Length;
        BidiClass previous = start, strong = start;
        for (int i = 0; i < n; i++)
        {
            if (c[i] == NSM) c[i] = previous is LRI or RLI or FSI or PDI ? ON : previous; // W1
            previous = c[i];
            if (c[i] is L or R or AL) strong = c[i];
            else if (c[i] == EN && strong == AL) c[i] = AN;                              // W2
        }
        for (int i = 0; i < n; i++) if (c[i] == AL) c[i] = R;                            // W3
        for (int i = 1; i + 1 < n; i++)                                                  // W4
        {
            if (c[i] == ES && c[i - 1] == EN && c[i + 1] == EN) c[i] = EN;
            else if (c[i] == CS && c[i - 1] == c[i + 1] && c[i - 1] is EN or AN) c[i] = c[i - 1];
        }
        for (int i = 0; i < n; i++)                                                      // W5
        {
            if (c[i] != ET) continue;
            int from = i;
            while (i < n && c[i] == ET) i++;
            if (from > 0 && c[from - 1] == EN || i < n && c[i] == EN) Array.Fill(c, EN, from, i - from);
        }
        strong = start;
        for (int i = 0; i < n; i++)
        {
            if (c[i] is ES or ET or CS) c[i] = ON;                                       // W6
            else if (c[i] is L or R) strong = c[i];
            else if (c[i] == EN && strong == L) c[i] = L;                                // W7
        }
    }

    /// <summary>N0: a pair of brackets has one direction, by what it holds and by what is before it.</summary>
    private static void Brackets(List<int> points, BidiClass[] original, BidiClass[] c, List<int> at, BidiClass start, int level)
    {
        var open = new List<(int Closing, int Index)>();
        var pairs = new List<(int Open, int Close)>();
        for (int i = 0; i < at.Count; i++)
        {
            if (c[i] != ON) continue;
            int point = Canonical(points[at[i]]);
            if (UnicodeRanges.ClosingOf(point) is not 0 and int closing)
            {
                if (open.Count == 63) break;
                open.Add((closing, i));
            }
            else if (UnicodeRanges.IsClosing(point))
            {
                for (int k = open.Count - 1; k >= 0; k--)
                {
                    if (open[k].Closing != point) continue;
                    pairs.Add((open[k].Index, i));
                    open.RemoveRange(k, open.Count - k);
                    break;
                }
            }
        }
        pairs.Sort();
        BidiClass own = Direction(level);
        foreach ((int from, int to) in pairs)
        {
            bool same = false, other = false;
            for (int i = from + 1; i < to && !same; i++)
            {
                if (Neutral(c[i])) continue;
                if (Strong(c[i]) == own) same = true;
                else other = true;
            }
            if (!same && !other) continue;
            BidiClass direction = own;
            if (!same)
            {
                BidiClass context = start;
                for (int i = from - 1; i >= 0; i--)
                    if (!Neutral(c[i])) { context = Strong(c[i]); break; }
                if (context != own) direction = context;
            }
            foreach (int bracket in (ReadOnlySpan<int>)[from, to])
            {
                c[bracket] = direction;
                for (int i = bracket + 1; i < at.Count && original[at[i]] == NSM; i++) c[i] = direction;
            }
        }
    }

    /// <summary>The angle brackets U+2329 and U+232A are the same characters as U+3008 and U+3009.</summary>
    private static int Canonical(int point) => point switch { 0x2329 => 0x3008, 0x232A => 0x3009, _ => point };
}
