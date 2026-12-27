using System.Text;

namespace Arkki.Pdf;

/// <summary>
/// One element of a tagged document's structure tree: what it is, and in reading order what it holds, which is other
/// elements, stretches of marked content on pages, and annotations.
/// </summary>
internal sealed class StructureElement(string type, StructureElement? parent, PdfPage? page)
{
    /// <summary>Something an element holds: another element, or marked content on a page, or an annotation.</summary>
    internal readonly record struct Kid(StructureElement? Element, PdfPage? Page, int Mark, PageAnnotation? Annotation);

    /// <summary>The standard structure type, such as "P" or "TD".</summary>
    public string Type { get; } = type;
    public StructureElement? Parent { get; } = parent;
    /// <summary>The page the element began on.</summary>
    public PdfPage? Page { get; } = page;
    public List<Kid> Kids { get; } = [];

    /// <summary>True for an element that only groups others: what is drawn straight into it is decoration, such as a cell's background.</summary>
    public bool Groups { get; init; }

    /// <summary>What a reader hears instead of the content.</summary>
    public string? Alt { get; set; }
    /// <summary>The text the content stands for, and what an abbreviation in it is short for.</summary>
    public string? ActualText { get; set; }
    public string? Expansion { get; set; }
    public string? Language { get; set; }
    /// <summary>The body of the attribute dictionary, such as "/O /Table /ColSpan 2"; null for none.</summary>
    public string? Attributes { get; set; }

    /// <summary>True for a header cell that other cells name as theirs: it is written with an id.</summary>
    public bool IsNamed { get; set; }
    /// <summary>The id the element was last written with.</summary>
    public byte[]? WrittenId { get; set; }
    /// <summary>The header cells of a cell of a table whose headers cannot be told by rows and columns alone.</summary>
    public List<StructureElement>? Headers { get; set; }
    /// <summary>What the layout keeps of an element between the pages it is drawn on.</summary>
    public object? State { get; set; }

    /// <summary>What the element is called in a message: a class name, or the text of a heading.</summary>
    public string? Name { get; set; }

    /// <summary>A link's text as it is drawn, which describes the link when nothing else does.</summary>
    public StringBuilder? Text { get; init; }
    /// <summary>What a link's annotation says of itself; null for its text.</summary>
    public string? Description { get; set; }

    /// <summary>For a list: the content of its last item, where a list nested under that item goes.</summary>
    public StructureElement? LastBody { get; set; }
    /// <summary>For a paragraph that goes on to the next page in the middle of a link: that link.</summary>
    public OpenLink? OpenLink { get; set; }

    /// <summary>A figure's box on its page, in the canvas's coordinates.</summary>
    public (double X0, double Y0, double X1, double Y1)? Box { get; private set; }
    private bool _framed;

    /// <summary>Sets the box, for a picture whose place is known: what is drawn of it may reach outside and be cut off.</summary>
    public void Frame(double x, double y, double width, double height)
    {
        Cover(x, y, width, height);
        _framed = true;
    }

    /// <summary>Makes the box reach over this rectangle too.</summary>
    public void Cover(double x, double y, double width, double height)
    {
        if (_framed) return;
        double x1 = Math.Max(x, x + width), y1 = Math.Max(y, y + height);
        (x, y) = (Math.Min(x, x + width), Math.Min(y, y + height));
        Box = Box is { } b ? (Math.Min(b.X0, x), Math.Min(b.Y0, y), Math.Max(b.X1, x1), Math.Max(b.Y1, y1)) : (x, y, x1, y1);
    }
}

/// <summary>A link in a paragraph being drawn, and its element: the link's text can go on over lines and pages.</summary>
internal sealed record OpenLink(Layout.TextLink Link, StructureElement Element);
