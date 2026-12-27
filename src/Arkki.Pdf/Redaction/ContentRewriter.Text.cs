using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

// Text: every glyph whose box reaches into an area is taken out of its string, and a gap of its advance keeps the
// glyphs after it in their places. Text that cannot be placed exactly goes whole when its line can reach an area.
internal sealed partial class ContentRewriter
{
    private Affine _tm = Affine.Identity, _tlm = Affine.Identity;
    private bool _inText;

    /// <summary>True when text was shown since the line began whose advance is not known exactly: where on its line the next text starts is not certain.</summary>
    private bool _uncertain;

    /// <summary>True when vertical text moved the position by an estimate: not even the line of the next text is certain.</summary>
    private bool _lineUnknown;

    private void MoveLine(double tx, double ty)
    {
        // The line matrix is never moved by showing text, so a new line puts the position back on certain ground.
        _tlm = _tlm with { E = _tlm.E + tx * _tlm.A + ty * _tlm.C, F = _tlm.F + tx * _tlm.B + ty * _tlm.D };
        _tm = _tlm;
        _uncertain = _lineUnknown = false;
    }

    private void ShowText(ContentOp op)
    {
        if (!_inText) throw new InvalidDataException($"A content stream shows text with '{op.Name}' outside a text object, where viewers place it differently.");
        List<PdfValue> o = op.Operands;
        List<PdfValue> items;
        switch (op.Name)
        {
            case "'":
                MoveLine(0, -_g.Leading);
                items = [o[0]];
                break;
            case "\"":
                _g = _g with { WordSpace = ((PdfNumber)o[0]).Value, CharSpace = ((PdfNumber)o[1]).Value };
                MoveLine(0, -_g.Leading);
                items = [o[2]];
                break;
            case "TJ":
                items = ((PdfArray)o[0]).Items;
                break;
            default:
                items = [o[0]];
                break;
        }

        var shown = new ShownText(_g.Size * _g.Scale);
        bool changed = false;
        foreach (PdfValue item in items)
        {
            switch (item)
            {
                case PdfNumber kern:
                    if (!double.IsFinite(kern.Value)) throw new InvalidDataException("A text adjustment is not a finite number.");
                    _tm = _tm.Advance(-kern.Value / 1000 * _g.Size * _g.Scale);
                    shown.Number(kern);
                    break;
                case PdfString s:
                    changed |= String(s, shown);
                    break;
                default:
                    changed = true; // a viewer skips it; it goes
                    break;
            }
        }
        Painted(fill: true, stroke: true); // text fills or strokes as its rendering mode says
        if (shown.HoldsText) Keeps();
        if (_g.Choice is { } choice && shown.HoldsText) choice.Used = true;
        if (!changed)
        {
            Emit(op);
            return;
        }
        Changed = true;
        if (op.Name == "'") Emit("T*");
        else if (op.Name == "\"") { Emit("Tw", o[0]); Emit("Tc", o[1]); Emit("T*"); }
        Emit("TJ", new PdfArray(shown.Finish()));
    }

    /// <summary>Shows one string; true when glyphs of it were removed.</summary>
    private bool String(PdfString s, ShownText shown)
    {
        RedactionFont font = _g.Font ?? RedactionFont.Missing;
        int step = font.CodeBytes;
        int count = s.Bytes.Length / step;
        if ((_ctx.Glyphs += count) > ReaderLimits.CharactersPerPage)
            throw new InvalidDataException($"A page shows more than {ReaderLimits.CharactersPerPage} glyphs; it is refused.");
        var codes = new int[count];
        for (int i = 0; i < count; i++)
            for (int k = 0; k < step; k++) codes[i] = codes[i] << 8 | s.Bytes[i * step + k];

        bool exact = font.Placeable && !font.Vertical && !_uncertain && !_lineUnknown && codes.All(c => font.Width(c).HasValue);
        if (!exact) return Unplaced(s, codes, font, shown);

        // A broken last code draws nothing viewers agree on: it goes.
        bool removed = s.Bytes.Length % step != 0;
        var advances = new double[count];
        var hits = new RedactionArea?[count];
        for (int i = 0; i < count; i++)
        {
            double width = font.Width(codes[i])!.Value / 1000 * _g.Size * _g.Scale;
            advances[i] = width + (_g.CharSpace + (step == 1 && codes[i] == 32 ? _g.WordSpace : 0)) * _g.Scale;
            hits[i] = _ctx.Hit(GlyphBox(width, font));
            _tm = _tm.Advance(advances[i]);
            if (hits[i] is null) continue;
            if (_ctx.Checking) Violation("A glyph");
            hits[i]!.Report.Glyphs++;
            removed = true;
        }
        if (!removed)
        {
            shown.KeepWhole(s);
            return false;
        }
        Remove();
        for (int i = 0; i < count; i++)
        {
            if (hits[i] is not null) shown.Gap(advances[i]);
            else shown.Code(s.Bytes.AsSpan(i * step, step), s.Hex);
        }
        return true;
    }

    /// <summary>A glyph's box on the page: its width along the baseline, and from the descent to the ascent across it.</summary>
    private Pt[] GlyphBox(double width, RedactionFont font)
    {
        Affine m = _tm.Then(_g.Ctm);
        double low = _g.Rise + font.Descent * _g.Size, high = _g.Rise + font.Ascent * _g.Size;
        return [m.Apply(0, low), m.Apply(width, low), m.Apply(width, high), m.Apply(0, high)];
    }

