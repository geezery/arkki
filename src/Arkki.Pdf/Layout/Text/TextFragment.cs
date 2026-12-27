namespace Arkki.Pdf.Layout;

/// <summary>The lines of a paragraph that landed on one page.</summary>
internal sealed partial class TextFragment : Fragment
{
    private readonly WrappedLines _lines;
    private readonly int _start, _count;
    private readonly TextStyle _style;
    private readonly HAlign _align;
    private readonly TextBlock _block;

    /// <summary>The lines of <paramref name="block"/> from <paramref name="start"/> on, <paramref name="count"/> of them.</summary>
    public TextFragment(TextBlock block, WrappedLines lines, int start, int count, double width)
    {
        _block = block; _lines = lines; _start = start; _count = count; _style = block.Style; _align = block.Align;
        Width = width;
        Height = count * _style.LineAdvance;
    }

    /// <summary>What this part has in common with the paragraph's parts on other pages; null for a whole paragraph.</summary>
    public object? Identity { get; init; }

    /// <summary>True for the label of a form field: its text belongs to the paragraph that is open and holds the field too.</summary>
    public bool JoinsParagraph { get; set; }

    internal override void Walk(LayoutWalk walk, double x, double y)
    {
        walk.Add(this, x, y, Width, Height);
        if (Source is DecimalCell number && _lines.Count > 1)
        {
            if (_start == 0) walk.Overflow(this, x, y, Width, number.OneLine, wrapped: true);
            return;
        }
        // Wrapping leaves a line wider than its room only when a single letter is.
        double widest = 0;
        for (int i = _start; i < _start + _count; i++) widest = Math.Max(widest, _lines[i].Pieces.Sum(p => p.Width));
        walk.Overflow(this, x, y, Width, widest);
    }

    public override void Draw(PdfCanvas canvas, double x, double y)
    {
        PdfFont font = _style.Font;
        double advance = _style.LineAdvance;
        HAlign align = _align;
        if (canvas.Direction == TextDirection.RightToLeft)
        {
            // From right to left, a line's start is the right edge. Numbers that line up on their separators keep doing
            // that, and move as one column to the side the column's other cells end at.
            if (Source is DecimalCell number) x -= number.Slack(Width);
            else align = align.Mirrored();
        }
        LineLevels?[]? levels = _lines.LevelsFor(_block.Direction != TextDirection.Auto ? _block.Direction
            : Source is DecimalCell && !Fonts.BidiText.Needed(_block.Text) ? TextDirection.LeftToRight // "1 250,00" is one number
            : canvas.Direction);
        // Centre the font's ascent+descent box inside the line box.
        double baseline = (advance - (font.Ascent - font.Descent) * _style.Size) / 2 + font.Ascent * _style.Size;
        if (_start == 0 && _block.HeadingLevel is { } heading) canvas.Headings?.Add(heading, _block.Text, canvas.Page, y);
        StructureElement? paragraph = EnterParagraph(canvas);
        bool tagged = paragraph is not null;
        OpenLink? open = paragraph?.OpenLink;
        for (int i = 0; i < _count; i++)
        {
            WrappedLine wrapped = _lines[_start + i];
            List<TextPiece> line = wrapped.Pieces;
            if (line.Count == 0) continue;
            double lineY = y + i * advance + baseline;
            if (levels?[_start + i] is { } turned)
            {
                DrawBidi(canvas, wrapped, turned, _start + i == _lines.Count - 1, x, lineY, align, tagged, ref open);
                continue;
            }
            double lineWidth = 0;
            if (align != HAlign.Left)
                foreach (TextPiece piece in line) lineWidth += piece.Width;
            lineWidth -= wrapped.HangingWidth;
            // A tab sets positions from the left edge, so a line with one is neither stretched nor moved.
            int gaps = align == HAlign.Justify && !wrapped.EndsParagraph && !wrapped.HasTab ? line.Sum(p => p.Text.Count(c => c == ' ')) - wrapped.HangingSpaces : 0;
            double extra = gaps > 0 ? (Width - lineWidth) / gaps : 0;
            double dx = gaps > 0 || wrapped.HasTab ? 0 : align switch
            {
                HAlign.Right => Width - lineWidth,
                HAlign.Center => (Width - lineWidth) / 2,
                _ => 0,
            };

            TextLink? link = null;
            StructureElement? linkElement = null;
            double linkStart = 0, linkEnd = 0;
            foreach (TextPiece piece in line)
            {
                double start = dx;
                if (tagged)
                {
                    // One link goes on over the pieces, the lines and the pages its text takes.
                    if (piece.Link is null) open = null;
                    else if (open?.Link != piece.Link) open = NewLink(canvas, piece.Link);
                    if (open is not null) canvas.Enter(open.Element);
                    // Words that are struck out are not what stands: the element says that they are.
                    else if (piece.Style.Strikethrough && !piece.IsTab && canvas.Enter("Span") is { } struck)
                    {
                        struck.Attributes = "/O /Layout /TextDecorationType /LineThrough";
                        open = new OpenLink(Struck, struck);
                    }
                }
                if (piece.IsTab)
                {
                    canvas.BeginArtifact();
                    DrawLeader(canvas, piece, x, dx, lineY);
                    canvas.EndArtifact();
                    if (tagged) DrawSpace(canvas, piece, x + dx, lineY);
                    dx += piece.Gap;
                }
                else if (gaps > 0) dx = DrawWords(canvas, piece, x, dx, lineY, extra, wrapped.AddedHyphen && ReferenceEquals(piece, line[^1]), tagged);
                else
                {
                    canvas.SetFillColor(piece.Style.InkColor);
                    if (tagged && wrapped.AddedHyphen && ReferenceEquals(piece, line[^1])) DrawHyphenated(canvas, piece, x + dx, lineY, piece.Text);
                    else TextRuns.Draw(canvas, piece.Font, piece.Style, x + dx, lineY, piece.Text);
                    if (tagged || line.Count > 1 || piece.IsDecorated) dx += piece.Width;
                }
                // A line that wrapped between words ends in a space, or its last word would run into the next line's first.
                if (tagged && ReferenceEquals(piece, line[^1]) && !wrapped.SplitsWord && _start + i < _lines.Count - 1 && !piece.Text.EndsWith(' '))
                    DrawSpace(canvas, piece, x + dx, lineY);
                if (piece.IsDecorated)
                {
                    canvas.BeginArtifact();
                    Decorate(canvas, piece, x + start, x + dx, lineY);
                    canvas.EndArtifact();
                }
                if (open is not null) canvas.EndTag();
                if (ReferenceEquals(open?.Link, Struck)) open = null;

                // Neighbouring pieces of one link (a bold word in it, a letter from a fallback font) make one clickable area.
                if (!Equals(piece.Link, link))
                {
                    AddLink(canvas, link, linkElement, linkStart, linkEnd, lineY);
                    link = piece.Link;
                    linkElement = open?.Element;
                    linkStart = x + start;
                }
                linkEnd = x + dx;
            }
            AddLink(canvas, link, linkElement, linkStart, linkEnd, lineY);
        }
        if (paragraph is null) return;
        paragraph.OpenLink = open;
        canvas.EndTag();
    }

