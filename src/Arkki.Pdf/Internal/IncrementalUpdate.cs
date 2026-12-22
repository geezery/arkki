using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Internal;

/// <summary>
/// An incremental update of a PDF: new and replaced objects appended after the original bytes with their own
/// cross-reference section, so everything already in the file, signatures included, stays byte for byte as it was.
/// </summary>
internal sealed class IncrementalUpdate
{
    private readonly byte[] _original;
    private readonly SortedDictionary<int, (int Generation, byte[] Body)> _changed = [];
    private int _next;

    public IncrementalUpdate(PdfReader reader, byte[] original)
    {
        Reader = reader;
        _original = original;
        PdfDict trailer = reader.Trailer;
        _next = (trailer.Get("Size") as PdfNumber)?.IntValue ?? throw new InvalidDataException("The trailer has no /Size.");
        // Some files give a /Size that is too small: a new object with an old one's number would take its place.
        foreach (var (number, _) in reader.Entries) _next = Math.Max(_next, number == int.MaxValue ? number : number + 1);
        if (_next > int.MaxValue - ReaderLimits.Objects) throw new InvalidDataException("The file's object numbers are too large to add to.");
        RootRef = trailer.Get("Root") as PdfRef ?? throw new InvalidDataException("The trailer has no /Root reference.");
        Catalog = reader.Catalog ?? throw new InvalidDataException("The document catalog is missing.");
    }

    public PdfReader Reader { get; }
    public PdfRef RootRef { get; }

    /// <summary>The catalog as this update leaves it; change it with <see cref="SetCatalog"/>.</summary>
    public PdfDict Catalog { get; private set; }

    /// <summary>The number of a new object.</summary>
    public int Reserve() => _next++;

    public static string MapRef(PdfRef r) => $"{r.Number} {r.Generation} R";

    /// <summary>Replaces an object of the file, or gives a reserved number its value.</summary>
    public void Put(int id, int generation, PdfValue value)
    {
        var b = new ByteBuf(256);
        PdfSerializer.Write(b, value, MapRef);
        _changed[id] = (generation, b.Span.ToArray());
    }

    /// <summary>Gives a reserved number an object written by hand.</summary>
    public void Put(int id, ReadOnlySpan<byte> body) => _changed[id] = (0, body.ToArray());

    /// <summary>Gives a reserved number a stream; <paramref name="dictionary"/> is its entries without /Length.</summary>
    public void PutStream(int id, string dictionary, ReadOnlySpan<byte> data)
    {
        var b = new ByteBuf(data.Length + dictionary.Length + 64);
        b.Ascii("<< ").Ascii(dictionary).Ascii(" /Length ").Int(data.Length).Ascii(" >>\nstream\n").Bytes(data).Ascii("\nendstream");
        _changed[id] = (0, b.Span.ToArray());
    }

    public void SetCatalog(PdfDict catalog)
    {
        Catalog = catalog;
        Put(RootRef.Number, RootRef.Generation, catalog);
    }

    /// <summary>
    /// Copies a value of another file into this update: every object it refers to gets a new number, once. Returns the
    /// value with its references pointing at the copies.
    /// </summary>
    public PdfValue Import(PdfReader source, PdfValue value, Dictionary<int, int> copied)
    {
        var references = new List<PdfRef>();
        References(value, references, 0);
        Copy(source, references, copied);
        return Rewrite(value, copied, 0);
    }

    /// <summary>A stream's dictionary entries, references copied, without /Length (the data is copied as stored).</summary>
    public string ImportEntries(PdfReader source, PdfStream stream, Dictionary<int, int> copied)
    {
        Copy(source, EntryReferences(stream), copied);
        return Entries(stream, copied);
    }

