using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// Copies the tags of opened files into a new one: the elements that hold something of the pages that are kept, with
/// their texts and attributes. Elements all of whose content went are left out, and one that never held any stays when
/// what it is in does, so the rows of a table keep their width.
/// </summary>
internal sealed class StructureCopy(PdfWriter writer, PageImporter importer, StructureNames names, TagPolicy policy)
{
    private static readonly HashSet<string> Standard = ["Document", "DocumentFragment", "Part", "Art", "Sect", "Div", "Aside", "NonStruct", "BlockQuote", "Caption", "TOC", "TOCI", "Index", "Private",
        "P", "H", "H1", "H2", "H3", "H4", "H5", "H6", "Title", "FENote", "Sub", "L", "LI", "Lbl", "LBody", "Table", "TR", "TH", "TD", "THead", "TBody", "TFoot",
        "Span", "Quote", "Note", "Reference", "BibEntry", "Code", "Link", "Annot", "Em", "Strong", "Ruby", "RB", "RT", "RP", "Warichu", "WT", "WP", "Figure", "Formula", "Form", "Artifact"];

    // What an element held is gone; it never held anything; it is a table's cell or row with its content gone; it holds something.
    private enum State { Gone, Neutral, Hollow, Kept }

    private sealed class Node(SourceStructure.Element source)
    {
        public SourceStructure.Element Source { get; } = source;
        public int Id { get; set; }
        public State State { get; set; }
        public bool Touched { get; set; }
        /// <summary>The standard type the element stands for.</summary>
        public string Role { get; init; } = "";
        /// <summary>The first page of the new file that has something of it.</summary>
        public int First { get; set; } = int.MaxValue;
        public string? Attributes { get; set; }
        public string? ActualText { get; set; }
        public byte[]? Name { get; set; }
        public List<(Node? Element, int Page, int Number, int Mark)> Kids { get; } = [];
    }

    /// <summary>The tree of one file for one copy of each of its pages: a page that is in the document twice is tagged twice.</summary>
    private sealed class Part(PdfReader reader, SourceStructure structure)
    {
        public PdfReader Reader { get; } = reader;
        public SourceStructure Structure { get; } = structure;
        /// <summary>The place in the new file of each page of the old one.</summary>
        public Dictionary<int, int> Pages { get; } = [];
        /// <summary>True when the pages are not in the order they had.</summary>
        public bool IsReordered => _reordered ??= !Pages.OrderBy(p => p.Key).Select(p => p.Value).SequenceEqual(Pages.Values.Order());
        private bool? _reordered;
        public Dictionary<int, Node> ByNumber { get; } = [];
        public Dictionary<string, byte[]> Ids { get; } = new(StringComparer.Ordinal);
    }

    private readonly List<Part> _parts = [];
    private readonly HashSet<(PdfReader, int)> _claimed = [];

    /// <summary>True when a page of a file with tags was added.</summary>
    public bool HasPages => _parts.Count > 0;

    /// <summary>For each object with a key of its own: the elements of its marked content, or its one element at -1.</summary>
    public SortedDictionary<int, SortedDictionary<int, int>> Owners { get; } = [];

    /// <summary>Adds a page of an opened file, at its place in the new one. Annotations and forms get their keys here, before they are copied.</summary>
    public void AddPage(PdfReader reader, int source, int page, Func<int> nextKey)
    {
        if (reader.Structure is not { } structure) return;
        Part? part = _parts.Find(p => p.Reader == reader && !p.Pages.ContainsKey(source));
        if (part is null)
        {
            _parts.Add(part = new Part(reader, structure));
            _objects.TryAdd(reader, Objects(structure));
        }
        part.Pages.Add(source, page);
        importer.StructureKeys ??= [];
        foreach (var (number, content) in _objects[reader][source])
            if (!importer.StructureKeys.ContainsKey((reader, number))) importer.StructureKeys.Add((reader, number), (nextKey(), content));
    }

    private readonly Dictionary<PdfReader, ILookup<int, (int Number, bool Content)>> _objects = [];

    /// <summary>The annotations, images and forms the tree speaks of, by page, and whether it speaks of the content of each.</summary>
    private static ILookup<int, (int Number, bool Content)> Objects(SourceStructure structure)
    {
        var found = new List<(int Page, int Number, bool Content)>();
        var open = new Stack<SourceStructure.Element>(structure.Tops.Reverse());
        while (open.TryPop(out SourceStructure.Element? e))
            foreach (SourceStructure.Kid k in e.Kids)
                if (k.Element is { } child) open.Push(child);
                else if (k.Number > 0) found.Add((k.Page, k.Number, k.Mark >= 0));
        return found.ToLookup(f => f.Page, f => (f.Number, f.Content));
    }

    private readonly List<(Part Part, Node Node)> _tops = [];

    /// <summary>How many trees have something in the new file.</summary>
    public int Files => _tops.Select(t => t.Part).Distinct().Count();

