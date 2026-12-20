using System.Text;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads a document's outline (bookmarks). The items are chained through /First and /Next links that come from the
/// file, so every item is visited once (a chain that loops ends there), nesting is limited, and so is the count.
/// </summary>
internal sealed class OutlineReader(PdfReader reader)
{
    /// <summary>More bookmarks than any real document has.</summary>
    internal const int MaxItems = 200_000;
    private const int MaxDepth = 64;

    private readonly HashSet<int> _visited = [];
    private readonly Dictionary<int, int> _pageIndex = [];
    private Dictionary<string, PdfValue>? _named;
    private int _count;

    public List<PdfBookmarkInfo> Read()
    {
        if (reader.Resolve(reader.Catalog?.Get("Outlines")) is not PdfDict root) return [];
        for (int i = 0; i < reader.Pages.Count; i++) _pageIndex.TryAdd(reader.Pages[i].Ref.Number, i);
        return Siblings(root.Get("First"), 0);
    }

    private List<PdfBookmarkInfo> Siblings(PdfValue? first, int depth)
    {
        var list = new List<PdfBookmarkInfo>();
        if (depth > MaxDepth) return list;
        PdfValue? next = first;
        while (next is PdfRef r && _count < MaxItems && _visited.Add(r.Number) && reader.Resolve(r) is PdfDict item)
        {
            _count++;
            string title = reader.Resolve(item.Get("Title")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : "";
            PdfArray? destination = Destination(item);
            int? page = destination is { Items.Count: > 0 } && destination.Items[0] is PdfRef pr && _pageIndex.TryGetValue(pr.Number, out int index) ? index : null;
            double top = page is int p ? Top(destination!, reader.Pages[p]) : 0;
            List<PdfBookmarkInfo> children = Siblings(item.Get("First"), depth + 1);
            bool open = children.Count > 0 && reader.Resolve(item.Get("Count")) is PdfNumber { Value: > 0 };
            list.Add(new PdfBookmarkInfo(title, page, top, open, children) { Item = item, Destination = page is null ? null : destination });
            next = item.Get("Next");
        }
        return list;
    }

    /// <summary>Where a destination scrolls to, in points from the top of the page's visible area.</summary>
    private double Top(PdfArray destination, ReaderPage page)
    {
        int at = (destination.Items.Count > 1 ? reader.Resolve(destination.Items[1]) as PdfName : null)?.Encoded switch
        {
            "XYZ" => 3,
            "FitH" or "FitBH" => 2,
            "FitR" => 5,
            _ => -1,
        };
        if (at < 0 || at >= destination.Items.Count || reader.Resolve(destination.Items[at]) is not PdfNumber n) return 0;
        double top = Math.Max(page.Box[1], page.Box[3]) - n.Value;
        return double.IsFinite(top) ? Math.Max(0, top) : 0;
    }

    /// <summary>The item's destination in this document: its /Dest, or the target of a go-to action.</summary>
    private PdfArray? Destination(PdfDict item)
    {
        PdfValue? destination = item.Get("Dest");
        if (destination is null && reader.Resolve(item.Get("A")) is PdfDict action && reader.Resolve(action.Get("S")) is PdfName { Encoded: "GoTo" })
            destination = action.Get("D");
        // A named destination leads to an array, or to a dictionary whose /D does; a file could chain them for ever.
        for (int hops = 0; hops < 8; hops++)
        {
            switch (reader.Resolve(destination))
            {
                case PdfArray explicitDestination: return explicitDestination;
                case PdfDict d: destination = d.Get("D"); break;
                case PdfName name: destination = (reader.Resolve(reader.Catalog?.Get("Dests")) as PdfDict)?.Get(name.Encoded); break;
                case PdfString s: destination = Named().GetValueOrDefault(Encoding.Latin1.GetString(s.Bytes)); break;
                default: return null;
            }
        }
        return null;
    }

    private Dictionary<string, PdfValue> Named()
    {
        if (_named is not null) return _named;
        _named = [];
        if (reader.Resolve(reader.Catalog?.Get("Names")) is PdfDict names)
            foreach (var (key, value) in NameTree.Read(reader, names.Get("Dests"))) _named.TryAdd(Encoding.Latin1.GetString(key), value);
        return _named;
    }
}
