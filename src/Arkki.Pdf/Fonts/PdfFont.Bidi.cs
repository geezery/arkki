using System.Text;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

// Text that has Hebrew or Arabic in it: put in the order it is seen in, its letters shaped, and drawn with the marks in
// their places. Text without either never comes here, so it is written as it always was.
public sealed partial class PdfFont
{
    private const int MostShapes = 4096;
    private readonly Dictionary<string, Shape> _shapes = new(StringComparer.Ordinal);
    private string? _shapedIn; // the document's language when it was last looked at
    private uint _language;
    private IReadOnlyDictionary<int, int>? _local;

    private sealed record Shape(List<PlacedGlyph> Glyphs, long Advance);

    /// <summary>A stretch of text of one direction, in the order the stretches are seen from the left.</summary>
    private readonly record struct Stretch(int Start, int Length, bool RightToLeft);

    /// <summary>The width of text whose direction is known: a stretch that the layout has cut out of a line.</summary>
    internal double Width(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures, bool rightToLeft)
    {
        if (rightToLeft) return ShapeOf(text).Advance * _scale * size;
        return WidthOfPlain(Seen(text), size, kerning, ligatures);
    }

    /// <summary>
    /// Writes the text with the operators that show it. A direction is given for a stretch cut out of a line; without one
    /// the text is a paragraph of its own, which runs the way its first letter does.
    /// </summary>
    internal void Show(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures, ByteBuf b, bool? rightToLeft = null)
    {
        if (rightToLeft is { } known) ShowStretch(text, known, size, kerning, ligatures, b);
        else if (!BidiText.Needed(text)) ShowPlain(text, kerning, ligatures, b);
        else
        {
            bool first = true;
            foreach (Stretch s in Stretches(text))
            {
                if (!first) b.Sp();
                first = false;
                ShowStretch(text.Slice(s.Start, s.Length), s.RightToLeft, size, kerning, ligatures, b);
            }
        }
    }

    private void ShowPlain(ReadOnlySpan<char> text, bool kerning, bool ligatures, ByteBuf b)
    {
        if (kerning || ligatures) { EncodeShaped(text, kerning, ligatures, b); return; }
        Encode(text, b);
        b.Ascii(" Tj");
    }

    private void ShowStretch(ReadOnlySpan<char> text, bool rightToLeft, double size, bool kerning, bool ligatures, ByteBuf b)
    {
        if (rightToLeft) ShowShape(text, ShapeOf(text), size, b);
        else ShowPlain(Seen(text), kerning, ligatures, b);
    }

    private double WidthOfPlain(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures)
    {
        if (kerning || ligatures) return WidthOfShaped(text, size, kerning, ligatures);
        IReadOnlyDictionary<int, int>? local = LocalForms();
        long units = 0;
        foreach (Rune r in text.EnumerateRunes()) units += Face.Advance(GlyphOf(r.Value, local));
        return units * _scale * size;
    }

    /// <summary>
    /// The glyphs the document's language draws in place of the font's usual ones; null, as nearly always, when there
    /// are none. A font may keep forms for one language, as for the digits of Urdu, and the document says which it is
    /// written in. The language may be set at any time, so it is looked at whenever text is measured or drawn.
    /// </summary>
    private IReadOnlyDictionary<int, int>? LocalForms()
    {
        string? language = _document?.Language;
        if (ReferenceEquals(language, _shapedIn)) return _local;
        _shapedIn = language;
        if (OpenTypeLayout.LanguageSystem(language) is var system && system == _language) return _local;
        _language = system;
        _shapes.Clear();
        return _local = Face.LocalForms(system);
    }

    /// <summary>The glyph of a character: the font's, or the one the language has for it.</summary>
    private int GlyphOf(int codePoint, IReadOnlyDictionary<int, int>? local)
    {
        int glyph = Face.GlyphIndex(codePoint);
        return local is not null && local.TryGetValue(glyph, out int own) ? own : glyph;
    }

    private double WidthOfMixed(ReadOnlySpan<char> text, double size, bool kerning, bool ligatures)
    {
        double width = 0;
        foreach (Stretch s in Stretches(text)) width += Width(text.Slice(s.Start, s.Length), size, kerning, ligatures, s.RightToLeft);
        return width;
    }

    private static List<Stretch> Stretches(ReadOnlySpan<char> text)
    {
        byte[] levels = BidiText.Levels(text, BidiText.BaseLevel(text));
        var starts = new List<int>();
        for (int i = 0; i < levels.Length; i++) if (i == 0 || levels[i] != levels[i - 1]) starts.Add(i);
        var stretches = new List<Stretch>(starts.Count);
        foreach (int k in BidiText.VisualOrder([.. starts.Select(i => levels[i])]))
        {
            int end = k + 1 < starts.Count ? starts[k + 1] : text.Length;
            stretches.Add(new Stretch(starts[k], end - starts[k], (levels[starts[k]] & 1) == 1));
        }
        return stretches;
    }