    /// <summary>Opens the paragraph's element, or null when what is drawn takes no tags. A paragraph with no text has none.</summary>
    private StructureElement? EnterParagraph(PdfCanvas canvas)
    {
        StructureElement? joined = JoinsParagraph && canvas.TakesTags ? canvas.OpenElement : null;
        if ((joined is null ? canvas.Enter(_block.HeadingLevel is { } level ? $"H{level}" : "P", Identity) : canvas.Enter(joined)) is not { } element) return null;
        element.Language = _block.Language;
        if (_block.HeadingLevel is not null) element.Name = _block.Text;
        return element;
    }

    /// <summary>Stands for struck-out words while their element is open.</summary>
    private static readonly TextLink Struck = new(null, null);

    private static OpenLink NewLink(PdfCanvas canvas, TextLink link)
    {
        // A span that only says something of its words, and leads nowhere, is a Span.
        StructureElement element = canvas.Enter(link.Target is null ? "Span" : "Link")!;
        canvas.EndTag();
        (element.Description, element.Language, element.ActualText, element.Expansion) = (link.Description, link.Language, link.ActualText, link.Expansion);
        return new OpenLink(link, element);
    }

    /// <summary>Draws a space no one sees after the text a piece ends with, for a reader that goes by the characters alone.</summary>
    private static void DrawSpace(PdfCanvas canvas, TextPiece after, double x, double y)
    {
        if (after.Font.Face.HasGlyph(' ')) canvas.Text(after.Font, after.Style.InkSize, x, y, " ");
    }

    /// <summary>
    /// Draws the end of a piece, <paramref name="text"/>, whose last character is a hyphen added at a line break: a
    /// reader is told that the hyphen is not a part of the word.
    /// </summary>
    private static void DrawHyphenated(PdfCanvas canvas, TextPiece piece, double x, double y, string text)
    {
        TextRuns.Draw(canvas, piece.Font, piece.Style, x, y, text.AsSpan(0, text.Length - 1));
        // Measured from the whole, so that kerning before the hyphen is kept.
        double before = piece.Measure(text) - piece.Measure("-");
        canvas.BeginActualText(TextWrapper.SoftHyphen);
        TextRuns.Draw(canvas, piece.Font, piece.Style, x + before, y, "-");
        canvas.EndActualText();
    }

