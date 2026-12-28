using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>Which layers of a document show when it is opened (optional content, ISO 32000-1, 8.11).</summary>
internal sealed class OptionalContent
{
    private const int MostGroups = 100_000, MostMembers = 1000;

    private readonly PdfReader _reader;
    private readonly HashSet<int> _off = [], _on = [];
    private readonly Dictionary<PdfDict, bool> _combined = new(ReferenceEqualityComparer.Instance);
    private readonly bool _allOff;

    public OptionalContent(PdfReader reader)
    {
        _reader = reader;
        if (reader.Resolve((reader.Resolve(reader.Catalog?.Get("OCProperties")) as PdfDict)?.Get("D")) is not PdfDict usual) return;
        _allOff = reader.Resolve(usual.Get("BaseState")) is PdfName { Decoded: "OFF" };
        Read(usual.Get("OFF"), _off);
        Read(usual.Get("ON"), _on);
    }

    private void Read(PdfValue? list, HashSet<int> to)
    {
        if (_reader.Resolve(list) is PdfArray groups)
            foreach (PdfValue g in groups.Items.Take(MostGroups)) if (g is PdfRef r) to.Add(r.Number);
    }

    /// <summary>Whether content that belongs to a layer, or to a combination of them, shows. Without a layer it does.</summary>
    public bool Shows(PdfValue? layer)
    {
        if (_reader.Resolve(layer) is not PdfDict dict) return true;
        if (_reader.Resolve(dict.Get("Type")) is not PdfName { Decoded: "OCMD" }) return IsOn(layer);
        // Worked out once: a page can ask at every piece of its content.
        if (!_combined.TryGetValue(dict, out bool shows)) _combined[dict] = shows = Combined(dict);
        return shows;
    }

    private bool Combined(PdfDict dict)
    {
        PdfValue? groups = dict.Get("OCGs");
        PdfValue[] all = _reader.Resolve(groups) switch { PdfArray a => [.. a.Items.Take(MostMembers).Where(g => _reader.Resolve(g) is PdfDict)], PdfDict => [groups!], _ => [] };
        if (all.Length == 0) return true;
        return (_reader.Resolve(dict.Get("P")) as PdfName)?.Decoded switch
        {
            "AllOn" => all.All(IsOn),
            "AnyOff" => !all.All(IsOn),
            "AllOff" => !all.Any(IsOn),
            _ => all.Any(IsOn),
        };
    }

    private bool IsOn(PdfValue? group) => group is not PdfRef r || (_allOff ? _on.Contains(r.Number) : !_off.Contains(r.Number));
}
