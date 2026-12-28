namespace Arkki.Pdf.Fonts;

/// <summary>The parts the GPOS and GSUB tables share: scripts, features, lookups, coverage and class definitions.</summary>
internal static class OpenTypeLayout
{
    public const uint Latin = 0x6C61746E, Greek = 0x6772656B, Cyrillic = 0x6379726C, Default = 0x44464C54; // latn grek cyrl DFLT

    /// <summary>The script tag of a character: Latin, Greek or Cyrillic, or 0 for anything else (digits, punctuation, other scripts).</summary>
    public static uint ScriptOf(int codePoint) => codePoint switch
    {
        (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= 0xC0 and <= 0x24F and not 0xD7 and not 0xF7) or (>= 0x1E00 and <= 0x1EFF) => Latin,
        (>= 0x370 and <= 0x3FF) or (>= 0x1F00 and <= 0x1FFF) => Greek,
        >= 0x400 and <= 0x52F => Cyrillic,
        _ => 0,
    };

    /// <summary>The script a run of text is shaped as: that of its first letter, and Latin when it has none.</summary>
    public static uint ScriptOf(ReadOnlySpan<char> text)
    {
        foreach (System.Text.Rune r in text.EnumerateRunes())
            if (ScriptOf(r.Value) is not 0 and uint script) return script;
        return Latin;
    }

    /// <summary>
    /// The language system a font may have for a language, from a BCP 47 tag such as "ur" or "fa-IR"; 0 when the tag is
    /// null or names none that is known here. Only languages written from right to left are listed, since only their
    /// shaping asks: Urdu, for one, writes the digits four, six and seven otherwise than Persian does.
    /// </summary>
    public static uint LanguageSystem(string? language)
    {
        if (string.IsNullOrEmpty(language)) return 0;
        int end = language.IndexOfAny(['-', '_']);
        ReadOnlySpan<char> primary = end < 0 ? language : language.AsSpan(0, end);
        Span<char> lower = stackalloc char[3];
        if (primary.Length is < 2 or > 3) return 0;
        for (int i = 0; i < primary.Length; i++) lower[i] = char.ToLowerInvariant(primary[i]);
        string? name = lower[..primary.Length] switch
        {
            "ar" or "ara" => "ARA ", "fa" or "fas" or "per" => "FAR ", "ur" or "urd" => "URD ", "sd" or "snd" => "SND ", "ks" or "kas" => "KSH ",
            "ps" or "pus" => "PAS ", "ku" or "kur" or "ckb" => "KUR ", "ug" or "uig" => "UYG ", "ms" or "msa" or "may" => "MLY ",
            "pa" or "pan" or "pnb" => "PAN ", "he" or "heb" or "iw" => "IWR ", "yi" or "yid" or "ji" => "JII ",
            _ => null,
        };
        return name is null ? 0 : (uint)(name[0] << 24 | name[1] << 16 | name[2] << 8 | name[3]);
    }

    /// <summary>
    /// The lookups a feature uses, per script, in lookup order. They are those of the script's default language system,
    /// or of the system for <paramref name="language"/> (<see cref="LanguageSystem"/>) when the script has one: a font
    /// keeps there the forms one language writes otherwise than the others.
    /// </summary>
    public static Dictionary<uint, int[]> FeatureLookups(TableReader t, uint feature, uint language = 0)
    {
        var result = new Dictionary<uint, int[]>();
        if (t.U16(0) != 1) return result; // an unknown major version
        int scripts = t.U16(4), features = t.U16(6);
        int featureCount = t.U16(features);
        int scriptCount = t.U16(scripts);
        for (int i = 0; i < scriptCount; i++)
        {
            t.Charge();
            uint tag = t.U32(scripts + 2 + i * 6);
            int script = scripts + t.U16(scripts + 6 + i * 6);
            int defaultOffset = t.U16(script), langSys = 0;
            if (language != 0)
                for (int k = 0, systems = t.U16(script + 2); k < systems && langSys == 0; k++)
                {
                    t.Charge();
                    if (t.U32(script + 4 + k * 6) == language) langSys = script + t.U16(script + 8 + k * 6);
                }
            if (langSys == 0 && defaultOffset == 0) continue;
            if (langSys == 0) langSys = script + defaultOffset;
            int count = t.U16(langSys + 4);
            var lookups = new SortedSet<int>();
            // -1 is the language system's required feature, which comes before the list.
            for (int j = -1; j < count; j++)
            {
                t.Charge();
                int index = j < 0 ? t.U16(langSys + 2) : t.U16(langSys + 6 + j * 2);
                if (index >= featureCount || t.U32(features + 2 + index * 6) != feature) continue;
                int table = features + t.U16(features + 6 + index * 6);
                int lookupCount = t.U16(table + 2);
                t.Charge(lookupCount);
                for (int k = 0; k < lookupCount; k++) lookups.Add(t.U16(table + 4 + k * 2));
            }
            if (lookups.Count > 0) result.TryAdd(tag, [.. lookups]);
        }
        return result;
    }

