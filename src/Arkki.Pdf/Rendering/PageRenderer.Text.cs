using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

// Text: each code of a string becomes the outline of a glyph, which is filled as any path.
internal sealed partial class PageRenderer
{
    private readonly TextFonts _textFonts;
    private readonly Func<string, byte[]?>? _findFont;
    private readonly Dictionary<PdfDict, RenderFont> _fonts = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, GlyphProgram?> _given = new(StringComparer.Ordinal);
    private readonly Dictionary<PdfStream, GlyphProgram?> _programs = new(ReferenceEqualityComparer.Instance);
    private Affine _tm = Affine.Identity, _lm = Affine.Identity;
    private Outline? _textClip; // the glyphs, in pixels, that become a clip where the text ends
    private int _characters;

    private bool TextOperator(string op, List<PdfValue> o)
    {
        switch (op)
        {
            case "BT": _tm = _lm = Affine.Identity; _textClip = null; break;
            case "ET":
                if (_textClip is not null) SetClip(new FlatPath(_textClip, Affine.Identity), false);
                _textClip = null;
                break;
            case "Tc": _s.CharSpace = Num(o, 0); break;
            case "Tw": _s.WordSpace = Num(o, 0); break;
            case "Tz": _s.Scale = Num(o, 0) / 100; break;
            case "TL": _s.Leading = Num(o, 0); break;
            case "Ts": _s.Rise = Num(o, 0); break;
            case "Tr": _s.TextMode = (int)Num(o, 0) & 7; break;
            case "Tf": SetFont(o is [PdfName name, ..] ? _reader.Resolve(Resource("Font", name)) as PdfDict : null, Num(o, 1)); break;
            case "Td": NextLine(Num(o, 0), Num(o, 1)); break;
            case "TD": _s.Leading = -Num(o, 1); NextLine(Num(o, 0), Num(o, 1)); break;
            case "Tm": _tm = _lm = new(Num(o, 0), Num(o, 1), Num(o, 2), Num(o, 3), Num(o, 4), Num(o, 5)); break;
            case "T*": NextLine(0, -_s.Leading); break;
            case "Tj": Show(o.ElementAtOrDefault(0)); break;
            case "'": NextLine(0, -_s.Leading); Show(o.ElementAtOrDefault(0)); break;
            case "\"": _s.WordSpace = Num(o, 0); _s.CharSpace = Num(o, 1); NextLine(0, -_s.Leading); Show(o.ElementAtOrDefault(2)); break;
            case "TJ":
                if (o is not [PdfArray { Items: var parts }, ..]) break;
                _budget.Spend(parts.Count);
                foreach (PdfValue part in parts)
                {
                    if (part is PdfNumber n && double.IsFinite(n.Value)) Go(-n.Value / 1000 * _s.FontSize);
                    else Show(part);
                }
                break;
            default: return false;
        }
        return true;
    }

    private void NextLine(double x, double y) => _tm = _lm = new Affine(1, 0, 0, 1, x, y).Then(_lm);

    private void SetFont(PdfDict? dict, double size)
    {
        _s.FontSize = size;
        if (dict is null) { _s.Font = null; return; }
        if (!_fonts.TryGetValue(dict, out RenderFont? font)) _fonts[dict] = font = new RenderFont(_reader, dict, _textFonts.Get(dict), Program, GivenFont);
        _s.Font = font;
    }

    /// <summary>The program of a font in the file, read once however many fonts of the page share it.</summary>
    private GlyphProgram? Program(PdfDict? descriptor)
    {
        if (GlyphProgram.FileOf(_reader, descriptor) is not { } file) return null;
        if (_programs.TryGetValue(file, out GlyphProgram? known)) return known;
        _budget.Spend(file.Data.Length);
        GlyphProgram? program = GlyphProgram.Read(_reader, file);
        _budget.Spend(program?.Size ?? 0);
        return _programs[file] = program;
    }

