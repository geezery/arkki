namespace Arkki.Pdf.Fonts;

/// <summary>
/// The names a CFF font gives its glyphs, and its own encoding: which glyph each of 256 codes shows. A CID-keyed font
/// has neither, since its glyphs are numbered.
/// </summary>
internal sealed class CffNames
{
    private const int EncodingOperator = 16;

    /// <summary>The names by glyph number.</summary>
    public string[] Glyphs { get; }

    /// <summary>The glyph names by code; null where the encoding shows nothing. The array is null for the standard encoding.</summary>
    public string?[]? Encoding { get; }

    /// <summary>Reads the names; null when the font has none, or they cannot be read.</summary>
    public static CffNames? TryRead(ReadOnlyMemory<byte> table)
    {
        if (CffTable.TryRead(table) is not { IsCidKeyed: false } font) return null;
        try { return new(table, font); }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException) { return null; }
    }

    private CffNames(ReadOnlyMemory<byte> table, CffTable font)
    {
        ReadOnlySpan<byte> t = table.Span;
        CffIndex index = CffIndex.Read(table, CffIndex.Read(table, CffIndex.Read(table, t[2]).End).End);
        var strings = new string[index.Count]; // made once: any number of glyphs can have the same name
        for (int i = 0; i < strings.Length; i++) strings[i] = System.Text.Encoding.Latin1.GetString(index[i]);
        int count = font.CharStrings.Count;
        int[] sids = Charset(t, font.Top.Integers(CffDict.Charset) is [int at] ? at : 0, count);
        Glyphs = [.. sids.Select(sid => Name(strings, sid))];
        Encoding = font.Top.Integers(EncodingOperator) is [int offset] && offset > 0 ? ReadEncoding(t, offset, strings) : null;
    }

    private static string Name(string[] strings, int sid) =>
        sid < StandardGlyphNames.Cff.Length ? StandardGlyphNames.Cff[sid]
        : sid - StandardGlyphNames.Cff.Length < strings.Length ? strings[sid - StandardGlyphNames.Cff.Length]
        : throw CffTable.Damaged();

    private static int[] Charset(ReadOnlySpan<byte> t, int at, int glyphs)
    {
        var sids = new int[glyphs];
        if (at == 0) // ISOAdobe: the first 229 strings, in order
        {
            if (glyphs > 229) throw CffTable.Damaged();
            for (int g = 1; g < glyphs; g++) sids[g] = g;
            return sids;
        }
        if (at <= 2) throw CffTable.Damaged(); // the two expert sets, which no text is set in
        int format = t[at++];
        if (format > 2) throw CffTable.Damaged();
        for (int g = 1; g < glyphs;)
        {
            int first = CffTable.Number(t, at, 2), more = 0;
            at += 2;
            if (format > 0) { more = CffTable.Number(t, at, format); at += format; }
            for (int k = 0; k <= more && g < glyphs; k++) sids[g++] = first + k;
        }
        return sids;
    }

    private string?[] ReadEncoding(ReadOnlySpan<byte> t, int at, string[] strings)
    {
        if (at == 1) throw CffTable.Damaged(); // the expert encoding
        var names = new string?[256];
        int format = t[at], count = t[at + 1], glyph = 1;
        at += 2;
        for (int i = 0; i < count; i++)
        {
            int code = t[at++], more = (format & 0x7F) switch { 0 => 0, 1 => t[at++], _ => throw CffTable.Damaged() };
            for (int k = 0; k <= more; k++, glyph++)
                if (code + k < 256 && glyph < Glyphs.Length) names[code + k] = Glyphs[glyph];
        }
        if ((format & 0x80) != 0) // glyphs that more than one code shows
            for (int i = t[at++]; i > 0; i--, at += 3) names[t[at]] = Name(strings, CffTable.Number(t, at + 1, 2));
        return names;
    }
}
