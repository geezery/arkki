namespace Arkki.Pdf.Fonts;

/// <summary>
/// Puts the marks on one letter in the order that fonts are made for. Text has them as they were typed, or in Unicode's
/// canonical order, where a Hebrew dagesh comes after the vowel and the dot of shin after both. A font joins a letter to
/// its dagesh or its dot, and a shadda to its vowel, only when they stand next to each other. Shaping engines therefore
/// sort the marks first, and fonts count on it.
/// </summary>
internal static class MarkOrder
{
    /// <summary>
    /// Sorts each run of Hebrew and Arabic marks: by Unicode's combining classes, with the points of Hebrew in the order
    /// of the SBL Hebrew manual (the dots of shin, dagesh, rafe, holam, then the vowels below) and the shadda of Arabic
    /// before the vowels. Marks of one class keep the order they were typed in. Each mark is given its place as
    /// <see cref="ShapingGlyph.Order"/>.
    /// </summary>
    public static void Sort(List<ShapingGlyph> glyphs)
    {
        for (int i = 0; i < glyphs.Count; i++)
        {
            if (Place(glyphs[i].CodePoint) is not (not 0 and int place)) continue;
            int start = i;
            bool sorted = true;
            glyphs[i] = glyphs[i] with { Order = place };
            for (i++; i < glyphs.Count && Place(glyphs[i].CodePoint) is not 0 and int next; i++)
            {
                sorted &= glyphs[i - 1].Order <= next;
                glyphs[i] = glyphs[i] with { Order = next };
            }
            if (!sorted)
            {
                // OrderBy keeps equals in their order, which List.Sort does not.
                ShapingGlyph[] run = [.. glyphs.GetRange(start, i - start).OrderBy(g => g.Order)];
                for (int k = 0; k < run.Length; k++) glyphs[start + k] = run[k];
            }
            Meteg(glyphs, start, i);
            Modifiers(glyphs, start, i);
            // Marks that changed places are one piece of text with their letter: the glyphs no longer tell it in the order
            // it was written, so it is told whole.
            bool moved = false;
            for (int k = start + 1; k < i && !moved; k++) moved = glyphs[k].Cluster < glyphs[k - 1].Cluster;
            for (int k = start, cluster = glyphs[start > 0 ? start - 1 : start].Cluster; moved && k < i; k++)
                glyphs[k] = glyphs[k] with { Cluster = Math.Min(cluster, glyphs[k].Cluster) };
            i--; // the glyph that ended the run is looked at by the loop
        }
    }

    /// <summary>
    /// The letter and the mark that one letter is made of, for the Arabic letters that Unicode has both ways, such as alef
    /// with a madda above; (0, 0) for any other character. A font may have a glyph for only one of the two ways.
    /// </summary>
    public static (int Letter, int Mark) Parts(int codePoint) => codePoint switch
    {
        0x622 => (0x627, 0x653), 0x623 => (0x627, 0x654), 0x624 => (0x648, 0x654), 0x625 => (0x627, 0x655), 0x626 => (0x64A, 0x654),
        0x6C0 => (0x6D5, 0x654), 0x6C2 => (0x6C1, 0x654), 0x6D3 => (0x6D2, 0x654),
        _ => (0, 0),
    };

    /// <summary>The letter that is the same as a letter with a mark; 0 when Unicode has none for the two.</summary>
    public static int Whole(int letter, int mark) => (letter, mark) switch
    {
        (0x627, 0x653) => 0x622, (0x627, 0x654) => 0x623, (0x648, 0x654) => 0x624, (0x627, 0x655) => 0x625, (0x64A, 0x654) => 0x626,
        (0x6D5, 0x654) => 0x6C0, (0x6C1, 0x654) => 0x6C2, (0x6D2, 0x654) => 0x6D3,
        _ => 0,
    };

    /// <summary>True for a mark that <see cref="Sort"/> gives a place.</summary>
    public static bool Sorts(int codePoint) => Place(codePoint) != 0;

    /// <summary>
    /// A meteg after a patah or qamats and a sheva or hiriq stands between the two: the three are then the vowel with its
    /// meteg and the next vowel, which is how a font draws a hataf vowel with a meteg in its middle.
    /// </summary>
    private static void Meteg(List<ShapingGlyph> glyphs, int start, int end)
    {
        for (int i = start + 2; i < end; i++)
        {
            if (UnicodeRanges.CombiningClassOf(glyphs[i - 2].CodePoint) is not (17 or 18) || UnicodeRanges.CombiningClassOf(glyphs[i - 1].CodePoint) is not (10 or 14)
                || UnicodeRanges.CombiningClassOf(glyphs[i].CodePoint) is not (22 or 220)) continue;
            (glyphs[i - 1], glyphs[i]) = (glyphs[i], glyphs[i - 1]);
            break;
        }
    }

    /// <summary>
    /// A hamza or a small letter written on an Arabic letter changes what the letter is, so it stands before the vowels
    /// though its class puts it after them (Unicode Technical Report 53): the ones that open the marks below, and then
    /// those that open the marks above, go to the front.
    /// </summary>
    private static void Modifiers(List<ShapingGlyph> glyphs, int start, int end)
    {
        foreach (int kind in (ReadOnlySpan<int>)[220, 230])
        {
            int first = start;
            while (first < end && Place(glyphs[first].CodePoint) < kind) first++;
            int last = first;
            while (last < end && Place(glyphs[last].CodePoint) == kind && Modifies(glyphs[last].CodePoint)) last++;
            if (last == first) continue;
            if (first > start)
            {
                List<ShapingGlyph> moved = glyphs.GetRange(first, last - first);
                glyphs.RemoveRange(first, last - first);
                glyphs.InsertRange(start, moved);
            }
            // At the front they are before everything else, and those from below before those from above.
            for (int k = 0; k < last - first; k++) glyphs[start + k] = glyphs[start + k] with { Order = kind == 220 ? 1 : 2 };
            start += last - first;
        }
    }

    private static bool Modifies(int mark) => mark is 0x654 or 0x655 or 0x658 or 0x6DC or 0x6E3 or 0x6E7 or 0x6E8 or >= 0x8CA and <= 0x8CF and not 0x8CC or 0x8D3 or 0x8F3;

    /// <summary>Where a mark stands among the marks of its letter: lower numbers first. 0 for what is not a mark that is sorted.</summary>
    private static int Place(int codePoint)
    {
        if (codePoint is < 0x591 or > 0x8FF and not 0xFB1E) return 0;
        int kind = UnicodeRanges.CombiningClassOf(codePoint);
        return kind switch
        {
            // Hebrew: shin dot, sin dot, dagesh, rafe, holam, the hatafs, tsere, segol, patah, qamats, sheva, hiriq, qubuts, meteg.
            10 => 22, 11 => 15, 12 => 16, 13 => 17, 14 => 23, 15 => 18, 16 => 19, 17 => 20, 18 => 21, 19 => 14, 20 => 24, 21 => 12, 22 => 25, 23 => 13, 24 => 10, 25 => 11,
            // Arabic: the shadda before the doubled and the single vowels.
            33 => 27, >= 27 and <= 32 => kind + 1,
            _ => kind,
        };
    }
}
