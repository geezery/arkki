namespace Arkki.Pdf.Layout;

public sealed partial class FlowDocument
{
    /// <summary>One page's content, where it starts below the header, and the room the page had for it.</summary>
    private sealed record PagePlan(Fragment? Content, double ContentTop, double Available)
    {
        /// <summary>What goes on to the next page; null on the last page.</summary>
        public Element? Next { get; init; }
        /// <summary>Why the page ended, when the pagination itself decided it rather than the content.</summary>
        public PageBreakKind? Reason { get; init; }
        /// <summary>Why the page ended, as noted by the content; null when it has nothing to tell.</summary>
        public BreakNote? Note { get; init; }
    }

    /// <summary>Where a page's content starts and how much height it has, between the header and the footer.</summary>
    private readonly record struct Room(double Top, double Available);

    private Room RoomOf(int pageNumber, double contentWidth)
    {
        var probe = new PageContext(pageNumber, 0);
        double headerHeight = LayRunning(Header, probe, contentWidth)?.Height ?? 0;
        double footerHeight = LayRunning(Footer, probe, contentWidth)?.Height ?? 0;
        double top = Margins.Top + headerHeight + (headerHeight > 0 ? HeaderGap : 0);
        double available = PageHeight - Margins.Bottom - footerHeight - (footerHeight > 0 ? FooterGap ?? HeaderGap : 0) - top;
        return new Room(top, available);
    }

    /// <summary>Paginates several flows as the sections of one document, with page numbers that run over all of them.</summary>
    private static List<PagePlan>[] PaginateAll(IReadOnlyList<FlowDocument> sections, out int total)
    {
        ArgumentNullException.ThrowIfNull(sections);
        if (sections.Count == 0) throw new ArgumentException("Pass at least one flow.", nameof(sections));
        var plans = new List<PagePlan>[sections.Count];
        total = 0;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i] is null) throw new ArgumentException($"Section {i} is null.", nameof(sections));
            plans[i] = sections[i].Paginate(total + 1);
            total += plans[i].Count;
        }
        return plans;
    }

    /// <summary>Lays the content out page by page; the first page has the number <paramref name="firstNumber"/>.</summary>
    private List<PagePlan> Paginate(int firstNumber)
    {
        double contentWidth = PageWidth - Margins.Left - Margins.Right;
        var plans = new List<PagePlan>();
        Element? pending = Content;
        Room? current = null, next = null;
        bool waited = false;

        while (pending is not null)
        {
            Room room = current ??= RoomOf(firstNumber + plans.Count, contentWidth);
            double available = room.Available, page = available;
            PageBreakKind? reason = null;

            // Elements learn how much an empty page offers, so that what is taller than that gives up
            // staying whole instead of waiting for a page that never comes.
            LayoutResult r = pending.Layout(contentWidth, available, page);
            if (r.Status != LayoutStatus.Full)
            {
                next ??= RoomOf(firstNumber + plans.Count + 1, contentWidth);
                if (next.Value.Available > available + 0.001)
                {
                    // The next page has more room, after a tall first-page header say: what fits whole there
                    // waits for it, and this page stays empty once when nothing else can start on it.
                    LayoutResult patient = pending.Layout(contentWidth, available, next.Value.Available);
                    if (patient.Status != LayoutStatus.None) (r, page) = (patient, next.Value.Available);
                    else if (!waited) (r, reason) = (new LayoutResult(LayoutStatus.Partial, null, pending), PageBreakKind.WaitedForRoom);
                }
            }

            if (r.Status == LayoutStatus.Full && LastPageReserve > 0 && r.Fragment!.Height > available - LastPageReserve)
            {
                // Everything fits on this page, but not together with the reserved area:
                // lay out again in the reduced space and let the rest flow to one more page.
                Fragment whole = r.Fragment;
                r = pending.Layout(contentWidth, available - LastPageReserve, page);
                reason = PageBreakKind.ReservedArea;
                // When nothing can be left for that page, the content keeps this one and the reserved
                // area gets a page to itself.
                if (r.Status == LayoutStatus.None) r = new LayoutResult(LayoutStatus.Partial, whole, new Spacer(0));
            }
            else if (r.Status == LayoutStatus.None)
            {
                throw new InvalidOperationException(TooTall(pending, contentWidth, available, firstNumber + plans.Count));
            }

            if (r is { Status: LayoutStatus.Partial, Fragment.IsBlank: true, Remainder: not null })
            {
                // Only white space fitted above something that needs a page of its own: the space is dropped,
                // as at the bottom of a page, instead of leaving an empty page behind.
                pending = r.Remainder;
                continue;
            }

            plans.Add(new PagePlan(r.Fragment, room.Top, available) { Next = r.Status == LayoutStatus.Full ? null : r.Remainder, Reason = reason, Note = r.Note });
            waited = r.Fragment is null;
            pending = r.Status == LayoutStatus.Full ? null : r.Remainder;
            (current, next) = (next, null);
        }
        return plans;
    }
}
