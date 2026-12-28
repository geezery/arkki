using System.Text;
using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Reading;

/// <summary>
/// An embedded TrueType or OpenType font, read for what it says of its characters: the character maps and the glyph
/// names. <see cref="TrueTypeFont"/> wants a whole font; one in a PDF is often a subset without the tables a viewer
/// can do without, so here every table may be missing and a damaged one counts as missing.
/// </summary>
internal sealed class EmbeddedTrueType
{
    private readonly byte[] _data;
    private readonly Func<int, bool> _keep;
    private readonly Dictionary<string, (int Offset, int Length)> _tables = [];
    private readonly Dictionary<int, int> _symbolCodes = [], _macCodes = [];
    private readonly Dictionary<int, int> _characters = []; // by glyph
    private readonly string?[] _names = [];

    /// <summary>Reads the font; null when it is not one. <paramref name="keep"/> counts characters: a few bytes can name a million.</summary>
    public static EmbeddedTrueType? TryRead(byte[] data, Func<int, bool> keep)
    {
        if (data.Length < 12) return null;
        uint version = new TableReader(data, 0, data.Length, "").U32(0);
        return version is 0x00010000 or 0x74727565 or 0x4F54544F ? new(data, keep) : null;
    }

    private EmbeddedTrueType(byte[] data, Func<int, bool> keep)
    {
        (_data, _keep) = (data, keep);
        var directory = new TableReader(data, 0, data.Length, "directory");
        int count = directory.U16(4);
        for (int i = 0; i < count && 28 + i * 16 <= data.Length; i++)
        {
            uint offset = directory.U32(20 + i * 16), length = directory.U32(24 + i * 16);
            if (offset < data.Length) _tables[Encoding.Latin1.GetString(data, 12 + i * 16, 4)] = ((int)offset, (int)Math.Min(length, data.Length - offset));
        }
        Try(ReadCharacterMaps);
        string?[]? names = null;
        Try(() => names = ReadNames());
        if (names is not null) _names = names;
    }

    private static void Try(Action read)
    {
        try { read(); }
        catch (InvalidDataException) { } // what was read before the damage stays
    }

    /// <summary>The glyph a one-byte code shows in a font that has no encoding outside; 0 when the font does not say.</summary>
    public int GlyphOfCode(int code) => _symbolCodes.TryGetValue(code, out int g) || _macCodes.TryGetValue(code, out g) ? g : 0;

    /// <summary>The glyph of a code in the Macintosh character map; 0 when there is none.</summary>
    public int GlyphOfMacCode(int code) => _macCodes.GetValueOrDefault(code);

    /// <summary>The glyph of a character in the Unicode character map; 0 when there is none.</summary>
    public int GlyphOfCharacter(int character)
    {
        if (_byCharacter is null)
        {
            // Finished before others see it: two pages can be drawn at the same time.
            var map = new Dictionary<int, int>();
            Try(() => ReadCharacterMaps((platform, encoding) => (platform, encoding) is (0, _) or (3, 1) or (3, 10) ? (c, g) => map.TryAdd(c, g) : null));
            _byCharacter = map;
        }
        return _byCharacter.GetValueOrDefault(character);
    }

    private Dictionary<int, int>? _byCharacter; // made when a page is drawn, which is when it is needed

    /// <summary>The glyph with a name; 0 when there is none.</summary>
    public int GlyphNamed(string name) => Math.Max(0, Array.IndexOf(_names, name));

    /// <summary>The bytes of a table; empty when the font does not have it.</summary>
    public ReadOnlyMemory<byte> Bytes(string tag) => _tables.TryGetValue(tag, out var t) ? _data.AsMemory(t.Offset, t.Length) : default;

    /// <summary>What a glyph stands for, by the Unicode character map and then by its name; null when neither tells.</summary>
    public string? TextOfGlyph(int glyph)
    {
        if (_characters.TryGetValue(glyph, out int c)) return char.ConvertFromUtf32(c);
        return (uint)glyph < (uint)_names.Length && _names[glyph] is { } name ? GlyphNames.ToText(name) : null;
    }

    public TableReader? Table(string tag) => _tables.TryGetValue(tag, out var t) ? new(_data, t.Offset, t.Length, tag) : null;

    private void ReadCharacterMaps() => ReadCharacterMaps((platform, encoding) => (platform, encoding) switch
    {
        // Microsoft's symbol map puts the codes in a private area, usually from U+F000.
        (3, 0) => (c, g) => _symbolCodes.TryAdd(c & 0xFF, g),
        (0, _) or (3, 1) or (3, 10) => TakeCharacter,
        (1, 0) => (c, g) => { if (c < 256) _macCodes.TryAdd(c, g); },
        _ => null,
    });

