using System.Globalization;
using System.Text;

namespace Arkki.Pdf.Fonts;

/// <summary>A glyph ready to be drawn: its place and advance in design units, and the characters its cluster stands for.</summary>
internal readonly record struct PlacedGlyph(int Glyph, int CodePoint, int Advance, int OffsetX, int OffsetY, int Start, int Length);

/// <summary>
/// Shapes a run of text that is written from right to left, Hebrew or Arabic: letters take the form their neighbours ask
/// for, the font's required and standard ligatures and contextual forms are made, and marks are set on their letters. It
/// follows the order the OpenType specification gives for these scripts. The result is in the order of drawing, from
/// left to right.
/// </summary>
internal static class RightToLeftShaper
{
    // The features in the order they are applied; those of one stage are applied together, lookup by lookup.
    private static readonly uint[][] ArabicBefore = [Tags("stch"), Tags("ccmp", "locl")];
    private static readonly (uint Feature, JoiningForm Form)[] Forms =
        [(Tag("isol"), JoiningForm.Isolated), (Tag("fina"), JoiningForm.Final), (Tag("medi"), JoiningForm.Medial), (Tag("init"), JoiningForm.Initial)];
    private static readonly uint[][] ArabicAfter = [Tags("rlig"), Tags("calt"), Tags("liga", "clig", "rclt", "mset", "mark", "mkmk", "curs", "kern")];
    private static readonly uint[][] Plain = [Tags("ccmp", "locl", "rlig", "calt", "clig", "liga", "rclt", "mark", "mkmk", "curs", "kern")];
    private static readonly uint[] Positions = Tags("curs", "dist", "kern", "mark", "mkmk");
    private static readonly uint Arabic = Tag("arab"), Hebrew = Tag("hebr");

    private static uint Tag(string name) => (uint)(name[0] << 24 | name[1] << 16 | name[2] << 8 | name[3]);
    private static uint[] Tags(params string[] names) => [.. names.Select(Tag)];

    /// <summary>
    /// Shapes the text. <paramref name="language"/> is the language system the font is asked for
    /// (<see cref="OpenTypeLayout.LanguageSystem"/>), 0 for the forms it draws when it is told no language.
    /// </summary>
    public static List<PlacedGlyph> Shape(TrueTypeFont face, ReadOnlySpan<char> text, uint language = 0)
    {
        // The text is shaped in stretches, each by itself:
        // - a word, and the spaces between two. Some fonts move letters by what stands on the other side of a space; a
        //   word must measure the same alone and in a line, for lines are broken by the widths of their words;
        // - Hebrew and Arabic apart. A font has lookups for each script, and Arabic letters join only by their own.
        var stretches = new List<(int Start, int End, bool? Hebrew)>();
        bool? hebrew = null;
        for (int i = 0, start = 0; i <= text.Length; i++)
        {
            bool? here = i == text.Length ? null : IsHebrew(text[i]) ? true : IsArabic(text[i]) ? false : null;
            bool ends = i == text.Length || i > start && ((text[i] == ' ') != (text[i - 1] == ' ') || here is not null && hebrew is not null && here != hebrew);
            if (ends && i > start)
            {
                stretches.Add((start, i, hebrew));
                (start, hebrew) = (i, null);
            }
            hebrew = here ?? hebrew;
        }
        if (stretches.Count <= 1) return Shape(face, text, stretches.Count == 1 ? stretches[0].Hebrew : null, language);
        // In the order of drawing, from left to right, what is read later comes first.
        var all = new List<PlacedGlyph>(text.Length);
        for (int k = stretches.Count - 1; k >= 0; k--)
        {
            var (from, to, script) = stretches[k];
            foreach (PlacedGlyph g in Shape(face, text[from..to], script, language)) all.Add(g with { Start = g.Start + from });
        }
        return all;
    }

    private static bool IsHebrew(char c) => c is >= '\u0590' and <= '\u05FF' or >= '\uFB1D' and <= '\uFB4F';
    private static bool IsArabic(char c) => c is >= '\u0600' and <= '\u08FF' or >= '\uFB50' and <= '\uFEFC';

