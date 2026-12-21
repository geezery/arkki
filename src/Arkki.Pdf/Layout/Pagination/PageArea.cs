namespace Arkki.Pdf.Layout;

/// <summary>The part of a page an element of a <see cref="LayoutReport"/> stands in.</summary>
public enum PageArea
{
    /// <summary>The content that flows over the pages (<see cref="FlowDocument.Content"/>).</summary>
    Content,
    /// <summary>The page's header (<see cref="FlowDocument.Header"/>).</summary>
    Header,
    /// <summary>The page's footer (<see cref="FlowDocument.Footer"/>).</summary>
    Footer,
}
