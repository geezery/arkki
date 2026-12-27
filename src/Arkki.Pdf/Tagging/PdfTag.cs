namespace Arkki.Pdf;

/// <summary>
/// What a piece of a page is to someone who cannot see it, for <see cref="PdfCanvas.BeginTag(PdfTag, string?)"/>: the standard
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
    /// <summary>A list item, holding <see cref="Lbl"/> and <see cref="LBody"/>; it holds nothing drawn itself.</summary>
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
    /// <summary>A footnote or an endnote, said apart from the text it belongs to.</summary>
    Note,
    /// <summary>What points to something elsewhere in the document: the mark of a footnote, an entry of a list of contents.</summary>
    Reference,
    /// <summary>A quotation of one or more paragraphs.</summary>
    BlockQuote,
    /// <summary>A quotation within a line of text.</summary>
    Quote,
    /// <summary>Program text.</summary>
    Code,
    /// <summary>A formula; like a <see cref="Figure"/> it needs a description of what it says.</summary>
    Formula,
    /// <summary>A list of contents, of <see cref="TOCI"/>; it holds nothing drawn itself.</summary>
    TOC,
    /// <summary>One entry of a list of contents.</summary>
    TOCI,
    /// <summary>A large part of a document, such as a volume or a chapter; it only groups other tags.</summary>
    Part,
    /// <summary>An article: a text that stands by itself among others; it only groups other tags.</summary>
    Art,
}