    /// <summary>Shapes a stretch of one script: <paramref name="hebrew"/> is null for one with no letter of either, such as a sign by itself.</summary>
    private static List<PlacedGlyph> Shape(TrueTypeFont face, ReadOnlySpan<char> text, bool? hebrew, uint language)
    {
        ShapingTables tables = face.Shaping;
        bool arabic = hebrew != true;
        var buffer = new ShapingBuffer(tables.Classes) { JoinersPart = arabic };
        // A sign that stands alone, the sheqel after an amount, has no letters to say which script's rules give it the
        // form of the language: it is looked up as it is for text that is not shaped.
        Fill(buffer, face, text, hebrew is null ? face.LocalForms(language) : null);
        List<ShapingGlyph> glyphs = buffer.Glyphs;
        uint script = arabic ? Arabic : Hebrew;
        buffer.Budget = (int)Math.Min(20_000_000, 20_000 + glyphs.Count * 4_000L);

        if (tables.Substitution is { } gsub)
        {
            var substitution = new GlyphSubstitution(gsub, buffer);
            if (arabic)
            {
                Join(glyphs);
                foreach (uint[] stage in ArabicBefore) Stage(stage, null);
                foreach ((uint feature, JoiningForm form) in Forms) Stage([feature], g => g.Form == form);
                foreach (uint[] stage in ArabicAfter) Stage(stage, null);
            }
            else foreach (uint[] stage in Plain) Stage(stage, null);

            void Stage(uint[] features, Func<ShapingGlyph, bool>? applies)
            {
                foreach (int lookup in features.SelectMany(f => gsub.Lookups(script, f, language)).Distinct().Order()) substitution.Apply(lookup, applies);
            }
        }

        // What only steers the shaping, such as a joiner, is not drawn. Its characters go with a neighbour.
        glyphs.RemoveAll(g => IsUnseen(g.CodePoint));
        for (int i = 0; i < glyphs.Count; i++) glyphs[i] = glyphs[i] with { Advance = face.Advance(glyphs[i].Glyph) };
        if (tables.Positioning is { } gpos)
        {
            buffer.Budget = (int)Math.Min(20_000_000, 20_000 + glyphs.Count * 4_000L);
            var positioning = new GlyphPositioning(gpos, buffer);
            foreach (int lookup in Positions.SelectMany(f => gpos.Lookups(script, f, language)).Distinct().Order()) positioning.Apply(lookup);
        }
        for (int i = 0; i < glyphs.Count; i++) if (glyphs[i].Class == 3) glyphs[i] = glyphs[i] with { Advance = 0 };
        GlyphPositioning.Settle(glyphs);
        return Placed(glyphs, text.Length);
    }

    /// <summary>True for a character that has no shape of its own: joiners, direction marks and other format characters.</summary>
    public static bool IsUnseen(int codePoint) =>
        codePoint is >= 0x200B and <= 0x200F or >= 0x202A and <= 0x202E or >= 0x2060 and <= 0x206F or 0x061C or 0x034F or 0xFEFF or >= 0xFE00 and <= 0xFE0F;

