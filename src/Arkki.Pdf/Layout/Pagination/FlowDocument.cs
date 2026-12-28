namespace Arkki.Pdf.Layout;

/// <summary>
/// Paginates an element tree. Layout runs first and produces positioned fragments for every
/// page; drawing happens afterwards, when the total page count is known, so headers and footers
/// can say "page 2 of 5" without a second layout pass.
/// <para>
/// Content that was asked to stay whole but is taller than an empty page breaks as a last resort instead of
/// failing: first what is kept with the next element lets go, then a <see cref="KeepTogether"/>, a
/// <see cref="Row"/> or a table row breaks where it can. Only what cannot break at all, such as an image or
/// one line of text taller than the page, ends in <see cref="InvalidOperationException"/>.
/// </para>
/// </summary>
public sealed partial class FlowDocument
{
    /// <summary>Page width in points (A4 by default).</summary>
    public double PageWidth { get; init; } = PageSize.A4.Width;
    /// <summary>Page height in points (A4 by default).</summary>
    public double PageHeight { get; init; } = PageSize.A4.Height;
    /// <summary>Space between the page edge and the content: 20 mm at the left and 15 mm at the other sides by default.</summary>
    public Margins Margins { get; init; } = Margins.Mm(20, 15, 15, 15);

    /// <summary>Builds the header for a page. Its height must not depend on <see cref="PageContext.PageCount"/>.</summary>
    public Func<PageContext, Element?>? Header { get; init; }

    /// <summary>Builds the footer for a page. Its height must not depend on <see cref="PageContext.PageCount"/>.</summary>
    public Func<PageContext, Element?>? Footer { get; init; }

    /// <summary>What flows over the pages.</summary>
    public required Element Content { get; init; }

    /// <summary>Gap between header and content, and between content and footer unless <see cref="FooterGap"/> is set, in points; 4 mm by default.</summary>
    public double HeaderGap { get; init; } = Unit.Mm(4);

    /// <summary>Gap between content and footer, in points; null (the default) uses <see cref="HeaderGap"/>.</summary>
    public double? FooterGap
    {
        get => _footerGap;
        init => _footerGap = value is null || (double.IsFinite(value.Value) && value.Value >= 0) ? value
            : throw new ArgumentOutOfRangeException(nameof(FooterGap), value, "The footer gap must be zero or a positive number of points.");
    }
    private readonly double? _footerGap;

    /// <summary>
    /// Makes bookmarks of the headings: every <see cref="TextBlock"/> with a <see cref="TextBlock.HeadingLevel"/> up to
    /// this one gets a bookmark at its place, under the heading of a lower level before it. 0 (the default) makes none.
    /// The pane of bookmarks is how someone who reads by keyboard or with a magnifier finds their way in a long
    /// document; a screen reader has the headings themselves.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 0 to 6.</exception>
    public int BookmarkHeadings
    {
        get => _bookmarks;
        init => _bookmarks = value is >= 0 and <= 6 ? value : throw new ArgumentOutOfRangeException(nameof(BookmarkHeadings), value, "A heading level is 1 to 6, and 0 makes no bookmarks.");
    }
    private readonly int _bookmarks;

