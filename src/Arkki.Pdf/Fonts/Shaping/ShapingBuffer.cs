namespace Arkki.Pdf.Fonts;

/// <summary>A glyph while text is shaped: what it stands for, what it is, and where it goes, in design units.</summary>
internal struct ShapingGlyph
{
    public int Glyph;
    /// <summary>The first of the characters it stands for, as a code point, and where in the text its cluster starts.</summary>
    public int CodePoint, Cluster;
    /// <summary>1 letter, 2 ligature, 3 mark, 4 component; 0 unknown.</summary>
    public byte Class;
    /// <summary>The form a joining letter takes here: one of the values of <see cref="JoiningForm"/>.</summary>
    public JoiningForm Form;
    /// <summary>Tells a ligature and the marks on its parts from others; the part a mark is on, from 1, and for a ligature how many it has.</summary>
    public int LigatureId, LigaturePart, LigatureParts;
    /// <summary>For a Hebrew or Arabic mark, where it stands among the marks of its letter: lower numbers first. 0 for every other glyph.</summary>
    public int Order;
    /// <summary>For a glyph that one glyph was divided into, which of them it is, from 0; 0 for every other glyph.</summary>
    public int Sequence;
    public int Advance, OffsetX, OffsetY;
    /// <summary>How far along the text stands the glyph this one hangs from; 0 for none.</summary>
    public int Attached;
    public bool Cursive;
}

internal enum JoiningForm : byte { None, Isolated, Final, Medial, Initial }

/// <summary>
/// The glyphs being shaped, in the order of the text, and the matching both substitution and positioning do: which glyphs
/// a lookup passes over, and whether what stands around a glyph is what a rule asks for.
/// </summary>
internal sealed class ShapingBuffer(GlyphClasses classes)
{
    public const int LongestMatch = 64;
    private const int ZeroWidthNonJoiner = 0x200C, ZeroWidthJoiner = 0x200D;

    public List<ShapingGlyph> Glyphs { get; } = [];
    public GlyphClasses Classes => classes;

    /// <summary>What is left of the work shaping may take: rules of a hostile font could call each other almost without end.</summary>
    public int Budget;

    /// <summary>
    /// True for Arabic, where a joiner between two letters keeps them from becoming one glyph: lam, a joiner and alef are
    /// two joined letters and no ligature. In other scripts a joiner is passed over wherever it stands.
    /// </summary>
    public bool JoinersPart;

    private int _ligatures;
    public int NextLigature() => ++_ligatures;

    public int GlyphAt(int i) => Glyphs[i].Glyph;

    public void SetGlyph(int i, int glyph, int fallbackClass = 0)
    {
        ShapingGlyph g = Glyphs[i];
        g.Glyph = glyph;
        g.Class = classes.HasClasses ? (byte)classes.ClassOf(glyph) : fallbackClass != 0 ? (byte)fallbackClass : g.Class;
        Glyphs[i] = g;
    }

    public bool Skips(ShapingTable.Lookup lookup, int i)
    {
        ShapingGlyph g = Glyphs[i];
        // A joiner has done its work when the letters' forms were chosen.
        if (g.CodePoint == ZeroWidthJoiner && !JoinersPart) return true;
        int flags = lookup.Flags;
        if ((flags & 0xFF1E) == 0) return false;
        switch (g.Class)
        {
            case 1: return (flags & 2) != 0;
            case 2: return (flags & 4) != 0;
            case 3:
                if ((flags & 8) != 0) return true;
                if (lookup.MarkSet >= 0) return !classes.InMarkSet(lookup.MarkSet, g.Glyph);
                return (flags >> 8) is not 0 and int only && classes.MarkClassOf(g.Glyph) != only;
            default: return false;
        }
    }

    public int Next(ShapingTable.Lookup lookup, int i)
    {
        for (i++; i < Glyphs.Count; i++) if (!Skips(lookup, i)) return i;
        return -1;
    }

    public int Previous(ShapingTable.Lookup lookup, int i)
    {
        for (i--; i >= 0; i--) if (!Skips(lookup, i)) return i;
        return -1;
    }

    /// <summary>
    /// Matches the glyphs after the one at <paramref name="start"/> with <paramref name="count"/> - 1 more; the places of
    /// all of them go to <paramref name="places"/>.
    /// </summary>
    public bool Input(ShapingTable.Lookup lookup, int start, int count, Func<int, int, bool> matches, Span<int> places)
    {
        if (count < 1 || count > LongestMatch) return false;
        places[0] = start;
        for (int k = 1, at = start; k < count; k++)
        {
            if ((at = Next(lookup, at)) < 0 || !matches(k, Glyphs[at].Glyph)) return false;
            places[k] = at;
        }
        return true;
    }

