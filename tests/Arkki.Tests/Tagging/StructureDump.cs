using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf.Reading;

namespace Arkki.Tests;

/// <summary>
/// Reads the structure tree of a saved file back as one line of text, such as <c>H1'Title' P'Some ' Table(TR(TH'Name'[Scope Column]))</c>:
/// an element is its type, then in the order it holds them its text in quotes, @Link or @Widget for an annotation and
/// its children in brackets, then its attributes. It also checks what ties the tree to the pages: every sequence has one
/// element that the parent tree names, and nothing is drawn outside a sequence.
/// </summary>
internal sealed partial class StructureDump
{
    private readonly PdfReader _reader;
    private readonly List<string[]> _marks = [];
    private readonly HashSet<(int Page, int Mark)> _used = [];
    private readonly Dictionary<int, PdfValue> _parents = [];
    private readonly Dictionary<int, int> _pageOf = [];

    /// <summary>What is wrong with the file's structure; empty when nothing is.</summary>
    public List<string> Problems { get; } = [];
    /// <summary>The tree, without the Document element around it.</summary>
    public string Text { get; }
    /// <summary>What is drawn as decoration, page by page.</summary>
    public List<string> Artifacts { get; } = [];
    /// <summary>Every element, in the order of the tree.</summary>
    public List<PdfDict> Elements { get; } = [];
    public PdfReader Reader => _reader;

    public StructureDump(byte[] pdf, string? password = null)
    {
        _reader = PdfReader.Open(pdf, password);
        PdfDict catalog = _reader.Catalog!;
        if (Dict(catalog.Get("MarkInfo"))?.Get("Marked") is not PdfBool { Value: true }) Problems.Add("the catalog does not say that the document is marked");
        if (Dict(catalog.Get("StructTreeRoot")) is not { } root) { Problems.Add("no structure tree"); Text = ""; return; }
        if (Dict(root.Get("ParentTree"))?.Get("Nums") is { } n && _reader.Resolve(n) is PdfArray nums)
            for (int i = 0; i + 1 < nums.Items.Count; i += 2) _parents.Add(Number(nums.Items[i]), nums.Items[i + 1]);
        for (int i = 0; i < _reader.PageCount; i++)
        {
            // Arkki writes the pages as one flat list.
            _pageOf[((PdfRef)((PdfArray)_reader.Resolve(Dict(catalog.Get("Pages"))!.Get("Kids"))!).Items[i]).Number] = i;
            ReadPage(i);
        }
        PdfDict document = Dict(root.Get("K"))!;
        if (Name(document.Get("S")) != "Document") Problems.Add("the top element is not a Document");
        Text = string.Join(" ", ((PdfArray)_reader.Resolve(document.Get("K"))!).Items.Select(k => Dump((PdfRef)k, ((PdfRef)root.Get("K")!).Number)));
        for (int p = 0; p < _marks.Count; p++)
            for (int m = 0; m < _marks[p].Length; m++)
                if (!_used.Contains((p, m))) Problems.Add($"page {p + 1}: sequence {m} '{_marks[p][m]}' is in no element");
    }

    private string Dump(PdfRef self, int parent)
    {
        PdfDict e = Dict(self)!;
        Elements.Add(e);
        string type = Name(e.Get("S"));
        if ((e.Get("P") as PdfRef)?.Number != parent) Problems.Add($"{type} {self.Number} does not name its parent");
        int page = e.Get("Pg") is PdfRef own ? _pageOf[own.Number] : -1;
        var parts = new StringBuilder();
        var children = new List<string>();
        void Flush()
        {
            if (children.Count > 0) parts.Append('(').AppendJoin(' ', children).Append(')');
            children.Clear();
        }
        foreach (PdfValue kid in (_reader.Resolve(e.Get("K")) as PdfArray)?.Items ?? [])
        {
            PdfDict? d = Dict(kid);
            string? kind = d is null ? null : Name(d.Get("Type"));
            if (kind == "OBJR")
            {
                Flush();
                PdfDict annotation = Dict(d!.Get("Obj"))!;
                parts.Append('@').Append(Name(annotation.Get("Subtype")));
                if (!_parents.TryGetValue(Number(annotation.Get("StructParent")), out PdfValue? up) || (up as PdfRef)?.Number != self.Number)
                    Problems.Add($"the parent tree does not lead from an annotation to {type} {self.Number}");
            }
            else if (d is null || kind == "MCR")
            {
                Flush();
                int on = d is null ? page : _pageOf[((PdfRef)d.Get("Pg")!).Number], mark = Number(d is null ? kid : d.Get("MCID"));
                if (!_used.Add((on, mark))) Problems.Add($"page {on + 1}: sequence {mark} is in two elements");
                if (!_parents.TryGetValue(on, out PdfValue? list) || ((_reader.Resolve(list) as PdfArray)?.Items[mark] as PdfRef)?.Number != self.Number)
                    Problems.Add($"the parent tree does not lead from page {on + 1}, sequence {mark}, to {type} {self.Number}");
                parts.Append('\'').Append(_marks[on][mark]).Append('\'');
            }
            else children.Add(Dump((PdfRef)kid, self.Number));
        }
        Flush();
        string extras = string.Join(" ", new[] { Attributes(e), Said(e, "Alt"), Said(e, "Lang") }.Where(s => s.Length > 0));
        return _dumps[e] = type + parts + (extras.Length > 0 ? $"[{extras}]" : "");
    }

