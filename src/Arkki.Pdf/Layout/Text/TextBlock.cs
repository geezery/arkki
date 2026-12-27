namespace Arkki.Pdf.Layout;

/// <summary>
/// A paragraph of text in one style or several (<see cref="TextSpan"/>). Wraps to the offered
/// width and can split between lines.
/// </summary>
public sealed class TextBlock : Element
{
    private WrappedLines? _lines;
    private double _wrappedWidth = -1;
    private int _start;
    private readonly double _spaceBefore, _spaceAfter;
    private readonly IReadOnlyList<TabStop> _tabStops = [];
    private readonly int _minLines = 1;
    private readonly int? _heading;
    private readonly string? _language;
    private readonly TextDirection _direction;
    // What the parts of a paragraph split over pages have in common, for the document's structure; null for one that is whole.
    private object? _identity;

    /// <summary>A paragraph in one style.</summary>
    public TextBlock(string text, TextStyle style, HAlign align = HAlign.Left) : this([new TextSpan(text, style)], align) { }

    /// <summary>A paragraph that mixes styles. Line spacing and the baseline follow the first span's style.</summary>
    public TextBlock(IReadOnlyList<TextSpan> spans, HAlign align = HAlign.Left)
    {
        ArgumentNullException.ThrowIfNull(spans);
        if (spans.Count == 0) throw new ArgumentException("A text block needs at least one span.", nameof(spans));
        Spans = spans; Align = align;
    }

    /// <summary>A paragraph with everything of <paramref name="source"/> but its alignment and the space around it.</summary>
    private TextBlock(TextBlock source, HAlign align, double before, double after)
    {
        Spans = source.Spans; Align = align;
        Hyphenator = source.Hyphenator; KeepSpaces = source.KeepSpaces;
        (_spaceBefore, _spaceAfter, _tabStops, _minLines) = (before, after, source._tabStops, source._minLines);
        (_heading, _language, _direction) = (source._heading, source._language, source._direction);
    }

    /// <summary>The runs of text and their styles.</summary>
    public IReadOnlyList<TextSpan> Spans { get; }
    /// <summary>The whole text.</summary>
    public string Text => Spans.Count == 1 ? Spans[0].Text : string.Concat(Spans.Select(s => s.Text));
    /// <summary>The first span's style, which sets line spacing.</summary>
    public TextStyle Style => Spans[0].Style;
    /// <summary>Horizontal alignment of the lines.</summary>
    public HAlign Align { get; }

    /// <summary>Where words may be hyphenated when they do not fit; null breaks only at soft hyphens (U+00AD) and a compound's own hyphen.</summary>
    public IHyphenator? Hyphenator { get; init; }

    /// <summary>
    /// Space above the paragraph, in points, when a <see cref="Column"/> stacks it below another element. Two
    /// neighbours' spaces do not add up: the larger of this and the space after the element above is used. None is
    /// left at the top of a column or a page.
    /// </summary>
    public double SpaceBefore { get => _spaceBefore; init => _spaceBefore = CheckSpace(value, nameof(SpaceBefore)); }

    /// <summary>
    /// Space below the paragraph, in points, when a <see cref="Column"/> stacks another element below it. The larger
    /// of this and the space before the element below is used. None is left at the bottom of a column or a page.
    /// </summary>
    public double SpaceAfter { get => _spaceAfter; init => _spaceAfter = CheckSpace(value, nameof(SpaceAfter)); }

