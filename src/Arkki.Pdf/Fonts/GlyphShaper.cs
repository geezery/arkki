using System.Text;

namespace Arkki.Pdf.Fonts;

/// <summary>One glyph of shaped text: the characters it stands for and the kerning between it and the next glyph.</summary>
internal struct ShapedGlyph
{
    /// <summary>The glyph id; 0 when the font has no glyph for the character.</summary>
    public int Glyph;
    /// <summary>The first character the glyph stands for, as a code point.</summary>
    public int CodePoint;
    /// <summary>Where the glyph's characters start in the text, and how many UTF-16 units they take.</summary>
    public int Start, Length;
    /// <summary>How many characters the glyph stands for; more than one for a ligature.</summary>
    public int Characters;
    /// <summary>Added to the glyph's advance, in design units: the kerning against the next glyph.</summary>
    public int Kern;
}

/// <summary>
/// Turns text into glyphs for one font with standard ligatures and pair kerning. This is all the shaping Arkki
/// does: left to right, one character at a time, which covers Latin, Greek and Cyrillic.
/// </summary>
internal static class GlyphShaper
{
    /// <summary><paramref name="local"/> has the glyphs a language draws in place of the font's usual ones, when it has any.</summary>
    public static List<ShapedGlyph> Shape(TrueTypeFont face, ReadOnlySpan<char> text, bool kerning, bool ligatures, IReadOnlyDictionary<int, int>? local = null)
    {
        var glyphs = new List<ShapedGlyph>(text.Length);
        int at = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            // A lone surrogate is read as one replacement character but still takes one unit of the text.
            int length = r.Value == 0xFFFD ? 1 : r.Utf16SequenceLength;
            int glyph = face.GlyphIndex(r.Value);
            if (local is not null && local.TryGetValue(glyph, out int own)) glyph = own;
            glyphs.Add(new ShapedGlyph { Glyph = glyph, CodePoint = r.Value, Start = at, Length = length, Characters = 1 });
            at += length;
        }
        uint script = OpenTypeLayout.ScriptOf(text);

        if (ligatures && face.Ligatures?.For(script) is { } lookups)
            foreach (Dictionary<ushort, Ligature[]> lookup in lookups) Substitute(glyphs, lookup);

        if (kerning && face.Kerning is { } pairs)
        {
            for (int i = 0; i + 1 < glyphs.Count; i++)
            {
                ShapedGlyph left = glyphs[i], right = glyphs[i + 1];
                // No kerning against a space: lines are measured word by word, and justified lines are drawn that way.
                if (IsSpace(left.CodePoint) || IsSpace(right.CodePoint) || left.Glyph == 0 || right.Glyph == 0) continue;
                left.Kern = pairs.Adjust(script, left.Glyph, right.Glyph);
                glyphs[i] = left;
            }
        }
        return glyphs;
    }

    private static bool IsSpace(int codePoint) => codePoint is ' ' or 0xA0;

    private static void Substitute(List<ShapedGlyph> glyphs, Dictionary<ushort, Ligature[]> lookup)
    {
        int write = 0;
        for (int read = 0; read < glyphs.Count; write++)
        {
            ShapedGlyph glyph = glyphs[read];
            int taken = 1;
            if (glyph.Glyph != 0 && lookup.TryGetValue((ushort)glyph.Glyph, out Ligature[]? candidates))
            {
                foreach (Ligature candidate in candidates)
                {
                    if (!Matches(glyphs, read + 1, candidate.Rest)) continue;
                    taken = candidate.Rest.Length + 1;
                    for (int k = 1; k < taken; k++)
                    {
                        glyph.Length += glyphs[read + k].Length;
                        glyph.Characters += glyphs[read + k].Characters;
                    }
                    glyph.Glyph = candidate.Glyph;
                    break;
                }
            }
            glyphs[write] = glyph;
            read += taken;
        }
        glyphs.RemoveRange(write, glyphs.Count - write);
    }

    private static bool Matches(List<ShapedGlyph> glyphs, int at, ushort[] rest)
    {
        if (at + rest.Length > glyphs.Count) return false;
        for (int k = 0; k < rest.Length; k++)
            if (glyphs[at + k].Glyph != rest[k]) return false;
        return true;
    }
}