    /// <summary>
    /// The direction of the document. With <see cref="TextDirection.RightToLeft"/> the header, the content and the footer are
    /// set as Arabic and Hebrew documents are, from right to left with every table, row and list turned to match (see
    /// <see cref="Directed"/>). The margins, and what the callbacks draw, stay where they are. The default,
    /// <see cref="TextDirection.Auto"/>, sets everything from left to right but lets each paragraph run the way of its
    /// first letter.
    /// </summary>
    public TextDirection Direction
    {
        get => _direction;
        init => _direction = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Direction), value, "Not a text direction.");
    }
    private readonly TextDirection _direction;

    /// <summary>
    /// Extra space kept free at the bottom of the last page (below the footer), for a form such
    /// as a payment slip that <see cref="LastPageOverlay"/> draws at a fixed position.
    /// </summary>
    public double LastPageReserve { get; init; }

    /// <summary>
    /// Draws directly on every page before its header, content and footer, so those lie on top: a letterhead
    /// (see <see cref="PdfCanvas.Graphic"/>), a tinted page, a frame.
    /// </summary>
    public Action<PdfCanvas, PageContext>? PageBackground { get; init; }

    /// <summary>Draws directly on every page after its content, header and footer, e.g. a watermark.</summary>
    public Action<PdfCanvas, PageContext>? PageOverlay { get; init; }

    /// <summary>
    /// Draws directly on the last page after its content, e.g. a pre-printed style form. In a tagged document
    /// (<see cref="PdfDocument.Tagged"/>) tag what it writes with <see cref="PdfCanvas.BeginTag(PdfTag, string?)"/>, or a screen reader
    /// passes over it; the header, the footer, <see cref="PageBackground"/> and <see cref="PageOverlay"/> are always decoration.
    /// </summary>
    public Action<PdfCanvas, PageContext>? LastPageOverlay { get; init; }

    /// <summary>Lays out the content and adds as many pages to <paramref name="document"/> as it needs.</summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public void RenderTo(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        List<PagePlan> plans = Paginate(1);
        Draw(document, plans, 1, plans.Count);
    }

    /// <summary>
    /// Renders several flows into <paramref name="document"/> as the sections of one document: each keeps its
    /// own page size, margins, header and footer, while <see cref="PageContext.PageNumber"/> and
    /// <see cref="PageContext.PageCount"/> run over all of them. A portrait report followed by a landscape
    /// appendix is two sections. Each section starts on a new page, and its <see cref="LastPageReserve"/> and
    /// <see cref="LastPageOverlay"/> apply to its own last page.
    /// </summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public static void RenderAll(PdfDocument document, params IReadOnlyList<FlowDocument> sections)
    {
        ArgumentNullException.ThrowIfNull(document);
        List<PagePlan>[] plans = PaginateAll(sections, out int total);
        for (int i = 0, first = 1; i < sections.Count; first += plans[i].Count, i++)
            sections[i].Draw(document, plans[i], first, total);
    }

    /// <summary>
    /// Paginates the content without drawing it or adding pages anywhere, and tells how many pages it takes and
    /// how full the last one is: the answer to "does this fit on one page, and how much room is left?".
    /// </summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public FlowMeasure Measure()
    {
        List<PagePlan> plans = Paginate(1);
        PagePlan last = plans[^1];
        double used = last.Content?.Height ?? 0;
        return new FlowMeasure(plans.Count, used, Math.Max(0, last.Available - LastPageReserve - used));
    }

    private void Draw(PdfDocument document, List<PagePlan> plans, int firstNumber, int pageCount)
    {
        double contentWidth = PageWidth - Margins.Left - Margins.Right;
        HeadingBookmarks? headings = BookmarkHeadings > 0 ? new HeadingBookmarks(document, BookmarkHeadings) : null;
        for (int i = 0; i < plans.Count; i++)
        {
            var context = new PageContext(firstNumber + i, pageCount);
            bool last = i == plans.Count - 1;
            PdfCanvas canvas = document.AddPage(PageWidth, PageHeight).Canvas;
            // What repeats on every page is no part of the text, so a tagged document marks it as decoration.
            canvas.BeginArtifactOf(PdfCanvas.BackgroundArtifact);
            Run(PageBackground, canvas, context);
            canvas.EndArtifact();
            canvas.BeginArtifactOf(PdfCanvas.HeaderArtifact);
            canvas.Direction = Direction;
            LayRunning(Header, context, contentWidth)?.Draw(canvas, Margins.Left, Margins.Top);
            canvas.EndArtifact();

            canvas.Headings = headings;
            plans[i].Content?.Draw(canvas, Margins.Left, plans[i].ContentTop);
            canvas.Headings = null;

            canvas.BeginArtifactOf(PdfCanvas.FooterArtifact);
            if (LayRunning(Footer, context, contentWidth) is { } footer)
                footer.Draw(canvas, Margins.Left, FooterBottom(last) - footer.Height);

            canvas.EndArtifact();
            canvas.Direction = TextDirection.Auto;
            if (last) Run(LastPageOverlay, canvas, context);
            canvas.BeginArtifact();
            Run(PageOverlay, canvas, context);
            canvas.EndArtifact();
        }
    }

    private static void Run(Action<PdfCanvas, PageContext>? draw, PdfCanvas canvas, PageContext context)
    {
        if (draw is null) return;
        int outer = canvas.BeginCallback();
        draw(canvas, context);
        canvas.EndCallback(outer);
    }

    /// <summary>A page's header or footer, laid out; null when there is none.</summary>
    private Fragment? LayRunning(Func<PageContext, Element?>? build, PageContext context, double width) =>
        build?.Invoke(context)?.Layout(width, PageHeight, double.PositiveInfinity).Fragment;

    private double FooterBottom(bool last) => PageHeight - Margins.Bottom - (last ? LastPageReserve : 0);
}
