using Entry = Arkki.Pdf.Reading.PdfReader.ObjectEntry;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Finds where every object of a file is, once, when the file opens: either by following its cross-reference sections
/// from <c>startxref</c> back through <c>/Prev</c>, or, for a damaged file, by scanning it for objects. What it finds
/// goes into the reader's table of entries and list of sections; the trailer is returned. It reads objects through the
/// reader, so the reader's limits hold for it too.
/// </summary>
internal sealed class CrossReferenceLoader(PdfReader reader, Dictionary<int, Entry> entries, List<(long Offset, PdfDict Trailer)> sections)
{
    private readonly ReadOnlyMemory<byte> _data = reader.Data;

    /// <summary>
    /// Reads the cross-reference sections the file names, newest first, and returns the newest trailer; null when the file
    /// names none. Damage ends in an exception, after which the caller rebuilds.
    /// </summary>
    public PdfDict? Read()
    {
        ReadOnlySpan<byte> s = _data.Span;
        int tail = Math.Max(0, s.Length - 2048);
        int at = s[tail..].LastIndexOf("startxref"u8);
        if (at < 0) return null;
        var p = new PdfParser(_data) { MaxDepth = reader.Options.MaxNestingDepth, Position = tail + at + 9 };
        string token = p.ReadToken();
        if (!long.TryParse(token, out long offset)) return null;

        var seen = new HashSet<long>();
        PdfDict? newest = null;
        while (offset > 0 && offset < s.Length && seen.Add(offset))
        {
            var free = new List<int>();
            PdfDict trailer = ReadSection((int)offset, free);
            sections.Add((offset, trailer));
            newest ??= trailer;
            // A hybrid file's table points to a cross-reference stream with the compressed objects, and calls them free
            // for programs that cannot read them: what the table says is free counts only after that stream.
            if (trailer.Get("XRefStm") is PdfNumber stm && seen.Add(stm.LongValue)) ReadSection(stm.IntValue, free);
            foreach (int number in free) entries.TryAdd(number, new Entry(0, 0, 0));
            reader.CheckObjectCount();
            offset = trailer.Get("Prev") is PdfNumber prev ? prev.LongValue : 0;
        }
        return newest;
    }

    /// <summary>
    /// Reads one cross-reference section (table or stream) and returns its trailer dictionary. The numbers a table lists as
    /// free go to <paramref name="free"/>.
    /// </summary>
    private PdfDict ReadSection(int offset, List<int> free)
    {
        reader.CheckOverlap();
        var p = new PdfParser(_data) { MaxDepth = reader.Options.MaxNestingDepth, Position = offset };
        if (p.TryReadKeyword("xref"))
        {
            while (true)
            {
                int saved = p.Position;
                string startTok = p.ReadToken();
                if (startTok == "trailer") break;
                string countTok = p.ReadToken();
                if (!PdfParser.IsInteger(startTok) || !PdfParser.IsInteger(countTok))
                {
                    p.Position = saved;
                    throw new InvalidDataException("Malformed cross-reference table.");
                }
                int start = int.Parse(startTok), count = int.Parse(countTok);
                // Each entry takes 20 bytes; a count the rest of the file cannot hold is damage, not a reason to allocate.
                if ((long)count * 18 > _data.Length - p.Position || (long)start + count > int.MaxValue)
                    throw new InvalidDataException("A cross-reference subsection claims more entries than the file holds.");
                for (int i = 0; i < count; i++)
                {
                    string off = p.ReadToken(), gen = p.ReadToken(), kind = p.ReadToken();
                    if (kind is not ("n" or "f") || !PdfParser.IsInteger(gen)) throw new InvalidDataException("Malformed cross-reference entry.");
                    int num = start + i;
                    if (entries.ContainsKey(num)) continue; // a newer section already defined it
                    if (kind == "n" && long.TryParse(off, out long o) && o > 0)
                        entries[num] = new Entry(1, o, int.Parse(gen));
                    else
                        free.Add(num);
                    reader.CheckObjectCount();
                }
            }
            PdfValue trailer = p.ReadObject();
            reader.SpendParsing(p.Position - offset);
            return trailer as PdfDict ?? throw new InvalidDataException("Malformed trailer.");
        }

        // A cross-reference stream (PDF 1.5).
        p.Position = offset;
        p.ReadObjectHeader();
        if (p.ReadObject(allowStream: true) is not PdfStream xs || !xs.IsType("XRef"))
            throw new InvalidDataException("startxref does not point to a cross-reference section.");
        reader.SpendParsing(p.Position - offset);
        byte[] data = reader.Decode(xs);
        int[] w = (xs.Get("W") as PdfArray)?.Items.Select(i => (i as PdfNumber)?.IntValue ?? 0).ToArray() ?? [];
        if (w.Length < 3) throw new InvalidDataException("Cross-reference stream has no valid /W.");
        int size = (xs.Get("Size") as PdfNumber)?.IntValue ?? 0;
        List<int> index = (xs.Get("Index") as PdfArray)?.Items.Select(i => (i as PdfNumber)?.IntValue ?? 0).ToList() ?? [0, size];
        if (w.Take(3).Any(x => x < 0 || x > 8) || w[1] == 0) throw new InvalidDataException("Cross-reference stream has an invalid /W.");
        int entryLength = w[0] + w[1] + w[2], pos = 0;
        for (int k = 0; k + 1 < index.Count; k += 2)
        {
            for (int i = 0; i < index[k + 1] && pos + entryLength <= data.Length; i++, pos += entryLength)
            {
                long type = w[0] == 0 ? 1 : Field(data, pos, w[0]);
                long f2 = Field(data, pos + w[0], w[1]);
                long f3 = Field(data, pos + w[0] + w[1], w[2]);
                int num = index[k] + i;
                if (entries.ContainsKey(num)) continue;
                entries[num] = type switch
                {
                    1 => new Entry(1, f2, (int)f3),
                    2 => new Entry(2, f2, (int)f3),
                    _ => new Entry(0, 0, 0),
                };
                reader.CheckObjectCount();
            }
        }
        return xs;
    }

