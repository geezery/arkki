using System.Globalization;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>The outlines of a CFF font: its charstrings, small programs that draw (Adobe Technical Note 5177). Hints are not followed.</summary>
internal sealed class CffOutlines : GlyphProgram
{
    private readonly CffTable _font;
    private readonly CffNames? _names;
    private readonly EmbeddedTrueType? _around;
    private readonly Affine[] _matrices;
    private readonly Dictionary<int, int>? _cids;
    private readonly NamedGlyphs _named;

    private CffOutlines(CffTable font, ReadOnlyMemory<byte> table, EmbeddedTrueType? around)
    {
        (_font, _around) = (font, around);
        _names = CffNames.TryRead(table);
        _named = new NamedGlyphs(_names?.Glyphs ?? []);
        Affine? top = MatrixOf(font.Top);
        if (top is { } own) Scale = own;
        // In a CID-keyed font each part can have a matrix, on top of the font's when both are given.
        _matrices = [.. font.Fonts.Select(f => f.Dict is not null && MatrixOf(f.Dict) is { } part ? top is { } whole ? part.Then(whole) : part : Scale)];
        if (font.IsCidKeyed && !font.HasIdentityCharset) _cids = ReadCids(table.Span, font.Top.Integers(CffDict.Charset) is [int at] ? at : 0, font.CharStrings.Count);
    }

    public static CffOutlines? TryRead(ReadOnlyMemory<byte> table, EmbeddedTrueType? around) =>
        CffTable.TryRead(table) is { } font ? new(font, table, around) : null;

    public override Affine Matrix(int glyph) => glyph < _font.CharStrings.Count ? _matrices[_font.FontOf(glyph)] : Scale;

    public override int GlyphOfCode(int code) => _names is null ? 0
        : _names.Encoding is { } own ? (uint)code < 256 && own[code] is { } name ? _named.Of(name) : 0
        : (uint)code < 256 && SimpleEncodings.Standard[code] is { } text ? _named.OfText(text) : 0;

    public override int GlyphNamed(string name) => _named.Of(name);

    public override int GlyphOfText(string text) => _named.OfText(text) is > 0 and int glyph ? glyph
        : _around is not null && text.Length == 1 ? _around.GlyphOfCharacter(text[0]) : 0;

    public override int GlyphOfCid(int cid) => _cids is null ? cid : _cids.GetValueOrDefault(cid);

    private static Affine? MatrixOf(CffDict dict)
    {
        if (!dict.Has(CffDict.FontMatrix)) return null;
        double[] m = Reals(dict.Operands(CffDict.FontMatrix).Span);
        return m.Length == 6 && m[0] != 0 && m[3] != 0 ? new Affine(m[0], m[1], m[2], m[3], m[4], m[5]) : null;
    }

    /// <summary>The operands of an operator, real numbers among them, which are written a digit in half a byte.</summary>
    private static double[] Reals(ReadOnlySpan<byte> d)
    {
        var numbers = new List<double>();
        for (int i = 0; i < d.Length;)
        {
            int b = d[i++];
            if (b == 30)
            {
                var text = new System.Text.StringBuilder();
                for (bool end = false; !end && i < d.Length; i++)
                    foreach (int half in (int[])[d[i] >> 4, d[i] & 15])
                    {
                        if (half == 15) { end = true; break; }
                        text.Append(half switch { < 10 => ((char)('0' + half)).ToString(), 10 => ".", 11 => "E", 12 => "E-", 14 => "-", _ => "" });
                    }
                numbers.Add(double.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? v : 0);
            }
            else if (b == 28 && i + 1 < d.Length) { numbers.Add((short)(d[i] << 8 | d[i + 1])); i += 2; }
            else if (b == 29 && i + 3 < d.Length) { numbers.Add(d[i] << 24 | d[i + 1] << 16 | d[i + 2] << 8 | d[i + 3]); i += 4; }
            else if (b is >= 32 and <= 246) numbers.Add(b - 139);
            else if (b is >= 247 and <= 250 && i < d.Length) numbers.Add((b - 247) * 256 + d[i++] + 108);
            else if (b is >= 251 and <= 254 && i < d.Length) numbers.Add(-(b - 251) * 256 - d[i++] - 108);
            else return [];
        }
        return [.. numbers];
    }

    private static Dictionary<int, int> ReadCids(ReadOnlySpan<byte> t, int at, int glyphs)
    {
        var cids = new Dictionary<int, int>();
        int format = t[at++];
        for (int glyph = 1; glyph < glyphs;)
        {
            int first = CffTable.Number(t, at, 2), more = 0;
            at += 2;
            if (format > 0) { more = CffTable.Number(t, at, format); at += format; }
            for (int k = 0; k <= more && glyph < glyphs; k++) cids.TryAdd(first + k, glyph++);
        }
        return cids;
    }

    protected override Outline? Read(int glyph)
    {
        if ((uint)glyph >= (uint)_font.CharStrings.Count) return null;
        var run = new Type2Charstring(_font, _font.FontOf(glyph));
        if (!run.Draw(glyph)) return null;
        if (run.Accent is not var (dx, dy, letter, accent)) return run.Outline;
        // An accented letter made of two others, which are named by their places in the standard encoding.
        foreach (var (code, x, y) in new[] { (letter, 0.0, 0.0), (accent, dx, dy) })
        {
            int part = (uint)code < 256 && SimpleEncodings.Standard[code] is { } text ? _named.OfText(text) : 0;
            var other = new Type2Charstring(_font, _font.FontOf(part));
            if (part == 0 || !other.Draw(part)) return null;
            run.Outline.Append(other.Outline, new Affine(1, 0, 0, 1, x, y));
        }
        return run.Outline;
    }
}

/// <summary>Finds glyphs by their names, and by what the names stand for.</summary>
internal sealed class NamedGlyphs
{
    private readonly Dictionary<string, int> _names = new(StringComparer.Ordinal);
    private Dictionary<string, int>? _texts;

    public NamedGlyphs(IReadOnlyList<string> names)
    {
        for (int g = 0; g < names.Count; g++) _names.TryAdd(names[g], g);
    }

    public int Of(string name) => _names.GetValueOrDefault(name);

    public int OfText(string text)
    {
        if (_texts is null)
        {
            _texts = new(StringComparer.Ordinal);
            // The plain letter before its variants, which have a period in their names.
            foreach (var (name, glyph) in _names.OrderBy(n => n.Key.Contains('.')).ThenBy(n => n.Value))
                if (GlyphNames.ToText(name) is { Length: > 0 } t) _texts.TryAdd(t, glyph);
        }
        return _texts.TryGetValue(text, out int found) ? found : text == "\u00A0" ? _names.GetValueOrDefault("space") : 0;
    }
}
