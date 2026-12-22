using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// Page labels and named destinations: what an opened file has of them is carried to the saved copy.
public sealed partial class PdfDocument
{
    private PdfReader? _openedFrom;
    private Dictionary<ReaderPage, PageLabel>? _labels;
    // The names of the old /Dests dictionary, as encoded, and those of the name tree, by their bytes in order.
    private readonly List<(string Name, PdfArray Place)> _oldDestinations = [];
    private readonly SortedDictionary<byte[], PdfArray> _destinations = new(ByteOrder.Instance);

    private void CarryNavigation(PdfReader reader)
    {
        _openedFrom = reader;
        try
        {
            if (PageLabelReader.Read(reader) is { } labels)
            {
                _labels = new Dictionary<ReaderPage, PageLabel>(ReferenceEqualityComparer.Instance);
                for (int i = 0; i < labels.Count; i++) _labels[reader.Pages[i]] = labels[i];
            }
        }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { _labels = null; }
        try
        {
            // The names are kept byte for byte: the links that use them are copied as they are.
            foreach (var (name, value) in reader.Destinations.OldEntries())
                if (reader.Destinations.Explicit(value) is { } place && reader.Destinations.PageOf(place) is not null) _oldDestinations.Add((name, place));
            foreach (var (key, value) in reader.Destinations.TreeEntries())
                if (reader.Destinations.Explicit(value) is { } place && reader.Destinations.PageOf(place) is not null) _destinations.TryAdd(key.Bytes, place);
        }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
    }

    /// <summary>The name dictionary's /Dests entry; empty when no name leads to a page still in the document.</summary>
    internal string NamedDestinations(Func<PageImporter> importer)
    {
        var b = new ByteBuf(64);
        foreach (var (key, place) in _destinations)
        {
            if (Place(importer, place) is not { } copied) continue;
            b.Ascii(b.Length == 0 ? " /Dests << /Names [" : " ");
            PdfSerializer.WriteString(b, key, hex: true);
            b.Sp().Ascii(copied);
        }
        return b.Length == 0 ? "" : Encoding.Latin1.GetString(b.Ascii("] >>").Span);
    }

    /// <summary>The catalog's /Dests and /PageLabels.</summary>
    internal void WriteNavigation(ByteBuf b, Func<PageImporter> importer)
    {
        bool any = false;
        foreach (var (name, place) in _oldDestinations)
        {
            if (Place(importer, place) is not { } copied) continue;
            if (!any) b.Ascii(" /Dests <<");
            any = true;
            b.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(name)).Sp().Ascii(copied);
        }
        if (any) b.Ascii(" >>");
        WritePageLabels(b);
    }

    /// <summary>A destination pointing at the page's copy; null when the page has been removed.</summary>
    private string? Place(Func<PageImporter> importer, PdfArray place)
    {
        string page = importer().MapValue(_openedFrom!, place.Items[0]);
        if (page == "null") return null;
        // No destination has more than six parts: the page, how it fits, and four numbers.
        return $"[{page} {string.Join(' ', place.Items.Skip(1).Take(5).Select(v => importer().MapValue(_openedFrom!, v)))}]";
    }

    /// <summary>
    /// Each page of the opened file keeps its label when pages are moved or removed; a page from elsewhere gets its
    /// number in the document. Labels that count on make one range, as in the file they came from.
    /// </summary>
    private void WritePageLabels(ByteBuf b)
    {
        if (_labels is null) return;
        b.Ascii(" /PageLabels << /Nums [");
        PageLabel? previous = null;
        for (int i = 0; i < _pages.Count; i++)
        {
            PageLabel label = _pages[i].Source == _openedFrom && _labels.TryGetValue(_pages[i].SourcePage!, out PageLabel own) ? own : new PageLabel("D", null, i + 1);
            bool goesOn = previous is { } p && p.Style == label.Style && ReferenceEquals(p.Prefix, label.Prefix) && (label.Style is null || p.Number + 1 == label.Number);
            previous = label;
            if (goesOn) continue;
            b.Ascii(i == 0 ? "" : " ").Int(i).Ascii(" <<");
            if (label.Style is not null) b.Ascii(" /S /").Ascii(label.Style);
            if (label.Prefix is { } prefix)
            {
                b.Ascii(" /P ");
                PdfSerializer.WriteString(b, prefix.Bytes, prefix.Hex);
            }
            if (label.Style is not null && label.Number != 1) b.Ascii(" /St ").Int(label.Number);
            b.Ascii(" >>");
        }
        b.Ascii("] >>");
    }
}
