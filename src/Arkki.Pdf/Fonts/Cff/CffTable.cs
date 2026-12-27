namespace Arkki.Pdf.Fonts;

/// <summary>
/// The outlines of an OpenType font with CFF outlines, read as far as a subset needs: the charstrings, the subroutines,
/// and the font dictionaries that say which of them a glyph uses. It is read when the font is first saved, not when it
/// is loaded, and a table that cannot be read is no error: the font is then embedded whole.
/// </summary>
internal sealed class CffTable
{
    /// <summary>One font dictionary with its private part. A font that is not CID-keyed has one, made of its top dictionary.</summary>
    internal sealed record FontDict(CffDict? Dict, CffDict Private, CffIndex Subrs);

    private readonly byte[] _fdSelect;

    /// <summary>True for a font whose glyphs are named by numbers (CIDs) and not by names.</summary>
    public bool IsCidKeyed { get; }

    /// <summary>True when a CID is the glyph's number, which is what the text Arkki writes takes for granted.</summary>
    public bool HasIdentityCharset { get; }

    /// <summary>The glyph of each CID, in a font whose CIDs are not its glyph numbers; null in every other.</summary>
    public IReadOnlyDictionary<int, int>? GlyphsOfCids { get; }

    public CffDict Top { get; }
    public CffIndex CharStrings { get; }
    public CffIndex GlobalSubrs { get; }
    public IReadOnlyList<FontDict> Fonts { get; }

    /// <summary>Index in <see cref="Fonts"/> of the glyph's font dictionary.</summary>
    public int FontOf(int glyph) => _fdSelect.Length == 0 ? 0 : _fdSelect[glyph];

    /// <summary>Reads the table; null when it is damaged or is not the kind of CFF a PDF embeds.</summary>
    public static CffTable? TryRead(ReadOnlyMemory<byte> table)
    {
        try { return new(table); }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException) { return null; }
    }

    private CffTable(ReadOnlyMemory<byte> table)
    {
        ReadOnlySpan<byte> t = table.Span;
        if (t[0] != 1) throw Damaged(); // CFF2, or no CFF at all
        CffIndex names = CffIndex.Read(table, t[2]);
        CffIndex tops = CffIndex.Read(table, names.End);
        if (tops.Count != 1) throw Damaged();
        GlobalSubrs = CffIndex.Read(table, CffIndex.Read(table, tops.End).End);
        Top = new CffDict(tops[0].ToArray());
        if (Top.Integers(CffDict.CharstringType) is { } type && type is not [2]) throw Damaged();
        CharStrings = CffIndex.Read(table, Offset(Top, CffDict.CharStrings));
        if (CharStrings.Count == 0) throw Damaged();

        IsCidKeyed = Top.Has(CffDict.Ros);
        if (IsCidKeyed)
        {
            CffIndex dicts = CffIndex.Read(table, Offset(Top, CffDict.FdArray));
            if (dicts.Count is 0 or > 256) throw Damaged();
            var fonts = new FontDict[dicts.Count];
            for (int i = 0; i < fonts.Length; i++) fonts[i] = ReadFont(table, new CffDict(dicts[i].ToArray()), keep: true);
            Fonts = fonts;
            _fdSelect = ReadFdSelect(t, Offset(Top, CffDict.FdSelect), CharStrings.Count);
            if (_fdSelect.Any(f => f >= fonts.Length)) throw Damaged();
            HasIdentityCharset = IsIdentity(t, Top.Integers(CffDict.Charset) is [int at] ? at : 0, CharStrings.Count);
            if (!HasIdentityCharset) GlyphsOfCids = ReadCids(t, Top.Integers(CffDict.Charset) is [int from] ? from : 0, CharStrings.Count);
        }
        else
        {
            Fonts = [ReadFont(table, Top, keep: false)];
            _fdSelect = [];
            // A glyph of a name-keyed font is asked for by its number, whatever its name.
            HasIdentityCharset = true;
        }
    }

    private static FontDict ReadFont(ReadOnlyMemory<byte> table, CffDict dict, bool keep)
    {
        if (dict.Integers(CffDict.Private) is not [int size, int at]) throw Damaged();
        var priv = new CffDict(table.Slice(at, size));
        CffIndex subrs = priv.Integers(CffDict.Subrs) switch
        {
            null => CffIndex.Empty,
            [int offset] when offset > 0 => CffIndex.Read(table, checked(at + offset)),
            _ => throw Damaged(),
        };
        return new(keep ? dict : null, priv, subrs);
    }

    private static int Offset(CffDict dict, int op) => dict.Integers(op) is [int at] && at > 0 ? at : throw Damaged();

    private static byte[] ReadFdSelect(ReadOnlySpan<byte> t, int at, int glyphs)
    {
        if (t[at] == 0) return t.Slice(at + 1, glyphs).ToArray();
        if (t[at] != 3) throw Damaged();
        var select = new byte[glyphs];
        int ranges = Number(t, at + 1, 2), first = Number(t, at + 3, 2);
        if (first != 0) throw Damaged();
        for (int i = 0; i < ranges; i++)
        {
            int next = Number(t, at + 6 + i * 3, 2);
            if (next <= first || next > glyphs) throw Damaged();
            select.AsSpan(first, next - first).Fill(t[at + 5 + i * 3]);
            first = next;
        }
        return first == glyphs ? select : throw Damaged();
    }

    private static bool IsIdentity(ReadOnlySpan<byte> t, int at, int glyphs)
    {
        if (at <= 2) return true; // the predefined charsets are for names; a CID-keyed font with one numbers its glyphs in order
        int format = t[at++];
        if (format > 2) throw Damaged();
        for (int glyph = 1; glyph < glyphs;)
        {
            if (Number(t, at, 2) != glyph) return false;
            at += 2;
            glyph++;
            if (format == 0) continue;
            glyph += Number(t, at, format);
            at += format;
        }
        return true;
    }

    /// <summary>A big-endian unsigned number of 1 to 4 bytes.</summary>
    private static Dictionary<int, int> ReadCids(ReadOnlySpan<byte> t, int at, int glyphs)
    {
        var cids = new Dictionary<int, int>();
        int format = t[at++];
        for (int glyph = 1; glyph < glyphs;)
        {
            int first = Number(t, at, 2), more = 0;
            at += 2;
            if (format > 0) { more = Number(t, at, format); at += format; }
            for (int k = 0; k <= more && glyph < glyphs; k++) cids.TryAdd(first + k, glyph++);
        }
        return cids;
    }

    public static int Number(ReadOnlySpan<byte> data, int at, int size)
    {
        long value = 0;
        foreach (byte b in data.Slice(at, size)) value = value << 8 | b;
        return checked((int)value);
    }

    public static InvalidDataException Damaged() => new("The font's 'CFF ' table is damaged.");
}