    private readonly Dictionary<PdfDict, string> _dumps = new(ReferenceEqualityComparer.Instance);

    /// <summary>An element as <see cref="Text"/> has it, with what is under it.</summary>
    public string TextOf(PdfDict element) => _dumps.GetValueOrDefault(element, "");

    private string Said(PdfDict e, string key) => _reader.Resolve(e.Get(key)) is PdfString s ? $"{key} {_reader.TextOf(s)}" : "";

    private string Attributes(PdfDict e) => Dict(e.Get("A")) is not { } a ? "" : string.Join(" ", a.Entries.Where(x => x.Key is not ("O" or "BBox" or "Headers" or "Summary"))
        .Select(x => $"{x.Key} {(_reader.Resolve(x.Value) is PdfNumber n ? n.Text : Name(x.Value))}"));

    /// <summary>The text of each marked-content sequence of a page, and a problem for anything painted outside one.</summary>
    private void ReadPage(int index)
    {
        PdfDict page = _reader.Pages[index].Dict;
        PdfDict? fonts = Dict(Dict(page.Get("Resources"))?.Get("Font"));
        var infos = new TextFonts(_reader);
        PdfValue? contents = _reader.Resolve(page.Get("Contents"));
        string content = string.Join("\n", (contents is PdfArray parts ? parts.Items : [contents!]).Select(s => Encoding.Latin1.GetString(_reader.Decode((PdfStream)_reader.Resolve(s)!))));
        var marks = new SortedDictionary<int, StringBuilder>();
        var artifact = new StringBuilder();
        var open = new Stack<StringBuilder?>();
        TextFonts.FontInfo font = TextFonts.FontInfo.Fallback;
        bool replaced = false;
        foreach (Match m in Token().Matches(content))
        {
            if (m.Groups["mcid"] is { Success: true } mcid)
            {
                var text = new StringBuilder();
                if (!marks.TryAdd(int.Parse(mcid.Value), text)) Problems.Add($"page {index + 1}: sequence {mcid.Value} is written twice");
                if (open.Count > 0) Problems.Add($"page {index + 1}: sequence {mcid.Value} is inside another");
                open.Push(text);
            }
            else if (m.Groups["actual"] is { Success: true } actual)
            {
                if (open.TryPeek(out StringBuilder? around)) around?.Append((char)Convert.ToInt32(actual.Value, 16));
                open.Push(null);
                replaced = true;
            }
            else if (m.Value.EndsWith("<< >> BDC", StringComparison.Ordinal)) open.Push(new StringBuilder());
            else if (m.Value.EndsWith("BMC", StringComparison.Ordinal) || m.Value.StartsWith("/Artifact <<", StringComparison.Ordinal)) open.Push(artifact);
            else if (m.Value == "EMC") { if (open.Count == 0) Problems.Add($"page {index + 1}: EMC with nothing open"); else if (open.Pop() is null) replaced = false; }
            else if (m.Groups["font"] is { Success: true } name) font = infos.Get(Dict(fonts!.Get(name.Value))!);
            else if (open.Count == 0) Problems.Add($"page {index + 1}: '{m.Value}' paints outside every sequence");
            else if (m.Groups["hex"] is { Success: true } hex && !replaced)
                for (int i = 0; i + 4 <= hex.Length; i += 4) open.Peek()!.Append(font.ToText(Convert.ToInt32(hex.Value.Substring(i, 4), 16)));
        }
        if (open.Count > 0) Problems.Add($"page {index + 1}: a sequence is not ended");
        if (!marks.Keys.SequenceEqual(Enumerable.Range(0, marks.Count))) Problems.Add($"page {index + 1}: the sequences are not numbered from 0");
        if (Name(page.Get("Tabs")) != "S") Problems.Add($"page {index + 1}: the tab order does not follow the structure");
        if (Number(page.Get("StructParents")) != index) Problems.Add($"page {index + 1}: a wrong key in the parent tree");
        _marks.Add([.. marks.Values.Select(t => t.ToString())]);
        Artifacts.Add(artifact.ToString());
    }

    [GeneratedRegex(@"/\w+ << /MCID (?<mcid>\d+) >> BDC|/Span << /ActualText <FEFF(?<actual>[0-9A-F]{4})> >> BDC|/Artifact BMC|/Artifact << [^>]* >> BDC|/\w+ << >> BDC|\bEMC\b|/(?<font>AkF\w+) [\d.]+ Tf|<(?<hex>[0-9A-F]+)>|(?<= )(?:f|S|B|Do)(?=\s)")]
    private static partial Regex Token();

    private PdfDict? Dict(PdfValue? v) => _reader.Resolve(v) as PdfDict;
    private string Name(PdfValue? v) => (_reader.Resolve(v) as PdfName)?.Encoded ?? "";
    private int Number(PdfValue? v) => _reader.Resolve(v) is PdfNumber n ? (int)n.Value : -1;
}
