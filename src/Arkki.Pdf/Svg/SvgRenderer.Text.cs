using System.Globalization;
using System.Text;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// Text: each character gets its place, and those that follow one another are shown together.
internal sealed partial class SvgRenderer
{
    private sealed class Letter(Rune rune, SvgNode node, SvgStyle style, PdfFont font)
    {
        public Rune Rune { get; } = rune;
        public SvgNode Node { get; } = node;
        public SvgStyle Style { get; } = style;
        public PdfFont Font { get; } = font;
        public double? X { get; set; }
        public double? Y { get; set; }
        public double Dx { get; set; }
        public double Dy { get; set; }
        public double Rotate { get; set; }
        /// <summary>From its start to the next one's.</summary>
        public double Advance { get; set; }
        public Pt At { get; set; }
    }

    private readonly Dictionary<TrueTypeFont, (int Target, PdfFont Font)> _fonts = new(ReferenceEqualityComparer.Instance);

    private PdfFont FontFor(SvgNode node, SvgStyle style, Rune rune)
    {
        if (!_options.HasFonts) throw new ArgumentException($"The SVG file has text ({node.Where}), and no font was given for it: add one with SvgOptions.AddFont.");
        if (rune.Value is >= 0x590 and <= 0x8FF or >= 0xFB1D and <= 0xFDFF or >= 0xFE70 and <= 0xFEFF) throw node.Unsupported("text that is written from right to left");
        foreach (TrueTypeFont face in _options.Faces(style.Families, style.Weight >= 600, style.Italic))
        {
            if (!face.HasGlyph(rune.Value)) continue;
            if (!_fonts.TryGetValue(face, out var known))
            {
                var font = new PdfFont(face, "", null);
                _externals.Add((w, id) => font.Write(w, id, subsetCff: true));
                _fonts.Add(face, known = (-_externals.Count, font));
            }
            return known.Font;
        }
        throw new ArgumentException($"None of the fonts given for the SVG file has the character U+{rune.Value:X4} ({node.Where}): add one that does with SvgOptions.AddFont.");
    }

    private void Text(SvgNode node, SvgStyle style)
    {
        List<Letter> letters = Letters(node, style);
        for (int i = 0; i < letters.Count;)
        {
            int end = i + 1;
            Letter first = letters[i];
            // Shown together: the same style, on one line, each where the last ended or moved along the line from there.
            while (end < letters.Count && ReferenceEquals(letters[end].Style, first.Style) && letters[end].Font == first.Font && letters[end].Rotate == 0 && first.Rotate == 0
                && Math.Abs(letters[end].At.Y - first.At.Y) < 1e-9) end++;
            if (first.Style.Visible) Show(letters[i..end]);
            i = end;
        }
    }

    private void Show(List<Letter> run)
    {
        Letter first = run[0], last = run[^1];
        SvgStyle style = first.Style;
        if (style.FontSize <= 0) return;
        void Line(bool through)
        {
            foreach (var (t, of) in style.Lines)
            {
                if (t != through) continue;
                TrueTypeFont face = first.Font.Face;
                double unit = style.FontSize / face.UnitsPerEm;
                double y = first.At.Y - (t ? face.StrikeoutPosition : face.UnderlinePosition) * unit, thick = Math.Max(t ? face.StrikeoutThickness : face.UnderlineThickness, face.UnitsPerEm / 25.0) * unit;
                // The position is the top of a line through the text, and the middle of one under it.
                Paint(first.Node, SvgPath.Rectangle(first.At.X, t ? y : y - thick / 2, last.At.X + last.Advance - first.At.X, thick), of, fill: true, stroke: false);
            }
        }
        Line(through: false);
        bool fill = style.Fill.Draws || style.Fill.Id is not null, stroke = (style.Stroke.Draws || style.Stroke.Id is not null) && style.StrokeWidth > 0;
        SvgNode whole = first.Node;
        while (whole.Name != "text" && whole.Parent is { } up) whole = up;
        foreach (bool line in style.StrokeFirst ? (bool[])[true, false] : [false, true])
        {
            if (!line && fill && SourceOf(whole, style, style.Fill, style.FillOpacity) is { } f) Painted(f, null, () => Glyphs(run, 0));
            if (line && stroke && SourceOf(whole, style, style.Stroke, style.StrokeOpacity) is { } s)
                Painted(null, s, () =>
                {
                    Stroke(style, s, 1);
                    Glyphs(run, 1);
                });
        }
        Line(through: true);
    }