    /// <summary>The text without the characters that only steer how text is set, such as a direction mark.</summary>
    private static ReadOnlySpan<char> Seen(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (!RightToLeftShaper.IsUnseen(c)) continue;
            var seen = new StringBuilder(text.Length);
            foreach (char d in text) if (!RightToLeftShaper.IsUnseen(d)) seen.Append(d);
            return seen.ToString();
        }
        return text;
    }

    private Shape ShapeOf(ReadOnlySpan<char> text)
    {
        LocalForms();
        // Layout measures each word several times before it draws it.
        var lookup = _shapes.GetAlternateLookup<ReadOnlySpan<char>>();
        if (lookup.TryGetValue(text, out Shape? known)) return known;
        List<PlacedGlyph> glyphs = RightToLeftShaper.Shape(Face, text, _language);
        long advance = 0;
        foreach (PlacedGlyph g in glyphs) advance += g.Advance;
        var shape = new Shape(glyphs, advance);
        if (_shapes.Count >= MostShapes) _shapes.Clear();
        lookup[text] = shape;
        return shape;
    }

    private void ShowShape(ReadOnlySpan<char> text, Shape shape, double size, ByteBuf b)
    {
        List<PlacedGlyph> glyphs = shape.Glyphs;
        // Where the next glyph belongs, and where the viewer would put it, in design units from the start.
        long pen = 0, viewer = 0;
        int rise = 0;
        bool open = false, inString = false, any = false;
        for (int i = 0; i < glyphs.Count;)
        {
            int end = i + 1;
            while (end < glyphs.Count && glyphs[end].Start == glyphs[i].Start) end++;
            bool told = Tell(text.Slice(glyphs[i].Start, glyphs[i].Length), glyphs, i, end);
            if (!told)
            {
                Close();
                if (any) b.Sp();
                b.Ascii("/Span << /ActualText <FEFF");
                foreach (char c in Seen(text.Slice(glyphs[i].Start, glyphs[i].Length))) b.Hex16(c);
                b.Ascii("> >> BDC");
                any = true;
            }
            for (; i < end; i++)
            {
                PlacedGlyph g = glyphs[i];
                if (g.Glyph == 0) Missing(g.CodePoint);
                if (g.OffsetY != rise)
                {
                    Close();
                    if (any) b.Sp();
                    b.Num((rise = g.OffsetY) * _scale * size).Ascii(" Ts");
                    any = true;
                }
                if (!open)
                {
                    if (any) b.Sp();
                    b.Byte((byte)'[');
                    open = any = true;
                }
                Move(pen + g.OffsetX);
                if (!inString) b.Byte((byte)'<');
                inString = true;
                b.Hex16(g.Glyph);
                viewer += Face.Advance(g.Glyph);
                pen += g.Advance;
            }
            if (told) continue;
            Close();
            b.Ascii(" EMC");
        }
        if (viewer != pen)
        {
            if (!open) b.Ascii(any ? " [" : "[");
            open = any = true;
            Move(pen);
        }
        Close();
        if (rise != 0) b.Ascii(" 0 Ts");
        if (!any) b.Ascii("<> Tj"); // only characters that are not seen

        void Move(long to)
        {
            if (viewer == to) return;
            if (inString) b.Byte((byte)'>');
            inString = false;
            b.Sp().Num((viewer - to) * 1000.0 * _scale).Sp();
            viewer = to;
        }

        void Close()
        {
            if (inString) b.Byte((byte)'>');
            if (open) b.Ascii("] TJ");
            open = inString = false;
        }
    }

    /// <summary>
    /// Records what the glyphs of a cluster stand for, and tells whether a reader gets the cluster's text from them. A dot
    /// that is part of many letters, or a glyph met before as another letter, does not say it; the text is then written
    /// beside the glyphs.
    /// </summary>
    private bool Tell(ReadOnlySpan<char> cluster, List<PlacedGlyph> glyphs, int from, int to)
    {
        ReadOnlySpan<char> seen = Seen(cluster);
        string text = seen.ToString();
        if (to - from == 1 && glyphs[from] is { Glyph: not 0 } only && text.Length > 0)
        {
            int point = text.EnumerateRunes().First().Value;
            // A bracket drawn as its mirror image is told as what it looks like: a reader turns it back with the line.
            if (only.CodePoint != point && UnicodeRanges.MirrorOf(point) == only.CodePoint) return _used.TryAdd(only.Glyph, only.CodePoint) || _used[only.Glyph] == only.CodePoint;
            if (_used.TryAdd(only.Glyph, point))
            {
                if (char.ConvertFromUtf32(point) != text) (_ligatures ??= [])[only.Glyph] = text;
                return true;
            }
            return (_ligatures?.GetValueOrDefault(only.Glyph) ?? char.ConvertFromUtf32(_used[only.Glyph])) == text;
        }
        for (int i = from; i < to; i++) if (glyphs[i].Glyph != 0) _used.TryAdd(glyphs[i].Glyph, glyphs[i].CodePoint);
        return text.Length == 0 || to - from == 1;
    }
}
