using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>
/// Writes the structure tree of a tagged document, and the parent tree that leads from the marked content of a page, or
/// from an annotation, back to its element. Pages and annotations are written first, with the keys this gives them.
/// <para>The tags of the pages of opened files come with them (<see cref="StructureCopy"/>), under one root with those of what is drawn here.</para>
/// </summary>
/// <param name="writer">Writes the objects.</param>
/// <param name="pageIds">The object number of each page.</param>
/// <param name="markCounts">How many marked sequences each page has; -1 for a page without tags.</param>
/// <param name="view">What is drawn in a tagged document; null in any other.</param>
/// <param name="names">The names the structure uses.</param>
internal sealed class StructureWriter(PdfWriter writer, int[] pageIds, int[] markCounts, StructureView? view, StructureNames names)
{
    private readonly Dictionary<PageAnnotation, (int Key, int Id)> _annotations = [];
    // The parent tree: for each page the element of every sequence on it, and for each annotation its element.
    private readonly int[][] _marks = [.. markCounts.Select(n => new int[Math.Max(n, 0)])];
    private readonly SortedDictionary<int, string> _owners = [];
    private int _nextKey = pageIds.Length;

    /// <summary>The tags of opened files; null when no page has any.</summary>
    public StructureCopy? Copy { get; set; }

    /// <summary>Makes room for sequences that were numbered after those counted at the start.</summary>
    public void AddMarks(int page, int count) => Array.Resize(ref _marks[page], _marks[page].Length + count);

    /// <summary>A new key of the parent tree.</summary>
    public int NextKey() => _nextKey++;

    /// <summary>The key of an annotation in the parent tree, its /StructParent. A page's /StructParents is its index.</summary>
    public int KeyOf(PageAnnotation annotation)
    {
        _annotations.Add(annotation, (_nextKey, 0));
        return _nextKey++;
    }

    /// <summary>Tells the object number of an annotation that was written.</summary>
    public void Written(PageAnnotation annotation, int id) => _annotations[annotation] = (_annotations[annotation].Key, id);

    /// <summary>What a link's annotation says of itself: its description, its text, or where it leads.</summary>
    public string DescriptionOf(LinkAnnotation link)
    {
        StructureElement element = link.Element!;
        if (element.Description is { } described) return described;
        if (element.Text!.ToString().Trim() is { Length: > 0 } text) return text;
        return link.Target is { } target ? $"{view!.IndexOf(target) + 1}" : link.Uri!;
    }

    /// <summary>Writes the tree and returns the object number of its root, for the catalog.</summary>
    public int Write(string? language)
    {
        int rootId = writer.Reserve();
        var b = new ByteBuf(256);
        string top;
        int parentsId;
        if (Copy is null)
        {
            int documentId = writer.Reserve();
            parentsId = writer.Reserve();
            WriteDocument(documentId, rootId, view!.Children.Select(c => Write(c, documentId)));
            top = $"{documentId} 0 R";
        }
        else
        {
            parentsId = writer.Reserve();
            top = WriteWithCopy(rootId, language);
        }

        var parents = new ByteBuf(1024);
        parents.Ascii("<< /Nums [");
        for (int i = 0; i < _marks.Length; i++)
        {
            if (markCounts[i] < 0) continue;
            int id = writer.Reserve();
            b.Reset();
            b.Ascii("[");
            foreach (int element in _marks[i]) b.Ascii(element == 0 ? "null " : $"{element} 0 R ");
            b.Ascii("]");
            writer.WriteObject(id, b);
            parents.Int(i).Sp().Int(id).Ascii(" 0 R ");
        }
        foreach (var (key, element) in _owners) parents.Int(key).Sp().Ascii(element).Sp();
        parents.Ascii("] >>");
        writer.WriteObject(parentsId, parents);

        b.Reset();
        b.Ascii("<< /Type /StructTreeRoot");
        if (top.Length > 0) b.Ascii(" /K ").Ascii(top);
        b.Ascii(" /ParentTree ").Int(parentsId).Ascii(" 0 R /ParentTreeNextKey ").Int(_nextKey);
        names.WriteEntries(b, writer);
        b.Ascii(" >>");
        writer.WriteObject(rootId, b);
        return rootId;
    }

    private void WriteDocument(int id, int rootId, IEnumerable<int> holds)
    {
        var b = new ByteBuf(256);
        b.Ascii("<< /Type /StructElem /S /Document /P ").Int(rootId).Ascii(" 0 R /K [");
        foreach (int kid in holds) b.Int(kid).Ascii(" 0 R ");
        b.Ascii("] >>");
        writer.WriteObject(id, b);
    }

