using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>The outlines of a TrueType font: the tables loca and glyf. The instructions for small sizes are not followed.</summary>
internal sealed class TrueTypeOutlines : GlyphProgram
{
    private const int MostDepth = 8, MostPoints = 100_000;

    private readonly EmbeddedTrueType _font;
    private readonly TableReader _glyf, _loca;
    private readonly bool _long;
    private readonly int _advances;
    private readonly double _em;

    private TrueTypeOutlines(EmbeddedTrueType font, TableReader glyf, TableReader loca)
    {
        (_font, _glyf, _loca) = (font, glyf, loca);
        TableReader? head = font.Table("head");
        _em = head is { Length: >= 20 } ? head.U16(18) : 0;
        if (_em is < 16 or > 16384) _em = 1000;
        _long = head is { Length: >= 52 } ? head.U16(50) != 0 : loca.Length > 131072;
        _advances = font.Table("hhea") is { Length: >= 36 } hhea ? hhea.U16(34) : 0;
        Scale = new(1 / _em, 0, 0, 1 / _em, 0, 0);
    }

    public static TrueTypeOutlines? TryRead(EmbeddedTrueType font) =>
        font.Table("glyf") is { } glyf && font.Table("loca") is { } loca ? new(font, glyf, loca) : null;

    public override int GlyphOfCode(int code) => _font.GlyphOfCode(code);
    public override int GlyphNamed(string name) => _font.GlyphNamed(name);

    public override int GlyphOfText(string text)
    {
        if (text.Length == 0 || !char.IsSurrogatePair(text, 0) && text.Length > 1) return 0;
        int c = char.ConvertToUtf32(text, 0);
        return _font.GlyphOfCharacter(c) is > 0 and int glyph ? glyph
            : c == 0xA0 ? _font.GlyphOfCharacter(' ') : c == 0xAD ? _font.GlyphOfCharacter('-') : 0;
    }

    /// <summary>The glyph of a code of the Macintosh map.</summary>
    public int GlyphOfMacCode(int code) => _font.GlyphOfMacCode(code);

    public override double? Advance(int glyph)
    {
        if (_advances == 0 || _font.Table("hmtx") is not { } hmtx) return null;
        int at = 4 * Math.Min(glyph, _advances - 1);
        return at + 2 <= hmtx.Length ? hmtx.U16(at) / _em : null;
    }

    protected override Outline? Read(int glyph)
    {
        var outline = new Outline();
        int points = 0;
        return Read(glyph, outline, Affine.Identity, 0, ref points) ? outline : null;
    }

    private bool Read(int glyph, Outline outline, Affine m, int depth, ref int points)
    {
        int size = _long ? 4 : 2;
        if (glyph < 0 || (long)(glyph + 2) * size > _loca.Length || depth > MostDepth) return false;
        long at = _long ? _loca.U32(glyph * 4) : _loca.U16(glyph * 2) * 2L, end = _long ? _loca.U32(glyph * 4 + 4) : _loca.U16(glyph * 2 + 2) * 2L;
        if (end <= at) return true; // no outline: a space
        if (at + 10 > _glyf.Length) return false;
        int contours = _glyf.I16((int)at);
        if (contours >= 0) Simple((int)at + 10, contours, outline, m, ref points);
        else Composite((int)at + 10, outline, m, depth, ref points);
        return true;
    }

    private void Composite(int at, Outline outline, Affine m, int depth, ref int points)
    {
        int flags;
        do
        {
            flags = _glyf.U16(at);
            int glyph = _glyf.U16(at + 2);
            at += 4;
            double dx = 0, dy = 0, a = 1, b = 0, c = 0, d = 1;
            bool offsets = (flags & 2) != 0; // otherwise numbers of points to lay on each other, which hardly a font uses
            if ((flags & 1) != 0) { if (offsets) (dx, dy) = (_glyf.I16(at), _glyf.I16(at + 2)); at += 4; }
            else { int both = _glyf.U16(at); if (offsets) (dx, dy) = ((sbyte)(both >> 8), (sbyte)(both & 0xFF)); at += 2; }
            double Part() { double v = _glyf.I16(at) / 16384.0; at += 2; return v; }
            if ((flags & 8) != 0) a = d = Part();
            else if ((flags & 0x40) != 0) { a = Part(); d = Part(); }
            else if ((flags & 0x80) != 0) { a = Part(); b = Part(); c = Part(); d = Part(); }
            points += 10;
            if (points > MostPoints) throw _glyf.Damaged();
            Read(glyph, outline, new Affine(a, b, c, d, dx, dy).Then(m), depth + 1, ref points);
        }
        while ((flags & 0x20) != 0);
    }

    private void Simple(int at, int contours, Outline outline, Affine m, ref int points)
    {
        if (contours == 0) return;
        var ends = new int[contours];
        for (int i = 0; i < contours; i++) ends[i] = _glyf.U16(at + 2 * i);
        int count = ends[^1] + 1;
        if ((points += count) > MostPoints) throw _glyf.Damaged();
        at += 2 * contours;
        at += 2 + _glyf.U16(at);
        int Byte(int i) => (i & 1) == 0 && i + 1 < _glyf.Length ? _glyf.U16(i) >> 8 : _glyf.U16(i - 1) & 0xFF;
        var flags = new byte[count];
        for (int i = 0; i < count;)
        {
            byte f = (byte)Byte(at++);
            flags[i++] = f;
            if ((f & 8) != 0) for (int n = Byte(at++); n > 0 && i < count; n--) flags[i++] = f;
        }
        var x = new double[count];
        var y = new double[count];
        Coordinates(x, 2, 16);
        Coordinates(y, 4, 32);
        for (int i = 0; i < count; i++) (x[i], y[i]) = (m.A * x[i] + m.C * y[i] + m.E, m.B * x[i] + m.D * y[i] + m.F);

        for (int c = 0, first = 0; c < contours; first = ends[c++] + 1)
        {
            int n = ends[c] - first + 1;
            if (n < 1 || ends[c] >= count) continue;
            bool On(int i) => (flags[first + i % n] & 1) != 0;
            (double X, double Y) P(int i) => (x[first + i % n], y[first + i % n]);
            static (double X, double Y) Middle((double X, double Y) p, (double X, double Y) q) => ((p.X + q.X) / 2, (p.Y + q.Y) / 2);
            int start = 0;
            while (start < n && !On(start)) start++;
            // A contour without a point on the curve starts between two that are not.
            (double X, double Y) from = start < n ? P(start) : Middle(P(n - 1), P(0));
            if (start == n) start = n - 1;
            outline.MoveTo(from.X, from.Y);
            for (int i = 1; i <= n; i++)
            {
                var p = P(start + i);
                if (On(start + i)) { if (i < n) outline.LineTo(p.X, p.Y); continue; }
                bool last = i == n;
                var next = last ? from : On(start + i + 1) ? P(start + i + 1) : Middle(p, P(start + i + 1));
                outline.QuadraticTo(p.X, p.Y, next.X, next.Y);
                if (!last && On(start + i + 1)) i++;
            }
            outline.Close();
        }

        void Coordinates(double[] to, int small, int same)
        {
            int v = 0;
            for (int i = 0; i < count; i++)
            {
                byte f = flags[i];
                if ((f & small) != 0) v += (f & same) != 0 ? Byte(at++) : -Byte(at++);
                else if ((f & same) == 0) { v += (short)(Byte(at) << 8 | Byte(at + 1)); at += 2; }
                to[i] = v;
            }
        }
    }
}
