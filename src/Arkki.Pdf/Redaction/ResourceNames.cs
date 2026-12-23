using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Which resources a content stream names. Pages often share one dictionary of resources, so a page that is not
/// redacted can name the picture or form another page was redacted of, without painting it; only what a stream's own
/// content names comes along. Names are found anywhere in the content, also in strings: that keeps too much and never
/// too little.
/// </summary>
internal sealed class ResourceNames(PdfReader reader)
{
    public static readonly string[] Kinds = ["Font", "XObject", "ExtGState", "Pattern", "Shading", "Properties", "ColorSpace"];

    /// <summary>The names in a page's content or a stream's; null when it cannot be read.</summary>
    public HashSet<string>? Of(PdfValue? contents)
    {
        var names = new HashSet<string>();
        IEnumerable<PdfValue> parts = reader.Resolve(contents) is PdfArray a ? a.Items : contents is null ? [] : [contents];
        foreach (PdfValue part in parts)
            if (reader.Resolve(part) is PdfStream s && !Add(s, names)) return null;
        return names;
    }

    /// <summary>The names a Type 3 font's glyph procedures use; null when one cannot be read.</summary>
    public HashSet<string>? OfGlyphs(PdfDict font)
    {
        var names = new HashSet<string>();
        foreach (var glyph in (reader.Resolve(font.Get("CharProcs")) as PdfDict)?.Entries ?? [])
            if (reader.Resolve(glyph.Value) is PdfStream s && !Add(s, names)) return null;
        return names;
    }

    /// <summary>
    /// Adds what the forms and Type 3 fonts among the named resources use, when they have no resources of their own: they
    /// take the page's. False when one of them cannot be read.
    /// </summary>
    public bool AddUnowned(PdfDict resources, HashSet<string> names)
    {
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        for (bool more = true; more;)
        {
            more = false;
            foreach (string kind in new[] { "XObject", "Font" })
                foreach (var e in (reader.Resolve(resources.Get(kind)) as PdfDict)?.Entries ?? [])
                {
                    if (!names.Contains(AttachmentReader.DecodeName(e.Key)) || reader.Resolve(e.Value) is not PdfDict item || !seen.Add(item)) continue;
                    if (reader.Resolve(item.Get("Resources")) is PdfDict) continue;
                    HashSet<string>? used = item is PdfStream form && reader.Resolve(form.Get("Subtype")) is PdfName { Decoded: "Form" } ? Of(form)
                        : reader.Resolve(item.Get("Subtype")) is PdfName { Decoded: "Type3" } ? OfGlyphs(item) : [];
                    if (used is null) return false;
                    names.UnionWith(used);
                    more = true;
                }
        }
        return true;
    }

    /// <summary>The resources with only the named ones left.</summary>
    public PdfDict Keep(PdfDict resources, HashSet<string> names)
    {
        var entries = new List<KeyValuePair<string, PdfValue>>();
        foreach (var e in resources.Entries)
        {
            if (!Kinds.Contains(e.Key)) { entries.Add(e); continue; }
            if (reader.Resolve(e.Value) is not PdfDict all) continue;
            var kept = all.Entries.Where(x => names.Contains(AttachmentReader.DecodeName(x.Key))).ToList();
            if (kept.Count > 0) entries.Add(new(e.Key, new PdfDict(kept)));
        }
        return new PdfDict(entries);
    }

    /// <summary>The forms, images and patterns a dictionary of resources leads to.</summary>
    public HashSet<PdfStream> Streams(PdfDict? resources)
    {
        var found = new HashSet<PdfStream>(ReferenceEqualityComparer.Instance);
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var left = new Stack<PdfDict>();
        if (resources is not null) left.Push(resources);
        while (left.TryPop(out PdfDict? r))
        {
            if (!seen.Add(r)) continue;
            foreach (string kind in new[] { "XObject", "Pattern", "ExtGState" })
                foreach (var e in (reader.Resolve(r.Get(kind)) as PdfDict)?.Entries ?? [])
                {
                    var item = reader.Resolve(e.Value) as PdfDict;
                    if (kind == "ExtGState") item = reader.Resolve((reader.Resolve(item?.Get("SMask")) as PdfDict)?.Get("G")) as PdfDict;
                    if (item is not PdfStream s || !found.Add(s)) continue;
                    if (reader.Resolve(s.Get("Resources")) is PdfDict own) left.Push(own);
                }
        }
        return found;
    }

    private bool Add(PdfStream stream, HashSet<string> names)
    {
        byte[] data;
        try { data = reader.Decode(stream); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return false; }
        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] != '/') continue;
            int start = i + 1, end = start;
            while (end < data.Length && !PdfParser.IsWhite(data[end]) && !PdfParser.IsDelimiter(data[end])) end++;
            names.Add(AttachmentReader.DecodeName(Encoding.Latin1.GetString(data, start, end - start)));
            i = end - 1;
        }
        return true;
    }
}
