using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>
/// Finds the updates appended to a file and checks that each is plain: whole objects, then a cross-reference that lists
/// exactly them, then the end-of-file mark, and nothing in between. Only then does every reader, and every person looking
/// at the bytes, find the same changes in it.
/// </summary>
internal static class RevisionChain
{
    private const int MaxUpdates = 500;
    private const long MaxWork = 5_000_000;

    /// <summary>One update: where it begins and ends, and where its cross-reference is. <see cref="End"/> is just after its %%EOF.</summary>
    internal readonly record struct Update(int Start, int CrossReference, int End);

    /// <summary>
    /// The updates after the first <paramref name="from"/> bytes, oldest first. <paramref name="reader"/> has the whole file open.
    /// </summary>
    public static List<Update> After(PdfReader reader, byte[] pdf, int from)
    {
        if (reader.WasRebuilt) throw new CannotJudgeException("the file's cross-reference is damaged");
        var later = new List<int>();
        long previous = -1;
        foreach (var (offset, trailer) in reader.Sections)
        {
            if (offset < from) { previous = offset; break; }
            if (later.Count > 0 && offset >= later[^1]) throw new CannotJudgeException("the updates are not in the order they were added in");
            if (trailer.Get("XRefStm") is not null) throw new CannotJudgeException("an update has two cross-references");
            later.Add((int)offset);
            if (later.Count > MaxUpdates || (long)later.Count * reader.ObjectCount > MaxWork) throw new CannotJudgeException("there are too many updates");
        }
        later.Reverse();
        var updates = new List<Update>();
        int start = from;
        foreach (int section in later)
        {
            int end = EndOf(pdf, section);
            updates.Add(new Update(start, section, end));
            start = end;
        }
        if (SkipWhite(pdf, start) != pdf.Length) throw new CannotJudgeException("there is data after the last end-of-file mark");
        if (updates.Count > 0 && previous < 0) throw new CannotJudgeException("the updates do not go back to the signed version");
        if (updates.Count > 0 && PdfReader.OpenRevision(pdf.AsMemory(0, from), reader.Options) is var signed
            && (signed.WasRebuilt || signed.Sections.Count == 0 || signed.Sections[0].Offset != previous))
            throw new CannotJudgeException("the updates pass over the signed version");
        return updates;
    }

