namespace Arkki.Pdf.Fonts;

/// <summary>
/// Applies the lookups of a GPOS table to text that runs from right to left: kerning, marks set on letters and on other
/// marks, and letters that hang from one another. The glyphs stand in the order of the text, so "next" is to the left.
/// </summary>
internal sealed class GlyphPositioning(ShapingTable table, ShapingBuffer buffer)
{
    private const int MaxDepth = 6;
    private readonly TableReader _t = table.Table;

    public void Apply(int index)
    {
        if (table.Read(index) is not { } lookup) return;
        for (int i = 0; i < buffer.Glyphs.Count && buffer.Budget > 0;)
        {
            int next = i + 1;
            if (!buffer.Skips(lookup, i)) At(lookup, i, 0, ref next);
            i = Math.Max(next, i + 1);
        }
    }

    private bool At(ShapingTable.Lookup lookup, int i, int depth, ref int next)
    {
        foreach (int o in lookup.Subtables)
        {
            if (buffer.Budget-- <= 0) return false;
            bool done = lookup.Type switch
            {
                1 => Single(o, i),
                2 => Pair(lookup, o, i, ref next),
                3 => Cursive(lookup, o, i),
                4 => Mark(o, i, onMark: false, lookup),
                5 => MarkOnLigature(o, i),
                6 => Mark(o, i, onMark: true, lookup),
                7 => Chain(lookup, o, i, depth, chained: false, ref next),
                8 => Chain(lookup, o, i, depth, chained: true, ref next),
                _ => false,
            };
            if (done) return true;
        }
        return false;
    }

    /// <summary>Adds a value record: a place, and a change of the advance. Vertical advances and device tables are passed over.</summary>
    private int Value(int at, int format, int i)
    {
        ShapingGlyph g = buffer.Glyphs[i];
        if ((format & 1) != 0) { g.OffsetX += _t.I16(at); at += 2; }
        if ((format & 2) != 0) { g.OffsetY += _t.I16(at); at += 2; }
        if ((format & 4) != 0) g.Advance += _t.I16(at);
        buffer.Glyphs[i] = g;
        return at;
    }

    private static int Size(int format) => System.Numerics.BitOperations.PopCount((uint)format & 0xFF) * 2;

