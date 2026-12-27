using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Counts what drawing a page takes, so that a file made to take forever, or all the memory there is, is refused instead.
/// Work is counted in units of about one pixel painted: every loop whose length the file decides counts its turns here.
/// Memory is what the page keeps at once in clips, masks and layers. Real pages stay far below both limits.
/// </summary>
/// <param name="pixels">The size of the picture.</param>
/// <param name="cancellation">Stops the drawing when the caller asks for it.</param>
internal sealed class RenderBudget(long pixels, CancellationToken cancellation)
{
    private const int ChecksApart = 256;

    // The heaviest pages of real documents take some thirty units for each pixel of the picture; a page of ten thousand
    // paths or letters takes some millions whatever its size. Here is room for more than ten times both.
    private long _left = 400_000_000 + pixels * 400;

    // Eight layers of the whole picture, or thirty-two clips: a page nests a handful.
    private readonly long _mostKept = 32L * 1024 * 1024 + pixels * 32;

    private int _untilCheck = ChecksApart;

    /// <summary>Counts work; throws when the page has asked for too much, or the caller has cancelled.</summary>
    public void Spend(long work)
    {
        if ((_left -= Math.Max(0, work)) < 0) throw ReaderLimit.Refused("The page asks for more work than any real page does; it is refused.");
        if (--_untilCheck > 0) return;
        _untilCheck = ChecksApart;
        cancellation.ThrowIfCancellationRequested();
    }

    /// <summary>Throws when the page keeps more bytes at once than any real page does.</summary>
    public void Keep(long bytes)
    {
        if (bytes > _mostKept) throw ReaderLimit.Refused("The page keeps more clips, masks and layers at once than any real page does; it is refused.");
    }
}
