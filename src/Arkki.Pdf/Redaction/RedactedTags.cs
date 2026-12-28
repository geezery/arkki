using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// What a redaction leaves of the tags. An element all of whose content was removed goes; one that lost some loses its
/// alternative and replacement texts, and so do the elements around it; and no text that holds a marked one stays.
/// </summary>
internal sealed class RedactedTags(PdfReader reader, PageImporter importer, TextMatcher texts) : TagPolicy
{
    private readonly Dictionary<(int Page, int Stream, int Mark), (bool Lost, bool Paints)> _sequences = [];
    private readonly HashSet<int> _rewritten = [];
    private readonly HashSet<(int Stream, int Mark)> _lost = [];
    private readonly Dictionary<int, int> _copies = [];

    public override bool Redacts => true;

    /// <summary>Tells what became of the sequences of a page's own content.</summary>
    public void Rewritten(int page, Dictionary<int, (bool, bool)> sequences)
    {
        _rewritten.Add(page);
        foreach (var (mark, state) in sequences) _sequences[(page, 0, mark)] = state;
    }

    /// <summary>
    /// The key for a rewritten copy of a form, or null when it takes none: the tags can speak of one form only, which is
    /// the original when a page before this one painted it, else the first copy.
    /// </summary>
    public int? KeyOfCopy(int form)
    {
        if (form == 0 || _copies.ContainsKey(form) || importer.IsCopied(reader, form) || !importer.StructureKeys!.TryGetValue((reader, form), out var place) || !place.Content) return null;
        importer.StructureMoved.Add((reader, form));
        return place.Key;
    }

    /// <summary>True for a form that has a place of its own in the tags: its marked content is numbered by itself, not with the page's.</summary>
    public bool OwnsMarks(int form) => form != 0 && importer.StructureKeys!.TryGetValue((reader, form), out var place) && place.Content;

    /// <summary>Tells that a form was copied for a page, and what became of its sequences there.</summary>
    public void Copied(int page, int form, int id, Dictionary<int, (bool Lost, bool Paints)> sequences)
    {
        if (form == 0) return;
        bool first = importer.StructureMoved.Contains((reader, form)) && _copies.TryAdd(form, id);
        foreach (var (mark, state) in sequences)
        {
            bool paints = first ? state.Paints : !_sequences.TryGetValue((page, form, mark), out var before) || before.Paints;
            _sequences[(page, form, mark)] = (state.Lost, paints);
            if (state.Lost) _lost.Add((form, mark));
        }
    }

    public override int? StreamCopy(PdfReader source, int number) => _copies.TryGetValue(number, out int id) ? id : null;

    // Nothing is copied for the tags alone: what no page brought into the file stays out of it.
    public override bool IsDropped(PdfReader source, int number) => !importer.IsCopied(source, number) || importer.Overrides.GetValueOrDefault((source, number)) is PdfNull;

    public override bool IsGone(int page, int stream, int mark) =>
        stream > 0 && !_copies.ContainsKey(stream) && !importer.IsCopied(reader, stream)
        || (_sequences.TryGetValue((page, stream, mark), out var s) ? !s.Paints && s.Lost : stream == 0 && _rewritten.Contains(page));

    public override bool IsTouched(int page, int stream, int mark) =>
        stream > 0 ? _lost.Contains((stream, mark)) : _sequences.TryGetValue((page, 0, mark), out var s) && s.Lost;

    public override PdfString? Text(PdfString text) => texts.Holds(PdfSerializer.DecodeText(text.Bytes)) ? null : text;
}
