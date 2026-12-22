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
    /// Lays the element out knowing <paramref name="page"/>, the height it would get at the top of an empty
    /// page. What is taller than that can never stay whole, so a container that knows it gives up, as a last
    /// resort, what it was asked to keep together. Positive infinity means the page is not known, and then
    /// nothing is given up. An element written outside the library lays out as it always did.
    /// </summary>
    internal virtual LayoutResult Layout(double width, double height, double page) => Layout(width, height);

    /// <summary>
    /// The width the element takes when nothing makes it wrap, in points: the longest line of a paragraph, an image's
    /// width at its largest, a container's children side by side or one above the other. An automatic column
    /// (<see cref="Len.Auto"/>) sizes itself from it. Zero for an element that cannot say, such as one written outside
    /// the library.
    /// </summary>
    internal virtual double NaturalWidth => 0;

    /// <summary>On an element that is the rest of another for the next page: why that one broke. Read by <see cref="FlowDocument.Diagnose"/>.</summary>
    internal BreakNote? Note { get; set; }

    /// <summary>Space wanted above the element when a <see cref="Column"/> stacks it below another; the larger of two neighbours' spaces wins.</summary>
    internal virtual double SpaceAbove => 0;

    /// <summary>Space wanted below the element when a <see cref="Column"/> stacks another below it.</summary>
    internal virtual double SpaceBelow => 0;
}
