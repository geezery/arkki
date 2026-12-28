namespace Arkki.Pdf;

/// <summary>
/// The structure tree as a file will have it: without what was drawn on pages that were removed since, without elements
/// that hold nothing, in the order of the pages, and with each form field that has no place of its own after its page.
/// The tree itself is not changed, so a document can be drawn on and saved again.
/// </summary>
internal sealed class StructureView
{
    private readonly Dictionary<PdfPage, int> _pages = [];
    // The first page that has something of an element, or -1 when none has.
    private readonly Dictionary<StructureElement, int> _firstPage = [];

    public StructureView(StructureTree tree, IReadOnlyList<PdfPage> pages)
    {
        for (int i = 0; i < pages.Count; i++) _pages.Add(pages[i], i);
        Children = [.. tree.Root.Kids.Select(k => (Element: k.Element!, IsLoose: false))
            .Concat(tree.LooseFields.Select(f => (Element: f, IsLoose: true)))
            .Where(c => FirstPage(c.Element) >= 0)
            .OrderBy(c => FirstPage(c.Element)).ThenBy(c => c.IsLoose)
            .Select(c => c.Element)];
    }

    /// <summary>The top elements of the document, in reading order.</summary>
    public IReadOnlyList<StructureElement> Children { get; }

    /// <summary>The page's place in the document, or -1 when it was removed.</summary>
    public int IndexOf(PdfPage page) => _pages.GetValueOrDefault(page, -1);

    /// <summary>What an element holds in the file.</summary>
    public IEnumerable<StructureElement.Kid> KidsOf(StructureElement element)
    {
        foreach (StructureElement.Kid kid in element.Kids)
            if (Keeps(kid)) yield return kid;
    }

    /// <summary>True for a kid the file will have.</summary>
    public bool Keeps(StructureElement.Kid kid) => kid.Element is { } child ? FirstPage(child) >= 0 || IsEmptyCell(child) : PageOf(kid) >= 0;

    /// <summary>Every element under the top, each before what it holds.</summary>
    public IEnumerable<StructureElement> All()
    {
        var open = new Stack<StructureElement>(Children.Reverse());
        while (open.TryPop(out StructureElement? element))
        {
            yield return element;
            // A large table has an element for every cell: no list is made of each one's kids to turn it around.
            for (int i = element.Kids.Count - 1; i >= 0; i--)
                if (element.Kids[i] is { Element: { } child } kid && Keeps(kid)) open.Push(child);
        }
    }

    // An empty cell stays, and an empty row: without them the rows of a table would not be of one width.
    private bool IsEmptyCell(StructureElement element) =>
        element.Type is "TR" or "TH" or "TD" && IndexOf(element.Page!) >= 0;

    private int PageOf(StructureElement.Kid kid) => kid.Annotation is not { } annotation ? IndexOf(kid.Page!)
        : annotation is LinkAnnotation { Target: { } target } && IndexOf(target) < 0 ? -1 : IndexOf(annotation.Page);

    /// <summary>The first page that has something of an element.</summary>
    public int FirstPageOf(StructureElement element) => FirstPage(element);

    private int FirstPage(StructureElement element)
    {
        if (_firstPage.TryGetValue(element, out int known)) return known;
        int first = -1;
        foreach (StructureElement.Kid kid in element.Kids)
        {
            int page = kid.Element is { } child ? FirstPage(child) : PageOf(kid);
            if (page >= 0 && (first < 0 || page < first)) first = page;
        }
        return _firstPage[element] = first;
    }
}
