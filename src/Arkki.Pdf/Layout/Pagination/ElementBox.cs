using System.Globalization;

namespace Arkki.Pdf.Layout;

/// <summary>
/// Where one element, or the part of it that is on this page, landed (<see cref="PageReport.Elements"/>). Places are in
/// points from the page's top-left corner, y down, as on a <see cref="PdfCanvas"/>.
/// </summary>
public sealed class ElementBox
{
    internal ElementBox(string element, PageArea area, int depth, double x, double y, double width, double height)
    {
        Element = element; Area = area; Depth = depth; X = x; Y = y; Width = width; Height = height;
    }

    /// <summary>The element, named by its kind and the start of its text, such as <c>text "Terms of payment"</c>.</summary>
    public string Element { get; }

    /// <summary>Whether it stands in the page's content, its header or its footer.</summary>
    public PageArea Area { get; }

    /// <summary>How many elements it is inside of: 0 for the outermost.</summary>
    public int Depth { get; }

    /// <summary>The distance from the page's left edge to the element's, in points.</summary>
    public double X { get; }

    /// <summary>The distance from the page's top edge to the element's, in points.</summary>
    public double Y { get; }

    /// <summary>The width in points: the drawn frame of an image or a barcode, and for other elements the width they were given.</summary>
    public double Width { get; }

    /// <summary>The height on this page, in points.</summary>
    public double Height { get; }

    /// <summary>The box as one line of text.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Element} at ({X:0.#}, {Y:0.#}), {Width:0.#} × {Height:0.#} pt");
}