    /// <summary>True when all that stays is under one element that groups others, such as the Document of one file.</summary>
    public bool HasOneGroup => _tops is [{ Node.Role: "Document" or "Part" or "Art" or "Sect" or "Div" }];

    /// <summary>
    /// Writes what was drawn here under the one group (<see cref="HasOneGroup"/>), given its number, and tells the
    /// elements with the first page of each: they are put among what the group holds, each after what stands on its
    /// page and the pages before it. A note added on page 1 is then read with page 1, and not after the last page.
    /// </summary>
    public Func<int, List<(int Id, int First)>>? Woven { get; set; }
    private List<(int Id, int First)> _woven = [];
    private Node? _into;

    /// <summary>Decides which elements stay. The pages and their annotations are written by then.</summary>
    public void Plan()
    {
        foreach (Part part in _parts)
            foreach (SourceStructure.Element e in part.Structure.Tops)
                if (Plan(part, e) is { State: State.Kept } top) _tops.Add((part, top));
    }

    /// <summary>
    /// Writes the elements, and returns the topmost with the first page of each. <paramref name="marks"/> takes the owner
    /// of every marked sequence of the pages.
    /// </summary>
    public List<(int Id, int First)> Write(int parentId, int[] pageIds, int[][] marks, string? language)
    {
        List<(Part Part, Node Node)> tops = _tops;
        foreach (var (part, top) in tops) Number(part, top);
        if (Woven is not null && HasOneGroup) (_into, _woven) = (tops[0].Node, [.. Woven(tops[0].Node.Id).OrderBy(w => w.First)]);
        foreach (var (part, top) in tops)
        {
            // A language the old file gave for all its text goes with the text when the new file does not say the same.
            string? own = part.Reader.Language is { Length: > 0 } l && l != language ? l : null;
            Write(part, top, parentId, pageIds, marks, own);
        }
        return [.. tops.Select(t => (t.Node.Id, t.Node.First))];
    }

    private Node Plan(Part part, SourceStructure.Element source)
    {
        var node = new Node(source) { Role = part.Structure.Role(source.Type) };
        bool had = false;
        foreach (SourceStructure.Kid kid in source.Kids)
        {
            if (kid.Element is { } element)
            {
                Node child = Plan(part, element);
                had |= child.State != State.Neutral;
                node.State = (State)Math.Max((int)node.State, (int)(child.State == State.Neutral ? State.Gone : child.State));
                node.Touched |= child.Touched;
                node.First = Math.Min(node.First, child.First);
                node.Kids.Add((child, 0, 0, 0));
                continue;
            }
            had = true;
            if (!part.Pages.TryGetValue(kid.Page, out int page)) continue;
            var (number, mark) = (kid.Number, kid.Mark);
            if (mark >= 0)
            {
                node.Touched |= policy.IsTouched(kid.Page, number, mark);
                if (policy.IsGone(kid.Page, number, mark)) continue;
                // A form's sequences have one element each, so those of a page's second copy have none.
                if (number > 0 && !ClaimStream(part, number)) continue;
            }
            else if (policy.Flattened(part.Reader, number, page) is { } flat) (number, mark, node.Attributes, node.ActualText) = (0, flat.Mark, flat.Attributes, flat.ActualText);
            else if (policy.IsDropped(part.Reader, number))
            {
                node.Touched = true;
                continue;
            }
            else if (!_claimed.Add((part.Reader, number))) continue;
            node.Kids.Add((null, page, number, mark));
            node.State = State.Kept;
            node.First = Math.Min(node.First, page);
        }
        if (!had) node.State = source.Dict.Get("Pg") is PdfRef pg && !part.Pages.Keys.Any(p => part.Reader.Pages[p].Ref.Number == pg.Number) ? State.Gone : State.Neutral;
        else if (node.State == State.Hollow && (node.Role == "Table" || node.Role == "TR" && !policy.Redacts)) node.State = State.Gone;
        else if (node.State == State.Gone && node.Role is "TH" or "TD") node.State = State.Hollow;
        if (part.IsReordered && node.Role is "Document" or "Part" or "Art" or "Sect" or "Div" or "NonStruct") Reorder(node);
        return node;
    }

    /// <summary>Puts what a group holds in the order of the new file's pages; what has no page stays after what it follows.</summary>
    private static void Reorder(Node node)
    {
        int last = -1;
        var placed = node.Kids.Select(k => (Kid: k, At: last = k.Element is null ? k.Page : k.Element.First < int.MaxValue ? k.Element.First : last)).ToList();
        node.Kids.Clear();
        node.Kids.AddRange(placed.OrderBy(p => p.At).Select(p => p.Kid));
    }

    private readonly Dictionary<(PdfReader, int), Part> _streams = [];

    private bool ClaimStream(Part part, int number)
    {
        _streams.TryAdd((part.Reader, number), part);
        return _streams[(part.Reader, number)] == part;
    }

