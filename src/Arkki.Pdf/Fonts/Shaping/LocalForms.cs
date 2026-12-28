namespace Arkki.Pdf.Fonts;

/// <summary>
/// The glyphs a font draws for one language in place of its usual ones: Urdu, Sindhi and Kashmiri write the digits four,
/// six and seven otherwise than Persian does, with the same characters, and a Hebrew font may have a sheqel sign for
/// Hebrew. Text from right to left gets them from the font's rules as it is shaped; digits and the signs of an amount
/// stand in text that runs to the right and is not shaped, so they are looked up here.
/// </summary>
internal static class LocalForms
{
    private const uint Arabic = 0x61726162, Hebrew = 0x68656272, Local = 0x6C6F636C; // arab, hebr, locl

    /// <summary>
    /// For each glyph that the language has a form of its own for, that form; null when the font has none for the
    /// language, or keeps them in rules that look at the neighbours, or its tables are damaged: the text is then drawn
    /// as it is without a language.
    /// </summary>
    public static Dictionary<int, int>? Read(ShapingTables tables, uint language)
    {
        if (language == 0 || tables.Substitution is not { } gsub) return null;
        try
        {
            var forms = new Dictionary<int, int>();
            TableReader t = gsub.Table;
            foreach (uint script in (ReadOnlySpan<uint>)[Arabic, Hebrew])
            {
                int[] own = gsub.Lookups(script, Local, language);
                // The same rules as without a language: the font has no system for it in this script.
                if (own.AsSpan().SequenceEqual(gsub.Lookups(script, Local))) continue;
                foreach (int index in own)
                {
                    if (gsub.Read(index) is not { Type: 1 } lookup) continue;
                    var step = new Dictionary<int, int>();
                    foreach (int o in lookup.Subtables)
                    {
                        ushort[] covered = OpenTypeLayout.Coverage(t, o + t.U16(o + 2));
                        int format = t.U16(o);
                        for (int i = 0; i < covered.Length && (format == 1 || format == 2 && i < t.U16(o + 4)); i++)
                            step.TryAdd(covered[i], format == 1 ? (covered[i] + t.I16(o + 4)) & 0xFFFF : t.U16(o + 6 + i * 2));
                    }
                    // A later rule changes what an earlier one made, as when the text is shaped.
                    foreach (int glyph in forms.Keys.ToArray()) if (step.TryGetValue(forms[glyph], out int next)) forms[glyph] = next;
                    foreach (var (glyph, form) in step) forms.TryAdd(glyph, form);
                }
            }
            return forms.Count > 0 ? forms : null;
        }
        catch (InvalidDataException) { return null; }
    }
}
