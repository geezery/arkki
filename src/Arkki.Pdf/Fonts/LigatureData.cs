namespace Arkki.Pdf.Fonts;

/// <summary>One ligature: the glyphs that follow its first one, and the glyph that replaces them all.</summary>
internal readonly record struct Ligature(ushort[] Rest, ushort Glyph);

/// <summary>
/// A font's standard ligatures: the GSUB table's <c>liga</c> feature, ligature substitution lookups (also behind
/// extension lookups). Each lookup maps a first glyph to the ligatures that start with it, in the font's order,
/// which puts the longest first.
/// </summary>
internal sealed class LigatureData
{
    private const uint LigaFeature = 0x6C696761;
    private readonly Dictionary<uint, Dictionary<ushort, Ligature[]>[]> _byScript;

    private LigatureData(Dictionary<uint, Dictionary<ushort, Ligature[]>[]> byScript) => _byScript = byScript;

    /// <summary>Reads the ligatures of a font; null when it has none.</summary>
    public static LigatureData? Load(TableReader? gsub)
    {
        if (gsub is null) return null;
        var parsed = new Dictionary<int, Dictionary<ushort, Ligature[]>>();
        var result = new Dictionary<uint, Dictionary<ushort, Ligature[]>[]>();
        foreach (var (script, indices) in OpenTypeLayout.FeatureLookups(gsub, LigaFeature))
        {
            var lookups = new List<Dictionary<ushort, Ligature[]>>();
            foreach (int index in indices)
            {
                if (!parsed.TryGetValue(index, out var lookup)) parsed[index] = lookup = Lookup(gsub, index);
                if (lookup.Count > 0) lookups.Add(lookup);
            }
            if (lookups.Count > 0) result[script] = [.. lookups];
        }
        return result.Count > 0 ? new(result) : null;
    }

    /// <summary>The ligature lookups to apply, in order, to text in the script; null when there are none.</summary>
    public Dictionary<ushort, Ligature[]>[]? For(uint script) => OpenTypeLayout.ForScript(_byScript, script);

    private static Dictionary<ushort, Ligature[]> Lookup(TableReader t, int index)
    {
        var lookup = new Dictionary<ushort, Ligature[]>();
        foreach (int o in OpenTypeLayout.Subtables(t, index, wantedType: 4, extensionType: 7))
        {
            if (t.U16(o) != 1) throw t.Damaged();
            ushort[] coverage = OpenTypeLayout.Coverage(t, o + t.U16(o + 2));
            int sets = Math.Min(t.U16(o + 4), coverage.Length);
            for (int i = 0; i < sets; i++)
            {
                int set = o + t.U16(o + 6 + i * 2);
                int count = t.U16(set);
                t.Charge(count);
                var ligatures = new List<Ligature>(count);
                for (int j = 0; j < count; j++)
                {
                    int ligature = set + t.U16(set + 2 + j * 2);
                    int components = t.U16(ligature + 2);
                    if (components == 0) throw t.Damaged();
                    t.Charge(components);
                    var rest = new ushort[components - 1];
                    for (int k = 0; k < rest.Length; k++) rest[k] = (ushort)t.U16(ligature + 4 + k * 2);
                    ligatures.Add(new Ligature(rest, (ushort)t.U16(ligature)));
                }
                // A later subtable is asked only when an earlier one has no match: appending keeps that order.
                lookup[coverage[i]] = lookup.TryGetValue(coverage[i], out Ligature[]? earlier) ? [.. earlier, .. ligatures] : [.. ligatures];
            }
        }
        return lookup;
    }
}
