namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads a name tree (ISO 32000-1, 7.9.6): the sorted map of strings to values that holds a file's attachments and
/// named destinations. The tree comes from the file, so nothing in it is trusted: a node is walked once however many
/// times it is linked, the depth is limited, and so is the number of entries taken.
/// </summary>
internal static class NameTree
{
    /// <summary>More entries than any real document has; a file cannot make the reader collect more.</summary>
    public const int MaxEntries = 1_000_000;
    private const int MaxDepth = 32;

    /// <summary>The entries in file order: each key's bytes and its value, unresolved.</summary>
    public static List<KeyValuePair<byte[], PdfValue>> Read(PdfReader reader, PdfValue? root)
    {
        var entries = new List<KeyValuePair<byte[], PdfValue>>();
        Walk(reader, root, entries, [], 0);
        return entries;
    }

    private static void Walk(PdfReader reader, PdfValue? node, List<KeyValuePair<byte[], PdfValue>> entries, HashSet<int> visited, int depth)
    {
        if (depth > MaxDepth || (node is PdfRef r && !visited.Add(r.Number)) || reader.Resolve(node) is not PdfDict d) return;
        if (reader.Resolve(d.Get("Names")) is PdfArray names)
        {
            for (int i = 0; i + 1 < names.Items.Count && entries.Count < MaxEntries; i += 2)
                if (reader.Resolve(names.Items[i]) is PdfString key) entries.Add(new(key.Bytes, names.Items[i + 1]));
        }
        if (reader.Resolve(d.Get("Kids")) is PdfArray kids)
        {
            foreach (PdfValue kid in kids.Items)
            {
                if (entries.Count >= MaxEntries) break;
                Walk(reader, kid, entries, visited, depth + 1);
            }
        }
    }
}