    private void ReadCharacterMaps(Func<int, int, Action<int, int>?> takers)
    {
        if (Table("cmap") is not { } t) return;
        int count = t.U16(2);
        for (int i = 0; i < count; i++)
        {
            int platform = t.U16(4 + i * 8), encoding = t.U16(6 + i * 8);
            uint at = t.U32(8 + i * 8);
            if (at >= t.Length) continue;
            if (takers(platform, encoding) is { } take) ReadMap(t, (int)at, take);
        }
    }

    /// <summary>Several characters can share a glyph, such as a space and a no-break space: the lowest speaks for it, a private one last.</summary>
    private void TakeCharacter(int character, int glyph)
    {
        if (character is 0 or > 0x10FFFF or >= 0xD800 and <= 0xDFFF) return;
        if (!_characters.TryGetValue(glyph, out int known) || Rank(character) < Rank(known)) _characters[glyph] = character;
        static int Rank(int c) => c is >= 0xE000 and <= 0xF8FF ? c + 0x200000 : c < 32 ? c + 0x400000 : c;
    }

    private void ReadMap(TableReader t, int at, Action<int, int> take)
    {
        void Map(int c, int glyph) { if (glyph != 0) take(c, glyph); }
        switch (t.U16(at))
        {
            case 0:
                for (int c = 0; c < 256; c++) Map(c, t.U16(at + 6 + (c & ~1)) >> ((c & 1) == 0 ? 8 : 0) & 0xFF);
                break;
            case 4:
                int size = t.U16(at + 6), ends = at + 14, starts = ends + size + 2, deltas = starts + size, ranges = deltas + size;
                for (int i = 0; i + 1 < size; i += 2)
                {
                    t.Charge(); // every map of the font can be this one again, and a part that maps nothing costs a turn too
                    int start = t.U16(starts + i), end = t.U16(ends + i), delta = t.U16(deltas + i), range = t.U16(ranges + i);
                    if (end < start) continue;
                    if (!_keep(end - start + 1)) return;
                    for (int c = start; c <= end && c != 0xFFFF; c++)
                    {
                        int glyph = range == 0 ? c : t.U16(ranges + i + range + 2 * (c - start));
                        if (range == 0 || glyph != 0) Map(c, (glyph + delta) & 0xFFFF);
                    }
                }
                break;
            case 6:
                int first = t.U16(at + 6), entries = t.U16(at + 8);
                t.Charge(entries);
                for (int i = 0; i < entries; i++) Map(first + i, t.U16(at + 10 + i * 2));
                break;
            case 12:
                uint groups = t.U32(at + 12);
                for (int i = 0; i < groups; i++)
                {
                    t.Charge();
                    uint start = t.U32(at + 16 + i * 12), end = t.U32(at + 20 + i * 12), glyph = t.U32(at + 24 + i * 12);
                    if (end < start || end > 0x10FFFF) continue;
                    if (!_keep((int)(end - start) + 1)) return;
                    for (uint c = start; c <= end && glyph + (c - start) <= 0xFFFF; c++) Map((int)c, (int)(glyph + (c - start)));
                }
                break;
        }
    }

    private string?[]? ReadNames()
    {
        if (_tables.TryGetValue("CFF ", out var cff)) return CffNames.TryRead(_data.AsMemory(cff.Offset, cff.Length))?.Glyphs;
        if (Table("post") is not { } t) return null;
        uint version = t.U32(0);
        if (version == 0x00010000) return StandardGlyphNames.Macintosh;
        if (version != 0x00020000) return null;
        int count = Math.Min(t.U16(32), (t.Length - 34) / 2), end = _tables["post"].Offset + t.Length;
        var own = new List<string>();
        // No more names than a glyph's number of two bytes can point at, whatever the table goes on with.
        for (int at = _tables["post"].Offset + 34 + count * 2; at < end && at + 1 + _data[at] <= end && own.Count < 65536; at += 1 + _data[at])
            own.Add(Encoding.Latin1.GetString(_data, at + 1, _data[at]));
        var names = new string?[count];
        for (int g = 0; g < count; g++)
        {
            int index = t.U16(34 + g * 2) - StandardGlyphNames.Macintosh.Length;
            names[g] = index < 0 ? StandardGlyphNames.Macintosh[index + StandardGlyphNames.Macintosh.Length] : index < own.Count ? own[index] : null;
        }
        return names;
    }
}
