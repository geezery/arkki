using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>
/// Writes the structure tree of a tagged document, and the parent tree that leads from the marked content of a page, or
/// from an annotation, back to its element. Pages and annotations are written first, with the keys this gives them.
/// </summary>
internal sealed class StructureWriter(PdfWriter writer, StructureView view, IReadOnlyList<PdfPage> pages, int[] pageIds)
{
    private readonly Dictionary<PageAnnotation, (int Key, int Id)> _annotations = [];
    // The parent tree: for each page the element of every sequence on it, and for each annotation its element.
    private readonly int[][] _marks = [.. pages.Select(p => new int[p.Canvas.Marks.Count])];
    private readonly SortedDictionary<int, int> _owners = [];
    private int _nextKey = pages.Count;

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
        return link.Target is { } target ? $"{view.IndexOf(target) + 1}" : link.Uri!;
    }

    /// <summary>Writes the tree and returns the object number of its root, for the catalog.</summary>
    public int Write()
    {
        int rootId = writer.Reserve(), documentId = writer.Reserve(), parentsId = writer.Reserve();
        var b = new ByteBuf(256);
        b.Ascii("<< /Type /StructElem /S /Document /P ").Int(rootId).Ascii(" 0 R /K [");
        foreach (StructureElement child in view.Children) b.Int(Write(child, documentId)).Ascii(" 0 R ");
        b.Ascii("] >>");
        writer.WriteObject(documentId, b);

        var parents = new ByteBuf(1024);
        parents.Ascii("<< /Nums [");
        for (int i = 0; i < _marks.Length; i++)
        {
            int id = writer.Reserve();
            b.Reset();
            b.Ascii("[");
            foreach (int element in _marks[i]) b.Int(element).Ascii(" 0 R ");
            b.Ascii("]");
            writer.WriteObject(id, b);
            parents.Int(i).Sp().Int(id).Ascii(" 0 R ");
        }
        foreach (var (key, element) in _owners) parents.Int(key).Sp().Int(element).Ascii(" 0 R ");
        parents.Ascii("] >>");
        writer.WriteObject(parentsId, parents);

        b.Reset();
        b.Ascii("<< /Type /StructTreeRoot /K ").Int(documentId).Ascii(" 0 R /ParentTree ").Int(parentsId)
            .Ascii(" 0 R /ParentTreeNextKey ").Int(_nextKey).Ascii(" >>");
        writer.WriteObject(rootId, b);
        return rootId;
    }

    private int Write(StructureElement element, int parentId)
    {
        int id = writer.Reserve();
        // A sequence on the element's own page is written as its number alone.
        int own = -1;
        var kids = new ByteBuf(64);
        foreach (StructureElement.Kid kid in view.KidsOf(element))
        {
            if (kid.Element is { } child) kids.Int(Write(child, id)).Ascii(" 0 R ");
            else if (kid.Annotation is { } annotation)
            {
                var (key, annotationId) = _annotations[annotation];
                _owners.Add(key, id);
                kids.Ascii("<< /Type /OBJR /Obj ").Int(annotationId).Ascii(" 0 R /Pg ").Int(pageIds[view.IndexOf(annotation.Page)]).Ascii(" 0 R >> ");
            }
            else
            {
                int page = view.IndexOf(kid.Page!);
                _marks[page][kid.Mark] = id;
                if (own < 0) own = page;
                if (page == own) kids.Int(kid.Mark).Sp();
                else kids.Ascii("<< /Type /MCR /Pg ").Int(pageIds[page]).Ascii(" 0 R /MCID ").Int(kid.Mark).Ascii(" >> ");
            }
        }

        var b = new ByteBuf(128);
        b.Ascii("<< /Type /StructElem /S /").Ascii(element.Type).Ascii(" /P ").Int(parentId).Ascii(" 0 R");
        if (own >= 0) b.Ascii(" /Pg ").Int(pageIds[own]).Ascii(" 0 R");
        if (element.Alt is { } alt) Text(b.Ascii(" /Alt "), alt);
        if (element.Language is { } language) Text(b.Ascii(" /Lang "), language);
        if (element.Attributes is { } attributes) b.Ascii(" /A << ").Ascii(attributes).Ascii(" >>");
        else if (element is { Type: "Figure", Box: { } box })
        {
            var (x1, y1, x2, y2) = element.Page!.ToPdfRect(box.X0, box.Y0, box.X1 - box.X0, box.Y1 - box.Y0);
            b.Ascii(" /A << /O /Layout /BBox [").Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Ascii("] >>");
        }
        b.Ascii(" /K [").Bytes(kids.Span).Ascii("] >>");
        writer.WriteObject(id, b);
        return id;
    }

    private static void Text(ByteBuf b, string text) => PdfSerializer.WriteString(b, PdfSerializer.TextBytes(text), hex: true);
}