    /// <summary>The position after the %%EOF that ends a cross-reference section.</summary>
    private static int EndOf(byte[] pdf, int section)
    {
        var p = new PdfParser(pdf) { Position = section };
        var listed = new List<(long First, long Count)>();
        if (p.TryReadKeyword("xref"))
        {
            while (true)
            {
                string token = p.ReadToken();
                if (token == "trailer") break;
                if (!long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out long first) || !int.TryParse(p.ReadToken(), NumberStyles.None, CultureInfo.InvariantCulture, out int count))
                    throw new CannotJudgeException("a cross-reference is not written as it should be");
                listed.Add((first, count));
                for (int i = 0; i < count; i++) // offset, generation, and n or f
                    if (p.ReadToken().Length == 0 || p.ReadToken().Length == 0 || p.ReadToken().Length == 0) throw new CannotJudgeException("a cross-reference has no trailer");
            }
            p.ReadObject();
        }
        else
        {
            p.Position = section;
            p.ReadObjectHeader();
            if (p.ReadObject(allowStream: true) is PdfDict stream && stream.Get("Index") is PdfArray index)
                for (int i = 0; i + 1 < index.Items.Count; i += 2)
                    listed.Add(((index.Items[i] as PdfNumber)?.LongValue ?? 0, (index.Items[i + 1] as PdfNumber)?.LongValue ?? 0));
            p.ExpectKeyword("endobj");
        }
        listed.Sort();
        for (int i = 1; i < listed.Count; i++)
            if (listed[i].First - listed[i - 1].First < listed[i - 1].Count) // some programs take the first, others the last
                throw new CannotJudgeException("an update lists an object twice");
        if (p.IsIrregular) throw new CannotJudgeException("a cross-reference is not written as it should be");
        int at = SkipWhite(pdf, p.Position);
        if (!pdf.AsSpan(at).StartsWith("startxref"u8)) throw new CannotJudgeException("a cross-reference does not end as it should");
        p.Position = at + 9;
        if (!long.TryParse(p.ReadToken(), NumberStyles.None, CultureInfo.InvariantCulture, out long said) || said != section)
            throw new CannotJudgeException("an update points to another cross-reference than its own");
        at = SkipWhite(pdf, p.Position);
        if (!pdf.AsSpan(at).StartsWith("%%EOF"u8)) throw new CannotJudgeException("an update has no end-of-file mark");
        return at + 5;
    }

    /// <summary>
    /// Checks that the bytes of an update are its objects and nothing else, and that every object it lists is in it.
    /// <paramref name="before"/> and <paramref name="after"/> are the versions around it.
    /// </summary>
    public static void CheckPlain(PdfReader before, PdfReader after, byte[] pdf, Update update)
    {
        if (before.WasRebuilt || after.WasRebuilt) throw new CannotJudgeException("a cross-reference is damaged");
        var own = new List<(int Number, int Offset, int Generation)>();
        foreach (var (number, entry) in after.Entries)
        {
            var was = before.EntryOf(number);
            // Object 0 heads the list of free numbers and is never an object: one that is used is a trap for readers
            // that resolve "0 0 R" anyway.
            if (number == 0 && entry.Type != 0) throw new CannotJudgeException("the update gives object number 0 a value");
            // A new generation of a number in use deletes the old object for readers that follow generations, and
            // keeps it for those that do not; which one a viewer shows cannot be told.
            if (entry != was && entry.Type == 1 && was.Type != 0 && entry.Index != (was.Type == 1 ? was.Index : 0))
                throw new CannotJudgeException($"object {number} is given a new generation number");
            if (entry.Type == 1 && entry.Offset >= update.Start)
            {
                if (entry.Offset > update.CrossReference) throw new CannotJudgeException($"object {number} is not where it should be");
                own.Add((number, (int)entry.Offset, entry.Index));
            }
            else if (entry.Type == 1 && entry != was)
                throw new CannotJudgeException($"object {number} is taken back to an older version");
            else if (entry.Type == 2 && entry != was && after.EntryOf((int)entry.Offset) is not { Type: 1 } container)
                throw new CannotJudgeException($"object {number} is in an object stream that is not there");
            else if (entry.Type == 2 && entry != was && after.EntryOf((int)entry.Offset).Offset < update.Start)
                throw new CannotJudgeException($"object {number} is taken back to an older version");
        }
        own.Sort((a, b) => a.Offset.CompareTo(b.Offset));
        int at = update.Start;
        var p = new PdfParser(pdf) { ResolveLength = r => after.Resolve(r) };
        foreach (var (number, offset, generation) in own)
        {
            at = SkipWhite(pdf, at);
            if (offset != at) throw new CannotJudgeException($"there is data outside the objects before byte {offset}");
            if (offset == update.CrossReference) break; // the cross-reference stream lists itself, and has been read
            p.Position = offset;
            var header = p.ReadObjectHeader();
            if (header.Number != number) throw new CannotJudgeException($"object {number} is not where it should be");
            if (header.Generation != generation) throw new CannotJudgeException($"object {number}'s generation differs from the cross-reference's");
            PdfValue value = p.ReadObject(allowStream: true);
            p.ExpectKeyword("endobj");
            at = p.Position;
            if (value is PdfStream s && s.IsType("ObjStm"))
            {
                List<int> inside = after.NumbersIn(number);
                for (int i = 0; i < inside.Count; i++)
                    if (after.EntryOf(inside[i]) != new PdfReader.ObjectEntry(2, number, i)) throw new CannotJudgeException($"object stream {number} holds objects the cross-reference does not list");
                if (after.IsIrregular(number)) throw new CannotJudgeException($"object stream {number} is not written as it should be");
            }
        }
        if (p.IsIrregular) throw new CannotJudgeException("an object is written so that programs may read it differently");
        if (SkipWhite(pdf, at) != update.CrossReference) throw new CannotJudgeException("there is data outside the objects of an update");
        foreach (var (number, entry) in after.Entries)
        {
            if (entry.Type != 2 || after.EntryOf((int)entry.Offset) is not { Type: 1 } container || container.Offset < update.Start) continue;
            List<int> inside = after.NumbersIn((int)entry.Offset);
            if (entry.Index < 0 || entry.Index >= inside.Count || inside[entry.Index] != number) throw new CannotJudgeException($"object {number} is not in its object stream");
        }
    }

    public static int SkipWhite(byte[] pdf, int at)
    {
        while (at < pdf.Length && PdfParser.IsWhite(pdf[at])) at++;
        return at;
    }
}
