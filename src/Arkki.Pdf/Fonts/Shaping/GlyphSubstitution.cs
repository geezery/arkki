namespace Arkki.Pdf.Fonts;

/// <summary>Applies the lookups of a GSUB table: the forms of joined letters, ligatures, and what depends on the neighbours.</summary>
internal sealed class GlyphSubstitution(ShapingTable table, ShapingBuffer buffer)
{
    private const int MaxDepth = 6, MaxGrowth = 32;
    private readonly TableReader _t = table.Table;
    private readonly int _most = Math.Max(1024, buffer.Glyphs.Count * MaxGrowth);

    /// <summary>Applies one lookup over the text, to the glyphs <paramref name="applies"/> picks.</summary>
    public void Apply(int index, Func<ShapingGlyph, bool>? applies)
    {
        if (table.Read(index) is not { } lookup) return;
        if (lookup.Type == 8)
        {
            for (int i = buffer.Glyphs.Count - 1; i >= 0; i--)
                if (!buffer.Skips(lookup, i) && (applies is null || applies(buffer.Glyphs[i]))) Reverse(lookup, i);
            return;
        }
        for (int i = 0; i < buffer.Glyphs.Count && buffer.Budget > 0;)
        {
            int at = i, next = i + 1;
            if (!buffer.Skips(lookup, i) && (applies is null || applies(buffer.Glyphs[i]))) At(lookup, i, 0, ref next);
            i = Math.Max(next, at);
            if (i == at) buffer.Budget--; // a glyph was deleted: what took its place is looked at, and that must come to an end
        }
    }

    /// <summary>Applies a lookup at one glyph; <paramref name="next"/> becomes the first glyph after what it changed.</summary>
    private bool At(ShapingTable.Lookup lookup, int i, int depth, ref int next)
    {
        foreach (int o in lookup.Subtables)
        {
            if (buffer.Budget-- <= 0) return false;
            bool done = lookup.Type switch
            {
                1 => Single(o, i),
                2 => Multiple(o, i, ref next),
                4 => Ligate(lookup, o, i, ref next),
                5 => Chain(lookup, o, i, depth, chained: false, ref next),
                6 => Chain(lookup, o, i, depth, chained: true, ref next),
                _ => false, // alternates are for a person to choose
            };
            if (done) return true;
        }
        return false;
    }

    private bool Single(int o, int i)
    {
        int glyph = buffer.GlyphAt(i), covered = table.Covered(o + _t.U16(o + 2), glyph);
        if (covered < 0) return false;
        if (_t.U16(o) == 1) buffer.SetGlyph(i, (glyph + _t.I16(o + 4)) & 0xFFFF);
        else if (covered < _t.U16(o + 4)) buffer.SetGlyph(i, _t.U16(o + 6 + covered * 2));
        else return false;
        return true;
    }

