using System.Buffers.Binary;
using System.Text;

namespace Arkki.Tests;

/// <summary>
/// Makes test fonts out of a real one by swapping tables: a font with a hand-written GPOS, GSUB or kern table, or
/// one whose character map covers only a few characters. The glyphs stay the real font's.
/// </summary>
internal sealed class FontBuilder
{
    private readonly SortedDictionary<string, byte[]> _tables = new(StringComparer.Ordinal);

    public FontBuilder(byte[] font)
    {
        int count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (int i = 0; i < count; i++)
        {
            int rec = 12 + i * 16;
            int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(rec + 8)), length = (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(rec + 12));
            _tables[Encoding.ASCII.GetString(font, rec, 4)] = font.AsSpan(offset, length).ToArray();
        }
    }

    public byte[] Table(string tag) => _tables[tag];
    public FontBuilder With(string tag, byte[] data) { _tables[tag] = data; return this; }
    public FontBuilder Without(params string[] tags) { foreach (string tag in tags) _tables.Remove(tag); return this; }

    /// <summary>Replaces the character map with one that has only <paramref name="characters"/>, each with the glyph <paramref name="glyph"/> gives.</summary>
    public FontBuilder WithOnly(string characters, Func<int, int> glyph)
    {
        char[] chars = [.. characters.Distinct().Order()];
        int segments = chars.Length + 1;
        var b = new Bytes().U16(0).U16(1).U16(3).U16(1).U32(12);
        b.U16(4).U16(16 + segments * 8).U16(0).U16(segments * 2).U16(0).U16(0).U16(0);
        foreach (char c in chars) b.U16(c);
        b.U16(0xFFFF).U16(0);
        foreach (char c in chars) b.U16(c);
        b.U16(0xFFFF);
        foreach (char c in chars) b.U16((glyph(c) - c) & 0xFFFF);
        b.U16(1);
        for (int i = 0; i < segments; i++) b.U16(0);
        return With("cmap", b.ToArray());
    }

    /// <summary>The font file. Table checksums are left zero: Arkki does not read them, and it writes its own in a subset.</summary>
    public byte[] Build()
    {
        var b = new Bytes().U32(0x00010000).U16(_tables.Count).U16(0).U16(0).U16(0);
        int offset = 12 + _tables.Count * 16;
        foreach (var (tag, data) in _tables)
        {
            b.Ascii(tag).U32(0).U32((uint)offset).U32((uint)data.Length);
            offset += (data.Length + 3) & ~3;
        }
        foreach (byte[] data in _tables.Values) b.Raw(data).Pad4();
        return b.ToArray();
    }

    /// <summary>A GPOS or GSUB table for Latin text with one feature and its lookups; each lookup is a type and its subtables.</summary>
    public static byte[] LayoutTable(string feature, params (int Type, byte[][] Subtables)[] lookups)
    {
        // Script list: latn with a default language system that uses feature 0.
        var scripts = new Bytes().U16(1).Ascii("latn").U16(8).U16(4).U16(0).U16(0).U16(0xFFFF).U16(1).U16(0);
        var features = new Bytes().U16(1).Ascii(feature).U16(8).U16(0).U16(lookups.Length);
        for (int i = 0; i < lookups.Length; i++) features.U16(i);

        var lookupTables = new List<byte[]>();
        foreach (var (type, subtables) in lookups)
        {
            var l = new Bytes().U16(type).U16(0).U16(subtables.Length);
            int at = 6 + subtables.Length * 2;
            foreach (byte[] s in subtables) { l.U16(at); at += s.Length; }
            foreach (byte[] s in subtables) l.Raw(s);
            lookupTables.Add(l.ToArray());
        }
        var list = new Bytes().U16(lookupTables.Count);
        int lookupAt = 2 + lookupTables.Count * 2;
        foreach (byte[] l in lookupTables) { list.U16(lookupAt); lookupAt += l.Length; }
        foreach (byte[] l in lookupTables) list.Raw(l);

        byte[] s1 = scripts.ToArray(), f1 = features.ToArray();
        return new Bytes().U16(1).U16(0).U16(10).U16(10 + s1.Length).U16(10 + s1.Length + f1.Length).Raw(s1).Raw(f1).Raw(list.ToArray()).ToArray();
    }

    /// <summary>An extension subtable (GPOS type 9, GSUB type 7) in front of the subtable it points at.</summary>
    public static byte[] Extension(int type, byte[] subtable) => new Bytes().U16(1).U16(type).U32(8).Raw(subtable).ToArray();

    /// <summary>Pair adjustment format 1: each pair of glyphs with the change to the first one's advance.</summary>
    public static byte[] GlyphPairs(params (int Left, int Right, int Value)[] pairs)
    {
        int[] lefts = [.. pairs.Select(p => p.Left).Distinct().Order()];
        var sets = lefts.Select(l => pairs.Where(p => p.Left == l).OrderBy(p => p.Right).ToArray()).ToArray();
        // Value format 5 for the first glyph (XPlacement and XAdvance), so the advance is not the record's first field.
        var b = new Bytes().U16(1).U16(0).U16(5).U16(0).U16(lefts.Length);
        int at = 10 + lefts.Length * 2;
        foreach (var set in sets) { b.U16(at); at += 2 + set.Length * 6; }
        foreach (var set in sets)
        {
            b.U16(set.Length);
            foreach (var p in set) b.U16(p.Right).U16(77).U16(p.Value);
        }
        b.PatchU16(2, b.Length);
        return b.U16(1).U16(lefts.Length).U16s(lefts).ToArray();
    }

    /// <summary>
    /// Pair adjustment format 2: the first glyphs in class 1 against the second glyphs in class 1 get
    /// <paramref name="value"/>; a covered first glyph outside the class gets nothing.
    /// </summary>
    public static byte[] ClassPairs(int[] covered, int[] firstClass, int[] secondClass, int value)
    {
        var b = new Bytes().U16(2).U16(0).U16(4).U16(0).U16(0).U16(0).U16(2).U16(2);
        b.U16(0).U16(0).U16(0).U16(value); // [class1][class2]: only [1][1] is set
        b.PatchU16(2, b.Length);
        b.U16(2).U16(1).U16(covered.Min()).U16(covered.Max()).U16(0);   // coverage as one range
        b.PatchU16(8, b.Length);
        b.U16(1).U16(firstClass.Min()).U16(firstClass.Max() - firstClass.Min() + 1);
        for (int g = firstClass.Min(); g <= firstClass.Max(); g++) b.U16(firstClass.Contains(g) ? 1 : 0);
        b.PatchU16(10, b.Length);
        b.U16(2).U16(secondClass.Length);
        foreach (int g in secondClass.Order()) b.U16(g).U16(g).U16(1);
        return b.ToArray();
    }

    /// <summary>Ligature substitution: each run of glyphs becomes one. Ligatures with the same first glyph keep the order given.</summary>
    public static byte[] Ligatures(params (int[] Glyphs, int Ligature)[] ligatures)
    {
        int[] firsts = [.. ligatures.Select(l => l.Glyphs[0]).Distinct().Order()];
        var b = new Bytes().U16(1).U16(0).U16(firsts.Length);
        var sets = new List<byte[]>();
        foreach (int first in firsts)
        {
            var own = ligatures.Where(l => l.Glyphs[0] == first).ToArray();
            var set = new Bytes().U16(own.Length);
            int at = 2 + own.Length * 2;
            foreach (var l in own) { set.U16(at); at += 4 + (l.Glyphs.Length - 1) * 2; }
            foreach (var l in own) set.U16(l.Ligature).U16(l.Glyphs.Length).U16s(l.Glyphs[1..]);
            sets.Add(set.ToArray());
        }
        int setAt = 6 + firsts.Length * 2;
        foreach (byte[] set in sets) { b.U16(setAt); setAt += set.Length; }
        foreach (byte[] set in sets) b.Raw(set);
        b.PatchU16(2, b.Length);
        return b.U16(1).U16(firsts.Length).U16s(firsts).ToArray();
    }

    /// <summary>A kern table with one format 0 subtable.</summary>
    public static byte[] KernTable(params (int Left, int Right, int Value)[] pairs)
    {
        var b = new Bytes().U16(0).U16(1).U16(0).U16(14 + pairs.Length * 6).U16(1).U16(pairs.Length).U16(0).U16(0).U16(0);
        foreach (var p in pairs.OrderBy(p => p.Left).ThenBy(p => p.Right)) b.U16(p.Left).U16(p.Right).U16(p.Value);
        return b.ToArray();
    }

    /// <summary>A big-endian byte writer.</summary>
    internal sealed class Bytes
    {
        private readonly List<byte> _b = [];
        public int Length => _b.Count;
        public Bytes U16(int v) { _b.Add((byte)(v >> 8)); _b.Add((byte)v); return this; }
        public Bytes U32(uint v) { U16((int)(v >> 16)); return U16((int)(v & 0xFFFF)); }
        public Bytes U16s(IEnumerable<int> values) { foreach (int v in values) U16(v); return this; }
        public Bytes Ascii(string s) { _b.AddRange(Encoding.ASCII.GetBytes(s)); return this; }
        public Bytes Raw(byte[] data) { _b.AddRange(data); return this; }
        public Bytes Pad4() { while (_b.Count % 4 != 0) _b.Add(0); return this; }
        public Bytes PatchU16(int at, int v) { _b[at] = (byte)(v >> 8); _b[at + 1] = (byte)v; return this; }
        public byte[] ToArray() => [.. _b];
    }
}