    /// <summary>
    /// Where a tab character ('\t') in the text moves to: the first stop to the right of the text before it. With a
    /// left-aligned stop the text after the tab starts there; with a right-aligned one it ends there, as far as the
    /// next tab or the end of the line. A tab with no stop to its right is a space. A line with a tab is set from the
    /// left edge whatever the paragraph's alignment. With no stops (the default) a tab is not handled at all: it is
    /// a character like any other, which most fonts have no glyph for.
    /// </summary>
    public IReadOnlyList<TabStop> TabStops
    {
        get => _tabStops;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(TabStops));
            if (value.Contains(null!)) throw new ArgumentException("A tab stop is null.", nameof(TabStops));
            _tabStops = [.. value.OrderBy(s => s.Position)];
        }
    }

    /// <summary>
    /// Keeps every space as it is written, also at the start of a line, for text laid out in columns with spaces such
    /// as a card terminal's receipt. A run of spaces stays with the word before it and a line may wrap after the run;
    /// spaces that would reach past the right edge there are left out. False by default: a run of spaces is one space,
    /// and a line starts with none.
    /// </summary>
    public bool KeepSpaces { get; init; }

    /// <summary>
    /// The fewest lines of the paragraph that may stand alone at the bottom of a page or at the top of the next
    /// when it splits (widow and orphan control). With 2, a paragraph never leaves a single line behind or sends a
    /// single line on, and one of three lines or fewer moves whole. The default, 1, splits after any line.
    /// </summary>
    public int MinLinesAtBreak
    {
        get => _minLines;
        init => _minLines = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(MinLinesAtBreak), value, "At least one line stays on each side of a page break.");
    }

    /// <summary>
    /// The level of the heading the text is, 1 to 6, or null (the default) for an ordinary paragraph. It changes nothing
    /// in how the text looks: it tells a screen reader, in a tagged document (<see cref="PdfDocument.Tagged"/>), what the
    /// size and weight of the letters tell the eye. Start with 1 and do not skip a level on the way down.
    /// </summary>
    public int? HeadingLevel
    {
        get => _heading;
        init => _heading = value is null or (>= 1 and <= 6) ? value
            : throw new ArgumentOutOfRangeException(nameof(HeadingLevel), value, "A heading's level is from 1 to 6; null for no heading.");
    }

    /// <summary>
    /// The language of the text as a BCP 47 tag such as "sv-FI", when it is not the document's
    /// (<see cref="PdfDocument.Language"/>); null (the default) for the document's. A screen reader pronounces the
    /// paragraph by it. Used in a tagged document (<see cref="PdfDocument.Tagged"/>).
    /// </summary>
    public string? Language { get => _language; init => _language = LanguageTag.Checked(value, nameof(Language)); }

    /// <summary>
    /// Which way the paragraph runs. <see cref="TextDirection.Auto"/>, the default, is the direction of the document or the
    /// element it stands in, and where none is given, that of the paragraph's first letter. It decides the order of words
    /// where Hebrew or Arabic stands beside Latin letters and numbers, and where the punctuation at the end goes. It does
    /// not move the paragraph to the other side: that is done by <see cref="Align"/>, or by the direction of what the
    /// paragraph stands in (<see cref="FlowDocument.Direction"/>, <see cref="Directed"/>).
    /// </summary>
    public TextDirection Direction
    {
        get => _direction;
        init => _direction = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Direction), value, "Not a text direction.");
    }

    private double _natural = -1;

    internal override double NaturalWidth
    {
        get
        {
            if (_natural >= 0) return _natural;
            // Wrapped with no limit, the paragraph breaks only at its own line breaks: its widest line is what it wants.
            double widest = 0;
            foreach (WrappedLine line in TextWrapper.Wrap(Spans, double.MaxValue, null, _tabStops, KeepSpaces))
            {
                double w = 0;
                foreach (TextPiece piece in line.Pieces) w += piece.Width;
                widest = Math.Max(widest, w);
            }
            return _natural = widest;
        }
    }

    internal override double SpaceAbove => _spaceBefore;
    internal override double SpaceBelow => _spaceAfter;

    /// <summary>The same paragraph with other space above and below it.</summary>
    internal TextBlock WithSpace(double before, double after) => new(this, Align, CheckSpace(before, nameof(SpaceBefore)), CheckSpace(after, nameof(SpaceAfter)));

    /// <summary>The same paragraph aligned otherwise.</summary>
    internal TextBlock WithAlign(HAlign align) => new(this, align, _spaceBefore, _spaceAfter);

    private static double CheckSpace(double value, string name) =>
        double.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "The space must be zero or a positive number of points.");

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        if (_lines is null || _wrappedWidth != width)
        {
            _lines = TextWrapper.Wrap(Spans, width, Hyphenator, _tabStops, KeepSpaces);
            _wrappedWidth = width;
        }
        int remaining = _lines.Count - _start;
        double advance = Style.LineAdvance;
        int fits = (int)Math.Floor((height + 0.001) / advance);
        if (remaining > 0 && fits <= 0) return LayoutResult.None(this);
        int take = Math.Min(fits, remaining);
        if (take < remaining && _minLines > 1)
        {
            // Leave enough lines for the next page; when that leaves too few here, the paragraph waits for it whole.
            int kept = Math.Min(take, remaining - _minLines);
            if (kept >= _minLines) take = kept;
            // On an empty page there is no better page to wait for: the paragraph breaks anyway, and still
            // carries its lines on when it can.
            else if (double.IsPositiveInfinity(page) || height < page - 0.001)
                return LayoutResult.None(this) with { Note = new BreakNote(PageBreakKind.KeptLines, this, _start, _lines.Count, height) { FirstLine = _start } };
            else if (kept >= 1) take = kept;
        }
        object? identity = take == remaining ? _identity : _identity ?? new object();
        var fragment = new TextFragment(this, _lines, _start, take, width) { Source = this, Identity = identity };
        if (take == remaining) return LayoutResult.Full(fragment);
        // The rest starts the next page, where no space is left above it.
        var rest = new TextBlock(this, Align, 0, SpaceAfter) { _lines = _lines, _wrappedWidth = width, _start = _start + take, _identity = identity };
        var note = new BreakNote(take < fits ? PageBreakKind.KeptLines : PageBreakKind.Split, this, _start + take, _lines.Count, Math.Max(0, height - take * advance)) { FirstLine = _start };
        return new LayoutResult(LayoutStatus.Partial, fragment, rest) { Note = note };
    }
}
