using System.Text;
using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Layout;

/// <summary>
/// The direction of every character of a line, for a line that is not simply set from left to right: even levels run to
/// the right and odd ones to the left. A tab counts as one character.
/// </summary>
internal sealed record LineLevels(byte[] Levels, int Base)
{
    /// <summary>
    /// The levels of every line; null for a line that is plain, and for all when they all are. The directions are those of
    /// the paragraph a line belongs to, also when that goes over several pages.
    /// </summary>
    public static LineLevels?[]? Of(List<WrappedLine> lines, TextDirection direction)
    {
        bool right = direction == TextDirection.RightToLeft;
        if (!right && !lines.Exists(l => l.Pieces.Exists(p => BidiText.Needed(p.Text)))) return null;
        var found = new LineLevels?[lines.Count];
        for (int first = 0; first < lines.Count;)
        {
            int end = first;
            while (end < lines.Count - 1 && !lines[end].EndsParagraph) end++;
            end++;
            Paragraph(lines, first, end, direction, found);
            first = end;
        }
        return found;
    }

    private static void Paragraph(List<WrappedLine> lines, int first, int end, TextDirection direction, LineLevels?[] found)
    {
        var text = new StringBuilder();
        var starts = new int[end - first];
        for (int i = first; i < end; i++)
        {
            starts[i - first] = text.Length;
            foreach (TextPiece piece in lines[i].Pieces) text.Append(piece.IsTab ? "\t" : piece.Text);
            // The hyphen of a divided word is not in the word, and the space a line broke at is between the words.
            if (lines[i].AddedHyphen) text.Length--;
            if (!lines[i].SplitsWord && i < end - 1) text.Append(' ');
        }
        string whole = text.ToString();
        int level = direction switch
        {
            TextDirection.RightToLeft => 1,
            TextDirection.LeftToRight => 0,
            _ => BidiText.BaseLevel(whole),
        };
        if (level == 0 && !BidiText.Needed(whole)) return;
        byte[] levels = BidiText.Levels(whole, level);
        for (int i = first; i < end; i++)
        {
            string line = string.Concat(lines[i].Pieces.Select(p => p.IsTab ? "\t" : p.Text));
            var own = new byte[line.Length];
            int from = starts[i - first], known = lines[i].AddedHyphen ? line.Length - 1 : line.Length;
            levels.AsSpan(from, known).CopyTo(own);
            if (known < line.Length) own[known] = known > 0 ? own[known - 1] : (byte)level;
            // White space at the end of a line is at its end whatever stands before it (rule L1).
            for (int k = line.Length - 1; k >= 0 && line[k] is ' ' or '\t'; k--) own[k] = (byte)level;
            found[i] = new LineLevels(own, level);
        }
    }
}