    /// <summary>
    /// A string that cannot be placed exactly. Its line (the band along its direction of writing that its letters can
    /// reach) is tested whole: when it meets an area the string goes, else it stays. Either way where the next text on
    /// the line starts is no longer certain.
    /// </summary>
    private bool Unplaced(PdfString s, int[] codes, RedactionFont font, ShownText shown)
    {
        RedactionArea? area = LineReaches(font);
        double estimate = codes.Sum(c => font.Estimate(c) / 1000 * _g.Size + _g.CharSpace) * _g.Scale;
        if (font.Vertical) _lineUnknown = true;
        else
        {
            _tm = _tm.Advance(estimate);
            _uncertain = true;
        }
        if (area is null)
        {
            shown.KeepWhole(s);
            return false;
        }
        if (_ctx.Checking) Violation("Text that cannot be placed exactly");
        area.Report.TextsRemovedWhole++;
        Remove();
        shown.DropWhole();
        return true;
    }

    /// <summary>The first area the line of the text about to be shown can reach; with no line known, the first area there is.</summary>
    private RedactionArea? LineReaches(RedactionFont font)
    {
        Affine m = _tm.Then(_g.Ctm);
        double size = _g.Size;
        Pt origin = m.Apply(0, _g.Rise);
        (Pt along, Pt across, double low, double high) band;
        if (_lineUnknown) return _ctx.Areas.Count > 0 ? _ctx.Areas[0] : null;
        if (font.Vertical)
        {
            // Vertical text runs down its text space's y axis; its glyphs sit around that line, about an em either side.
            band = (new Pt(m.C, m.D), new Pt(m.A, m.B), -Math.Abs(size), Math.Abs(size));
        }
        else if (font.Type3)
        {
            if (font.Type3Reach is not { } reach) return _ctx.Areas.Count > 0 ? _ctx.Areas[0] : null;
            band = (new Pt(m.A, m.B), new Pt(m.C, m.D), Math.Min(reach.Low * size, reach.High * size), Math.Max(reach.Low * size, reach.High * size));
        }
        else
        {
            double low = font == RedactionFont.Missing ? -0.5 : font.Descent - 0.1, high = font == RedactionFont.Missing ? 1.5 : font.Ascent + 0.1;
            band = (new Pt(m.A, m.B), new Pt(m.C, m.D), Math.Min(low * size, high * size), Math.Max(low * size, high * size));
        }
        double length = Math.Sqrt(band.along.X * band.along.X + band.along.Y * band.along.Y);
        if (!(length > 1e-12) || !double.IsFinite(length)) return _ctx.Areas.Count > 0 ? _ctx.Areas[0] : null;
        var normal = new Pt(-band.along.Y / length, band.along.X / length);
        double Project(Pt p) => p.X * normal.X + p.Y * normal.Y;
        double e1 = Project(origin + band.across * band.low), e2 = Project(origin + band.across * band.high);
        double lo = Math.Min(e1, e2), hi = Math.Max(e1, e2);
        foreach (RedactionArea a in _ctx.Areas)
        {
            Rect r = a.Rect.Shrunk(Geom.Margin);
            double c0 = Project(new Pt(r.X0, r.Y0)), c1 = Project(new Pt(r.X1, r.Y0)), c2 = Project(new Pt(r.X1, r.Y1)), c3 = Project(new Pt(r.X0, r.Y1));
            double rLo = Math.Min(Math.Min(c0, c1), Math.Min(c2, c3)), rHi = Math.Max(Math.Max(c0, c1), Math.Max(c2, c3));
            if (hi >= rLo && rHi >= lo) return a;
        }
        return null;
    }

    /// <summary>
    /// The items of the TJ array a rewritten text operation becomes. Removed glyphs, and the adjustments between them,
    /// become one gap: its width shows the removed text's length, as a box over it does, but nothing of its letters.
    /// </summary>
    private sealed class ShownText(double unit)
    {
        private readonly List<PdfValue> _items = [];
        private readonly List<byte> _chunk = [];
        private bool _chunkHex;
        private double _gap; // in text space units, positive to the right
        private bool _inGap;

        public void Number(PdfNumber kern)
        {
            if (_inGap) _gap += -kern.Value / 1000 * unit;
            else { FlushChunk(); _items.Add(kern); }
        }

        public void Gap(double advance)
        {
            FlushChunk();
            _gap += advance;
            _inGap = true;
        }

        public void Code(ReadOnlySpan<byte> code, bool hex)
        {
            FlushGap();
            if (_chunk.Count > 0 && _chunkHex != hex) FlushChunk();
            _chunkHex = hex;
            HoldsText = true;
            _chunk.AddRange(code);
        }

        public void KeepWhole(PdfString s)
        {
            FlushGap();
            FlushChunk();
            HoldsText = true;
            _items.Add(s);
        }

        public void DropWhole() { }

        /// <summary>True when text was left in the operation.</summary>
        public bool HoldsText { get; private set; }

        public List<PdfValue> Finish()
        {
            FlushChunk();
            FlushGap();
            return _items;
        }

        private void FlushChunk()
        {
            if (_chunk.Count == 0) return;
            _items.Add(new PdfString([.. _chunk], _chunkHex));
            _chunk.Clear();
        }

        private void FlushGap()
        {
            if (!_inGap) return;
            _inGap = false;
            double gap = _gap;
            _gap = 0;
            if (gap == 0) return;
            if (unit == 0 || !double.IsFinite(gap / unit))
                throw new NotSupportedException("Text of size zero with spacing cannot keep its place once a glyph of it is removed.");
            _items.Add(new PdfNumber(Geom.Format(-gap * 1000 / unit)));
        }
    }
}
