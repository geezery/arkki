using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Internal;

/// <summary>Adds to the structure tree of a tagged file in an incremental update.</summary>
internal static class TagUpdate
{
    /// <summary>
    /// Puts a form field's widget at the end of the tags as a Form element, and returns the /StructParent its dictionary
    /// is to have; null when the file is not tagged, or its tree cannot take it.
    /// </summary>
    public static int? AddWidget(IncrementalUpdate update, PdfRef page, int widgetId)
    {
        PdfReader reader = update.Reader;
        if (update.Catalog.Get("StructTreeRoot") is not PdfRef rootRef || reader.Resolve(rootRef) is not PdfDict root) return null;

        PdfValue? tree = root.Get("ParentTree");
        int key = Math.Max(0, reader.Resolve(root.Get("ParentTreeNextKey")) is PdfNumber next ? next.IntValue : 0);
        foreach (var (used, _) in NameTree.ReadNumbers(reader, tree)) if (used >= key) key = used == int.MaxValue ? used : used + 1;
        if (key == int.MaxValue) return null;

        // The document's one element at the top takes the new one; a tree with several takes it beside them.
        PdfValue? top = reader.Resolve(root.Get("K")) is PdfArray { Items: [var only] } ? only : root.Get("K");
        PdfRef? parent = top is PdfRef r && reader.Resolve(r) is PdfDict d && d.Get("S") is not null ? r : null;
        int id = update.Reserve();
        var element = new PdfOutputRef(id);
        update.Put(id, System.Text.Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture,
            $"<< /Type /StructElem /S /Form /P {IncrementalUpdate.MapRef(parent ?? rootRef)} /Pg {IncrementalUpdate.MapRef(page)} /K << /Type /OBJR /Obj {widgetId} 0 R >> >>")));
        if (parent is not null) update.Put(parent.Number, parent.Generation, WithKid((PdfDict)reader.Resolve(parent)!));
        else root = WithKid(root);

        PdfValue number = new PdfNumber(key.ToString(CultureInfo.InvariantCulture));
        PdfDict numbers = reader.Resolve(tree) as PdfDict ?? new PdfDict([]);
        if (reader.Resolve(numbers.Get("Kids")) is PdfArray kids)
        {
            int leaf = update.Reserve();
            update.Put(leaf, 0, new PdfDict([new("Limits", new PdfArray([number, number])), new("Nums", new PdfArray([number, element]))]));
            numbers = IncrementalUpdate.With(numbers, "Kids", new PdfArray([.. kids.Items, new PdfOutputRef(leaf)]));
        }
        else numbers = IncrementalUpdate.With(numbers, "Nums", new PdfArray([.. (reader.Resolve(numbers.Get("Nums")) as PdfArray)?.Items ?? [], number, element]));
        if (tree is PdfRef treeRef && reader.Resolve(treeRef) is PdfDict) update.Put(treeRef.Number, treeRef.Generation, numbers);
        else root = IncrementalUpdate.With(root, "ParentTree", numbers);
        update.Put(rootRef.Number, rootRef.Generation, IncrementalUpdate.With(root, "ParentTreeNextKey", new PdfNumber((key + 1).ToString(CultureInfo.InvariantCulture))));
        return key;

        PdfDict WithKid(PdfDict holder)
        {
            PdfValue? k = holder.Get("K");
            List<PdfValue> before = k is null ? [] : reader.Resolve(k) is PdfArray a ? a.Items : [k];
            return IncrementalUpdate.With(holder, "K", new PdfArray([.. before, element]));
        }
    }
}
