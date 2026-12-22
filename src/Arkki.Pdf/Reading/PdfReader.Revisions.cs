namespace Arkki.Pdf.Reading;

// What comparing the revisions of a file needs: a file updated by appending holds every earlier version of itself, and
// the bytes up to the end of one are that version.
public sealed partial class PdfReader
{
    /// <summary>One entry of the cross-reference: 0 for a free number, 1 with a byte offset, 2 with an object stream and an index in it.</summary>
    internal readonly record struct ObjectEntry(byte Type, long Offset, int Index);

    private readonly List<(long Offset, PdfDict Trailer)> _sections = [];

    /// <summary>
    /// Opens the first bytes of a file as the file they were, sharing the memory, with the password and limits the
    /// whole file was opened with.
    /// </summary>
    internal static PdfReader OpenRevision(ReadOnlyMemory<byte> data, PdfReaderOptions options) => OpenCore(data, options);

    /// <summary>True when the cross-reference was unusable and the objects were found by scanning: what the file says is then a guess.</summary>
    internal bool WasRebuilt { get; private set; }

    /// <summary>The cross-reference sections from the newest to the oldest, as /Prev chains them; empty when rebuilt.</summary>
    internal IReadOnlyList<(long Offset, PdfDict Trailer)> Sections => _sections;

    internal int ObjectCount => _xref.Count;

    /// <summary>Every number the cross-reference lists, free ones included.</summary>
    internal IEnumerable<KeyValuePair<int, ObjectEntry>> Entries => _xref.Select(e => new KeyValuePair<int, ObjectEntry>(e.Key, new ObjectEntry(e.Value.Type, e.Value.Offset, e.Value.Index)));

    internal ObjectEntry EntryOf(int number) => _xref.TryGetValue(number, out XrefEntry e) ? new ObjectEntry(e.Type, e.Offset, e.Index) : default;

    /// <summary>The numbers of the objects in an object stream, in its own order.</summary>
    internal List<int> NumbersIn(int objectStream)
    {
        int count = OpenObjectStream(objectStream).Offsets.Length;
        return [.. Enumerable.Range(0, count).Select(i => ObjectStreamNumber(objectStream, i))];
    }

    /// <summary>True when an object of an object stream is written so that readers may differ about it.</summary>
    internal bool IsIrregular(int objectStream)
    {
        var (shared, offsets, first) = OpenObjectStream(objectStream);
        var p = new PdfParser(shared.Data);
        foreach (int offset in offsets)
        {
            if (offset < 0 || first < 0 || (long)first + offset >= shared.Data.Length || _parseLeft <= 0) return true;
            p.Position = first + offset;
            p.ReadObject();
            _parseLeft -= p.Position - first - offset;
        }
        return p.IsIrregular;
    }
}
