using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>
/// Who refers to certain objects in one version of a file. An object may be changed because of what it is, a form field
/// for example; that holds only while nothing uses it as something else. A file made with a trap in it, a page's picture
/// that is also some field's appearance, is told by these references.
/// </summary>
internal sealed class References
{
    /// <summary>A reference: the object it stands in (0 for the trailer) and the closest key above it, "[]" for an array that is an object itself.</summary>
    internal readonly record struct Use(int Owner, string Key);

    private readonly Dictionary<int, HashSet<Use>> _uses = [];

    public References(PdfReader reader, IReadOnlySet<int> targets)
    {
        Walk(reader.Trailer, 0, "", targets, trailer: true);
        foreach (var (number, entry) in reader.Entries)
        {
            if (entry.Type == 0) continue;
            PdfValue? value = reader.GetObject(number);
            // The cross-reference stream's own entries are the trailer's.
            if (value is PdfStream s && s.IsType("XRef")) continue;
            Walk(value, number, value is PdfArray ? "[]" : "", targets, trailer: false);
        }
    }

    public bool Any(int number) => _uses.ContainsKey(number);

    /// <summary>The uses of an object, those through an array that is an object itself given as the array's own.</summary>
    public IEnumerable<Use> Of(int number)
    {
        if (!_uses.TryGetValue(number, out var uses)) yield break;
        foreach (Use use in uses) yield return use;
    }

    private void Walk(PdfValue? value, int owner, string key, IReadOnlySet<int> targets, bool trailer)
    {
        switch (value)
        {
            case PdfRef r:
                if (!targets.Contains(r.Number)) return;
                if (!_uses.TryGetValue(r.Number, out var uses)) _uses[r.Number] = uses = [];
                uses.Add(new Use(owner, key));
                break;
            case PdfArray a:
                foreach (PdfValue item in a.Items) Walk(item, owner, key, targets, trailer);
                break;
            case PdfDict d:
                foreach (var e in d.Entries) if (!trailer || e.Key is not ("Prev" or "XRefStm")) Walk(e.Value, owner, e.Key, targets, trailer: false);
                break;
        }
    }
}