    /// <summary>
    /// Gives every object the references reach a number and a copy. The numbers are handed out depth first, in the
    /// order the references come, as a copy that called itself for each reference would; a stack of the objects still
    /// being walked takes the place of those calls, so a chain of thousands of objects each referring to the next
    /// needs no deep call stack.
    /// </summary>
    private void Copy(PdfReader source, List<PdfRef> references, Dictionary<int, int> copied)
    {
        var walking = new Stack<Walk>();
        walking.Push(new Walk(-1, null, references));
        while (walking.TryPeek(out Walk? top))
        {
            if (top.Next == top.References.Count)
            {
                // Everything this object refers to has its number now, so the object can be written.
                walking.Pop();
                if (top.Target is PdfStream stream) PutStream(top.Id, Entries(stream, copied), stream.Data.Span);
                else if (top.Target is not null) Put(top.Id, 0, Rewrite(top.Target, copied, 0));
                continue;
            }
            PdfRef r = top.References[top.Next++];
            // A missing object is left out: Rewrite makes its references null, as it finds no number for them.
            if (copied.ContainsKey(r.Number) || source.Resolve(r) is not { } target) continue;
            int id = Reserve();
            copied[r.Number] = id;
            List<PdfRef> inner;
            if (target is PdfStream s) inner = EntryReferences(s);
            else References(target, inner = [], 0);
            walking.Push(new Walk(id, target, inner));
        }
    }

    /// <summary>An object being copied, the references in it, and how many of them have been followed.</summary>
    private sealed class Walk(int id, PdfValue? target, List<PdfRef> references)
    {
        public int Id { get; } = id;
        public PdfValue? Target { get; } = target;
        public List<PdfRef> References { get; } = references;
        public int Next { get; set; }
    }

    /// <summary>The references in one value, in the order they are written.</summary>
    private static void References(PdfValue value, List<PdfRef> into, int depth)
    {
        if (depth > PdfSerializer.MaxDepth) throw new InvalidDataException("Objects are nested too deeply.");
        switch (value)
        {
            case PdfRef r: into.Add(r); break;
            case PdfArray a: foreach (PdfValue item in a.Items) References(item, into, depth + 1); break;
            case PdfDict d: foreach (var e in d.Entries) References(e.Value, into, depth + 1); break;
        }
    }

    private static List<PdfRef> EntryReferences(PdfStream stream)
    {
        var into = new List<PdfRef>();
        foreach (var e in stream.Entries)
            if (e.Key != "Length") References(e.Value, into, 1);
        return into;
    }

    /// <summary>The value with each reference pointing at its copy, or null where the object is missing.</summary>
    private static PdfValue Rewrite(PdfValue value, Dictionary<int, int> copied, int depth)
    {
        if (depth > PdfSerializer.MaxDepth) throw new InvalidDataException("Objects are nested too deeply.");
        return value switch
        {
            PdfRef r => copied.TryGetValue(r.Number, out int id) ? new PdfOutputRef(id) : PdfNull.Instance,
            PdfArray a => new PdfArray([.. a.Items.Select(i => Rewrite(i, copied, depth + 1))]),
            PdfDict d => new PdfDict([.. d.Entries.Select(e => new KeyValuePair<string, PdfValue>(e.Key, Rewrite(e.Value, copied, depth + 1)))]),
            _ => value,
        };
    }

    private static string Entries(PdfStream stream, Dictionary<int, int> copied)
    {
        var b = new ByteBuf(128);
        foreach (var e in stream.Entries)
        {
            if (e.Key == "Length") continue;
            b.Ascii("/").Bytes(Encoding.Latin1.GetBytes(e.Key)).Sp();
            PdfSerializer.Write(b, Rewrite(e.Value, copied, 1), MapRef);
            b.Sp();
        }
        return Encoding.Latin1.GetString(b.Span);
    }