    private void Glyphs(List<Letter> run, int mode)
    {
        Letter first = run[0];
        double size = first.Style.FontSize;
        ByteBuf b = _out.Out;
        _out.Set("spacing", "0 Tc 0 Tw 100 Tz 0 Ts");
        _out.Set("mode", mode + " Tr");
        b.Ascii("BT ").Ascii(_out.Name("Font", _fonts[first.Font.Face].Target)).Sp();
        SvgStream.Num(b, size).Ascii("Tf ");
        Affine turn = SvgValues.Rotation(first.Rotate);
        foreach (double v in (ReadOnlySpan<double>)[turn.A, turn.B, -turn.C, -turn.D, first.At.X, first.At.Y]) SvgStream.Num(b, v);
        b.Ascii("Tm [");
        double shown = first.At.X;
        var text = new StringBuilder();
        void Flush()
        {
            if (text.Length > 0) first.Font.Encode(text.ToString(), b);
            text.Clear();
        }
        foreach (Letter l in run)
        {
            double gap = l.At.X - shown;
            if (Math.Abs(gap) > size * 1e-4)
            {
                Flush();
                SvgStream.Num(b, Math.Round(-gap * 1000 / size, 3));
                shown = l.At.X;
            }
            text.Append(l.Rune.ToString());
            shown += Width(l);
        }
        Flush();
        b.Ascii("] TJ ET\n");
    }

    private static double Width(Letter l) => l.Font.Width(l.Rune.ToString(), l.Style.FontSize);

    /// <summary>The characters of a text element where they are drawn.</summary>
    private List<Letter> Letters(SvgNode text, SvgStyle style)
    {
        var letters = new List<Letter>();
        bool space = true; // one at the start goes
        Collect(text, style, style.FontSize, letters, ref space);
        Count(letters.Count);
        if (letters.Count > 0 && letters[^1] is { Rune.Value: ' ', Style.PreservesSpace: false }) letters.RemoveAt(letters.Count - 1);
        if (letters.Count > 0)
        {
            letters[0].X ??= 0;
            letters[0].Y ??= 0;
        }

        double x = 0, y = 0;
        for (int i = 0; i < letters.Count;)
        {
            // A place of its own begins a new line of text, which is anchored by itself.
            int end = i + 1;
            while (end < letters.Count && letters[end].X is null && letters[end].Y is null) end++;
            x = letters[i].X ?? x;
            double start = x;
            for (int k = i; k < end; k++)
            {
                Letter l = letters[k];
                y = l.Y ?? y;
                x += l.Dx;
                y += l.Dy;
                l.At = new Pt(x, y + Shift(l));
                x += l.Advance;
            }
            double back = (x - start) * letters[i].Style.Anchor;
            if (back != 0) for (int k = i; k < end; k++) letters[k].At -= new Pt(back, 0);
            x -= back;
            i = end;
        }
        return letters;
    }

    private void Collect(SvgNode node, SvgStyle style, double sizeAround, List<Letter> letters, ref bool space)
    {
        int first = letters.Count;
        foreach (SvgNode child in node.Children)
        {
            switch (child.Name)
            {
                case "#text":
                    string text = style.Capitals switch { true => child.Text.ToUpperInvariant(), false => child.Text.ToLowerInvariant(), null => child.Text };
                    foreach (Rune rune in text.EnumerateRunes())
                    {
                        Rune r = rune.Value is '\n' or '\r' or '\t' ? new Rune(' ') : rune;
                        if (!style.PreservesSpace && r.Value == ' ' && space) continue;
                        space = r.Value == ' ';
                        if (letters.Count >= MaxElements) throw new InvalidDataException("The SVG file draws more than any drawing does.");
                        var letter = new Letter(r, node, style, FontFor(node, style, r));
                        letter.Advance = Width(letter) + style.LetterSpacing + (r.Value is ' ' or 0xA0 ? style.WordSpacing : 0);
                        letters.Add(letter);
                    }
                    break;
                case "tspan" or "a":
                    if (child.Property("display") == "none") break;
                    Refuse(child);
                    if (child.Property("opacity") is { } o && o != "inherit")
                    {
                        double share = SvgValues.Share(child, o);
                        SvgStyle s = style.Of(child, _viewport);
                        Collect(child, s with { FillOpacity = s.FillOpacity * share, StrokeOpacity = s.StrokeOpacity * share }, style.FontSize, letters, ref space);
                    }
                    else Collect(child, style.Of(child, _viewport), style.FontSize, letters, ref space);
                    break;
                case "#other" or "title" or "desc" or "metadata":
                    break;
                default:
                    throw child.Unsupported($"<{child.Name}> in a text");
            }
        }
        Place(node, style, sizeAround, letters, first);
    }

