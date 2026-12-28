using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// The elements of the tree: what each is, where it stands, and what it must say.
internal sealed partial class TagCheck
{
    /// <summary>The structure types of PDF 1.7 and those PDF 2.0 added; a heading is H with any level.</summary>
    private static readonly HashSet<string> StandardTypes =
    [
        "Document", "Part", "Art", "Sect", "Div", "BlockQuote", "Caption", "TOC", "TOCI", "Index", "NonStruct", "Private", "P", "H",
        "L", "LI", "Lbl", "LBody", "Table", "TR", "TH", "TD", "THead", "TBody", "TFoot", "Span", "Quote", "Note", "Reference", "BibEntry",
        "Code", "Link", "Annot", "Ruby", "RB", "RT", "RP", "Warichu", "WT", "WP", "Figure", "Formula", "Form",
        "DocumentFragment", "Aside", "Title", "FENote", "Sub", "Em", "Strong", "Artifact",
    ];

    /// <summary>The content each page has in the tree, in the order of the tree: the form it is in (0 for the page), its number and its element.</summary>
    private readonly Dictionary<int, List<(int Form, int Mark, SourceStructure.Element Element)>> _onPage = [];
    private readonly HashSet<(int Page, int Form, int Mark)> _held = [];

    /// <summary>The annotations, pictures and forms that elements hold as whole objects, by object number.</summary>
    private readonly Dictionary<int, SourceStructure.Element> _objects = [];

    private readonly List<string> _unknown = [];
    private readonly Dictionary<string, int> _unknownCount = [];
    private readonly Stack<TableHeaders> _tables = new();
    private SourceStructure.Element? _firstUnsaid;
    private int _unsaid, _level;

    /// <summary>What is known of the headers of the table being gone through: whether any cell names its headers, and the header cells without a scope.</summary>
    private sealed class TableHeaders
    {
        public bool AreNamed { get; set; }
        public List<SourceStructure.Element> Unscoped { get; } = [];
    }

    private static int Heading(string role) =>
        role.Length is > 1 and < 5 && role[0] == 'H' && int.TryParse(role.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int level) && level > 0 ? level : 0;

    /// <summary>What a tag means: itself when it is standard, and otherwise what the file's role map makes of it.</summary>
    private string Role(string type) => StandardTypes.Contains(type) || Heading(type) > 0 ? type : _tree.Role(type);

    private void Elements()
    {
        foreach (SourceStructure.Element top in _tree.Tops) Element(top, null, "", !string.IsNullOrEmpty(_language));
        if (_unsaid > 0) Add(_document, PdfTagIssueKind.NoLanguage, count: _unsaid, element: _firstUnsaid);
        foreach (string type in _unknown) Add(_document, PdfTagIssueKind.UnknownTag, count: _unknownCount[type], detail: PdfName(type));
    }

