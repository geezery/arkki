using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// The structure tree of a file that was opened: every element with what it holds, in reading order. The tree comes from
/// the file, so nothing in it is trusted: an element is read once however often it is linked, the depth and the number
/// of elements are limited, and what cannot be understood is left out.
/// </summary>
internal sealed class SourceStructure
{
    private const int MaxDepth = 256, MaxKids = 5_000_000;

    /// <summary>More sequences than a page has. The parent tree lists every number up to the highest, so a hostile one costs memory.</summary>
    private const int MaxMark = 200_000;

    /// <summary>The same for all pages together.</summary>
    private const int MaxMarks = 8_000_000;

    internal sealed class Element(PdfDict dict, int number)
    {
        public PdfDict Dict { get; } = dict;
        /// <summary>The element's object number; 0 for one written inside its parent.</summary>
        public int Number { get; } = number;
        /// <summary>The structure type as the file writes it.</summary>
        public string Type { get; init; } = "";
        public List<Kid> Kids { get; } = [];
    }

    /// <summary>
    /// What an element holds: another element; the marked content <paramref name="Mark"/> of a page, or of the form
    /// XObject <paramref name="Number"/> painted on it; or, with a mark of -1, the object of that number (an annotation, an image).
    /// </summary>
    internal readonly record struct Kid(Element? Element, int Page, int Number, int Mark);

    private readonly PdfReader _reader;
    private readonly Dictionary<int, int> _pages = [];
    private readonly Dictionary<int, int> _annotationPages = [];
    private readonly HashSet<int> _seen = [], _lists = [];
    private readonly Dictionary<int, int> _formMarks = [];
    private int _kids, _marks;
    private bool _holds;

    private SourceStructure(PdfReader reader, PdfDict root)
    {
        (_reader, Root) = (reader, root);
        for (int i = 0; i < reader.PageCount; i++) _pages.TryAdd(reader.Pages[i].Ref.Number, i);
        Marks = new int[reader.PageCount];
        for (int i = 0; i < reader.PageCount; i++)
            if (Get(reader.Pages[i].Dict.Get("Annots")) is PdfArray annots)
                foreach (PdfValue a in annots.Items.Take(ReaderLimits.AnnotationsPerPage)) if (a is PdfRef r) _annotationPages.TryAdd(r.Number, i);
        ReadParents();
        Tops = [.. Read(root.Get("K"), -1, 0).Where(k => k.Element is not null).Select(k => k.Element!)];
    }

    public PdfDict Root { get; }

    /// <summary>The elements at the top of the tree.</summary>
    public IReadOnlyList<Element> Tops { get; }

    /// <summary>For each page, one more than the highest number its marked content has.</summary>
    public int[] Marks { get; }

    /// <summary>True when the file says that it follows the rules of a tagged PDF.</summary>
    public bool IsMarked => Get((Get(_reader.Catalog?.Get("MarkInfo")) as PdfDict)?.Get("Marked")) is PdfBool { Value: true };

    /// <summary>True for the object number of an element.</summary>
    public bool IsElement(int number) => _seen.Contains(number);

    /// <summary>The tree of a file; null when it has none, or none that holds anything of a page.</summary>
    public static SourceStructure? Read(PdfReader reader)
    {
        PdfDict? root;
        try { root = reader.Resolve(reader.Catalog?.Get("StructTreeRoot")) as PdfDict; }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { return null; }
        if (root is null) return null;
        var structure = new SourceStructure(reader, root);
        return structure._holds ? structure : null;
    }

    /// <summary>The type an element has by the file's role map, for one the standard does not know; the type itself otherwise.</summary>
    public string Role(string type)
    {
        var roles = Get(Root.Get("RoleMap")) as PdfDict;
        for (int i = 0; i < 16 && roles is not null && Get(roles.Get(type)) is PdfName next && next.Encoded != type; i++) type = next.Encoded;
        return type;
    }

