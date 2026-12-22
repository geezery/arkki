namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads a name tree (ISO 32000-1, 7.9.6), the sorted map of strings to values that holds a file's attachments and
/// named destinations, and a number tree (7.9.7), the same with numbers for keys, which holds its page labels. The
/// tree comes from the file, so nothing in it is trusted: a node is walked once however many times it is linked, the
/// depth is limited, and so is the number of entries looked at.
/// </summary>
internal static class NameTree
{
    /// <summary>The entries of a name tree in file order: each key's bytes and its value, unresolved.</summary>
    public static List<KeyValuePair<byte[], PdfValue>> Read(PdfReader reader, PdfValue? root)
    {
        var entries = new List<KeyValuePair<byte[], PdfValue>>();
        foreach (var (key, value) in Walk(reader, root, "Names")) if (key is PdfString s) entries.Add(new(s.Bytes, value));
        return entries;
    }

    /// <summary>The entries of a number tree in file order: each key and its value, unresolved.</summary>
    public static List<KeyValuePair<int, PdfValue>> ReadNumbers(PdfReader reader, PdfValue? root)
    {
        var entries = new List<KeyValuePair<int, PdfValue>>();
        foreach (var (key, value) in Walk(reader, root, "Nums")) if (key is PdfNumber n) entries.Add(new(n.IntValue, value));
        return entries;
    }

    /// <summary>The entries of either tree, with the keys resolved: <paramref name="leaves"/> is the entry that holds them.</summary>
    public static List<(PdfValue? Key, PdfValue Value)> Walk(PdfReader reader, PdfValue? root, string leaves)
    {
        var entries = new List<(PdfValue?, PdfValue)>();
        Walk(reader, root, leaves, entries, [], new(ReferenceEqualityComparer.Instance), 0);
        return entries;
    }

    private static void Walk(PdfReader reader, PdfValue? node, string leaves, List<(PdfValue?, PdfValue)> entries, HashSet<int> visited, HashSet<PdfArray> walked, int depth)
    {
        if (depth > ReaderLimits.TreeDepth || (node is PdfRef r && !visited.Add(r.Number)) || reader.Resolve(node) is not PdfDict d) return;
        if (reader.Resolve(d.Find(leaves)) is PdfArray items)
        {
            for (int i = 0; i + 1 < items.Items.Count && entries.Count < ReaderLimits.TreeEntries; i += 2)
                entries.Add((reader.Resolve(items.Items[i]), items.Items[i + 1]));
        }
        if (reader.Resolve(d.Find("Kids")) is PdfArray kids && walked.Add(kids)) // nodes can share one long list of kids
        {
            foreach (PdfValue kid in kids.Items)
            {
                if (entries.Count >= ReaderLimits.TreeEntries) break;
                Walk(reader, kid, leaves, entries, visited, walked, depth + 1);
            }
        }
    }
}
