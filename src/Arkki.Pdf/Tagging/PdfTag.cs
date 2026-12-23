namespace Arkki.Pdf;

/// <summary>
/// What a piece of a page is to someone who cannot see it, for <see cref="PdfCanvas.BeginTag"/>: the standard
/// structure types of a tagged PDF that Arkki writes. The layout engine tags its own elements.
/// </summary>
public enum PdfTag
{
    /// <summary>A paragraph.</summary>
    P,
    /// <summary>A heading of the first level: the document's title or a chapter.</summary>
    H1,
    /// <summary>A heading of the second level.</summary>
    H2,
    /// <summary>A heading of the third level.</summary>
    H3,
    /// <summary>A heading of the fourth level.</summary>
    H4,
    /// <summary>A heading of the fifth level.</summary>
    H5,
    /// <summary>A heading of the sixth level.</summary>
    H6,
    /// <summary>A part of a paragraph.</summary>
    Span,
    /// <summary>A link: its text and the area made with <see cref="PdfCanvas.Link(double, double, double, double, Uri)"/>.</summary>
    Link,
    /// <summary>A picture, a chart or a barcode, described by its alternative text.</summary>
    Figure,
    /// <summary>The caption of a picture or a table.</summary>
    Caption,
    /// <summary>A section: it groups other tags and holds nothing drawn itself.</summary>
    Sect,
    /// <summary>A group with no meaning of its own; it holds nothing drawn itself.</summary>
    Div,
    /// <summary>A list, of <see cref="LI"/>; it holds nothing drawn itself.</summary>
    L,
    /// <summary>A list item, of an <see cref="Lbl"/> and an <see cref="LBody"/>; it holds nothing drawn itself.</summary>
    LI,
    /// <summary>A list item's bullet or number.</summary>
    Lbl,
    /// <summary>A list item's content.</summary>
    LBody,
    /// <summary>A table, of <see cref="TR"/>; it holds nothing drawn itself.</summary>
    Table,
    /// <summary>A table row, of <see cref="TH"/> and <see cref="TD"/>; it holds nothing drawn itself.</summary>
    TR,
    /// <summary>A cell that heads its column.</summary>
    TH,
    /// <summary>A table cell.</summary>
    TD,
}
