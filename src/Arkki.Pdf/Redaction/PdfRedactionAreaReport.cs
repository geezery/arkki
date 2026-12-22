using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>What was removed for one marked area. Something that lay in two areas is counted in the first.</summary>
public sealed class PdfRedactionAreaReport
{
    internal PdfRedactionAreaReport(int pageIndex, PdfBox box, string? text)
    {
        PageIndex = pageIndex;
        Box = box;
        Text = text;
    }

    /// <summary>The zero-based page of the area.</summary>
    public int PageIndex { get; }

    /// <summary>The area, in the coordinates of the page's canvas.</summary>
    public PdfBox Box { get; }

    /// <summary>The text given to <see cref="PdfRedactionPlan.Text"/> that this area is a match of; null for an area marked by place.</summary>
    public string? Text { get; }

    /// <summary>Glyphs taken out of the page's text, including text in forms the page paints and text no one sees.</summary>
    public int Glyphs { get; internal set; }

    /// <summary>
    /// Pieces of text removed whole because their places could not be known exactly (a font without exact widths, a
    /// Type 3 font, vertical writing) and their line could reach the area.
    /// </summary>
    public int TextsRemovedWhole { get; internal set; }

    /// <summary>Images whose samples or blocks were blanked where the area covers them.</summary>
    public int ImagesBlanked { get; internal set; }

    /// <summary>Images removed whole: inline images, images the area covers wholly, and images whose coding cannot be blanked in part.</summary>
    public int ImagesRemoved { get; internal set; }

    /// <summary>Paths cut at the area's edge, or not painted when their paint could not be cut.</summary>
    public int Paths { get; internal set; }

    /// <summary>Shadings and other painting operations removed whole because they reach the area.</summary>
    public int OtherRemoved { get; internal set; }

    /// <summary>Annotations removed because their box touches the area, form field widgets included.</summary>
    public int Annotations { get; internal set; }

    /// <summary>Form fields removed with their values because one of their widgets touches the area.</summary>
    public int Fields { get; internal set; }

    /// <summary>True when anything was removed for the area.</summary>
    public bool RemovedAnything => Glyphs + TextsRemovedWhole + ImagesBlanked + ImagesRemoved + Paths + OtherRemoved + Annotations + Fields > 0;
}
