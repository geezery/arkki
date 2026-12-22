using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// The resources of a rewritten page or form: only the fonts, images, forms, states, patterns, shadings, colour spaces
/// and properties the new content uses, so a font subset made for the removed words does not stay behind, and the new
/// objects the rewriting made under names of their own.
/// </summary>
internal sealed class ResourceBuilder(PdfReader reader, PdfDict? source)
{
    private readonly HashSet<(string Kind, string Name)> _used = [];
    private readonly List<(string Kind, string Name, PdfValue Value)> _added = [];
    private int _next;

    public PdfDict? Source => source;

    /// <summary>The resource dictionary of one kind, resolved; null when there is none.</summary>
    public PdfDict? Category(string kind) => reader.Resolve(source?.Get(kind)) as PdfDict;

    /// <summary>The value a name stands for, resolved; null when the resources do not have it.</summary>
    public PdfValue? Lookup(string kind, string name) => reader.Resolve(Category(kind)?.Get(name));

    public void Use(string kind, string name) => _used.Add((kind, name));

    /// <summary>Adds a new object under a name no resource of the kind has, and returns the name.</summary>
    public string Add(string kind, PdfValue value)
    {
        PdfDict? existing = Category(kind);
        string name;
        do name = "Rd" + ++_next;
        while (existing?.Get(name) is not null || _added.Any(a => a.Kind == kind && a.Name == name));
        _added.Add((kind, name, value));
        return name;
    }

    /// <summary>The new resource dictionary; references are still the source file's, for the importer to copy.</summary>
    public PdfDict Build(ResourceNames names)
    {
        // A Type 3 font without resources draws with the page's.
        var fonts = new HashSet<string>(_used.Where(u => u.Kind == "Font").Select(u => AttachmentReader.DecodeName(u.Name)));
        var ofGlyphs = new HashSet<string>(fonts);
        if (source is not null && fonts.Count > 0 && !names.AddUnowned(new PdfDict([.. source.Entries.Where(e => e.Key == "Font")]), ofGlyphs))
            throw new NotSupportedException("A font's glyphs are coded with a filter Arkki does not decode, so what they draw with is not known.");
        ofGlyphs.ExceptWith(fonts);
        var entries = new List<KeyValuePair<string, PdfValue>>();
        foreach (var e in source?.Entries ?? [])
        {
            if (!ResourceNames.Kinds.Contains(e.Key)) { entries.Add(e); continue; }
        }
        foreach (string kind in ResourceNames.Kinds)
        {
            var items = new List<KeyValuePair<string, PdfValue>>();
            if (Category(kind) is { } dict)
                foreach (var e in dict.Entries)
                    if (_used.Contains((kind, e.Key)) || ofGlyphs.Contains(AttachmentReader.DecodeName(e.Key))) items.Add(e);
            foreach (var a in _added) if (a.Kind == kind) items.Add(new(a.Name, a.Value));
            if (items.Count > 0) entries.Add(new(kind, new PdfDict(items)));
        }
        return new PdfDict(entries);
    }
}
