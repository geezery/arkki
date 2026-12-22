namespace Arkki.Pdf.Layout;

/// <summary>One page of a <see cref="LayoutReport"/>.</summary>
public sealed class PageReport
{
    internal PageReport(int pageNumber, double available, double used, IReadOnlyList<PageBreakStep> breakSteps, LayoutWalk walk)
    {
        PageNumber = pageNumber; Available = available; Used = used; Break = breakSteps;
        Elements = walk.Elements; Overflows = walk.Overflows;
    }

    /// <summary>The page's number, from 1; over all the sections in a report from <see cref="FlowDocument.DiagnoseAll"/>.</summary>
    public int PageNumber { get; }

    /// <summary>The height the page had for content, in points, between the header and the footer.</summary>
    public double Available { get; }

    /// <summary>The height the content takes on the page, in points.</summary>
    public double Used { get; }

    /// <summary>The height left below the content, in points.</summary>
    public double Free => Math.Max(0, Available - Used);

    /// <summary>
    /// Why the page ended, from the outermost element in to the one where the break fell: "the column's third element,
    /// a table, split; its row 41 moved whole: it needs 28.4 points and 12.1 were left". Empty on the last page.
    /// </summary>
    public IReadOnlyList<PageBreakStep> Break { get; }

    /// <summary>
    /// Where each element landed on the page: the header's elements, then the content's, then the footer's, each
    /// container before what it holds. White space and page breaks are left out. What <see cref="FlowDocument"/>'s
    /// callbacks draw straight on the canvas is not an element and is not here.
    /// </summary>
    public IReadOnlyList<ElementBox> Elements { get; }

    /// <summary>The elements that are wider than the room they had; empty on a page where everything fits.</summary>
    public IReadOnlyList<LayoutOverflow> Overflows { get; }
}
