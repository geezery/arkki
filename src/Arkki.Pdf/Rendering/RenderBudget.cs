using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Counts the work of drawing a page, so that a file made to take forever is refused instead. The unit is about the
/// work of painting one pixel; real pages stay far below the limit.
/// </summary>
internal sealed class RenderBudget(long pixels)
{
    // Room for a page that paints all its pixels some hundreds of times, at any resolution.
    private long _left = 1_500_000_000 + pixels * 100;

    public void Spend(long work)
    {
        if ((_left -= Math.Max(0, work)) < 0) throw ReaderLimit.Refused("The page asks for more work than any real page does; it is refused.");
    }
}
