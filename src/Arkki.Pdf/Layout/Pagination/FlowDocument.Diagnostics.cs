namespace Arkki.Pdf.Layout;

public sealed partial class FlowDocument
{
    /// <summary>
    /// Paginates the content as <see cref="Measure"/> does and reports, page by page, the room there was, how much was
    /// used, and why each page ended where it did: which element split or moved to the next page, at which row or line,
    /// and how much room it needed and had. The report also says where every element landed
    /// (<see cref="PageReport.Elements"/>) and which are wider than their room (<see cref="PageReport.Overflows"/>).
    /// Nothing is drawn. <c>Console.WriteLine(flow.Diagnose())</c> prints it all but the places.
    /// </summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public LayoutReport Diagnose() => Report([this]);

    /// <summary>
    /// Reports on several flows as <see cref="RenderAll"/> renders them, the sections of one document: one report, whose
    /// page numbers run over all of them. See <see cref="Diagnose"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Something that cannot break is taller than an empty page.</exception>
    public static LayoutReport DiagnoseAll(params IReadOnlyList<FlowDocument> sections) => Report(sections);

    private static LayoutReport Report(IReadOnlyList<FlowDocument> sections)
    {
        List<PagePlan>[] plans = PaginateAll(sections, out int total);
        var pages = new List<PageReport>(total);
        for (int s = 0; s < plans.Length; s++)
        {
            for (int i = 0; i < plans[s].Count; i++)
            {
                PagePlan plan = plans[s][i];
                var context = new PageContext(pages.Count + 1, total);
                pages.Add(new PageReport(context.PageNumber, plan.Available, plan.Content?.Height ?? 0, Steps(plan),
                    sections[s].Walk(plan, context, last: i == plans[s].Count - 1)));
            }
        }
        return new LayoutReport(pages);
    }

    private static List<PageBreakStep> Steps(PagePlan plan)
    {
        var steps = new List<PageBreakStep>();
        if (plan.Next is null) return steps;
        if (plan.Reason is { } reason)
            steps.Add(new PageBreakStep(reason, BreakNote.Describe(plan.Next), "the content", plan.Available - (plan.Content?.Height ?? 0), null));
        for (BreakNote? note = plan.Note; note is not null; note = note.Inner) steps.Add(note.ToStep());
        return steps;
    }

    /// <summary>Where everything on a page landed, at the places <see cref="Draw"/> draws it.</summary>
    private LayoutWalk Walk(PagePlan plan, PageContext context, bool last)
    {
        double width = PageWidth - Margins.Left - Margins.Right;
        var walk = new LayoutWalk { Area = PageArea.Header, Direction = Direction };
        if (LayRunning(Header, context, width) is { } header) walk.Visit(header, Margins.Left, Margins.Top, width);
        walk.Area = PageArea.Content;
        if (plan.Content is { } content) walk.Visit(content, Margins.Left, plan.ContentTop, width);
        walk.Area = PageArea.Footer;
        if (LayRunning(Footer, context, width) is { } footer) walk.Visit(footer, Margins.Left, FooterBottom(last) - footer.Height, width);
        return walk;
    }

    /// <summary>
    /// The message for content that cannot start even on an empty page. It names the innermost element that is in the
    /// way, found by asking each container for the room it would give its children there.
    /// </summary>
    private static string TooTall(Element content, double width, double page, int pageNumber)
    {
        Element culprit = content;
        while (Blocked(culprit, width, page) is { } inner) (culprit, width, page) = inner;
        double? needed = culprit switch
        {
            // A paragraph splits between lines, so it is one line that does not fit.
            TextBlock t => t.Style.LineAdvance,
            // Each of its rows would fit; the header, the opening and the footer rows leave too little.
            Table => null,
            _ => culprit.Layout(width, double.PositiveInfinity, double.PositiveInfinity).Fragment?.Height,
        };
        string what = culprit is TextBlock ? $"a line of {BreakNote.Describe(culprit)}" : BreakNote.Describe(culprit);
        string room = needed is { } n
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what} needs {n:0.#} pt and has {page:0.#} pt on page {pageNumber}")
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what} has {page:0.#} pt on page {pageNumber}, too little for its repeated rows and one more");
        return $"Content does not fit on an empty page; an unbreakable element is taller than the page: {room}.";
    }

    private static (Element, double, double)? Blocked(Element container, double width, double page)
    {
        foreach (var (element, room, height) in container.Inside(width, page))
        {
            if (element.Unspaced is PageBreak) continue;
            LayoutResult r = element.Layout(room, height, height);
            if (r.Status != LayoutStatus.Full && !r.Started) return (element, room, height);
        }
        return null;
    }
}
