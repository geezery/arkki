using System.Globalization;

namespace Arkki.Pdf.Layout;

/// <summary>One step of the explanation of a page break: which element, what happened to it, and the room there was.</summary>
public sealed class PageBreakStep
{
    private readonly bool _withNext;

    internal PageBreakStep(PageBreakKind kind, string element, string detail, double roomLeft, double? needed, bool withNext = false)
    {
        Kind = kind; Element = element; Detail = detail; RoomLeft = roomLeft; Needed = needed; _withNext = withNext;
    }

    /// <summary>What happened.</summary>
    public PageBreakKind Kind { get; }

    /// <summary>The element, named by its kind and the start of its text, such as <c>text "Terms of payment"</c>.</summary>
    public string Element { get; }

    /// <summary>Where in its container it is, or which of its own rows or lines the break fell at.</summary>
    public string Detail { get; }

    /// <summary>The room left on the page where the element stood, in points.</summary>
    public double RoomLeft { get; }

    /// <summary>
    /// For an element that moved whole, the height it takes on an empty page, in points; for one that was to stay whole
    /// and could not (<see cref="PageBreakKind.KeepGivenUp"/>), the height all of it takes. Null otherwise.
    /// </summary>
    public double? Needed { get; }

    /// <summary>
    /// True when a paragraph split after its first line, which stands alone at the bottom of the page (an orphan).
    /// <see cref="TextBlock.MinLinesAtBreak"/> prevents it.
    /// </summary>
    public bool LeavesOrphan { get; internal init; }

    /// <summary>
    /// True when a paragraph split before its last line, which stands alone at the top of the next page (a widow).
    /// <see cref="TextBlock.MinLinesAtBreak"/> prevents it.
    /// </summary>
    public bool LeavesWidow { get; internal init; }

    /// <summary>The step as one line of text.</summary>
    public override string ToString()
    {
        string what = Kind switch
        {
            PageBreakKind.Split => "split here",
            PageBreakKind.MovedWhole => "moved whole to the next page",
            PageBreakKind.KeptWithNext => "moved to the next page to stay with what follows it",
            PageBreakKind.ForcedBreak => "ends the page",
            PageBreakKind.ReservedArea => "moved on to leave room for the last page's reserved area",
            PageBreakKind.KeepGivenUp when _withNext => "could not stay with what follows it: a page is too short for both",
            PageBreakKind.KeepGivenUp => "was to stay whole but split: a page is too short for it",
            PageBreakKind.KeptLines => "starts the next page so that enough lines stay together",
            _ => "waited for the next page, which has more room",
        };
        string room = Needed is { } n
            ? string.Create(CultureInfo.InvariantCulture, $": needs {n:0.#} pt, {RoomLeft:0.#} pt were left")
            : Kind is PageBreakKind.Split or PageBreakKind.KeptWithNext or PageBreakKind.KeepGivenUp or PageBreakKind.KeptLines
                ? string.Create(CultureInfo.InvariantCulture, $" ({RoomLeft:0.#} pt were left)") : "";
        string alone = (LeavesOrphan, LeavesWidow) switch
        {
            (true, true) => ", one line alone on each side",
            (true, false) => ", the first line alone at the bottom",
            (false, true) => ", the last line alone on the next page",
            _ => "",
        };
        return $"{Detail}: {Element} {what}{room}{alone}";
    }
}
