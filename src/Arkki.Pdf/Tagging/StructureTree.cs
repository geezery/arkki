namespace Arkki.Pdf;

/// <summary>
/// The structure of a tagged document as its pages are drawn: elements are added in drawing order, which for a layout is
/// reading order. An element that goes on over a page break is asked for again by its identity, a token that the layout
/// makes where it breaks the element.
/// </summary>
internal sealed class StructureTree
{
    private readonly Dictionary<object, StructureElement> _known = [];

    /// <summary>The element everything else is in.</summary>
    public StructureElement Root { get; } = new("Document", null, null) { Groups = true };

    /// <summary>The form fields made with no tag open, which follow the content of their page.</summary>
    public List<StructureElement> LooseFields { get; } = [];

    /// <summary>The element known by <paramref name="identity"/>, or a new one at the end of <paramref name="parent"/>.</summary>
    public StructureElement Element(string type, StructureElement parent, PdfPage page, object? identity, bool groups)
    {
        if (identity is not null && _known.TryGetValue(identity, out StructureElement? known)) return known;
        var element = new StructureElement(type, parent, page) { Groups = groups, Text = type == "Link" ? new() : null };
        parent.Kids.Add(new(element, null, 0, null));
        if (identity is not null) _known.Add(identity, element);
        return element;
    }
}
