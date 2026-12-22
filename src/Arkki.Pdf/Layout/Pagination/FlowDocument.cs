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
    /// <summary>Space between the page edge and the content.</summary>
    public Margins Margins { get; init; } = Margins.Mm(20, 15, 15, 15);

    /// <summary>Builds the header for a page. Its height must not depend on <see cref="PageContext.PageCount"/>.</summary>
    public Func<PageContext, Element?>? Header { get; init; }

    /// <summary>Builds the footer for a page. Its height must not depend on <see cref="PageContext.PageCount"/>.</summary>
    public Func<PageContext, Element?>? Footer { get; init; }

    /// <summary>What flows over the pages.</summary>
    public required Element Content { get; init; }

    /// <summary>Gap between header and content, and between content and footer unless <see cref="FooterGap"/> is set.</summary>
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

    /// <summary>Draws directly on the last page after its content, e.g. a pre-printed style form.</summary>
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
        ArgumentNullException.ThrowIfNull(sections);
        if (sections.Count == 0) throw new ArgumentException("Pass at least one flow to render.", nameof(sections));
        var plans = new List<PagePlan>[sections.Count];
        int total = 0;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i] is null) throw new ArgumentException($"Section {i} is null.", nameof(sections));
            plans[i] = sections[i].Paginate(total + 1);
            total += plans[i].Count;
        }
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

    /// <summary>
    /// Paginates the content as <see cref="Measure"/> does and reports, page by page, the room there was, how much was
    /// used, and why each page ended where it did: which element split or moved to the next page, at which row or line,
    /// and how much room it needed and had. Nothing is drawn. <c>Console.WriteLine(flow.Diagnose())</c> prints it all.
    /// </summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public LayoutReport Diagnose()
    {
        List<PagePlan> plans = Paginate(1);
        var pages = new List<PageReport>(plans.Count);
        for (int i = 0; i < plans.Count; i++)
        {
            PagePlan plan = plans[i];
            var steps = new List<PageBreakStep>();
            if (plan.Reason is PageBreakKind.WaitedForRoom or PageBreakKind.ReservedArea && plan.Next is { } next)
                steps.Add(new PageBreakStep(plan.Reason.Value, BreakNote.Describe(next), "the content", plan.Available - (plan.Content?.Height ?? 0), null));
            // Each note leads to the element that broke inside the one before; a depth limit guards against a loop.
            for (Element? at = plan.Next; at?.Note is { } note && steps.Count < 64; at = note.Inner)
            {
                double? needed = note.Needed;
                if (needed is null && note.Name is null && note.Kind is PageBreakKind.MovedWhole && double.IsFinite(note.Page))
                    needed = note.Element.Layout(note.Width, note.Page, note.Page).Fragment?.Height;
                steps.Add(new PageBreakStep(note.Kind, note.Name ?? BreakNote.Describe(note.Element), note.Step, note.RoomLeft, needed));
            }
            pages.Add(new PageReport(i + 1, plan.Available, plan.Content?.Height ?? 0, steps));
        }
        return new LayoutReport(pages);
    }

    private void Draw(PdfDocument document, List<PagePlan> plans, int firstNumber, int pageCount)
    {
        double contentWidth = PageWidth - Margins.Left - Margins.Right;
        for (int i = 0; i < plans.Count; i++)
        {
            var context = new PageContext(firstNumber + i, pageCount);
            bool last = i == plans.Count - 1;
            PdfCanvas canvas = document.AddPage(PageWidth, PageHeight).Canvas;
            PageBackground?.Invoke(canvas, context);

            if (Header?.Invoke(context) is { } header && header.Layout(contentWidth, PageHeight).Fragment is { } hf)
                hf.Draw(canvas, Margins.Left, Margins.Top);

            plans[i].Content?.Draw(canvas, Margins.Left, plans[i].ContentTop);

            if (Footer?.Invoke(context) is { } footer && footer.Layout(contentWidth, PageHeight).Fragment is { } ff)
            {
                double bottom = PageHeight - Margins.Bottom - (last ? LastPageReserve : 0);
                ff.Draw(canvas, Margins.Left, bottom - ff.Height);
            }

            if (last) LastPageOverlay?.Invoke(canvas, context);
            PageOverlay?.Invoke(canvas, context);
        }
    }

    private double HeightOf(Element? element, double width) =>
        element?.Layout(width, PageHeight).Fragment?.Height ?? 0;
}