    public bool Around(ShapingTable.Lookup lookup, int from, int step, int count, Func<int, int, bool> matches)
    {
        for (int k = 0, at = from; k < count; k++)
        {
            at = step > 0 ? Next(lookup, at) : Previous(lookup, at);
            // A joiner or non-joiner is not part of what stands around a glyph, unless the rule names it.
            while (at >= 0 && Glyphs[at].CodePoint is ZeroWidthJoiner or ZeroWidthNonJoiner && !matches(k, Glyphs[at].Glyph)) at = step > 0 ? Next(lookup, at) : Previous(lookup, at);
            if (at < 0 || !matches(k, Glyphs[at].Glyph)) return false;
        }
        return true;
    }

    /// <summary>
    /// Looks for a rule of a contextual (types 5 and 7) or chained contextual (6 and 8) subtable that holds at
    /// <paramref name="at"/>. On success the matched places are in <paramref name="places"/> and the offset and number of
    /// the actions to take come back.
    /// </summary>
    public (int Count, int Actions, int ActionCount)? Context(ShapingTable table, ShapingTable.Lookup lookup, int o, int at, bool chained, Span<int> places)
    {
        TableReader t = table.Table;
        int glyph = Glyphs[at].Glyph, format = t.U16(o);
        if (format == 3)
        {
            int p = o + 2, before = 0, beforeAt = 0, after = 0, afterAt = 0;
            if (chained) { before = t.U16(p); beforeAt = p + 2; p = beforeAt + before * 2; }
            int count = t.U16(p), inputAt, actions = 0;
            if (chained)
            {
                inputAt = p + 2;
                p = inputAt + count * 2;
                after = t.U16(p); afterAt = p + 2; p = afterAt + after * 2;
                actions = t.U16(p); p += 2;
            }
            else { actions = t.U16(p + 2); inputAt = p + 4; p = inputAt + count * 2; }
            if (count == 0 || table.Covered(o + t.U16(inputAt), glyph) < 0
                || !Input(lookup, at, count, (k, g) => table.Covered(o + t.U16(inputAt + k * 2), g) >= 0, places)
                || !Around(lookup, at, -1, before, (k, g) => table.Covered(o + t.U16(beforeAt + k * 2), g) >= 0)
                || !Around(lookup, places[count - 1], 1, after, (k, g) => table.Covered(o + t.U16(afterAt + k * 2), g) >= 0)) return null;
            return (count, p, actions);
        }
        if (format is not (1 or 2)) return null;
        int covered = table.Covered(o + t.U16(o + 2), glyph);
        if (covered < 0) return null;
        int beforeClasses = 0, inputClasses = 0, afterClasses = 0, header = 4;
        if (format == 2)
        {
            if (chained) { beforeClasses = o + t.U16(o + 4); inputClasses = o + t.U16(o + 6); afterClasses = o + t.U16(o + 8); header = 10; }
            else { inputClasses = o + t.U16(o + 4); header = 6; }
            covered = table.ClassOf(inputClasses, glyph);
        }
        if (covered >= t.U16(o + header) || t.U16(o + header + 2 + covered * 2) is 0) return null;
        int set = o + t.U16(o + header + 2 + covered * 2);
        int rules = t.U16(set);
        for (int r = 0; r < rules && Budget-- > 0; r++)
        {
            int p = set + t.U16(set + 2 + r * 2), before = 0, beforeAt = 0, after = 0, afterAt = 0, actions = 0;
            if (chained) { before = t.U16(p); beforeAt = p + 2; p = beforeAt + before * 2; }
            int count = t.U16(p), inputAt;
            if (chained)
            {
                inputAt = p + 2;
                p = inputAt + Math.Max(0, count - 1) * 2;
                after = t.U16(p); afterAt = p + 2; p = afterAt + after * 2;
                actions = t.U16(p); p += 2;
            }
            else { actions = t.U16(p + 2); inputAt = p + 4; p = inputAt + Math.Max(0, count - 1) * 2; }
            bool Same(int definition, int g, int wanted) => format == 1 ? g == wanted : table.ClassOf(definition, g) == wanted;
            if (count > 0
                && Input(lookup, at, count, (k, g) => Same(inputClasses, g, t.U16(inputAt + (k - 1) * 2)), places)
                && Around(lookup, at, -1, before, (k, g) => Same(beforeClasses, g, t.U16(beforeAt + k * 2)))
                && Around(lookup, places[count - 1], 1, after, (k, g) => Same(afterClasses, g, t.U16(afterAt + k * 2)))) return (count, p, actions);
        }
        return null;
    }
}
