namespace Arkki.Pdf.Layout;

/// <summary>
/// Collects where every element of a page landed, for <see cref="FlowDocument.Diagnose"/>. It goes through the page's
/// fragments the way drawing does (<see cref="Fragment.Walk"/>), after pagination; rendering never runs it.
/// </summary>
internal sealed class LayoutWalk
{
    // Less than anything one can see; sums of shares of a width miss it by far less.
    private const double Tolerance = 0.01;

    private int _depth;

    public List<ElementBox> Elements { get; } = [];
    public List<LayoutOverflow> Overflows { get; } = [];

    /// <summary>The part of the page being walked.</summary>
    public PageArea Area { get; set; }

    /// <summary>The direction of what is being walked, as <see cref="PdfCanvas.Direction"/> has it when it is drawn.</summary>
    public TextDirection Direction { get; set; }

    /// <summary>Goes through a fragment and what it holds; <paramref name="room"/> is the width its container gave it.</summary>
    public void Visit(Fragment fragment, double x, double y, double room)
    {
        if (fragment.IsBlank) return;
        // Elements of the library are as wide as they are told; one written outside may answer with more.
        Overflow(fragment, x, y, room, fragment.Width);
        fragment.Walk(this, x, y);
    }

    /// <summary>Records the element a fragment is of.</summary>
    public void Add(Fragment fragment, double x, double y, double width, double height) =>
        Elements.Add(new ElementBox(NameOf(fragment), Area, _depth, x, y, Math.Max(0, width), height));

    /// <summary>What is visited until <see cref="Leave"/> stands inside the element added last.</summary>
    public void Enter() => _depth++;

    /// <summary>Ends <see cref="Enter"/>.</summary>
    public void Leave() => _depth--;

    /// <summary>Records an overflow when <paramref name="needed"/> is more than <paramref name="room"/>.</summary>
    public void Overflow(Fragment fragment, double x, double y, double room, double needed, bool wrapped = false)
    {
        room = Math.Max(0, room);
        if (needed > room + Tolerance) Overflows.Add(new LayoutOverflow(NameOf(fragment), Area, x, y, room, needed - room, wrapped));
    }

    private static string NameOf(Fragment fragment) => fragment.Source is { } source ? BreakNote.Describe(source) : fragment.GetType().Name;
}
