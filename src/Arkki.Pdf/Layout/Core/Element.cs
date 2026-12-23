namespace Arkki.Pdf.Layout;

/// <summary>
/// A node of the document tree. Elements are plain data: they can be built in code, by a fluent
/// chain of modifiers, or from a stored template. Layout is a pure function of the element and
/// the space offered, which is what makes pagination and testing simple.
/// </summary>
public abstract class Element
{
    /// <summary>Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.</summary>
    public abstract LayoutResult Layout(double width, double height);

    /// <summary>
    /// Draws the element at one place on a page, with its top left corner at (<paramref name="x"/>, <paramref name="y"/>)
    /// in points, and returns the height it took: a table in a corner of a drawing, a paragraph on a label. A flow of
    /// pages is a <see cref="FlowDocument"/>; this draws all of the element or nothing.
    /// </summary>
    /// <param name="canvas">The canvas to draw on.</param>
    /// <param name="x">Points from the left edge of the page.</param>
    /// <param name="y">Points from the top edge of the page.</param>
    /// <param name="width">The width the element is laid out in, in points.</param>
    /// <param name="height">The most height it may take, in points; what is left of the page below <paramref name="y"/> when null.</param>
    /// <exception cref="InvalidOperationException">The element does not fit; nothing is drawn.</exception>
    public double DrawOn(PdfCanvas canvas, double x, double y, double width, double? height = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        double room = height ?? canvas.Page.Height - y;
        LayoutResult result = Layout(width, room, double.PositiveInfinity);
        if (result.Status != LayoutStatus.Full || result.Fragment is not { } fragment)
            throw new InvalidOperationException(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{GetType().Name} does not fit in {width:0.#} x {room:0.#} pt. Give it more height or width, or let a FlowDocument divide it over pages."));
        fragment.Draw(canvas, x, y);
        return fragment.Height;
    }

    /// <summary>
    /// Lays the element out knowing <paramref name="page"/>, the height it would get at the top of an empty
    /// page. What is taller than that can never stay whole, so a container that knows it gives up, as a last
    /// resort, what it was asked to keep together. Positive infinity means the page is not known, and then
    /// nothing is given up. An element written outside the library lays out as it always did.
    /// </summary>
    internal virtual LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = Layout(width, height);
        // What the element is, for a layout report; an element written outside the library is named here too.
        if (r.Fragment is { Source: null } fragment) fragment.Source = this;
        return r;
    }

    /// <summary>
    /// The elements inside this one, each with the width and the height an empty page of height <paramref name="page"/>
    /// leaves it. Asked only when nothing fits, to name what is in the way.
    /// </summary>
    internal virtual IEnumerable<(Element Element, double Width, double Page)> Inside(double width, double page) => [];

    /// <summary>
    /// The width the element takes when nothing makes it wrap, in points: the longest line of a paragraph, an image's
    /// width at its largest, a container's children side by side or one above the other. An automatic column
    /// (<see cref="Len.Auto"/>) sizes itself from it. Zero for an element that cannot say, such as one written outside
    /// the library.
    /// </summary>
    internal virtual double NaturalWidth => 0;

    /// <summary>Space wanted above the element when a <see cref="Column"/> stacks it below another; the larger of two neighbours' spaces wins.</summary>
    internal virtual double SpaceAbove => 0;

    /// <summary>Space wanted below the element when a <see cref="Column"/> stacks another below it.</summary>
    internal virtual double SpaceBelow => 0;

    /// <summary>The element without the <see cref="Spaced"/> around it: what a container asks when an element's kind matters to it.</summary>
    internal virtual Element Unspaced => this;
}
