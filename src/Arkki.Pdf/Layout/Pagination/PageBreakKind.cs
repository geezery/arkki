namespace Arkki.Pdf.Layout;

/// <summary>Why one step of a page break happened, in a <see cref="LayoutReport"/>.</summary>
public enum PageBreakKind
{
    /// <summary>The element began on this page and goes on on the next: a paragraph between lines, a table between rows.</summary>
    Split,

    /// <summary>The element did not fit in the room left and moves whole to the next page.</summary>
    MovedWhole,

    /// <summary>The element moves to the next page to stay with what follows it (<see cref="KeepWithNext"/>, a row's <c>KeepWithNext</c>, a group's header).</summary>
    KeptWithNext,

    /// <summary>A <see cref="PageBreak"/> ended the page.</summary>
    ForcedBreak,

    /// <summary>The content fitted, but not together with <see cref="FlowDocument.LastPageReserve"/>, so its end moved to one more page.</summary>
    ReservedArea,

    /// <summary>The page stayed empty because what comes next fits whole only on the next page, which has more room.</summary>
    WaitedForRoom,

    /// <summary>
    /// Something that was to stay on one page could not, because a page is too short for it: a <see cref="KeepTogether"/>,
    /// a <see cref="Row"/> or a table row that split as a last resort, or an element, a table row or a group's header that
    /// was to stay with what follows it and does not.
    /// </summary>
    KeepGivenUp,

    /// <summary>
    /// Lines of a paragraph that would have fitted moved to the next page so that at least
    /// <see cref="TextBlock.MinLinesAtBreak"/> lines stand together on each side of the break.
    /// </summary>
    KeptLines,
}