    /// <summary>The caller's font for one that is only named in the file.</summary>
    private GlyphProgram? GivenFont(string name)
    {
        if (_findFont is null || name.Length == 0) return null;
        if (_given.TryGetValue(name, out GlyphProgram? font)) return font;
        byte[]? data = _findFont(name);
        _budget.Spend(data?.Length ?? 0);
        return _given[name] = data is null ? null : GlyphProgram.TryRead(data);
    }

    /// <summary>Moves the text on: across, or down in vertical writing.</summary>
    private void Go(double way) =>
        _tm = _s.Font?.IsVertical == true ? new Affine(1, 0, 0, 1, 0, way).Then(_tm) : _tm.Advance(way * _s.Scale);

    private void Show(PdfValue? value)
    {
        if (value is not PdfString { Bytes: var text }) return;
        if (_s.Font is not { } font)
        {
            if (text.Length > 0) _report.Add(PdfRenderIssueKind.CharacterNotDrawn, "");
            return;
        }
        for (int at = 0; at < text.Length;)
        {
            if (++_characters > _reader.Options.MaxCharactersPerPage) throw ReaderLimit.Refused("The page holds more text than any real page does; it is refused.");
            var (code, length, glyph) = font.Next(text.AsSpan(at));
            Draw(font, glyph);
            at += Math.Max(1, length);
            Go(glyph.Width * _s.FontSize + _s.CharSpace + (length == 1 && code == ' ' ? _s.WordSpace : 0));
        }
    }

    private void Draw(RenderFont font, RenderGlyph glyph)
    {
        if (glyph.Missing && _s.TextMode != 3 && _hidden == 0) _report.Add(PdfRenderIssueKind.CharacterNotDrawn, font.Name);
        // From parts of the font size to the space of the text, and to that of the page.
        Affine place = new Affine(1, 0, 0, 1, -glyph.Origin.X, -glyph.Origin.Y).Then(new Affine(_s.FontSize * _s.Scale, 0, 0, _s.FontSize, 0, _s.Rise)).Then(_tm);
        if (glyph.Procedure is not null) { DrawProcedure(font, glyph.Procedure, glyph.Matrix.Then(place)); return; }
        if (glyph.Shape is not { IsEmpty: false } shape) return;
        int mode = _s.TextMode;
        if (font.IsReplaced && mode != 3 && _hidden == 0) _report.Add(PdfRenderIssueKind.FontReplaced, font.Name);
        _budget.Spend(shape.Length * 4L);
        place = glyph.Matrix.Then(place);
        Affine toPixels = place.Then(_s.Ctm);
        if (mode is 0 or 2 or 4 or 6) Fill(new FlatPath(shape, toPixels), false, _s.Fill, _s.FillAlpha);
        if (mode is 1 or 2 or 5 or 6)
        {
            // The line's width is of the page's space, not of the glyph's.
            var outline = new Outline();
            outline.Append(shape, place);
            Stroke(outline, _s.Ctm);
        }
        if (mode < 4) return;
        _textClip ??= new Outline();
        if (_textClip.Length < MostPathPoints) _textClip.Append(shape, toPixels);
    }

    /// <summary>A glyph of a Type 3 font is a small page of its own.</summary>
    private void DrawProcedure(RenderFont font, PdfStream procedure, Affine m)
    {
        if (_s.TextMode == 3 || _hidden > 0 || _depth >= ReaderLimits.FormDepth || Decode(procedure) is not { } content || !_active.Add(procedure)) return;
        var (state, locked) = (_s, _colorsLocked);
        _s = _s.Copy();
        _s.Ctm = m.Then(_s.Ctm);
        _s.Stroke = _s.Fill;
        (_s.LineWidth, _s.Dash, _s.Cap, _s.Join, _s.TextMode) = (1, [], 0, 0, 0);
        _depth++;
        Run(content, font.Resources ?? _resources);
        _depth--;
        (_s, _colorsLocked) = (state, locked);
        _active.Remove(procedure);
    }
}
