using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads a document's outline (bookmarks). The items are chained through /First and /Next links that come from the
/// file, so every item is visited once (a chain that loops ends there), nesting is limited, and so is the count.
/// </summary>
internal sealed class OutlineReader(PdfReader reader)
{
    private readonly HashSet<int> _visited = [];
    private int _count;

    public List<PdfBookmarkInfo> Read()
    {
        if (reader.Resolve(reader.Catalog?.Get("Outlines")) is not PdfDict root) return [];
        return Siblings(root.Get("First"), 0);
    }

    private List<PdfBookmarkInfo> Siblings(PdfValue? first, int depth)
    {
        var list = new List<PdfBookmarkInfo>();
        if (depth > ReaderLimits.OutlineDepth) return list;
        PdfValue? next = first;
        while (next is PdfRef r && _count < ReaderLimits.OutlineItems && _visited.Add(r.Number) && reader.Resolve(r) is PdfDict item)
        {
            _count++;
            string title = reader.Resolve(item.Get("Title")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : "";
            PdfArray? destination = Destination(item);
            int? page = reader.Destinations.PageOf(destination);
            double top = page is int p ? reader.Destinations.Position(destination!, reader.Pages[p]).Top ?? 0 : 0;
            List<PdfBookmarkInfo> children = Siblings(item.Get("First"), depth + 1);
            bool open = children.Count > 0 && reader.Resolve(item.Get("Count")) is PdfNumber { Value: > 0 };
            list.Add(new PdfBookmarkInfo(title, page, top, open, children) { Item = item, Destination = page is null ? null : destination });
            next = item.Get("Next");
        }
        return list;
    }

    /// <summary>The item's destination in this document: its /Dest, or the target of a go-to action.</summary>
    private PdfArray? Destination(PdfDict item)
    {
        PdfValue? destination = item.Get("Dest");
        if (destination is null && reader.Resolve(item.Get("A")) is PdfDict action && reader.Resolve(action.Get("S")) is PdfName { Encoded: "GoTo" })
            destination = action.Get("D");
        return reader.Destinations.Explicit(destination);
    }
}