    private bool Single(int o, int i)
    {
        int covered = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i)), format = _t.U16(o + 4);
        if (covered < 0) return false;
        if (_t.U16(o) == 1) Value(o + 6, format, i);
        else if (covered < _t.U16(o + 6)) Value(o + 8 + covered * Size(format), format, i);
        else return false;
        return true;
    }

    private bool Pair(ShapingTable.Lookup lookup, int o, int i, ref int next)
    {
        int first = buffer.GlyphAt(i), covered = table.Covered(o + _t.U16(o + 2), first);
        if (covered < 0) return false;
        int j = buffer.Next(lookup, i);
        if (j < 0) return false;
        int second = buffer.GlyphAt(j), format1 = _t.U16(o + 4), format2 = _t.U16(o + 6), size1 = Size(format1), size2 = Size(format2), at = -1;
        if (_t.U16(o) == 1)
        {
            if (covered >= _t.U16(o + 8)) return false;
            int set = o + _t.U16(o + 10 + covered * 2), low = 0, high = _t.U16(set) - 1, record = 2 + size1 + size2;
            while (low <= high)
            {
                int middle = (low + high) / 2, g = _t.U16(set + 2 + middle * record);
                if (g == second) { at = set + 4 + middle * record; break; }
                if (g < second) low = middle + 1; else high = middle - 1;
            }
            if (at < 0) return false;
        }
        else
        {
            int class1 = table.ClassOf(o + _t.U16(o + 8), first), class2 = table.ClassOf(o + _t.U16(o + 10), second), count2 = _t.U16(o + 14);
            if (class1 >= _t.U16(o + 12) || class2 >= count2) return false;
            at = o + 16 + (class1 * count2 + class2) * (size1 + size2);
        }
        Value(at, format1, i);
        Value(at + size1, format2, j);
        next = format2 != 0 ? j + 1 : j;
        return true;
    }

    private (int X, int Y) Anchor(int at) => (_t.I16(at + 2), _t.I16(at + 4));

    /// <summary>Joins a letter to the one before it, where that one's stroke ends: how Nastaliq and Amiri slope their words.</summary>
    private bool Cursive(ShapingTable.Lookup lookup, int o, int i)
    {
        int covered = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i));
        if (covered < 0 || covered >= _t.U16(o + 4) || _t.U16(o + 6 + covered * 4) is 0) return false;
        int entry = o + _t.U16(o + 6 + covered * 4), j = buffer.Previous(lookup, i);
        if (j < 0) return false;
        int before = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(j));
        if (before < 0 || before >= _t.U16(o + 4) || _t.U16(o + 8 + before * 4) is 0) return false;
        (int entryX, int entryY) = Anchor(entry);
        (int exitX, int exitY) = Anchor(o + _t.U16(o + 8 + before * 4));
        ShapingGlyph left = buffer.Glyphs[i], right = buffer.Glyphs[j];
        int moved = exitX + right.OffsetX;
        right.Advance -= moved;
        right.OffsetX -= moved;
        left.Advance = entryX + left.OffsetX;
        // The one whose height follows the other's: with the flag, the last letter stands on the line.
        if ((lookup.Flags & 1) != 0) (right.Attached, right.Cursive, right.OffsetY) = (i - j, true, entryY - exitY);
        else (left.Attached, left.Cursive, left.OffsetY) = (j - i, true, exitY - entryY);
        if ((lookup.Flags & 1) != 0 && left.Cursive && left.Attached == j - i) left.Attached = 0;
        if ((lookup.Flags & 1) == 0 && right.Cursive && right.Attached == i - j) right.Attached = 0;
        (buffer.Glyphs[i], buffer.Glyphs[j]) = (left, right);
        return true;
    }

    /// <summary>Sets a mark on the letter before it, or on the mark before it.</summary>
    private bool Mark(int o, int i, bool onMark, ShapingTable.Lookup lookup)
    {
        int mark = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i));
        if (mark < 0) return false;
        int j;
        if (onMark)
        {
            j = buffer.Previous(lookup, i);
            if (j < 0 || buffer.Glyphs[j].Class != 3 || !SamePart(buffer.Glyphs[i], buffer.Glyphs[j])) return false;
        }
        else j = Base(i, o + _t.U16(o + 4));
        if (j < 0) return false;
        int placed = table.Covered(o + _t.U16(o + 4), buffer.GlyphAt(j)), classes = _t.U16(o + 6), bases = o + _t.U16(o + 10);
        if (placed < 0 || placed >= _t.U16(bases)) return false;
        return Hang(o, i, j, mark, classes, bases, bases + 2 + placed * classes * 2);
    }

    private bool MarkOnLigature(int o, int i)
    {
        int mark = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i)), j = mark < 0 ? -1 : Base(i);
        if (j < 0) return false;
        int placed = table.Covered(o + _t.U16(o + 4), buffer.GlyphAt(j)), classes = _t.U16(o + 6), ligatures = o + _t.U16(o + 10);
        if (placed < 0 || placed >= _t.U16(ligatures)) return false;
        int ligature = ligatures + _t.U16(ligatures + 2 + placed * 2), parts = _t.U16(ligature);
        if (parts == 0) return false;
        ShapingGlyph on = buffer.Glyphs[j], own = buffer.Glyphs[i];
        int part = on.LigatureId != 0 && on.LigatureId == own.LigatureId && own.LigaturePart > 0 ? Math.Min(parts, own.LigaturePart) - 1 : parts - 1;
        return Hang(o, i, j, mark, classes, ligature, ligature + 2 + part * classes * 2);
    }

    private bool Hang(int o, int i, int j, int mark, int classes, int anchors, int row)
    {
        int marks = o + _t.U16(o + 8);
        if (mark >= _t.U16(marks)) return false;
        int kind = _t.U16(marks + 2 + mark * 4);
        if (kind >= classes || _t.U16(row + kind * 2) is not (not 0 and int offset)) return false;
        (int baseX, int baseY) = Anchor(anchors + offset);
        (int markX, int markY) = Anchor(marks + _t.U16(marks + 4 + mark * 4));
        ShapingGlyph g = buffer.Glyphs[i];
        (g.OffsetX, g.OffsetY, g.Attached, g.Cursive) = (baseX - markX, baseY - markY, j - i, false);
        buffer.Glyphs[i] = g;
        return true;
    }

    /// <summary>
    /// The letter or ligature a mark belongs to: the nearest before it that is no mark. Where a font has divided a letter
    /// into several glyphs, such as a lam and the stroke that joins it to the next letter, the later ones are passed over
    /// unless the subtable has a place for the mark on them (<paramref name="letters"/> is its coverage of letters): the
    /// mark is then on the first.
    /// </summary>
    private int Base(int i, int letters = -1)
    {
        for (i--; i >= 0; i--)
        {
            ShapingGlyph g = buffer.Glyphs[i];
            if (g.Class == 3) continue;
            if (letters < 0 || g.Sequence == 0 || i == 0 || table.Covered(letters, g.Glyph) >= 0) return i;
            ShapingGlyph before = buffer.Glyphs[i - 1];
            if (before.Class == 3 || before.LigatureId != g.LigatureId || before.Sequence != g.Sequence - 1) return i;
        }
        return -1;
    }

    /// <summary>Marks on different parts of a ligature do not stack.</summary>
    private static bool SamePart(ShapingGlyph a, ShapingGlyph b) =>
        a.LigatureId == b.LigatureId ? a.LigatureId == 0 || a.LigaturePart == b.LigaturePart
        : a.LigatureId > 0 && a.LigaturePart == 0 || b.LigatureId > 0 && b.LigaturePart == 0;

    private bool Chain(ShapingTable.Lookup lookup, int o, int i, int depth, bool chained, ref int next)
    {
        Span<int> places = stackalloc int[ShapingBuffer.LongestMatch];
        if (depth >= MaxDepth || buffer.Context(table, lookup, o, i, chained, places) is not { } rule) return false;
        for (int a = 0; a < rule.ActionCount && buffer.Budget-- > 0; a++)
        {
            int place = _t.U16(rule.Actions + a * 4), unused = 0;
            if (place < rule.Count && table.Read(_t.U16(rule.Actions + a * 4 + 2)) is { } inner) At(inner, places[place], depth + 1, ref unused);
        }
        next = places[rule.Count - 1] + 1;
        return true;
    }

    /// <summary>Adds up what glyphs hang from: a mark on a mark on a letter moves with the letter.</summary>
    public static void Settle(List<ShapingGlyph> glyphs)
    {
        var done = new bool[glyphs.Count];
        var chain = new List<int>();
        for (int i = 0; i < glyphs.Count; i++)
        {
            // From the glyph that hangs from none back to this one, without recursion: a chain may be as long as the text.
            chain.Clear();
            for (int at = i; !done[at]; at += glyphs[at].Attached)
            {
                done[at] = true;
                chain.Add(at);
                if (glyphs[at].Attached == 0 || at + glyphs[at].Attached < 0 || at + glyphs[at].Attached >= glyphs.Count) break;
            }
            for (int k = chain.Count - 1; k >= 0; k--)
            {
                ShapingGlyph g = glyphs[chain[k]];
                int from = chain[k] + g.Attached;
                if (g.Attached == 0 || from < 0 || from >= glyphs.Count) continue;
                g.OffsetY += glyphs[from].OffsetY;
                if (!g.Cursive)
                {
                    g.OffsetX += glyphs[from].OffsetX;
                    // Right to left: the letter stands to the right, past the advances of what is between and of the mark itself.
                    for (int m = from + 1; m <= chain[k]; m++) g.OffsetX += glyphs[m].Advance;
                }
                glyphs[chain[k]] = g;
            }
        }
    }
}
