namespace Arkki.Pdf.Fonts;

/// <summary>
/// The lookups of a font's GSUB or GPOS table for one script, by feature, and what the two tables share when lookups are
/// applied: coverage, classes, and the glyphs a lookup passes over. Read straight from the table as it is needed; every
/// read is checked, so a damaged table ends in <see cref="InvalidDataException"/>.
/// </summary>
internal sealed class ShapingTable
{
    private readonly TableReader _t;
    private readonly int _lookups, _count, _extension;
    private readonly Dictionary<ulong, Dictionary<uint, int[]>> _features = []; // by language system and feature
    private Lookup?[]? _read; // each lookup as it was first read

    public ShapingTable(TableReader table, int extensionType)
    {
        _t = table; _extension = extensionType;
        _lookups = table.U16(8);
        _count = table.U16(_lookups);
    }

    /// <summary>For another table that uses coverage and classes but has no lookups.</summary>
    public ShapingTable(TableReader table) => _t = table;

    public TableReader Table => _t;

    /// <summary>
    /// The lookups of a feature for the script: its own when the font has the script, else the default script's. With a
    /// <paramref name="language"/> (<see cref="OpenTypeLayout.LanguageSystem"/>) they are those the script has for it.
    /// </summary>
    public int[] Lookups(uint script, uint feature, uint language = 0)
    {
        Dictionary<uint, int[]>? byScript;
        ulong key = (ulong)language << 32 | feature;
        lock (_features)
            if (!_features.TryGetValue(key, out byScript)) _features[key] = byScript = OpenTypeLayout.FeatureLookups(_t, feature, language);
        return byScript.TryGetValue(script, out int[]? found) || byScript.TryGetValue(OpenTypeLayout.Default, out found) ? found : [];
    }

    /// <summary>A lookup: its type, looked up through an extension, its flags, its mark filtering set (-1 for none) and its subtables.</summary>
    public Lookup? Read(int index)
    {
        if ((uint)index >= (uint)_count) return null;
        // Read once: a text asks for the same lookups at every glyph, and a font can say that each has 65 535 parts.
        lock (_features) return (_read ??= new Lookup?[_count])[index] ??= ReadFromTable(index);
    }

    private Lookup ReadFromTable(int index)
    {
        int at = _lookups + _t.U16(_lookups + 2 + index * 2);
        int type = _t.U16(at), flags = _t.U16(at + 2), count = _t.U16(at + 4);
        _t.Charge(count + 1);
        var subtables = new int[count];
        for (int i = 0; i < count; i++)
        {
            int subtable = at + _t.U16(at + 6 + i * 2);
            if (type == _extension)
            {
                uint offset = _t.U32(subtable + 4);
                if (offset > (uint)_t.Length) throw _t.Damaged();
                int inner = _t.U16(subtable + 2);
                if (i == count - 1) type = inner;
                subtable += (int)offset;
            }
            subtables[i] = subtable;
        }
        return new Lookup(type, flags, (flags & 0x10) != 0 ? _t.U16(at + 6 + count * 2) : -1, subtables);
    }

    /// <summary>The place of a glyph in a coverage table, or -1.</summary>
    public int Covered(int offset, int glyph)
    {
        int format = _t.U16(offset), low = 0, high = _t.U16(offset + 2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (format == 1)
            {
                int g = _t.U16(offset + 4 + middle * 2);
                if (g == glyph) return middle;
                if (g < glyph) low = middle + 1; else high = middle - 1;
            }
            else if (format == 2)
            {
                int o = offset + 4 + middle * 6, first = _t.U16(o);
                if (glyph < first) high = middle - 1;
                else if (glyph > _t.U16(o + 2)) low = middle + 1;
                else return _t.U16(o + 4) + glyph - first;
            }
            else return -1;
        }
        return -1;
    }

    /// <summary>The class a class definition gives a glyph; 0 when it names none.</summary>
    public int ClassOf(int offset, int glyph)
    {
        int format = _t.U16(offset);
        if (format == 1)
        {
            int at = glyph - _t.U16(offset + 2);
            return at >= 0 && at < _t.U16(offset + 4) ? _t.U16(offset + 6 + at * 2) : 0;
        }
        if (format != 2) return 0;
        int low = 0, high = _t.U16(offset + 2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2, o = offset + 4 + middle * 6;
            if (glyph < _t.U16(o)) high = middle - 1;
            else if (glyph > _t.U16(o + 2)) low = middle + 1;
            else return _t.U16(o + 4);
        }
        return 0;
    }

    internal sealed record Lookup(int Type, int Flags, int MarkSet, int[] Subtables);
}

/// <summary>The GDEF table: which glyphs are letters, ligatures and marks, and the groups marks are told apart by.</summary>
internal sealed class GlyphClasses
{
    private readonly ShapingTable? _reader;
    private readonly TableReader? _t;
    private readonly int _classes, _markClasses, _markSets;

    public GlyphClasses(TableReader? gdef)
    {
        if (gdef is null) return;
        _t = gdef;
        _reader = new ShapingTable(gdef);
        _classes = gdef.U16(4);
        _markClasses = gdef.U16(10);
        _markSets = gdef.U16(2) >= 2 && gdef.U16(0) == 1 ? gdef.U16(12) : 0;
    }

    public bool HasClasses => _classes != 0;

    /// <summary>1 for a letter, 2 for a ligature, 3 for a mark, 4 for a part of a letter, and 0 when the font does not say.</summary>
    public int ClassOf(int glyph) => _classes == 0 ? 0 : _reader!.ClassOf(_classes, glyph);

    public int MarkClassOf(int glyph) => _markClasses == 0 ? 0 : _reader!.ClassOf(_markClasses, glyph);

    public bool InMarkSet(int set, int glyph)
    {
        if (_markSets == 0 || set >= _t!.U16(_markSets + 2)) return false;
        uint offset = _t.U32(_markSets + 4 + set * 4);
        if (offset > (uint)_t.Length) throw _t.Damaged();
        return _reader!.Covered(_markSets + (int)offset, glyph) >= 0;
    }
}