    /// <summary>
    /// Writes the file with the update appended. <paramref name="bodyStart"/> receives, for each object of the update,
    /// the offset of the first byte of its body, so a signature's placeholders can be found again.
    /// </summary>
    public byte[] Write(out IReadOnlyDictionary<int, long> bodyStart)
    {
        using var output = new MemoryStream(_original.Length + _changed.Values.Sum(c => c.Body.Length + 32) + 1024);
        output.Write(_original);
        if (_original.Length > 0 && _original[^1] != '\n') output.WriteByte((byte)'\n');
        var offsets = new SortedDictionary<int, (long Offset, int Generation)>();
        var starts = new Dictionary<int, long>();
        foreach (var (id, (generation, body)) in _changed)
        {
            offsets[id] = (output.Position, generation);
            Ascii(output, $"{id} {generation} obj\n");
            starts[id] = output.Position;
            output.Write(body);
            Ascii(output, "\nendobj\n");
        }

        PdfDict trailer = Reader.Trailer;
        long previous = StartXref(_original);
        string trailerEntries = $"/Root {MapRef(RootRef)}"
            + (trailer.Get("Info") is PdfRef info ? $" /Info {MapRef(info)}" : "")
            + IdEntry(trailer)
            + $" /Prev {previous}";
        long xrefOffset = output.Position;
        if (!_original.AsSpan((int)previous).StartsWith("xref"u8)) WriteXrefStream(output, offsets, _next, trailerEntries, xrefOffset);
        else
        {
            var b = new StringBuilder("xref\n");
            foreach (var run in Runs(offsets.Keys))
            {
                b.Append(CultureInfo.InvariantCulture, $"{run[0]} {run.Count}\n");
                foreach (int id in run) b.Append(CultureInfo.InvariantCulture, $"{offsets[id].Offset:D10} {offsets[id].Generation:D5} n \n");
            }
            b.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {_next} {trailerEntries} >>\n");
            Ascii(output, b.ToString());
        }
        Ascii(output, $"startxref\n{xrefOffset}\n%%EOF\n");
        bodyStart = starts;
        return output.ToArray();
    }

    private static void WriteXrefStream(MemoryStream output, SortedDictionary<int, (long Offset, int Generation)> offsets, int size, string trailerEntries, long xrefOffset)
    {
        // The update of a file whose last section is a cross-reference stream is one as well. Its own entry is included.
        int xrefId = size;
        offsets[xrefId] = (xrefOffset, 0);
        var data = new MemoryStream();
        var index = new StringBuilder();
        foreach (var run in Runs(offsets.Keys))
        {
            index.Append(CultureInfo.InvariantCulture, $"{run[0]} {run.Count} ");
            foreach (int id in run)
            {
                long o = offsets[id].Offset;
                data.WriteByte(1);
                for (int s = 24; s >= 0; s -= 8) data.WriteByte((byte)(o >> s));
                data.WriteByte((byte)(offsets[id].Generation >> 8));
                data.WriteByte((byte)offsets[id].Generation);
            }
        }
        Ascii(output, $"{xrefId} 0 obj\n<< /Type /XRef /Size {size + 1} /Index [{index.ToString().TrimEnd()}] /W [1 4 2] {trailerEntries} /Length {data.Length} >>\nstream\n");
        output.Write(data.ToArray());
        Ascii(output, "\nendstream\nendobj\n");
    }

    private static IEnumerable<List<int>> Runs(IEnumerable<int> sortedIds)
    {
        var run = new List<int>();
        foreach (int id in sortedIds)
        {
            if (run.Count > 0 && id != run[^1] + 1) { yield return run; run = []; }
            run.Add(id);
        }
        if (run.Count > 0) yield return run;
    }

    private string IdEntry(PdfDict trailer)
    {
        if (trailer.Get("ID") is PdfArray { Items: [PdfString first, PdfString second] })
            return $" /ID [<{Convert.ToHexString(first.Bytes)}> <{Convert.ToHexString(second.Bytes)}>]";
        // A file without an identifier gets one made of its own bytes, so the same input gives the same output.
        string id = Convert.ToHexString(SHA256.HashData(_original)[..16]);
        return $" /ID [<{id}> <{id}>]";
    }

    internal static long StartXref(byte[] file)
    {
        int from = Math.Max(0, file.Length - 1024);
        int at = file.AsSpan(from).LastIndexOf("startxref"u8);
        if (at < 0) throw new InvalidDataException("The file has no startxref; it cannot take an incremental update.");
        int i = from + at + 9;
        while (i < file.Length && (file[i] is (byte)' ' or (byte)'\r' or (byte)'\n')) i++;
        long value = 0;
        while (i < file.Length && file[i] is >= (byte)'0' and <= (byte)'9') value = value * 10 + (file[i++] - '0');
        if (value <= 0 || value >= file.Length) throw new InvalidDataException("The startxref offset lies outside the file.");
        return value;
    }

    public static PdfDict With(PdfDict dict, string key, PdfValue value)
    {
        var entries = dict.Entries.Where(e => e.Key != key).ToList();
        entries.Add(new(key, value));
        return new PdfDict(entries);
    }

    private static void Ascii(Stream s, string text) => s.Write(Encoding.ASCII.GetBytes(text));
}