    /// <summary>The lookups for a script: its own, else the default script's, else Latin's.</summary>
    public static T? ForScript<T>(Dictionary<uint, T> byScript, uint script) where T : class =>
        byScript.TryGetValue(script, out T? found) || byScript.TryGetValue(Default, out found) || byScript.TryGetValue(Latin, out found) ? found : null;

    /// <summary>
    /// The offsets of a lookup's subtables of the wanted type, looking through extension subtables. A lookup of
    /// another type gives none: features may mix lookup types, and Arkki applies the ones it knows.
    /// </summary>
    public static List<int> Subtables(TableReader t, int lookupIndex, int wantedType, int extensionType)
    {
        var result = new List<int>();
        int list = t.U16(8);
        if (lookupIndex >= t.U16(list)) return result;
        int lookup = list + t.U16(list + 2 + lookupIndex * 2);
        int type = t.U16(lookup), count = t.U16(lookup + 4);
        if (type != wantedType && type != extensionType) return result;
        t.Charge(count);
        for (int i = 0; i < count; i++)
        {
            int subtable = lookup + t.U16(lookup + 6 + i * 2);
            if (type == extensionType)
            {
                if (t.U16(subtable) != 1) throw t.Damaged();
                uint offset = t.U32(subtable + 4);
                if (offset > (uint)t.Length) throw t.Damaged();
                if (t.U16(subtable + 2) != wantedType) continue;
                subtable += (int)offset;
            }
            result.Add(subtable);
        }
        return result;
    }

    /// <summary>The glyphs of a coverage table in coverage-index order.</summary>
    public static ushort[] Coverage(TableReader t, int offset)
    {
        int format = t.U16(offset), count = t.U16(offset + 2);
        if (format == 1)
        {
            t.Charge(count);
            var glyphs = new ushort[count];
            for (int i = 0; i < count; i++) glyphs[i] = (ushort)t.U16(offset + 4 + i * 2);
            return glyphs;
        }
        if (format != 2) throw t.Damaged();
        var list = new List<ushort>();
        for (int i = 0; i < count; i++)
        {
            int first = t.U16(offset + 4 + i * 6), last = t.U16(offset + 6 + i * 6);
            // The coverage index must run on from range to range; anything else would give two glyphs one index.
            if (last < first || t.U16(offset + 8 + i * 6) != list.Count) throw t.Damaged();
            t.Charge(last - first + 1);
            for (int g = first; g <= last; g++) list.Add((ushort)g);
        }
        return [.. list];
    }

    /// <summary>The glyphs a class definition puts in a class other than 0.</summary>
    public static Dictionary<ushort, ushort> ClassDef(TableReader t, int offset)
    {
        var classes = new Dictionary<ushort, ushort>();
        int format = t.U16(offset);
        if (format == 1)
        {
            int first = t.U16(offset + 2), count = t.U16(offset + 4);
            if (first + count > 0x10000) throw t.Damaged();
            t.Charge(count);
            for (int i = 0; i < count; i++)
                if (t.U16(offset + 6 + i * 2) is not 0 and int c) classes[(ushort)(first + i)] = (ushort)c;
            return classes;
        }
        if (format != 2) throw t.Damaged();
        int ranges = t.U16(offset + 2);
        for (int i = 0; i < ranges; i++)
        {
            int first = t.U16(offset + 4 + i * 6), last = t.U16(offset + 6 + i * 6), c = t.U16(offset + 8 + i * 6);
            if (last < first) throw t.Damaged();
            t.Charge(last - first + 1);
            if (c == 0) continue;
            for (int g = first; g <= last; g++) classes[(ushort)g] = (ushort)c;
        }
        return classes;
    }
}