    /// <summary>
    /// Draws a piece of a justified line word by word, each space widened by <paramref name="extra"/>, and returns
    /// where it ends. Word spacing (Tw) is not used: it does not apply to the two-byte codes of embedded fonts.
    /// In a tagged document each word is drawn with the space after it, so that words do not run together when read.
    /// </summary>
    private static double DrawWords(PdfCanvas canvas, TextPiece piece, double x, double dx, double y, double extra, bool hyphenated, bool tagged)
    {
        canvas.SetFillColor(piece.Style.InkColor);
        string[] words = piece.Text.Split(' ');
        for (int w = 0; w < words.Length; w++)
        {
            if (w > 0) dx += piece.Measure(" ") + extra;
            if (tagged)
            {
                if (hyphenated && w == words.Length - 1) DrawHyphenated(canvas, piece, x + dx, y, words[w]);
                else TextRuns.Draw(canvas, piece.Font, piece.Style, x + dx, y, w < words.Length - 1 ? words[w] + " " : words[w]);
            }
            else if (words[w].Length > 0) TextRuns.Draw(canvas, piece.Font, piece.Style, x + dx, y, words[w]);
            if (words[w].Length > 0) dx += piece.Measure(words[w]);
        }
        return dx;
    }

    /// <summary>
    /// Fills a tab's gap with its leader. The repeats sit on a grid measured from the paragraph's left edge, so the
    /// dots of one line stand under the dots of the line above.
    /// </summary>
    private static void DrawLeader(PdfCanvas canvas, TextPiece tab, double x, double dx, double y)
    {
        if (tab.Leader is null || tab.Gap <= 0) return;
        double size = tab.Style.InkSize;
        double step = tab.Font.Width(tab.Leader, size);
        if (step <= 0) return;
        long first = (long)Math.Ceiling(dx / step - 1e-6), end = (long)Math.Floor((dx + tab.Gap) / step + 1e-6);
        // A leader too narrow to see would otherwise write an endless row of it.
        int count = (int)Math.Clamp(end - first, 0, 2000);
        if (count == 0) return;
        canvas.SetFillColor(tab.Style.InkColor);
        // Drawn unkerned, so that each repeat is exactly one step wide.
        canvas.Text(tab.Font, size, x + first * step, y - tab.Style.Rise, string.Concat(Enumerable.Repeat(tab.Leader, count)));
    }

    /// <summary>
    /// Underlines or strikes out a piece from <paramref name="x0"/> to <paramref name="x1"/>. The lines take their
    /// place and weight from the style's own font, so they run on evenly under letters from a fallback font. The
    /// underline stays under the line's baseline for a superscript too; the strikethrough follows the letters.
    /// </summary>
    private static void Decorate(PdfCanvas canvas, TextPiece piece, double x0, double x1, double baseline)
    {
        TextStyle style = piece.Style;
        if (x1 <= x0 || !(style.Underline || style.Strikethrough)) return;
        Fonts.TrueTypeFont face = style.Font.Face;
        canvas.SetFillColor(style.InkColor);
        if (style.Underline)
        {
            double k = style.Size / face.UnitsPerEm;
            canvas.FillRect(x0, baseline - face.UnderlinePosition * k, x1 - x0, face.UnderlineThickness * k);
        }
        if (style.Strikethrough)
        {
            double k = style.InkSize / face.UnitsPerEm;
            canvas.FillRect(x0, baseline - style.Rise - face.StrikeoutPosition * k, x1 - x0, face.StrikeoutThickness * k);
        }
    }

    /// <summary>Makes the stretch of the line a link, as tall as the paragraph's font from ascent to descent.</summary>
    private void AddLink(PdfCanvas canvas, TextLink? link, StructureElement? element, double x0, double x1, double baseline)
    {
        if (link?.Target is null || x1 <= x0) return;
        PdfFont font = _style.Font;
        // In a footer the text of the link is decoration, so the link has to say for itself where it leads.
        string? description = canvas.IsTagged && element is null
            ? link.Description ?? string.Concat(_block.Spans.Where(s => s.Target == link).Select(s => s.Text)) : null;
        canvas.Page.AddLink(x0, baseline - font.Ascent * _style.Size, x1 - x0, (font.Ascent - font.Descent) * _style.Size, link.Target, element, description);
    }
}
