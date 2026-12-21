using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>
/// How a <see cref="FlowDocument"/> fills its pages, from <see cref="FlowDocument.Diagnose"/>: for each page the room it
/// had, how much was used, why it ended where it did, where every element landed and which ones are too wide. For
/// finding out why a table moved to the next page, why a page ends with white space, or how close a one-page invoice is
/// to a second page. <see cref="ToString"/> gives the report as text for a log, without the elements' places.
/// </summary>
public sealed class LayoutReport
{
    internal LayoutReport(IReadOnlyList<PageReport> pages) => Pages = pages;

    /// <summary>The pages, first to last.</summary>
    public IReadOnlyList<PageReport> Pages { get; }

    /// <summary>The number of pages.</summary>
    public int PageCount => Pages.Count;

    /// <summary>The report as lines of text, one block per page: the room, why the page ended, and what is too wide.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (PageReport page in Pages)
        {
            sb.Append(CultureInfo.InvariantCulture, $"Page {page.PageNumber}: {page.Used:0.#} of {page.Available:0.#} pt used, {page.Free:0.#} pt free");
            sb.Append('\n');
            foreach (PageBreakStep step in page.Break) sb.Append("  ").Append(step).Append('\n');
            foreach (LayoutOverflow overflow in page.Overflows) sb.Append("  ").Append(overflow).Append('\n');
        }
        return sb.ToString();
    }
}
