namespace Arkki.Pdf.Layout;

/// <summary>The outcome of laying out an element in the space offered.</summary>
/// <param name="Status">Whether all, part or none of the element fit.</param>
/// <param name="Fragment">What fit, ready to draw; null when nothing did.</param>
/// <param name="Remainder">What did not fit, to lay out on the next page; null when everything fit.</param>
public readonly record struct LayoutResult(LayoutStatus Status, Fragment? Fragment, Element? Remainder)
{
    /// <summary>Nothing fits: the whole element waits for the next page.</summary>
    public static LayoutResult None(Element self) => new(LayoutStatus.None, null, self);
    /// <summary>Everything fits in this fragment.</summary>
    public static LayoutResult Full(Fragment fragment) => new(LayoutStatus.Full, fragment, null);

    /// <summary>Why the element broke, for <see cref="FlowDocument.Diagnose"/>; null when it did not, or has nothing to tell.</summary>
    internal BreakNote? Note { get; init; }

    /// <summary>True when something that can be seen was placed: white space alone does not start an element on a page.</summary>
    internal bool Started => Status != LayoutStatus.None && Fragment is { IsBlank: false };
}