    /// <summary>A value of the file, or null when it is damaged: a tag that cannot be read is left out, and the pages still open.</summary>
    private PdfValue? Get(PdfValue? value)
    {
        try { return _reader.Resolve(value); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { return null; }
    }

    /// <summary>The parent tree lists every sequence of a page, also one that no element holds: new ones are numbered after them all.</summary>
    private void ReadParents()
    {
        var byKey = new Dictionary<int, PdfValue>();
        try { foreach (var (key, value) in NameTree.ReadNumbers(_reader, Root.Get("ParentTree"))) byKey.TryAdd(key, value); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { return; }
        for (int i = 0; i < Marks.Length; i++)
            if (Get(_reader.Pages[i].Dict.Get("StructParents")) is PdfNumber key && byKey.TryGetValue(key.IntValue, out PdfValue? list) && Get(list) is PdfArray marks)
                Reach(i, Math.Min(marks.Items.Count, MaxMark));
    }

    private bool Reach(int page, int count)
    {
        int more = count - Marks[page];
        if (more <= 0) return true;
        if (_marks + more > MaxMarks) return false;
        _marks += more;
        Marks[page] = count;
        return true;
    }

    /// <summary>The marks of a form are numbered by themselves, and counted with those of the pages: each takes a place in the parent tree.</summary>
    private bool ReachInForm(int stream, int count)
    {
        int more = count - _formMarks.GetValueOrDefault(stream);
        if (more <= 0) return true;
        if (_marks + more > MaxMarks) return false;
        _marks += more;
        _formMarks[stream] = count;
        return true;
    }

    private List<Kid> Read(PdfValue? holds, int page, int depth)
    {
        var kids = new List<Kid>();
        if (depth > MaxDepth) return kids;
        // A list that is an object of its own belongs to one element. Read wherever it is named, a list whose elements
        // name the list again would be a tree of millions of elements in a file of a few lines.
        if (holds is PdfRef listed && Get(holds) is PdfArray && !_lists.Add(listed.Number)) return kids;
        foreach (PdfValue item in Get(holds) is PdfArray list ? list.Items : holds is null ? [] : [holds])
        {
            if (++_kids > MaxKids) break;
            PdfValue? value = Get(item);
            if (value is PdfNumber mark) Marked(kids, page, 0, mark.IntValue);
            else if (value is PdfDict d)
            {
                int on = PageOf(d) ?? page;
                switch ((Get(d.Get("Type")) as PdfName)?.Decoded)
                {
                    case "MCR":
                        if (Get(d.Get("MCID")) is not PdfNumber n) break;
                        if (d.Get("Stm") is not PdfRef stream) Marked(kids, on, 0, n.IntValue);
                        else if (Get(stream) is PdfStream) Marked(kids, on, stream.Number, n.IntValue);
                        break;
                    case "OBJR":
                        if (d.Get("Obj") is not PdfRef target) break;
                        // An annotation is where the page that lists it says; one that no page lists is not in the document.
                        if (_annotationPages.TryGetValue(target.Number, out int its)) on = its;
                        else if (on < 0 || Get(target) is not PdfStream) break;
                        kids.Add(new(null, on, target.Number, -1));
                        _holds = true;
                        break;
                    default:
                        if (Get(d.Get("S")) is not PdfName type || item is PdfRef r && !_seen.Add(r.Number)) break;
                        var element = new Element(d, (item as PdfRef)?.Number ?? 0) { Type = type.Encoded };
                        element.Kids.AddRange(Read(d.Get("K"), on, depth + 1));
                        kids.Add(new(element, -1, 0, 0));
                        break;
                }
            }
        }
        return kids;
    }

    private void Marked(List<Kid> kids, int page, int stream, int mark)
    {
        if (page < 0 || mark is < 0 or >= MaxMark || !(stream == 0 ? Reach(page, mark + 1) : ReachInForm(stream, mark + 1))) return;
        kids.Add(new(null, page, stream, mark));
        _holds = true;
    }

    private int? PageOf(PdfDict d) => d.Get("Pg") is PdfRef r && _pages.TryGetValue(r.Number, out int page) ? page : null;
}
