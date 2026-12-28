using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Puts a page's runs in reading order. Runs are first set apart by the direction they are written in, the direction
/// of most of the text first, so a watermark across the page does not mix with the text under it. Runs of one direction
/// that stand on (nearly) one baseline are a line, lines go from top to bottom, and the runs of a line from left to right.
/// <para>Columns are not told apart when lines are made: on an invoice, a label and the amount far to its right belong
/// together, and nothing in the file says that two columns of prose do not. For the search, each line is also cut
/// where the gap is wide, and the pieces standing under one another are chained into <see cref="Blocks"/>, so text
/// that wraps inside a column is found too.</para>
/// </summary>
internal sealed class TextLines
{
    /// <summary>A run in a line: where it starts and ends along the line, and its baseline's distance down the page.</summary>
    internal readonly record struct Placed(PdfTextRun Run, int Order, double Start, double End, double Baseline);

    /// <summary>A line; <see cref="Group"/> numbers its direction, and <see cref="First"/> its first run among all the runs in reading order. <see cref="LeansLeft"/>: most of the page is Hebrew or Arabic.</summary>
    internal sealed record Line(List<Placed> Runs, int Group, double Baseline, double Height, int First, bool LeansLeft);

    /// <summary>A stretch of a line with no wide gap in it: runs <see cref="From"/> to <see cref="To"/> (exclusive).</summary>
    internal sealed record Piece(Line Line, int From, int To, double Start, double End);

    // In parts of the letters' height: what counts as a space between two runs, what cuts a line into pieces, and how
    // far below a piece its continuation may stand.
    private const double SpaceGap = 0.15, PieceGap = 1.5, NextLine = 2.2;
    private const int LinesAhead = 3;

    public List<Line> Lines { get; } = [];

    public TextLines(IReadOnlyList<PdfTextRun> runs, HashSet<int>? leansLeft = null)
    {
        leansLeft ??= ReadingOrder.LeansLeft(runs);
        // Directions are told apart by the degree.
        var groups = new List<(int Angle, int Characters, List<int> Runs)>();
        var byAngle = new Dictionary<int, int>();
        for (int i = 0; i < runs.Count; i++)
        {
            PdfBox box = runs[i].Box;
            if (runs[i].Text.Length == 0 || !double.IsFinite(box.X + box.Y + box.Width + box.Height)) continue;
            int angle = AngleOf(runs[i]);
            if (!byAngle.TryGetValue(angle, out int g))
            {
                byAngle[angle] = g = groups.Count;
                groups.Add((angle, 0, []));
            }
            groups[g].Runs.Add(i);
            groups[g] = groups[g] with { Characters = groups[g].Characters + runs[i].Text.Length };
        }
        int group = 0, first = 0;
        foreach (var (angle, _, members) in groups.OrderByDescending(g => g.Characters)) // a stable sort: ties keep the page's order
        {
            foreach (List<Placed> line in Gather(runs, members, angle, leansLeft.Contains(angle)))
            {
                double height = line.Max(r => r.Run.FontSize);
                Lines.Add(new Line(line, group, line.First(r => r.Run.FontSize == height).Baseline, height, first, leansLeft.Contains(angle)));
                first += line.Count;
            }
            group++;
        }
    }

    /// <summary>The direction a run is written in, in whole degrees.</summary>
    public static int AngleOf(PdfTextRun run)
    {
        var (dx, dy) = run.Direction;
        return ((int)Math.Round(Math.Atan2(dy, dx) * 180 / Math.PI) + 360) % 360;
    }

    private static List<List<Placed>> Gather(IReadOnlyList<PdfTextRun> runs, List<int> members, int angle, bool leansLeft)
    {
        // Along and across the direction of writing: for ordinary text, x and y.
        double cos = angle switch { 0 => 1, 90 or 270 => 0, 180 => -1, _ => Math.Cos(angle * Math.PI / 180) };
        double sin = angle switch { 90 => 1, 0 or 180 => 0, 270 => -1, _ => Math.Sin(angle * Math.PI / 180) };
        var placed = new List<Placed>(members.Count);
        Placed Place(PdfTextRun run, int order)
        {
            var (x0, y0, x1, y1) = run.Baseline;
            return new Placed(run, order, x0 * cos + y0 * sin, x1 * cos + y1 * sin, (y0 + y1) / 2 * cos - (x0 + x1) / 2 * sin);
        }
        foreach (int i in members) placed.Add(Place(runs[i], i));
        var lines = new List<List<Placed>>();
        List<Placed>? line = null;
        Placed largest = default;
        foreach (Placed r in placed.OrderBy(p => p.Baseline).ThenBy(p => p.Order))
        {
            // A raised or lowered figure is smaller and off the baseline, but not by its own height; the next line is.
            if (line is null || Math.Abs(r.Baseline - largest.Baseline) > 0.7 * Math.Min(r.Run.FontSize, largest.Run.FontSize))
            {
                lines.Add(line = []);
                largest = r;
            }
            else if (r.Run.FontSize > largest.Run.FontSize) largest = r;
            line.Add(r);
        }
        for (int i = 0; i < lines.Count; i++) lines[i] = ReadingOrder.Resolve(InOrder(lines[i]), Place, Between, leansLeft);
        return lines;
    }