    /// <summary>Gives the elements that stay their object numbers and ids, each before what it holds.</summary>
    private void Number(Part part, Node node)
    {
        node.Id = writer.Reserve();
        if (node.Source.Number > 0) part.ByNumber[node.Source.Number] = node;
        // Of an element that held nothing it is not known which page it was for; a cell is for its row's.
        bool whole = part.Pages.Count == part.Reader.PageCount;
        node.Kids.RemoveAll(k => k.Element is { State: State.Gone } || !whole && k.Element is { State: State.Neutral, Role: not ("TR" or "TH" or "TD") });
        if (part.Reader.Resolve(node.Source.Dict.Get("ID")) is PdfString id)
        {
            string key = Encoding.Latin1.GetString(id.Bytes);
            if (!part.Ids.ContainsKey(key)) names.Owner(part.Ids[key] = node.Name = names.Id(id.Bytes, policy.Redacts), node.Id);
        }
        foreach (var kid in node.Kids) if (kid.Element is { } child) Number(part, child);
    }

    private void Write(Part part, Node node, int parentId, int[] pageIds, int[][] marks, string? language)
    {
        int own = -1;
        var kids = new ByteBuf(64);
        int woven = 0;
        foreach (var (element, page, number, mark) in node.Kids)
        {
            // What was drawn on an earlier page than this kid begins on comes before it.
            if (ReferenceEquals(node, _into))
                for (int first = element?.First ?? page; woven < _woven.Count && _woven[woven].First < first; woven++) kids.Int(_woven[woven].Id).Ascii(" 0 R ");
            if (element is not null)
            {
                kids.Int(element.Id).Ascii(" 0 R ");
                continue;
            }
            if (number == 0)
            {
                marks[page][mark] = node.Id;
                if (own < 0) own = page;
                if (page == own) kids.Int(mark).Sp();
                else kids.Ascii("<< /Type /MCR /Pg ").Int(pageIds[page]).Ascii(" 0 R /MCID ").Int(mark).Ascii(" >> ");
                continue;
            }
            int key = importer.StructureKeys![(part.Reader, number)].Key;
            if (!Owners.TryGetValue(key, out SortedDictionary<int, int>? owners)) Owners.Add(key, owners = []);
            owners[mark] = node.Id;
            int target = policy.StreamCopy(part.Reader, number) ?? importer.ImportObject(part.Reader, number);
            if (mark < 0) kids.Ascii("<< /Type /OBJR /Obj ").Int(target).Ascii(" 0 R /Pg ").Int(pageIds[page]).Ascii(" 0 R >> ");
            else kids.Ascii("<< /Type /MCR /Pg ").Int(pageIds[page]).Ascii(" 0 R /Stm ").Int(target).Ascii(" 0 R /MCID ").Int(mark).Ascii(" >> ");
        }

        if (ReferenceEquals(node, _into))
            for (; woven < _woven.Count; woven++) kids.Int(_woven[woven].Id).Ascii(" 0 R ");
        var b = new ByteBuf(128);
        b.Ascii("<< /Type /StructElem /S /").Bytes(Encoding.Latin1.GetBytes(TypeOf(part, node))).Ascii(" /P ").Int(parentId).Ascii(" 0 R");
        if (own >= 0) b.Ascii(" /Pg ").Int(pageIds[own]).Ascii(" 0 R");
        if (node.Name is { } id) PdfSerializer.WriteString(b.Ascii(" /ID "), id, hex: false);
        var entries = new StructureEntries(part.Reader, part.Structure, importer, names, policy, part.Ids);
        entries.Write(b, node.Source.Dict, node.Touched || node.State == State.Hollow, node.Attributes, language, node.ActualText);
        if (part.Reader.Resolve(node.Source.Dict.Get("Ref")) is PdfArray refs)
        {
            int[] kept = [.. refs.Items.OfType<PdfRef>().Select(r => part.ByNumber.TryGetValue(r.Number, out Node? n) ? n.Id : 0).Where(n => n > 0)];
            if (kept.Length > 0) b.Ascii(" /Ref [").Ascii(string.Join(' ', kept.Select(n => $"{n} 0 R"))).Ascii("]");
        }
        if (kids.Length > 0) b.Ascii(" /K [").Bytes(kids.Span).Ascii("]");
        b.Ascii(" >>");
        writer.WriteObject(node.Id, b);
        foreach (var kid in node.Kids) if (kid.Element is { } child) Write(part, child, node.Id, pageIds, marks, null);
    }

    private string TypeOf(Part part, Node node)
    {
        string type = node.Source.Type;
        if (node.Source.Dict.Get("NS") is not null && !policy.Redacts) return type; // its namespace says what it is
        if (policy.Redacts)
        {
            // A name of the file's own could tell what was removed.
            return Standard.Contains(node.Role) ? node.Role : "NonStruct";
        }
        return Named(type, 0);

        string Named(string name, int depth)
        {
            string? next = depth < 16 && part.Reader.Resolve((part.Reader.Resolve(part.Structure.Root.Get("RoleMap")) as PdfDict)?.Get(name)) is PdfName n && n.Encoded != name ? n.Encoded : null;
            return names.Type(name, next is null ? null : Named(next, depth + 1));
        }
    }
}
