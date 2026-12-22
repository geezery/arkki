using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// What <see cref="PdfRedactor.Redact"/> removes: areas of pages, every place a text is written, and which items of the
/// document to keep. Areas are in the coordinates <see cref="PdfTextRun"/> boxes use (points from the top-left corner
/// of the page's crop box, y down, before the page's rotation), so a box that <see cref="PdfReader.FindText"/> or
/// <see cref="PdfReader.SearchText(string, PdfTextSearchOptions?)"/> returns can be marked as it is.
/// </summary>
public sealed class PdfRedactionPlan
{
    internal PdfRedactionPlan() { }

    internal List<(int PageIndex, PdfBox Box, Color Color)> Areas { get; } = [];
    internal List<(string Text, Color Color)> Texts { get; } = [];

    /// <summary>
    /// Keeps the document information (title, author, subject, keywords and the rest) in the redacted file. An entry
    /// that holds a text given to <see cref="Text"/> is left out all the same.
    /// </summary>
    public bool KeepDocumentInfo { get; set; }

    /// <summary>
    /// Keeps the bookmarks, as titles and the places they open; their actions are not kept. A bookmark whose title holds
    /// a text given to <see cref="Text"/> is left out, and its children take its place.
    /// </summary>
    public bool KeepBookmarks { get; set; }

    /// <summary>Keeps the document's attached files. They are kept as they are: nothing inside them is redacted.</summary>
    public bool KeepAttachments { get; set; }

    /// <summary>Marks an area of a page; what lies in it is removed and the area is painted over.</summary>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="x">Points from the left edge of the page's crop box.</param>
    /// <param name="y">Points down from the top edge of the page's crop box.</param>
    /// <param name="width">The area's width in points; more than zero.</param>
    /// <param name="height">The area's height in points; more than zero.</param>
    /// <param name="color">The colour the area is painted with; black when null.</param>
    /// <returns>This plan, to mark the next.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page index is negative, or a number is not finite or the size not positive.</exception>
    public PdfRedactionPlan Area(int pageIndex, double x, double y, double width, double height, Color? color = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        if (!double.IsFinite(x) || !double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(x), "An area's place must be a finite number.");
        if (!(width > 0) || !double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width), "An area's width must be a finite number above zero.");
        if (!(height > 0) || !double.IsFinite(height)) throw new ArgumentOutOfRangeException(nameof(height), "An area's height must be a finite number above zero.");
        Areas.Add((pageIndex, new PdfBox(x, y, width, height), color ?? new Color(0, 0, 0)));
        return this;
    }

    /// <summary>Marks an area of a page given as a box, such as one that text search returned.</summary>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="box">The area, in the coordinates of the page's canvas.</param>
    /// <param name="color">The colour the area is painted with; black when null.</param>
    /// <returns>This plan, to mark the next.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page index is negative, or the box is not finite or has no size.</exception>
    public PdfRedactionPlan Area(int pageIndex, PdfBox box, Color? color = null) => Area(pageIndex, box.X, box.Y, box.Width, box.Height, color);

    /// <summary>
    /// Marks every place a text is written, on every page, as <see cref="PdfReader.SearchText(string, PdfTextSearchOptions?)"/>
    /// finds it with case and character forms ignored; each line a match touches becomes an area. Annotations and
    /// form fields whose text holds it are removed, and the result is searched again for it.
    /// <para>Only text is found: a picture of the words, or text a page draws as outlines, is not.</para>
    /// </summary>
    /// <param name="text">What to remove; not empty or only white space.</param>
    /// <param name="color">The colour each match is painted with; black when null.</param>
    /// <returns>This plan, to mark the next.</returns>
    /// <exception cref="ArgumentException">The text is empty or only white space.</exception>
    public PdfRedactionPlan Text(string text, Color? color = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Texts.Add((text, color ?? new Color(0, 0, 0)));
        return this;
    }
}