    private static List<Placed> InOrder(List<Placed> line)
    {
        var ordered = new List<Placed>(line.Count);
        foreach (Placed r in line.OrderBy(p => p.Start).ThenBy(p => p.Order))
        {
            // Some programs make bold by drawing a text twice, a hair apart: it is read once.
            if (ordered.Count > 0 && ordered[^1] is var last && last.Run.Text == r.Run.Text
                && Math.Abs(last.Start - r.Start) < 0.1 * r.Run.FontSize && Math.Abs(last.Baseline - r.Baseline) < 0.1 * r.Run.FontSize) continue;
            ordered.Add(r);
        }
        return ordered;
    }

    /// <summary>True when the reader sees a space before run <paramref name="i"/> of a line.</summary>
    public static bool SpaceBefore(Line line, int i) => Between(line.Runs[i - 1], line.Runs[i]) is not null;

    // Two amounts far apart are two cells, and do not run on as one number would: a tab keeps them apart.
    private static char? Between(Placed left, Placed right) =>
        right.Start - left.End is var gap && gap > PieceGap * Math.Max(left.Run.FontSize, right.Run.FontSize) ? '\t'
        : gap > SpaceGap * Math.Min(left.Run.FontSize, right.Run.FontSize) ? ' ' : null;

    /// <summary>
    /// The runs of a part of a line in the order they are read, each with whether a space is seen before it: from left to
    /// right, or as the text runs when it is Hebrew or Arabic.
    /// </summary>
    public static IEnumerable<(int Index, bool Space)> InReadingOrder(Line line, int from, int to)
    {
        if (ReadingOrder.Of([.. Enumerable.Range(from, to - from).Select(i => line.Runs[i].Run.Text)], i => Between(line.Runs[from + i - 1], line.Runs[from + i]), line.LeansLeft, i => line.Runs[from + i].Run.Turned) is not var (order, _))
        {
            for (int i = from; i < to; i++) yield return (i, i > from && SpaceBefore(line, i));
            yield break;
        }
        foreach (var (index, space) in order) yield return (from + index, space);
    }

    public static string TextOf(Line line)
    {
        var text = new StringBuilder();
        foreach (var (i, space) in InReadingOrder(line, 0, line.Runs.Count))
        {
            if (space) text.Append(' ');
            text.Append(line.Runs[i].Run.Text);
        }
        return text.ToString();
    }

    public List<PdfTextLine> ToPublic()
    {
        var list = new List<PdfTextLine>(Lines.Count);
        foreach (Line line in Lines)
        {
            PdfBox box = line.Runs[0].Run.Box;
            for (int i = 0; i < line.Runs.Count; i++) box = box.Union(line.Runs[i].Run.Box);
            list.Add(new PdfTextLine(TextOf(line), box, [.. InReadingOrder(line, 0, line.Runs.Count).Select(r => line.Runs[r.Index].Run)]));
        }
        return list;
    }

    private List<Piece>[] Pieces => field ??= [.. Lines.Select(Cut)];

    /// <summary>
    /// True when the text of a line may go on in the next one: both are of one piece, or the end of the first stands
    /// over the start of the second. The end of a right-hand column does not go on at the start of a left-hand one.
    /// </summary>
    public bool GoesOn(int line)
    {
        if (Lines[line].Group != Lines[line + 1].Group) return false;
        Piece last = Pieces[line][^1], first = Pieces[line + 1][0];
        return (Pieces[line].Count == 1 && Pieces[line + 1].Count == 1) || (last.Start < first.End && first.Start < last.End);
    }

    /// <summary>
    /// The columns' text: pieces of lines, each followed by the piece under it, for blocks of more than one piece.
    /// Every piece is in one block, so the blocks together are never longer than the page.
    /// </summary>
    public List<List<Piece>> Blocks()
    {
        List<Piece>[] pieces = Pieces;
        var blocks = new List<List<Piece>>();
        var taken = new HashSet<Piece>(ReferenceEqualityComparer.Instance);
        for (int l = 0; l < Lines.Count; l++)
        {
            foreach (Piece start in pieces[l])
            {
                if (!taken.Add(start)) continue;
                var block = new List<Piece> { start };
                int at = l;
                while (Under(pieces, ref at, block[^1]) is { } next && taken.Add(next)) block.Add(next);
                if (block.Count > 1) blocks.Add(block);
            }
        }
        return blocks;
    }

    private static List<Piece> Cut(Line line)
    {
        var pieces = new List<Piece>();
        int from = 0;
        double end = line.Runs[0].End;
        for (int i = 1; i <= line.Runs.Count; i++)
        {
            if (i < line.Runs.Count && line.Runs[i].Start - end <= PieceGap * line.Height) { end = Math.Max(end, line.Runs[i].End); continue; }
            pieces.Add(new Piece(line, from, i, line.Runs[from].Start, end));
            if (i < line.Runs.Count) (from, end) = (i, Math.Max(end, line.Runs[i].End));
        }
        return pieces;
    }

    /// <summary>The nearest piece under this one that shares some of its width; <paramref name="at"/> moves to its line.</summary>
    private Piece? Under(List<Piece>[] pieces, ref int at, Piece piece)
    {
        for (int l = at + 1; l <= at + LinesAhead && l < Lines.Count; l++)
        {
            Line line = Lines[l];
            if (line.Group != piece.Line.Group || line.Baseline - piece.Line.Baseline > NextLine * Math.Max(line.Height, piece.Line.Height)) return null;
            // The pieces of a line do not overlap and are in order: find the first that ends after this one starts.
            List<Piece> row = pieces[l];
            int low = 0, high = row.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (row[middle].End > piece.Start) high = middle;
                else low = middle + 1;
            }
            if (low < row.Count && row[low].Start < piece.End) { at = l; return row[low]; }
        }
        return null;
    }
}
