using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Layout;

// Lines with Hebrew or Arabic in them, and lines of any text that run from right to left.
internal sealed partial class TextFragment
{
    /// <summary>A stretch of a line in one style and one direction, and where it stands from the paragraph's left edge.</summary>
    private sealed class Part(TextPiece piece, string text, int level)
    {
        public TextPiece Piece => piece;
        public string Text => text;
        public int Level => level;
        public bool IsHyphen { get; init; }
        public double Width { get; set; }
        public double X { get; set; }
        public StructureElement? Link { get; set; }
    }

    /// <summary>
    /// Draws a line whose parts run in different directions: each part is put where it is seen, and all are drawn in the
    /// order they are read, so that the order of the page's content is the order of the text.
    /// </summary>
    private void DrawBidi(PdfCanvas canvas, WrappedLine wrapped, LineLevels levels, bool isLast, double x, double lineY, HAlign align, bool tagged, ref OpenLink? open)
    {
        bool right = levels.Base == 1;
        int gaps = align == HAlign.Justify && !wrapped.EndsParagraph && !wrapped.HasTab ? wrapped.Pieces.Sum(p => p.Text.Count(c => c == ' ')) - wrapped.HangingSpaces : 0;
        List<Part> parts = Parts(wrapped, levels, words: gaps > 0);
        double total = 0;
        foreach (Part part in parts) total += part.Width;
        if (gaps > 0)
        {
            double extra = (Width - total + wrapped.HangingWidth) / gaps;
            int left = gaps;
            foreach (Part part in parts)
                if (part.Text == " " && left-- > 0) part.Width += extra;
            total += extra * gaps;
        }
        double shown = total - wrapped.HangingWidth, room = Width - shown;
        // A line that is stretched or has a tab starts from the edge its text starts from, as a paragraph's last line does.
        double start = wrapped.HasTab || align == HAlign.Justify ? right ? room : 0
            : align switch { HAlign.Right => room, HAlign.Center => room / 2, _ => 0 };
        if (right) start -= wrapped.HangingWidth; // they hang past the end, which is the left one
        double at = start;
        int[] order = BidiText.VisualOrder([.. parts.Select(p => (byte)p.Level)]);
        foreach (int i in order)
        {
            parts[i].X = at;
            at += parts[i].Width;
        }

        foreach (Part part in parts)
        {
            TextPiece piece = part.Piece;
            double from = x + part.X;
            if (tagged)
            {
                if (piece.Link is null) open = null;
                else if (open?.Link != piece.Link) open = NewLink(canvas, piece.Link);
                if (open is not null) canvas.Enter(open.Element);
                part.Link = open?.Element;
            }
            if (piece.IsTab)
            {
                canvas.BeginArtifact();
                DrawLeader(canvas, piece, x, part.X, lineY);
                canvas.EndArtifact();
                if (tagged) DrawSpace(canvas, piece, from, lineY);
            }
            else if (tagged || !string.IsNullOrWhiteSpace(part.Text))
            {
                canvas.SetFillColor(piece.Style.InkColor);
                if (part.IsHyphen && tagged) canvas.BeginActualText(TextWrapper.SoftHyphen);
                TextRuns.Draw(canvas, piece.Font, piece.Style, from, lineY, part.Text, (part.Level & 1) == 1);
                if (part.IsHyphen && tagged) canvas.EndActualText();
            }
            if (tagged && ReferenceEquals(part, parts[^1]) && !wrapped.SplitsWord && !isLast && !part.Text.EndsWith(' '))
                DrawSpace(canvas, piece, x + (right ? start : start + total), lineY);
            if (piece.IsDecorated)
            {
                canvas.BeginArtifact();
                Decorate(canvas, piece, from, from + part.Width, lineY);
                canvas.EndArtifact();
            }
            if (open is not null) canvas.EndTag();
        }

        // One clickable area for each stretch of a link that is seen in one piece.
        for (int i = 0; i < order.Length;)
        {
            Part first = parts[order[i]];
            int end = i + 1;
            while (end < order.Length && Equals(parts[order[end]].Piece.Link, first.Piece.Link)) end++;
            Part last = parts[order[end - 1]];
            AddLink(canvas, first.Piece.Link, first.Link, x + first.X, x + last.X + last.Width, lineY);
            i = end;
        }
    }

    /// <summary>The line cut where the direction changes; with <paramref name="words"/> each space is a part of its own, to be widened.</summary>
    private static List<Part> Parts(WrappedLine wrapped, LineLevels levels, bool words)
    {
        var parts = new List<Part>();
        int at = 0;
        foreach (TextPiece piece in wrapped.Pieces)
        {
            if (piece.IsTab)
            {
                parts.Add(new Part(piece, "", levels.Levels[at++]) { Width = piece.Gap });
                continue;
            }
            string text = piece.Text;
            int hyphen = wrapped.AddedHyphen && ReferenceEquals(piece, wrapped.Pieces[^1]) ? text.Length - 1 : text.Length;
            for (int from = 0; from < text.Length;)
            {
                int level = levels.Levels[at + from], end = from + 1;
                while (end < text.Length && end != hyphen && levels.Levels[at + end] == level && !(words && (text[end] == ' ' || text[from] == ' '))) end++;
                string part = text[from..end];
                parts.Add(new Part(piece, part, level) { IsHyphen = from == hyphen, Width = TextRuns.Width(piece.Font, piece.Style, part, (level & 1) == 1) });
                from = end;
            }
            at += text.Length;
        }
        return parts;
    }
}
