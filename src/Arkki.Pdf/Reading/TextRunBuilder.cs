using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>A transformation matrix [a b c d e f]: x' = a·x + c·y + e, y' = b·x + d·y + f.</summary>
internal readonly record struct Affine(double A, double B, double C, double D, double E, double F)
{
    public static readonly Affine Identity = new(1, 0, 0, 1, 0, 0);

    /// <summary>This transformation followed by <paramref name="next"/>.</summary>
    public Affine Then(Affine next) => new(
        A * next.A + B * next.C, A * next.B + B * next.D,
        C * next.A + D * next.C, C * next.B + D * next.D,
        E * next.A + F * next.C + next.E, E * next.B + F * next.D + next.F);

    /// <summary>The same matrix moved <paramref name="tx"/> along its own x axis, as showing a glyph moves the text matrix.</summary>
    public Affine Advance(double tx) => this with { E = E + tx * A, F = F + tx * B };
}

/// <summary>
/// Gathers the glyphs a page shows into runs: glyphs join a run while each starts where the last one ended, on the
/// same line and in the same size. A gap about a space wide becomes a space; a larger jump starts a new run, so the
/// cells of a table row come out apart.
/// </summary>
internal sealed class TextRunBuilder(double originX, double top)
{
    private readonly List<PdfTextRun> _runs = [];
    private readonly StringBuilder _text = new();
    private readonly List<double> _points = [];
    private readonly List<int> _glyphs = []; // where each glyph's text starts
    private readonly List<(string Text, double X, double Y)> _marks = []; // Hebrew or Arabic ones, whose letter comes next
    private double _dirX, _dirY, _height, _ascentX, _ascentY, _descentX, _descentY, _endX, _endY;
    private int _total;

    /// <summary>
    /// One glyph. <paramref name="m"/> takes text space to the page; the glyph starts at the matrix's origin, raised
    /// by <paramref name="rise"/>, and is <paramref name="width"/> wide, and the next one starts <paramref name="advance"/> on.
    /// </summary>
    public void Glyph(string text, Affine m, double width, double advance, double rise, double size, double ascent, double descent)
    {
        // A glyph that says nothing and takes no room, such as a vowel sign whose letter tells the text of both, is no part of a run.
        if (text.Length == 0 && width == 0) return;
        // Into canvas coordinates: from the left edge of the visible page, and down from its top.
        double sx = m.C * rise + m.E - originX, sy = top - (m.D * rise + m.F);
        double upX = m.C * size, upY = -m.D * size;
        double height = Math.Sqrt(upX * upX + upY * upY), length = Math.Sqrt(m.A * m.A + m.B * m.B);
        if (!double.IsFinite(sx + sy + height + length + width + advance) || height <= 0 || length <= 0)
        {
            Flush(); // text scaled to nothing, or numbers no page has: it has no box
            return;
        }
        if (text.Length > 0 && text[0] >= 0x590 && ReadingOrder.IsRightToLeftMark(text))
        {
            // It stands on a letter, wherever that is, and does not move the text on.
            _marks.Add((text, sx, sy));
            if (_text.Length > 0 && _marks.Count > ReaderLimits.CharactersPerPage) Flush();
            return;
        }
        double dirX = m.A / length, dirY = -m.B / length;
        if (_text.Length > 0)
        {
            double gapX = sx - _endX, gapY = sy - _endY;
            double along = gapX * dirX + gapY * dirY, across = Math.Abs(gapX * dirY - gapY * dirX);
            bool continues = Math.Abs(height - _height) <= 0.02 * _height && dirX * _dirX + dirY * _dirY > 0.999
                && across <= 0.2 * _height && along >= -0.5 * _height && along <= _height;
            if (!continues) Flush();
            else if (along > 0.15 * _height && text.Length > 0 && _text[^1] != ' ' && text[0] != ' ') Add(" ", _endX, _endY, sx, sy);
        }
        if (text.Length > 0)
        {
            if (_text.Length == 0)
            {
                (_dirX, _dirY, _height) = (dirX, dirY, height);
                (_ascentX, _ascentY, _descentX, _descentY) = (upX * ascent, upY * ascent, upX * descent, upY * descent);
            }
            foreach (var mark in _marks) Add(mark.Text, sx, sy, sx, sy);
            _marks.Clear();
            Add(text, sx, sy, sx + width * m.A, sy - width * m.B);
        }
        (_endX, _endY) = (sx + advance * m.A, sy - advance * m.B);
    }

    /// <summary>A glyph's characters share its stretch of the baseline evenly (a ligature is one glyph of two letters).</summary>
    private void Add(string text, double sx, double sy, double ex, double ey)
    {
        if ((_total += text.Length) > ReaderLimits.CharactersPerPage)
            throw new InvalidDataException($"A page has more than {ReaderLimits.CharactersPerPage} characters of text; it is refused.");
        _glyphs.Add(_text.Length);
        _text.Append(text);
        for (int i = 0; i < text.Length; i++)
        {
            double from = (double)i / text.Length, to = (double)(i + 1) / text.Length;
            _points.Add(sx + (ex - sx) * from); _points.Add(sy + (ey - sy) * from);
            _points.Add(sx + (ex - sx) * to); _points.Add(sy + (ey - sy) * to);
        }
    }

    /// <summary>Ends the run being gathered. Spaces at its ends are dropped, so the box hugs the visible text.</summary>
    public void Flush()
    {
        int start = 0, end = _text.Length;
        while (start < end && char.IsWhiteSpace(_text[start])) start++;
        while (end > start && char.IsWhiteSpace(_text[end - 1])) end--;
        if (end > start && Fonts.BidiText.Needed(_text.ToString()))
            _runs.AddRange(ReadingOrder.Split(new PdfTextRun(_text.ToString(), [.. _points], _ascentX, _ascentY, _descentX, _descentY, _height), _glyphs));
        else if (end > start)
            _runs.Add(new PdfTextRun(_text.ToString(start, end - start), [.. _points.GetRange(start * 4, (end - start) * 4)],
                _ascentX, _ascentY, _descentX, _descentY, _height));
        _text.Clear();
        _glyphs.Clear();
        _points.Clear();
    }

    public List<PdfTextRun> Finish()
    {
        Flush();
        return _runs;
    }
}
