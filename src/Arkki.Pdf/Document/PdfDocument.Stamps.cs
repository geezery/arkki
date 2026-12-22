using Arkki.Pdf.Merging;

namespace Arkki.Pdf;

// Stamps on imported pages: the names this document gives its resources, checked against the page's own.
public sealed partial class PdfDocument
{
    /// <summary>
    /// The new names this document's resources take on an imported page that already uses their usual names;
    /// null for a page without such a clash.
    /// </summary>
    internal Dictionary<string, string>? StampRenames(PdfPage page)
    {
        string[] fonts = [.. _fonts.Where(f => f.IsUsed).Select(f => f.ResourceName)];
        string[] xobjects = [.. Enumerable.Range(1, _images.Count).Select(i => "AkI" + i), .. Enumerable.Range(1, _graphics.Count).Select(i => "AkX" + i)];
        string[] states = [.. Enumerable.Range(1, _opacities.Count).Select(i => "AkG" + i)];
        return StampNames.Clashes(page.Source!, page.SourcePage!, ("Font", fonts), ("XObject", xobjects), ("ExtGState", states));
    }
}
