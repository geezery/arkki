using System.Text;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Follows destinations: what bookmarks, links and names point at. A name is looked up in the catalog's /Dests
/// dictionary (PDF 1.1) or in the /Names /Dests name tree, both read once for a reader.
/// </summary>
internal sealed class DestinationReader(PdfReader reader)
{
    private Dictionary<int, int>? _pageIndex;
    private Dictionary<string, PdfValue>? _named;

    /// <summary>The page an explicit destination opens; null when it names none of this file's pages.</summary>
    public int? PageOf(PdfArray? destination)
    {
        if (_pageIndex is null)
        {
            _pageIndex = [];
            for (int i = 0; i < reader.Pages.Count; i++) _pageIndex.TryAdd(reader.Pages[i].Ref.Number, i);
        }
        return destination is { Items.Count: > 0 } && destination.Items[0] is PdfRef r && _pageIndex.TryGetValue(r.Number, out int index) ? index : null;
    }

    /// <summary>
    /// The explicit destination a value stands for ([page /XYZ left top zoom] and its kin), a name looked up; null when
    /// there is none. A name leads to an array, or to a dictionary whose /D does; a file could chain them for ever.
    /// </summary>
    public PdfArray? Explicit(PdfValue? destination)
    {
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

    /// <summary>Where on its page an explicit destination scrolls to, in canvas coordinates; null for what it does not say.</summary>
    public (double? Left, double? Top) Position(PdfArray destination, ReaderPage page)
    {
        var (left, top) = (destination.Items.Count > 1 ? reader.Resolve(destination.Items[1]) as PdfName : null)?.Encoded switch
        {
            "XYZ" => (2, 3),
            "FitH" or "FitBH" => (-1, 2),
            "FitV" or "FitBV" => (2, -1),
            "FitR" => (2, 5),
            _ => (-1, -1),
        };
        double? At(int i, Func<double, double> toCanvas) =>
            i >= 0 && i < destination.Items.Count && reader.Resolve(destination.Items[i]) is PdfNumber n && double.IsFinite(toCanvas(n.Value))
                ? Math.Max(0, toCanvas(n.Value)) : null;
        return (At(left, x => x - Math.Min(page.Box[0], page.Box[2])), At(top, y => Math.Max(page.Box[1], page.Box[3]) - y));
    }

    /// <summary>What a link's or an action's destination value says: its name when it has one, and the place.</summary>
    public PdfDestination Describe(PdfValue? destination)
    {
        string? name = reader.Resolve(destination) switch
        {
            PdfName n => AttachmentReader.DecodeName(n.Encoded),
            PdfString s => reader.TextOf(s),
            _ => null,
        };
        return Describe(name, Explicit(destination));
    }

    private PdfDestination Describe(string? name, PdfArray? place)
    {
        if (PageOf(place) is not { } page) return new PdfDestination(name, null, null, null);
        var (left, top) = Position(place!, reader.Pages[page]);
        return new PdfDestination(name, page, left, top);
    }

    /// <summary>Every named destination: those of the old dictionary, then those of the name tree. The first of a name counts.</summary>
    public List<PdfDestination> All()
    {
        var list = new List<PdfDestination>();
        var seen = new HashSet<string>();
        foreach (var (key, value) in OldEntries())
            if (AttachmentReader.DecodeName(key) is var name && seen.Add(name)) list.Add(Describe(name, Explicit(value)));
        foreach (var (key, value) in TreeEntries())
            if (reader.TextOf(key) is var name && seen.Add(name)) list.Add(Describe(name, Explicit(value)));
        return list;
    }

    /// <summary>The entries of the catalog's /Dests dictionary, by their names as encoded.</summary>
    public List<KeyValuePair<string, PdfValue>> OldEntries() =>
        reader.Resolve(reader.Catalog?.Get("Dests")) is PdfDict d ? [.. d.Entries.Take(ReaderLimits.TreeEntries)] : [];

    /// <summary>The entries of the /Names /Dests name tree.</summary>
    public IEnumerable<(PdfString Key, PdfValue Value)> TreeEntries()
    {
        if (reader.Resolve(reader.Catalog?.Get("Names")) is not PdfDict names) yield break;
        foreach (var (key, value) in NameTree.Walk(reader, names.Get("Dests"), "Names"))
            if (key is PdfString s) yield return (s, value);
    }

    private Dictionary<string, PdfValue> Named()
    {
        if (_named is not null) return _named;
        var named = new Dictionary<string, PdfValue>();
        foreach (var (key, value) in TreeEntries()) named.TryAdd(Encoding.Latin1.GetString(key.Bytes), value);
        return _named = named;
    }
}
