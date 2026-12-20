using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Merging;

/// <summary>
/// Keeps a stamp's resource names apart from the names of the page it is drawn on. The document names its fonts,
/// images and graphics states AkF1, AkI1, AkG1 and so on, and a page of a file that Arkki itself wrote uses those very
/// names for other things. One dictionary cannot hold a name twice, so on such a page the stamp's resource takes a
/// name that is free there, and the stamp's content is written with it.
/// </summary>
internal static class StampNames
{
    /// <summary>
    /// The document's names that the page already uses, each with the name to use on this page instead; null when
    /// none clash, which is every page of a file from another producer.
    /// </summary>
    public static Dictionary<string, string>? Clashes(PdfReader reader, ReaderPage page, params (string Kind, IReadOnlyList<string> Names)[] mine)
    {
        if (reader.Resolve(page.Resources) is not PdfDict resources) return null;
        Dictionary<string, string>? map = null;
        foreach (var (kind, names) in mine)
        {
            if (names.Count == 0 || reader.Resolve(resources.Get(kind)) is not PdfDict theirs) continue;
            var taken = new HashSet<string>(theirs.Entries.Select(e => e.Key), StringComparer.Ordinal);
            if (!names.Any(taken.Contains)) continue;
            taken.UnionWith(names);
            foreach (string name in names)
            {
                if (theirs.Get(name) is null) continue;
                string free;
                for (int n = 1; !taken.Add(free = $"{name}_{n}"); n++) { }
                (map ??= new(StringComparer.Ordinal))[name] = free;
            }
        }
        return map;
    }

    /// <summary>
    /// Writes canvas content, or the entries of a resource dictionary, with the names changed. Both are Arkki's own
    /// output, where a slash only ever starts a name: text is written as hex strings.
    /// </summary>
    public static byte[] Apply(ReadOnlySpan<byte> source, Dictionary<string, string> map)
    {
        var b = new ByteBuf(source.Length + 64);
        int from = 0;
        while (true)
        {
            int slash = source[from..].IndexOf((byte)'/');
            if (slash < 0) break;
            int start = from + slash + 1, end = start;
            while (end < source.Length && (char.IsAsciiLetterOrDigit((char)source[end]) || source[end] == '_')) end++;
            b.Bytes(source[from..start]);
            string name = System.Text.Encoding.ASCII.GetString(source[start..end]);
            b.Ascii(map.TryGetValue(name, out string? renamed) ? renamed : name);
            from = end;
        }
        b.Bytes(source[from..]);
        return b.Span.ToArray();
    }

    /// <summary>The document's own resource entries as this page gets them.</summary>
    public static OwnResources Apply(OwnResources own, Dictionary<string, string> map)
    {
        static string In(string entries, Dictionary<string, string> map) =>
            System.Text.Encoding.ASCII.GetString(Apply(System.Text.Encoding.ASCII.GetBytes(entries), map));
        return new OwnResources(In(own.Fonts, map), In(own.XObjects, map), In(own.States, map));
    }
}
