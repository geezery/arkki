using System.Text;

namespace Arkki.Pdf.Fonts;

/// <summary>
/// Writes a CFF font program with the outlines of some glyphs only. Glyph numbers stay as they are, and the program is
/// always CID-keyed with the identity as its charset, so the CID a page asks for is the glyph's number by construction.
/// A glyph that is not kept is an empty charstring, and a subroutine no kept glyph calls is an empty one.
/// </summary>
internal static class CffSubset
{
    private const byte Return = 11, EndChar = 14;

    // The strings of the subset follow the 391 standard ones.
    private const int Adobe = 391, Identity = 392, Name = 393;

    /// <summary>
    /// The font program under <paramref name="name"/> with the given glyphs and glyph 0; null when the font cannot be
    /// subset with certainty, and must be embedded whole.
    /// </summary>
    public static byte[]? Build(CffTable font, IEnumerable<int> glyphs, string name)
    {
        var kept = new SortedSet<int>(glyphs) { 0 };
        if (kept.Max >= font.CharStrings.Count) return null; // the font's tables do not agree on how many glyphs it has
        if (CffSubroutines.Find(font, kept) is not { } called) return null;

        // Nothing after the highest kept glyph is needed.
        int count = kept.Max + 1;
        var charStrings = new List<ReadOnlyMemory<byte>>(count);
        for (int g = 0; g < count; g++) charStrings.Add(kept.Contains(g) ? font.CharStrings[g].ToArray() : new[] { EndChar });

        // The font dictionaries the kept glyphs use, numbered again. A glyph that is not kept takes the one before it.
        int[] fonts = [.. kept.Select(font.FontOf).Distinct().Order()];
        var select = new Bytes();
        select.Number(3, 1);
        var ranges = new List<(int First, int Font)>();
        foreach (int g in kept)
        {
            int f = Array.IndexOf(fonts, font.FontOf(g));
            if (ranges.Count == 0 || ranges[^1].Font != f) ranges.Add((g, f));
        }
        select.Number(ranges.Count, 2);
        foreach (var (first, f) in ranges) select.Number(first, 2).Number(f, 1);
        select.Number(count, 2);

        var charset = new Bytes();
        if (count == 1) charset.Number(0, 1);
        else charset.Number(2, 1).Number(1, 2).Number(count - 2, 2);

        byte[] latinName = Encoding.Latin1.GetBytes(name);
        byte[] names = Index([latinName]), strings = Index(["Adobe"u8.ToArray(), "Identity"u8.ToArray(), latinName]);
        byte[] globals = Subrs(font.GlobalSubrs, called.Global), glyphData = Index(charStrings);

        // Offsets are written in a fixed five bytes, so the top dictionary's length is known before the offsets are.
        int topLength = Index([Top(font, count, 0, 0, 0, 0)]).Length;
        int charsetAt = 4 + names.Length + topLength + strings.Length + globals.Length;
        int selectAt = charsetAt + charset.Length, charStringsAt = selectAt + select.Length, at = charStringsAt + glyphData.Length;

        var privates = new Bytes();
        var dicts = new List<ReadOnlyMemory<byte>>();
        foreach (int f in fonts)
        {
            CffTable.FontDict source = font.Fonts[f];
            var priv = new Bytes();
            foreach (var (op, operands) in source.Private.Entries)
                if (op != CffDict.Subrs) priv.Entry(op, operands.Span);
            // The subroutines come right after the dictionary, whose length counts the entry that says so.
            if (source.Subrs.Count > 0) priv.Offset(priv.Length + 6).Operator(CffDict.Subrs);
            var dict = new Bytes().Offset(Name).Operator(CffDict.FontName);
            if (source.Dict is { } d)
            {
                if (d.Has(CffDict.FontMatrix)) dict.Entry(CffDict.FontMatrix, d.Operands(CffDict.FontMatrix).Span);
            }
            // The name-keyed font's own matrix is in the top dictionary, and the two are multiplied.
            else if (font.Top.Has(CffDict.FontMatrix)) dict.Entry(CffDict.FontMatrix, [140, 139, 139, 140, 139, 139]);
            dict.Offset(priv.Length).Offset(at + privates.Length).Operator(CffDict.Private);
            dicts.Add(dict.ToArray());
            privates.Add(priv.ToArray());
            if (source.Subrs.Count > 0) privates.Add(Subrs(source.Subrs, called.Local[f]));
        }

        var program = new Bytes();
        program.Add([1, 0, 4, 4]).Add(names).Add(Index([Top(font, count, charsetAt, selectAt, charStringsAt, at + privates.Length)]))
            .Add(strings).Add(globals).Add(charset.ToArray()).Add(select.ToArray()).Add(glyphData).Add(privates.ToArray()).Add(Index(dicts));
        return program.ToArray();
    }

    private static byte[] Top(CffTable font, int count, int charset, int select, int charStrings, int fonts)
    {
        // The operator that says the font is CID-keyed must come first. Its numbers, 391, 392 and 0, are in their short
        // form, as fonts have them: veraPDF looks for the operator there and warns when it is further on.
        var top = new Bytes().Entry(CffDict.Ros, [248, Adobe - 256 - 108, 248, Identity - 256 - 108, 139]);
        foreach (int op in (int[])[CffDict.FontMatrix, CffDict.FontBBox])
            if (font.Top.Has(op)) top.Entry(op, font.Top.Operands(op).Span);
        return top.Offset(count).Operator(CffDict.CidCount).Offset(charset).Operator(CffDict.Charset).Offset(select).Operator(CffDict.FdSelect)
            .Offset(charStrings).Operator(CffDict.CharStrings).Offset(fonts).Operator(CffDict.FdArray).ToArray();
    }

    /// <summary>The subroutines with the ones that are not called emptied. Their numbers stay, so no call is rewritten.</summary>
    private static byte[] Subrs(CffIndex subrs, bool[] called)
    {
        var kept = new List<ReadOnlyMemory<byte>>(subrs.Count);
        for (int i = 0; i < subrs.Count; i++) kept.Add(called[i] ? subrs[i].ToArray() : new[] { Return });
        return Index(kept);
    }

    private static byte[] Index(IReadOnlyList<ReadOnlyMemory<byte>> entries)
    {
        var b = new Bytes().Number(entries.Count, 2);
        if (entries.Count == 0) return b.ToArray();
        int end = 1 + entries.Sum(e => e.Length), size = end < 0x100 ? 1 : end < 0x10000 ? 2 : end < 0x1000000 ? 3 : 4, offset = 1;
        b.Number(size, 1).Number(offset, size);
        foreach (var e in entries) b.Number(offset += e.Length, size);
        foreach (var e in entries) b.Add(e.Span);
        return b.ToArray();
    }

    /// <summary>The bytes of a CFF structure as it is put together.</summary>
    private sealed class Bytes
    {
        private readonly MemoryStream _data = new();

        public int Length => (int)_data.Length;
        public byte[] ToArray() => _data.ToArray();

        public Bytes Add(ReadOnlySpan<byte> bytes) { _data.Write(bytes); return this; }

        public Bytes Number(int value, int size)
        {
            for (int shift = (size - 1) * 8; shift >= 0; shift -= 8) _data.WriteByte((byte)(value >> shift));
            return this;
        }

        /// <summary>A whole number as a dictionary's operand, always five bytes long.</summary>
        public Bytes Offset(int value) => Number(29, 1).Number(value, 4);

        public Bytes Operator(int op) => op >= 0x0C00 ? Number(op, 2) : Number(op, 1);

        public Bytes Entry(int op, ReadOnlySpan<byte> operands) => Add(operands).Operator(op);
    }
}
