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
}