    /// <summary>
    /// The elements of opened files with what is drawn here. The tree of one file stays as it was; of several files, or
    /// of a file and new content, each is a part of one document, in the order of the pages.
    /// </summary>
    private string WriteWithCopy(int rootId, string? language)
    {
        IReadOnlyList<StructureElement> drawn = view?.Children ?? [];
        if (view is not null) names.Type("Document", null);
        foreach (StructureElement element in view?.All() ?? []) names.Type(element.Type, null);
        Copy!.Plan();
        // What is drawn on the pages of one file goes into that file's own document, at the place of its page.
        bool woven = drawn.Count > 0 && Copy.Files == 1 && Copy.HasOneGroup;
        bool joined = !woven && (drawn.Count > 0 || Copy.Files > 1);
        int parentId = joined ? writer.Reserve() : rootId;
        if (woven) Copy.Woven = top => [.. drawn.Select(e => (Write(e, top), view!.FirstPageOf(e)))];
        var tops = Copy.Write(parentId, pageIds, _marks, language);
        if (!woven) tops.AddRange(drawn.Select(e => (Write(e, parentId), view!.FirstPageOf(e))));
        foreach (var (key, elements) in Copy.Owners)
            _owners.Add(key, elements.TryGetValue(-1, out int one) ? $"{one} 0 R"
                : "[" + string.Join(' ', Enumerable.Range(0, elements.Keys.Max() + 1).Select(n => elements.TryGetValue(n, out int e) ? $"{e} 0 R" : "null")) + "]");
        if (!joined) return tops.Count == 0 ? "" : tops.Count == 1 ? $"{tops[0].Id} 0 R" : "[" + string.Join(' ', tops.Select(t => $"{t.Id} 0 R")) + "]";
        WriteDocument(parentId, rootId, tops.OrderBy(t => t.First).Select(t => t.Id));
        return $"{parentId} 0 R";
    }

    private int Write(StructureElement element, int parentId)
    {
        int id = writer.Reserve();
        // A sequence on the element's own page is written as its number alone.
        // A header cell that others name is given its id before anything under or after it is written.
        if (element.IsNamed) names.Owner(element.WrittenId = names.Id(System.Text.Encoding.ASCII.GetBytes($"H{++_named}"), replace: false), id);
        int own = -1;
        bool hasContent = false;
        LinkAnnotation? leads = null;
        // A table has an element for every cell, so the buffers are used again: one for each depth of the tree, for an
        // element's kids are gathered while the elements under it are written.
        if (_depth == _kids.Count) _kids.Add(new ByteBuf(64));
        ByteBuf kids = _kids[_depth++];
        kids.Reset();
        foreach (StructureElement.Kid kid in element.Kids)
        {
            if (!view!.Keeps(kid)) continue;
            if (kid.Element is { } child) kids.Int(Write(child, id)).Ascii(" 0 R ");
            else if (kid.Annotation is { } annotation)
            {
                var (key, annotationId) = _annotations[annotation];
                leads ??= annotation as LinkAnnotation;
                _owners.Add(key, $"{id} 0 R");
                kids.Ascii("<< /Type /OBJR /Obj ").Int(annotationId).Ascii(" 0 R /Pg ").Int(pageIds[view.IndexOf(annotation.Page)]).Ascii(" 0 R >> ");
            }
            else
            {
                int page = view.IndexOf(kid.Page!);
                hasContent = true;
                _marks[page][kid.Mark] = id;
                if (own < 0) own = page;
                if (page == own) kids.Int(kid.Mark).Sp();
                else kids.Ascii("<< /Type /MCR /Pg ").Int(pageIds[page]).Ascii(" 0 R /MCID ").Int(kid.Mark).Ascii(" >> ");
            }
        }

        _depth--;
        ByteBuf b = _body;
        b.Reset();
        b.Ascii("<< /Type /StructElem /S /").Ascii(element.Type).Ascii(" /P ").Int(parentId).Ascii(" 0 R");
        if (own >= 0) b.Ascii(" /Pg ").Int(pageIds[own]).Ascii(" 0 R");
        // A link is named by its element: by its description when it has one, and when it has no words of its own
        // (a link in a footer, whose words are not in the tree) by what its annotation says of it.
        string? alt = element.Alt ?? (element.Type != "Link" ? null : element.Description ?? (!hasContent && leads is not null ? DescriptionOf(leads) : null));
        if (alt is not null) Text(b.Ascii(" /Alt "), alt);
        if (element.ActualText is { } actual) Text(b.Ascii(" /ActualText "), actual);
        if (element.Expansion is { } expansion) Text(b.Ascii(" /E "), expansion);
        if (element.Language is { } language) Text(b.Ascii(" /Lang "), language);
        if (element.IsNamed) PdfSerializer.WriteString(b.Ascii(" /ID "), element.WrittenId!, hex: false);
        string? headers = element.Headers is { Count: > 0 } heads && heads.Exists(h => h.WrittenId is not null)
            ? " /Headers [" + string.Concat(heads.Where(h => h.WrittenId is not null).Select(h => $"({System.Text.Encoding.ASCII.GetString(h.WrittenId!)}) ")) + "]" : null;
        if (element.Attributes is { } attributes) b.Ascii(" /A << ").Ascii(attributes).Ascii(headers ?? "").Ascii(" >>");
        else if (headers is not null) b.Ascii(" /A << /O /Table").Ascii(headers).Ascii(" >>");
        else if (element is { Type: "Figure", Box: { } box })
        {
            var (x1, y1, x2, y2) = element.Page!.ToPdfRect(box.X0, box.Y0, box.X1 - box.X0, box.Y1 - box.Y0);
            b.Ascii(" /A << /O /Layout /BBox [").Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Ascii("] >>");
        }
        b.Ascii(" /K [").Bytes(kids.Span).Ascii("] >>");
        writer.WriteObject(id, b);
        return id;
    }

    private int _named;
    private readonly List<ByteBuf> _kids = [];
    private readonly ByteBuf _body = new(256);
    private int _depth;

    private static void Text(ByteBuf b, string text) => PdfSerializer.WriteString(b, PdfSerializer.TextBytes(text), hex: true);
}