    private bool Multiple(int o, int i, ref int next)
    {
        int covered = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i));
        if (covered < 0 || covered >= _t.U16(o + 4)) return false;
        int sequence = o + _t.U16(o + 6 + covered * 2), count = _t.U16(sequence);
        if (buffer.Glyphs.Count + count > _most) { buffer.Budget = 0; return false; }
        if (count == 0) { buffer.Glyphs.RemoveAt(i); next = i; return true; }
        ShapingGlyph first = buffer.Glyphs[i];
        // The glyphs remember that they were one, unless they are part of a ligature, which already says where its marks go.
        for (int k = 1; k < count; k++) buffer.Glyphs.Insert(i + k, first with { Sequence = first.LigatureId == 0 ? k : first.Sequence });
        if (first.LigatureId == 0) buffer.Glyphs[i] = first with { Sequence = 0 };
        for (int k = 0; k < count; k++) buffer.SetGlyph(i + k, _t.U16(sequence + 2 + k * 2), first.Class == 2 ? 1 : 0);
        next = i + count;
        return true;
    }

    private bool Ligate(ShapingTable.Lookup lookup, int o, int i, ref int next)
    {
        int covered = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i));
        if (covered < 0 || covered >= _t.U16(o + 4)) return false;
        int set = o + _t.U16(o + 6 + covered * 2), count = _t.U16(set);
        Span<int> places = stackalloc int[ShapingBuffer.LongestMatch];
        for (int n = 0; n < count && buffer.Budget-- > 0; n++)
        {
            int ligature = set + _t.U16(set + 2 + n * 2), parts = _t.U16(ligature + 2);
            if (!buffer.Input(lookup, i, parts, (k, g) => g == _t.U16(ligature + 4 + (k - 1) * 2), places)) continue;
            Join(places[..parts], _t.U16(ligature));
            next = i + 1;
            return true;
        }
        return false;
    }

    /// <summary>Makes one glyph of several. Marks that stood between them stay, and remember which part they were on.</summary>
    private void Join(ReadOnlySpan<int> places, int glyph)
    {
        List<ShapingGlyph> glyphs = buffer.Glyphs;
        int first = places[0];
        bool marks = true;
        foreach (int p in places) marks &= glyphs[p].Class == 3;
        ShapingGlyph whole = glyphs[first];
        whole.Sequence = 0;
        if (places.Length > 1)
        {
            int id = marks ? whole.LigatureId : buffer.NextLigature(), before = 0, lastId = 0;
            for (int k = 0; k < places.Length; k++)
            {
                int parts = Math.Max(1, glyphs[places[k]].LigatureParts), own = glyphs[places[k]].LigatureId;
                int end = k + 1 < places.Length ? places[k + 1] : places[k] + 1;
                if (!marks)
                {
                    for (int m = places[k] + 1; m < end; m++) Rename(m, own, before, parts);
                    if (k == places.Length - 1)
                        for (int m = end; m < glyphs.Count && own != 0 && glyphs[m].Class == 3 && glyphs[m].LigatureId == own; m++) Rename(m, own, before, parts);
                }
                before += parts;
                whole.Cluster = Math.Min(whole.Cluster, glyphs[places[k]].Cluster);
                lastId = id;
            }
            if (!marks) (whole.LigatureId, whole.LigatureParts, whole.LigaturePart) = (lastId, before, 0);

            void Rename(int m, int own, int ahead, int parts)
            {
                ShapingGlyph mark = glyphs[m];
                int part = own != 0 && mark.LigatureId == own && mark.LigaturePart > 0 ? Math.Min(mark.LigaturePart, parts) : parts;
                (mark.LigatureId, mark.LigaturePart) = (id, ahead + part);
                glyphs[m] = mark;
            }
        }
        glyphs[first] = whole;
        // Every glyph up to the last part belongs to one cluster now: a reader cannot take them apart.
        for (int m = first; m <= places[^1]; m++) glyphs[m] = glyphs[m] with { Cluster = whole.Cluster };
        for (int k = places.Length - 1; k > 0; k--) glyphs.RemoveAt(places[k]);
        buffer.SetGlyph(first, glyph, marks ? 3 : 2);
    }

    private bool Chain(ShapingTable.Lookup lookup, int o, int i, int depth, bool chained, ref int next)
    {
        Span<int> places = stackalloc int[ShapingBuffer.LongestMatch];
        if (depth >= MaxDepth || buffer.Context(table, lookup, o, i, chained, places) is not { } rule) return false;
        int count = rule.Count, end = places[count - 1] + 1;
        for (int a = 0; a < rule.ActionCount && buffer.Budget-- > 0; a++)
        {
            int place = _t.U16(rule.Actions + a * 4), index = _t.U16(rule.Actions + a * 4 + 2);
            if (place >= count || places[place] >= buffer.Glyphs.Count || table.Read(index) is not { } inner) continue;
            int length = buffer.Glyphs.Count, unused = 0, at = places[place];
            if (!At(inner, at, depth + 1, ref unused)) continue;
            int more = buffer.Glyphs.Count - length;
            if (more == 0) continue;
            // The places after the changed one move; those a ligature swallowed are gone.
            end = Math.Max(at + 1, end + more);
            if (more < 0)
            {
                int gone = Math.Min(-more, count - place - 1);
                for (int k = place + 1; k + gone < count; k++) places[k] = places[k + gone];
                count -= gone;
            }
            else
            {
                int added = Math.Min(more, ShapingBuffer.LongestMatch - count);
                for (int k = count - 1; k > place; k--) if (k + added < ShapingBuffer.LongestMatch) places[k + added] = places[k];
                for (int k = 1; k <= added; k++) places[place + k] = at + k;
                count += added;
                for (int k = place + added + 1; k < count; k++) places[k] += more;
                continue;
            }
            for (int k = place + 1; k < count; k++) places[k] = Math.Max(at + 1, places[k] + more);
        }
        next = end;
        return true;
    }

    private void Reverse(ShapingTable.Lookup lookup, int i)
    {
        foreach (int o in lookup.Subtables)
        {
            if (buffer.Budget-- <= 0) return;
            int covered = table.Covered(o + _t.U16(o + 2), buffer.GlyphAt(i));
            if (covered < 0) continue;
            int before = _t.U16(o + 4), p = o + 6 + before * 2, after = _t.U16(p), glyphs = p + 2 + after * 2;
            if (covered >= _t.U16(glyphs)
                || !buffer.Around(lookup, i, -1, before, (k, g) => table.Covered(o + _t.U16(o + 6 + k * 2), g) >= 0)
                || !buffer.Around(lookup, i, 1, after, (k, g) => table.Covered(o + _t.U16(p + 2 + k * 2), g) >= 0)) continue;
            buffer.SetGlyph(i, _t.U16(glyphs + 2 + covered * 2));
            return;
        }
    }
}
