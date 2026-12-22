using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// The bookmarks a plan keeps, written anew as titles and the places they open: no action of a bookmark comes along,
/// and no named destination, which the redacted file does not have. A bookmark whose title holds a marked text is left
/// out, and its children take its place.
/// </summary>
internal sealed class OutlineCopy(PdfReader reader, RedactionOutput output, TextMatcher texts)
{
    private sealed record Item(string Title, int? PageIndex, double Top, bool IsOpen, List<Item> Children);

    public int? Write(int[] pageIds)
    {
        List<Item> items = Keep(reader.GetBookmarks(), 0);
        if (items.Count == 0) return null;
        int root = output.Writer.Reserve();
        (int first, int last, int count) = WriteLevel(items, root, pageIds);
        output.Writer.WriteObject(root, Encoding.ASCII.GetBytes($"<< /Type /Outlines /First {first} 0 R /Last {last} 0 R /Count {count} >>"));
        return root;
    }

    private List<Item> Keep(IReadOnlyList<PdfBookmarkInfo> bookmarks, int depth)
    {
        var kept = new List<Item>();
        if (depth > 32) return kept;
        foreach (PdfBookmarkInfo b in bookmarks)
        {
            List<Item> children = Keep(b.Children, depth + 1);
            if (texts.Holds(b.Title)) kept.AddRange(children);
            else kept.Add(new Item(b.Title, b.PageIndex, b.Top, b.IsOpen, children));
        }
        return kept;
    }

    /// <summary>Writes one level's items, linked to each other and their parent; returns the first, the last and the count shown.</summary>
    private (int First, int Last, int Count) WriteLevel(List<Item> items, int parent, int[] pageIds)
    {
        var ids = items.Select(_ => output.Writer.Reserve()).ToArray();
        int shown = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            var b = new ByteBuf(128);
            b.Ascii("<< /Title ").TextString(item.Title).Ascii(" /Parent ").Int(parent).Ascii(" 0 R");
            if (i > 0) b.Ascii(" /Prev ").Int(ids[i - 1]).Ascii(" 0 R");
            if (i + 1 < items.Count) b.Ascii(" /Next ").Int(ids[i + 1]).Ascii(" 0 R");
            if (item.Children.Count > 0)
            {
                (int first, int last, int count) = WriteLevel(item.Children, ids[i], pageIds);
                b.Ascii(" /First ").Int(first).Ascii(" 0 R /Last ").Int(last).Ascii(" 0 R /Count ").Int(item.IsOpen ? count : -count);
                if (item.IsOpen) shown += count;
            }
            if (item.PageIndex is int page && page >= 0 && page < pageIds.Length)
            {
                double[] box = reader.Pages[page].Box;
                double top = Math.Max(box[1], box[3]) - item.Top;
                b.Ascii(" /Dest [").Int(pageIds[page]).Ascii(" 0 R /XYZ null ").Ascii(item.Top > 0 ? Geom.Format(top) : "null").Ascii(" null]");
            }
            b.Ascii(" >>");
            output.Writer.WriteObject(ids[i], b.Span);
        }
        return (ids[0], ids[^1], shown);
    }
}
