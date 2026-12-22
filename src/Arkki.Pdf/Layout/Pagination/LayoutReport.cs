using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>
/// How a <see cref="FlowDocument"/> fills its pages, from <see cref="FlowDocument.Diagnose"/>: for each page the room it
/// had, how much was used, and why it ended where it did. For finding out why a table moved to the next page, why a page
/// ends with white space, or how close a one-page invoice is to a second page. <see cref="ToString"/> gives the whole
/// report as text for a log.
/// </summary>
public sealed class LayoutReport
{
    internal LayoutReport(IReadOnlyList<PageReport> pages) => Pages = pages;

    /// <summary>The pages, first to last.</summary>
    public IReadOnlyList<PageReport> Pages { get; }

    /// <summary>The number of pages.</summary>
    public int PageCount => Pages.Count;

    /// <summary>The report as lines of text, one block per page.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (PageReport page in Pages)
        {
            sb.Append(CultureInfo.InvariantCulture, $"Page {page.PageNumber}: {page.Used:0.#} of {page.Available:0.#} pt used, {page.Free:0.#} pt free");
            sb.Append('\n');
            foreach (PageBreakStep step in page.Break) sb.Append("  ").Append(step).Append('\n');
        }
        return sb.ToString();
    }
}

/// <summary>One page of a <see cref="LayoutReport"/>.</summary>
public sealed class PageReport
{
    internal PageReport(int pageNumber, double available, double used, IReadOnlyList<PageBreakStep> breakSteps)
    {
        PageNumber = pageNumber; Available = available; Used = used; Break = breakSteps;
    }

    /// <summary>The page's number in the flow, from 1.</summary>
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
}

/// <summary>One step of the explanation of a page break: which element, what happened to it, and the room there was.</summary>
public sealed class PageBreakStep
{
    internal PageBreakStep(PageBreakKind kind, string element, string detail, double roomLeft, double? needed)
    {
        Kind = kind; Element = element; Detail = detail; RoomLeft = roomLeft; Needed = needed;
    }

    /// <summary>What happened.</summary>
    public PageBreakKind Kind { get; }

    /// <summary>The element, named by its kind and the start of its text, such as <c>text "Terms of payment"</c>.</summary>
    public string Element { get; }

    /// <summary>Where in its container it is, or which of its own rows or lines the break fell at.</summary>
    public string Detail { get; }

    /// <summary>The room left on the page where the element stood, in points.</summary>
    public double RoomLeft { get; }

    /// <summary>For an element that moved whole: the height it takes on an empty page, in points; null otherwise.</summary>
    public double? Needed { get; }

    /// <summary>The step as one line of text.</summary>
    public override string ToString()
    {
        string what = Kind switch
        {
            PageBreakKind.Split => "split here",
            PageBreakKind.MovedWhole => "moved whole to the next page",
            PageBreakKind.KeptWithNext => "moved to the next page to stay with what follows it",
            PageBreakKind.ForcedBreak => "ends the page",
            PageBreakKind.ReservedArea => "moved on to leave room for the last page's reserved area",
            _ => "waited for the next page, which has more room",
        };
        string room = Needed is { } n
            ? string.Create(CultureInfo.InvariantCulture, $": needs {n:0.#} pt, {RoomLeft:0.#} pt were left")
            : Kind is PageBreakKind.Split or PageBreakKind.KeptWithNext ? string.Create(CultureInfo.InvariantCulture, $" ({RoomLeft:0.#} pt were left)") : "";
        return $"{Detail}: {Element} {what}{room}";
    }
}