    private void Element(SourceStructure.Element e, SourceStructure.Element? parent, string parentRole, bool language)
    {
        _parent[e] = parent;
        string role = Role(e.Type);
        if (!StandardTypes.Contains(role) && Heading(role) == 0)
        {
            if (!_unknownCount.ContainsKey(e.Type)) _unknown.Add(e.Type);
            _unknownCount[e.Type] = _unknownCount.GetValueOrDefault(e.Type) + 1;
        }
        if (Text(e.Dict, "Lang") is { Length: > 0 } own) language = LanguageTag.IsWellFormed(own);
        Place(e, role, parent is null ? null : parentRole);

        if (role is "Figure" or "Formula" && !Says(e.Dict, "Alt") && !Says(e.Dict, "ActualText"))
            Add(_elements, PdfTagIssueKind.FigureWithoutDescription, PageOf(e), element: e);
        if (Heading(role) is > 0 and var level)
        {
            if (level > _level + 1)
                Add(_elements, PdfTagIssueKind.HeadingLevelSkipped, PageOf(e), element: e, detail: string.Create(CultureInfo.InvariantCulture,
                    $"{(_level == 0 ? $"the first heading is of level {level}" : $"level {level} after level {_level}")}"));
            _level = level;
        }
        if (role == "Table") _tables.Push(new TableHeaders());
        if (role is "TH" or "TD" && _tables.TryPeek(out TableHeaders? table))
        {
            if (Attribute(e, "Headers")) table.AreNamed = true;
            if (role == "TH" && !Attribute(e, "Scope")) table.Unscoped.Add(e);
        }

        bool content = false;
        foreach (SourceStructure.Kid kid in e.Kids)
        {
            if (kid.Element is { } child) Element(child, e, role, language);
            else if (kid.Mark < 0) content |= _objects.TryAdd(kid.Number, e);
            else if (_held.Add((kid.Page, kid.Number, kid.Mark)))
            {
                content = true;
                if (!_onPage.TryGetValue(kid.Page, out var list)) _onPage[kid.Page] = list = [];
                list.Add((kid.Number, kid.Mark, e));
            }
        }
        if (content && !language && _unsaid++ == 0) _firstUnsaid = e;

        // A table whose cells name their headers needs no scopes; one that does neither leaves a reader guessing.
        if (role == "Table" && _tables.Pop() is { AreNamed: false } done)
            foreach (SourceStructure.Element header in done.Unscoped) Add(_elements, PdfTagIssueKind.HeaderCellWithoutScope, PageOf(header), element: header);
    }

    /// <summary>The parts of tables and lists stand only where ISO 32000-1 puts them (tables 336 and 337).</summary>
    private void Place(SourceStructure.Element e, string role, string? parentRole)
    {
        string[]? under = role switch
        {
            "TR" => ["Table", "THead", "TBody", "TFoot"],
            "TH" or "TD" => ["TR"],
            "THead" or "TBody" or "TFoot" => ["Table"],
            "LI" => ["L"],
            "LBody" => ["LI"],
            _ => null,
        };
        string[]? holds = parentRole switch
        {
            "Table" => ["TR", "THead", "TBody", "TFoot", "Caption"],
            "THead" or "TBody" or "TFoot" => ["TR"],
            "TR" => ["TH", "TD"],
            // A list straight inside a list is not in the table of the standard, but it is how many programs nest them, and readers follow it.
            "L" => ["LI", "L", "Caption"],
            "LI" => ["Lbl", "LBody"],
            _ => null,
        };
        if (under is not null && (parentRole is null || !under.Contains(parentRole)))
            Add(_elements, role is "LI" or "LBody" ? PdfTagIssueKind.ListStructure : PdfTagIssueKind.TableStructure, PageOf(e), element: e,
                detail: parentRole is null ? $"{role} at the top of the tree" : $"{role} inside {parentRole}");
        else if (holds is not null && !holds.Contains(role))
            Add(_elements, parentRole is "L" or "LI" ? PdfTagIssueKind.ListStructure : PdfTagIssueKind.TableStructure, PageOf(e), element: e, detail: $"{role} straight inside {parentRole}");
    }

    /// <summary>True when an element has an attribute, in its own attribute objects or in a class it names.</summary>
    private bool Attribute(SourceStructure.Element e, string key)
    {
        if (Objects(Get(e.Dict.Get("A"))).Any(a => a.Get(key) is not null)) return true;
        if (Get(e.Dict.Get("C")) is not { } classes || Get(_tree.Root.Get("ClassMap")) is not PdfDict map) return false;
        foreach (PdfValue named in classes is PdfArray list ? list.Items.Take(PdfDict.ManyKeys) : [classes])
            if (Get(named) is PdfName name && Objects(Get(map.Get(name.Encoded))).Any(a => a.Get(key) is not null)) return true;
        return false;
    }

    /// <summary>Attribute objects stand alone or in a list, where a revision number may follow each.</summary>
    private IEnumerable<PdfDict> Objects(PdfValue? value)
    {
        if (value is PdfDict one) yield return one;
        else if (value is PdfArray many)
            foreach (PdfValue item in many.Items.Take(PdfDict.ManyKeys))
                if (Get(item) is PdfDict d) yield return d;
    }
}