    /// <summary>Gives the characters of an element the places it lists. An element inside has given its own already, and they stay.</summary>
    private void Place(SvgNode node, SvgStyle style, double sizeAround, List<Letter> letters, int first)
    {
        SvgValues.Units units = _viewport with { FontSize = style.FontSize };
        double[] List(string name, SvgValues.Side side) => node.Attribute(name) is not { } text ? []
            : [.. text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(t => SvgValues.Length(node, t, units, side))];
        double[] x = List("x", SvgValues.Side.X), y = List("y", SvgValues.Side.Y), dx = List("dx", SvgValues.Side.X), dy = List("dy", SvgValues.Side.Y), turn = List("rotate", SvgValues.Side.Other);
        for (int i = first; i < letters.Count; i++)
        {
            int n = i - first;
            if (n < x.Length) letters[i].X ??= x[n];
            if (n < y.Length) letters[i].Y ??= y[n];
            if (n < dx.Length) letters[i].Dx += dx[n];
            if (n < dy.Length) letters[i].Dy += dy[n];
            if (turn.Length > 0 && letters[i].Rotate == 0) letters[i].Rotate = turn[Math.Min(n, turn.Length - 1)];
        }
        if (node.Attribute("textLength") is { } wanted && letters.Count - first > 1)
        {
            if (node.Attribute("lengthAdjust") == "spacingAndGlyphs") throw node.Unsupported("text squeezed to a length (lengthAdjust)");
            double natural = letters.Skip(first).Sum(l => l.Advance + l.Dx), more = (SvgValues.Length(node, wanted, units, SvgValues.Side.X) - natural) / (letters.Count - first - 1);
            for (int i = first; i < letters.Count - 1; i++) letters[i].Advance += more;
        }
        if (node.Property("baseline-shift") is { } shift && shift is not ("baseline" or "0") && letters.Count > first)
        {
            double up = shift switch { "sub" => -0.2 * sizeAround, "super" => 0.4 * sizeAround, _ => SvgValues.Length(node, shift, new(style.FontSize, style.FontSize, style.FontSize)) };
            letters[first].Dy -= up;
            _shifted.Add((letters, letters.Count, up));
        }
        // What follows a raised or lowered part is on the line again. Those of a text that has ended are not kept.
        _shifted.RemoveAll(s => !ReferenceEquals(s.Item1, letters));
        foreach (var (list, at, up) in _shifted.ToArray())
            if (ReferenceEquals(list, letters) && letters.Count > at)
            {
                letters[at].Dy += up;
                _shifted.Remove((list, at, up));
            }
    }

    private readonly List<(List<Letter>, int, double)> _shifted = [];

    /// <summary>From the point of a text to its baseline, for text that is hung from another line.</summary>
    private static double Shift(Letter l)
    {
        PdfFont f = l.Font;
        double up = l.Style.Baseline switch
        {
            "auto" or "alphabetic" or "baseline" or "inherit" => 0,
            "middle" => f.CapHeight * 0.36, // half the height of a small x
            "central" => (f.Ascent + f.Descent) / 2,
            "hanging" => f.Ascent * 0.8,
            "text-before-edge" or "before-edge" or "text-top" or "top" => f.Ascent,
            "text-after-edge" or "after-edge" or "ideographic" or "text-bottom" or "bottom" => f.Descent,
            "mathematical" => f.Ascent * 0.5,
            _ => throw l.Node.Unsupported($"the baseline '{l.Style.Baseline}'"),
        };
        return up * l.Style.FontSize;
    }

    private Rect? TextBounds(SvgNode node, SvgStyle style) => Around(Letters(node, style).Select(l =>
        (Rect?)new Rect(l.At.X, l.At.Y - l.Font.Ascent * l.Style.FontSize, l.At.X + l.Advance, l.At.Y - l.Font.Descent * l.Style.FontSize)));
}
