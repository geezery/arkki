namespace Arkki.Pdf.Fonts;

/// <summary>
/// A font's pair kerning: the GPOS table's <c>kern</c> feature (pair adjustment in both formats, also behind
/// extension lookups) or, in a font without one, the <c>kern</c> table's format 0 pairs. Only the change to the
/// first glyph's advance is read, which is what horizontal kerning is.
/// </summary>
internal sealed class KerningData
{
    private const uint KernFeature = 0x6B65726E;
    private readonly Dictionary<uint, PairSubtable[][]>? _byScript; // script -> lookups -> subtables
    private readonly Dictionary<uint, int>? _pairs;                 // the kern table

    private KerningData(Dictionary<uint, PairSubtable[][]>? byScript, Dictionary<uint, int>? pairs)
    {
        _byScript = byScript; _pairs = pairs;
    }

    /// <summary>Reads the kerning of a font; null when it has none. GPOS wins over the older kern table, as in every shaper.</summary>
    public static KerningData? Load(TableReader? gpos, TableReader? kern)
    {
        if (gpos is not null && LoadGpos(gpos) is { Count: > 0 } byScript) return new(byScript, null);
        if (kern is not null && LoadKern(kern) is { Count: > 0 } pairs) return new(null, pairs);
        return null;
    }

    /// <summary>The change to the advance of <paramref name="left"/> when <paramref name="right"/> follows it, in design units.</summary>
    public int Adjust(uint script, int left, int right)
    {
        if (_pairs is not null) return _pairs.GetValueOrDefault(Key(left, right));
        if (OpenTypeLayout.ForScript(_byScript!, script) is not { } lookups) return 0;
        int sum = 0;
        foreach (PairSubtable[] lookup in lookups)
        {
            // Within a lookup the first subtable that knows the pair ends the search; lookups add up.
            foreach (PairSubtable subtable in lookup)
                if (subtable.TryGet(left, right, out int value)) { sum += value; break; }
        }
        return sum;
    }

    private static uint Key(int left, int right) => (uint)left << 16 | (uint)right;

    private static Dictionary<uint, PairSubtable[][]> LoadGpos(TableReader t)
    {
        var parsed = new Dictionary<int, PairSubtable[]>();
        var result = new Dictionary<uint, PairSubtable[][]>();
        foreach (var (script, indices) in OpenTypeLayout.FeatureLookups(t, KernFeature))
        {
            var lookups = new List<PairSubtable[]>();
            foreach (int index in indices)
            {
                if (!parsed.TryGetValue(index, out PairSubtable[]? subtables))
                {
                    subtables = [.. OpenTypeLayout.Subtables(t, index, wantedType: 2, extensionType: 9).Select(o => Subtable(t, o))];
                    parsed[index] = subtables;
                }
                if (subtables.Length > 0) lookups.Add(subtables);
            }
            if (lookups.Count > 0) result[script] = [.. lookups];
        }
        return result;
    }

    private static PairSubtable Subtable(TableReader t, int o)
    {
        int format = t.U16(o), format1 = t.U16(o + 4), format2 = t.U16(o + 6);
        // A value record holds one 16-bit field per bit set; XAdvance (bit 2) follows XPlacement and YPlacement.
        bool hasAdvance = (format1 & 4) != 0;
        int advanceAt = 2 * int.PopCount(format1 & 3);
        int size1 = 2 * int.PopCount(format1 & 0xFF), size2 = 2 * int.PopCount(format2 & 0xFF);
        ushort[] coverage = OpenTypeLayout.Coverage(t, o + t.U16(o + 2));

        if (format == 1)
        {
            var pairs = new Dictionary<uint, short>();
            int sets = Math.Min(t.U16(o + 8), coverage.Length);
            for (int i = 0; i < sets; i++)
            {
                int set = o + t.U16(o + 10 + i * 2);
                int count = t.U16(set), record = 2 + size1 + size2;
                t.Charge(count);
                for (int j = 0; j < count; j++)
                {
                    int at = set + 2 + j * record;
                    pairs.TryAdd(Key(coverage[i], t.U16(at)), hasAdvance ? (short)t.I16(at + 2 + advanceAt) : (short)0);
                }
            }
            return new GlyphPairs(pairs);
        }
        if (format != 2) throw t.Damaged();

        Dictionary<ushort, ushort> classes1 = OpenTypeLayout.ClassDef(t, o + t.U16(o + 8)), classes2 = OpenTypeLayout.ClassDef(t, o + t.U16(o + 10));
        int count1 = t.U16(o + 12), count2 = t.U16(o + 14);
        var first = new Dictionary<ushort, ushort>(coverage.Length);
        foreach (ushort g in coverage) first.TryAdd(g, classes1.GetValueOrDefault(g));
        short[] values = [];
        if (hasAdvance)
        {
            // The whole matrix must lie inside the table before it is allocated.
            int record = size1 + size2;
            if ((long)count1 * count2 * record > t.Length) throw t.Damaged();
            t.Charge(count1 * count2);
            values = new short[count1 * count2];
            for (int i = 0; i < values.Length; i++) values[i] = (short)t.I16(o + 16 + i * record + advanceAt);
        }
        return new ClassPairs(first, classes2, values, count1, count2);
    }

    private static Dictionary<uint, int> LoadKern(TableReader t)
    {
        var pairs = new Dictionary<uint, int>();
        if (t.U16(0) != 0) return pairs; // Apple's version 1 layout is not read
        int tables = t.U16(2), o = 4;
        for (int i = 0; i < tables && o < t.Length; i++)
        {
            t.Charge();
            int length = t.U16(o + 2), coverage = t.U16(o + 4);
            int count = t.U16(o + 6);
            // Format 0, horizontal, and neither minimum nor cross-stream values.
            bool pairList = (coverage >> 8) == 0;
            if (pairList && (coverage & 7) == 1)
            {
                bool replace = (coverage & 8) != 0;
                t.Charge(count);
                for (int j = 0; j < count; j++)
                {
                    int at = o + 14 + j * 6;
                    uint key = Key(t.U16(at), t.U16(at + 2));
                    int value = t.I16(at + 4);
                    pairs[key] = replace ? value : pairs.GetValueOrDefault(key) + value;
                }
            }
            // A table longer than 64 KB cannot say so in its 16-bit length; the pair count is what holds.
            o += pairList ? Math.Max(length, 14 + count * 6) : Math.Max(length, 6);
        }
        return pairs;
    }

    private abstract class PairSubtable
    {
        public abstract bool TryGet(int left, int right, out int value);
    }

    private sealed class GlyphPairs(Dictionary<uint, short> pairs) : PairSubtable
    {
        public override bool TryGet(int left, int right, out int value)
        {
            bool found = pairs.TryGetValue(Key(left, right), out short v);
            value = v;
            return found;
        }
    }

    private sealed class ClassPairs(Dictionary<ushort, ushort> first, Dictionary<ushort, ushort> second, short[] values, int count1, int count2) : PairSubtable
    {
        public override bool TryGet(int left, int right, out int value)
        {
            value = 0;
            // A class table applies to every pair whose first glyph it covers, also with no adjustment.
            if (!first.TryGetValue((ushort)left, out ushort c1)) return false;
            int c2 = second.GetValueOrDefault((ushort)right);
            if (c1 < count1 && c2 < count2 && values.Length > 0) value = values[c1 * count2 + c2];
            return true;
        }
    }
}