    private static long Field(byte[] data, int pos, int width)
    {
        long v = 0;
        for (int i = 0; i < width; i++) v = (v << 8) | data[pos + i];
        return v;
    }

    /// <summary>Recovery for damaged files: finds every "n g obj" and the last trailer or cross-reference stream.</summary>
    public PdfDict Rebuild()
    {
        ReadOnlySpan<byte> s = _data.Span;
        PdfDict? trailer = null;
        int pos = 0;
        while (true)
        {
            int rel = s[pos..].IndexOf("obj"u8);
            if (rel < 0) break;
            int at = pos + rel;
            pos = at + 3;
            if (pos < s.Length && !PdfParser.IsWhite(s[pos]) && !PdfParser.IsDelimiter(s[pos])) continue;
            // Walk back over "n g " before the keyword.
            int i = at - 1;
            while (i >= 0 && PdfParser.IsWhite(s[i])) i--;
            int genEnd = i + 1;
            while (i >= 0 && char.IsAsciiDigit((char)s[i])) i--;
            int genStart = i + 1;
            if (genStart == genEnd) continue;
            while (i >= 0 && PdfParser.IsWhite(s[i])) i--;
            int numEnd = i + 1;
            while (i >= 0 && char.IsAsciiDigit((char)s[i])) i--;
            int numStart = i + 1;
            if (numStart == numEnd || numEnd - numStart > 10) continue;
            if (!int.TryParse(s[numStart..numEnd], out int num) || !int.TryParse(s[genStart..genEnd], out int gen)) continue;
            entries[num] = new Entry(1, numStart, gen); // later definitions win, as in an update
            reader.CheckObjectCount();
        }

        // The trailer first: the last cross-reference stream that names a catalog, or the last "trailer" keyword. An
        // encrypted file's object streams can be read only once decryption is set up from it; cross-reference streams
        // and the trailer are never encrypted.
        List<(int Number, long Offset)> order = [.. entries.Select(e => (e.Key, e.Value.Offset)).OrderBy(e => e.Offset)];
        foreach (var (num, _) in order)
        {
            if (TryGet(num) is PdfStream xs && xs.IsType("XRef") && xs.Get("Root") is not null) trailer = xs;
        }
        int t = s.LastIndexOf("trailer"u8);
        if (t >= 0)
        {
            try
            {
                var p = new PdfParser(_data) { MaxDepth = reader.Options.MaxNestingDepth, Position = t + 7 };
                if (p.ReadObject() is PdfDict d && d.Get("Root") is not null) trailer = d;
            }
            catch (Exception e) when (PdfReader.IsDamage(e)) { }
        }
        if (trailer is not null && TryResolve(trailer.Get("Encrypt")) is PdfDict) reader.StartDecryption(trailer);

        // Objects inside object streams. What is written later in the file is newer, so a stream's version of an object
        // replaces one that stands before the stream.
        foreach (var (num, place) in order)
        {
            if (TryGet(num) is not PdfStream st || !st.IsType("ObjStm")) continue;
            try
            {
                List<int> inside = reader.NumbersIn(num);
                for (int k = 0; k < inside.Count; k++)
                {
                    int inner = inside[k];
                    if (inner == num || (entries.TryGetValue(inner, out Entry known) && known.Type == 1 && known.Offset > place)) continue;
                    entries[inner] = new Entry(2, num, k);
                    reader.Forget(inner);
                    reader.CheckObjectCount();
                }
            }
            catch (Exception e) when (PdfReader.IsDamage(e)) { }
        }
        if (trailer is null)
        {
            // Last resort: any catalog object.
            foreach (int num in entries.Keys)
            {
                if (TryGet(num) is PdfDict d && d.IsType("Catalog")) { trailer = new PdfDict([new("Root", new PdfRef(num, 0))]); break; }
            }
        }
        return trailer ?? throw new InvalidDataException("The PDF file is damaged beyond repair: no document catalog was found.");
    }

    /// <summary>An object of the file, or null when it is damaged: the scan goes on without it.</summary>
    private PdfValue? TryGet(int number)
    {
        try { return reader.GetObject(number); } catch (Exception e) when (PdfReader.IsDamage(e)) { return null; }
    }

    private PdfValue? TryResolve(PdfValue? value)
    {
        try { return reader.Resolve(value); } catch (Exception e) when (PdfReader.IsDamage(e)) { return null; }
    }
}
