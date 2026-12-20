namespace Arkki.Pdf.Layout;

/// <summary>What <see cref="FlowDocument.Measure"/> found: how many pages a flow takes and how full the last one is.</summary>
/// <param name="PageCount">The number of pages.</param>
/// <param name="LastPageUsed">The height of the content on the last page, in points, without the header and the footer.</param>
/// <param name="LastPageFree">
/// The height left for content below it on the last page, in points, after the footer and
/// <see cref="FlowDocument.LastPageReserve"/>.
/// </param>
public readonly record struct FlowMeasure(int PageCount, double LastPageUsed, double LastPageFree);