    private static void Fill(ShapingBuffer buffer, TrueTypeFont face, ReadOnlySpan<char> text, IReadOnlyDictionary<int, int>? local)
    {
        List<ShapingGlyph> glyphs = buffer.Glyphs;
        int at = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            int start = at, point = r.Value;
            at += point == 0xFFFD ? 1 : r.Utf16SequenceLength;
            // A bracket opens towards what follows it, so here it is drawn as its mirror image.
            if (UnicodeRanges.MirrorOf(point) is var mirror && mirror != point && face.GlyphIndex(mirror) != 0) point = mirror;
            // A letter that is also a letter and a mark is taken apart when more marks follow, so that all its marks are
            // put in order together; below it becomes one letter again where it can.
            if (MarkOrder.Parts(point) is (not 0, _) parts && at < text.Length && MarkOrder.Sorts(text[at]) && face.GlyphIndex(parts.Letter) != 0 && face.GlyphIndex(parts.Mark) != 0)
            {
                glyphs.Add(new ShapingGlyph { CodePoint = parts.Letter, Cluster = start });
                point = parts.Mark;
            }
            glyphs.Add(new ShapingGlyph { CodePoint = point, Cluster = start });
        }
        MarkOrder.Sort(glyphs);
        int kept = 0, letter = -1;
        for (int i = 0; i < glyphs.Count; i++)
        {
            ShapingGlyph g = glyphs[i];
            bool mark = CharUnicodeInfo.GetUnicodeCategory(g.CodePoint) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;
            // A letter and its mark that Unicode also has as one letter, when the font has that one. A mark between the
            // two does not keep them apart unless it is of the mark's own kind: that is Unicode's rule for the same.
            if (g.Order != 0 && letter >= 0 && (letter == kept - 1 || glyphs[kept - 1].Order < g.Order)
                && MarkOrder.Whole(glyphs[letter].CodePoint, g.CodePoint) is not 0 and int whole && face.GlyphIndex(whole) is not 0 and int one)
            {
                glyphs[letter] = glyphs[letter] with { CodePoint = whole, Glyph = one, Class = Kind(one, false) };
                continue;
            }
            if (g.Order == 0) letter = kept;
            g.Glyph = face.GlyphIndex(g.CodePoint);
            if (local is not null && local.TryGetValue(g.Glyph, out int own)) g.Glyph = own;
            g.Class = Kind(g.Glyph, mark);
            glyphs[kept++] = g;
        }
        glyphs.RemoveRange(kept, glyphs.Count - kept);

        byte Kind(int glyph, bool mark) => (byte)(buffer.Classes.HasClasses ? buffer.Classes.ClassOf(glyph) : mark ? 3 : 1);
    }

    /// <summary>Chooses each letter's form by whether it joins the letters before and after it.</summary>
    private static void Join(List<ShapingGlyph> glyphs)
    {
        int previous = -1;
        bool joinsOn = false; // the letter before reaches out to the next one
        for (int i = 0; i < glyphs.Count; i++)
        {
            char type = UnicodeRanges.JoiningOf(glyphs[i].CodePoint);
            if (type == 'T') continue;
            bool joined = joinsOn && type is 'D' or 'R' or 'C' && joinsOn;
            if (joined && previous >= 0 && glyphs[previous] is var before && before.Form != JoiningForm.None)
                glyphs[previous] = before with { Form = before.Form == JoiningForm.Final ? JoiningForm.Medial : JoiningForm.Initial };
            if (type is 'D' or 'R' or 'L') glyphs[i] = glyphs[i] with { Form = joined ? JoiningForm.Final : JoiningForm.Isolated };
            joinsOn = type is 'D' or 'L' or 'C';
            previous = i;
        }
    }

    /// <summary>The glyphs in drawing order, each with the stretch of text its cluster takes.</summary>
    private static List<PlacedGlyph> Placed(List<ShapingGlyph> glyphs, int length)
    {
        var placed = new List<PlacedGlyph>(glyphs.Count);
        // Clusters go forward in the text: a glyph that was moved belongs to the earliest of those it crossed.
        int end = length;
        for (int i = glyphs.Count - 1; i >= 0; i--)
            if (i + 1 < glyphs.Count && glyphs[i].Cluster > glyphs[i + 1].Cluster) glyphs[i] = glyphs[i] with { Cluster = glyphs[i + 1].Cluster };
        if (glyphs.Count > 0 && glyphs[0].Cluster > 0)
            for (int i = 0, first = glyphs[0].Cluster; i < glyphs.Count && glyphs[i].Cluster == first; i++) glyphs[i] = glyphs[i] with { Cluster = 0 };
        for (int i = glyphs.Count - 1; i >= 0; i--)
        {
            ShapingGlyph g = glyphs[i];
            if (i + 1 < glyphs.Count && glyphs[i + 1].Cluster != g.Cluster) end = glyphs[i + 1].Cluster;
            placed.Add(new PlacedGlyph(g.Glyph, g.CodePoint, g.Advance, g.OffsetX, g.OffsetY, g.Cluster, end - g.Cluster));
        }
        return placed;
    }
}

/// <summary>The tables of a font that shaping right-to-left text needs; each is null when the font has none.</summary>
internal sealed record ShapingTables(GlyphClasses Classes, ShapingTable? Substitution, ShapingTable? Positioning);
