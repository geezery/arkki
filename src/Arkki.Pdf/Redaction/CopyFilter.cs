using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// What every object goes through on its way from the source into the redacted file. It leaves out what no page needs to
/// show itself: metadata, application data and files hung on an object, and resources the object's own content does
/// not name. A string outside the pages' content that holds a marked text, such as a layer's name, becomes empty.
/// </summary>
internal sealed class CopyFilter
{
    private static readonly HashSet<string> Dropped = ["Metadata", "PieceInfo", "OPI"];

    // Strings that are not words: a short marked text may stand in them by chance, and the file needs them as they are.
    private static readonly HashSet<string> NotWords = ["DA", "Registry", "Ordering", "Panose", "CharSet", "CIDSet", "ID", "M", "CreationDate", "ModDate", "Lang"];

    // Entries that hold text. A damaged or careless file may write the text as a name; names elsewhere are the file's own.
    private static readonly HashSet<string> Words = ["Name", "Title", "Contents", "Subj", "Subject", "Author", "Keywords", "T", "TU", "TM", "Alt", "ActualText", "E", "CA", "RC", "AC", "NM", "Desc", "Info", "URI", "JS"];

    private readonly PdfReader _reader;
    private readonly PdfRedactionPlan _plan;
    private readonly TextMatcher _texts;
    private readonly HashSet<PdfStream> _redacted = new(ReferenceEqualityComparer.Instance);

    public CopyFilter(PdfReader reader, PdfRedactionPlan plan, IReadOnlyList<RedactionArea>[] areas, TextMatcher texts)
    {
        (_reader, _plan, _texts) = (reader, plan, texts);
        Names = new ResourceNames(reader);
        for (int i = 0; i < areas.Length; i++)
            if (areas[i].Count > 0) _redacted.UnionWith(Names.Streams(reader.Resolve(reader.Pages[i].Resources) as PdfDict));
    }

    public ResourceNames Names { get; }

    /// <summary>The value as it is copied; the same one when nothing of it goes.</summary>
    public PdfValue Clean(PdfValue value) => Clean(value, "");

    private PdfValue Clean(PdfValue value, string key)
    {
        switch (value)
        {
            case PdfString s:
                return _texts.Any && !NotWords.Contains(key) && _texts.Holds(PdfSerializer.DecodeText(s.Bytes)) ? new PdfString([], false) : s;
            case PdfName n:
                return _texts.Any && Words.Contains(key) && _texts.Holds(n.Decoded) ? new PdfString([], false) : n;
            case PdfArray { Items: [PdfName { Encoded: "Indexed" or "I" }, ..] }:
                return value; // its string is a table of colours
            case PdfArray a:
                List<PdfValue>? items = null;
                for (int i = 0; i < a.Items.Count; i++)
                {
                    PdfValue item = Clean(a.Items[i], key);
                    if (items is null && ReferenceEquals(item, a.Items[i])) continue;
                    items ??= [.. a.Items];
                    items[i] = item;
                }
                return items is null ? a : new PdfArray(items);
            case PdfStream s:
                PdfDict head = Entries(s);
                if (_reader.Resolve(s.Get("Resources")) is PdfDict own)
                    head = With(head, "Resources", Prune(own, Names.Of(s), "A form or pattern"));
                return ReferenceEquals(head, s) ? s : new PdfStream(head.Entries, s.Data);
            case PdfDict d:
                PdfDict copy = Entries(d);
                if (_reader.Resolve(d.Get("Subtype")) is PdfName { Decoded: "Type3" } && _reader.Resolve(d.Get("Resources")) is PdfDict glyphs)
                    copy = With(copy, "Resources", Prune(glyphs, Names.OfGlyphs(d), "A font"));
                return copy;
            default:
                return value;
        }
    }

    /// <summary>The resources of a page that is copied as it is.</summary>
    public PdfDict PageResources(ReaderPage page) => Prune(_reader.Resolve(page.Resources) as PdfDict ?? new PdfDict([]), Names.Of(page.Dict.Get("Contents")), "A page");

    /// <summary>
    /// The resources without what the content does not name. Content that cannot be read could name anything, and could
    /// hold a marked text: with a text to remove, or when the resources lead to what a redacted page has, the call fails.
    /// </summary>
    private PdfDict Prune(PdfDict resources, HashSet<string>? names, string what)
    {
        if (names is not null && Names.AddUnowned(resources, names)) return Names.Keep(resources, names);
        if (_texts.Any) throw new NotSupportedException($"{what} is coded so that Arkki cannot read it, so whether it holds a marked text is not known.");
        if (Names.Streams(resources).Overlaps(_redacted))
            throw new NotSupportedException($"{what} is coded so that Arkki cannot read it, and shares resources with a redacted page, so whether what was removed is used there is not known.");
        return resources;
    }

    private PdfDict Entries(PdfDict d)
    {
        List<KeyValuePair<string, PdfValue>>? kept = null;
        // A file that is kept is kept as it is, with its name.
        bool file = _plan.KeepAttachments && d.Get("EF") is not null;
        for (int i = 0; i < d.Entries.Count; i++)
        {
            var (key, value) = d.Entries[i];
            bool goes = Dropped.Contains(key) || !_plan.KeepAttachments && key is "AF" or "EF" or "RF";
            // The names an attachment is found by, in order, belong to the files that are kept.
            PdfValue clean = goes || file || _plan.KeepAttachments && key is "Names" or "Limits" ? value : Clean(value, key);
            if (!goes && ReferenceEquals(clean, value)) { kept?.Add(d.Entries[i]); continue; }
            kept ??= d.Entries[..i];
            if (!goes) kept.Add(new(key, clean));
        }
        return kept is null ? d : new PdfDict(kept);
    }

    private static PdfDict With(PdfDict d, string key, PdfValue value) =>
        new([.. d.Entries.Where(e => e.Key != key), new KeyValuePair<string, PdfValue>(key, value)]);
}
