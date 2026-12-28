using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>What drawing one character code takes.</summary>
/// <param name="Shape">The outline; null for a character without one, such as a space, and for a Type 3 glyph.</param>
/// <param name="Matrix">Takes the outline to parts of the font size.</param>
/// <param name="Width">How far the text goes on, in parts of the font size: across, or down in vertical writing.</param>
/// <param name="Origin">Where the glyph's own origin lies from the point the text has come to, in vertical writing.</param>
/// <param name="Procedure">The drawing of a Type 3 glyph.</param>
/// <param name="Missing">The character cannot be drawn.</param>
internal sealed record RenderGlyph(Outline? Shape, Affine Matrix, double Width, (double X, double Y) Origin = default, PdfStream? Procedure = null, bool Missing = false);

/// <summary>A font of a page, made ready for drawing: from the program in the file, or with letters that stand in for one that is not there.</summary>
internal sealed class RenderFont
{
    private readonly PdfReader _reader;
    private readonly PdfDict _dict;
    private readonly TextFonts.FontInfo _info;
    private readonly GlyphProgram? _program;
    private readonly GlyphProgram? _given;
    private readonly StandardFonts.Look _look;
    private readonly bool _composite, _symbolic, _fromCff;
    private readonly bool _codesUnknown; // a composite font whose codes are cut by a map that is not in the file and not known here
    private readonly CodeMap? _codes;
    private readonly byte[]? _cidToGlyph;
    private readonly Dictionary<int, string> _names = [];
    private readonly string?[]? _base;
    private readonly PdfDict? _procedures;
    private readonly Affine _type3 = new(0.001, 0, 0, 0.001, 0, 0);
    private readonly Dictionary<int, RenderGlyph> _glyphs = [];
    private readonly Dictionary<int, (double Down, double X, double Y)> _down = [];
    private readonly (double Y, double Down) _downDefault = (0.88, -1);

    public string Name => _info.Name;
    public bool IsType3 { get; }
    public bool IsVertical { get; }

    /// <summary>True when letters of another font are drawn.</summary>
    public bool IsReplaced => _program is null && !IsType3;

    /// <summary>Resources of a Type 3 font's glyphs; null when they use the page's.</summary>
    public PdfDict? Resources { get; }
    public Affine Type3Matrix => _type3;

    /// <param name="reader">The file.</param>
    /// <param name="dict">The font.</param>
    /// <param name="info">What the font's codes stand for and how wide they are.</param>
    /// <param name="program">Reads the program a font descriptor has in the file.</param>
    /// <param name="given">A font of the caller's for one that is not in the file, by its name.</param>
    public RenderFont(PdfReader reader, PdfDict dict, TextFonts.FontInfo info, Func<PdfDict?, GlyphProgram?> program, Func<string, GlyphProgram?> given)
    {
        (_reader, _dict, _info) = (reader, dict, info);
        string subtype = (reader.Resolve(dict.Get("Subtype")) as PdfName)?.Decoded ?? "";
        PdfValue? encoding = reader.Resolve(dict.Get("Encoding"));
        _composite = subtype == "Type0";
        PdfDict owner = dict;
        if (_composite)
        {
            owner = reader.Resolve((reader.Resolve(dict.Get("DescendantFonts")) as PdfArray)?.Items.FirstOrDefault()) as PdfDict ?? dict;
            if (encoding is PdfStream map) _codes = Decoded(map) is { } text ? CodeMap.Read(text) : null;
            IsVertical = _codes?.IsVertical ?? (encoding as PdfName)?.Decoded.EndsWith("-V", StringComparison.Ordinal) == true;
            // Of the maps that the standard names, only the two that change nothing and those of Unicode can be followed.
            _codesUnknown = _codes is null && encoding is PdfName { Decoded: not ("Identity-H" or "Identity-V") and var map2 } && !map2.StartsWith("Uni", StringComparison.Ordinal);
            if (reader.Resolve(owner.Get("CIDToGIDMap")) is PdfStream glyphs) _cidToGlyph = Decoded(glyphs);
            if (IsVertical) _downDefault = ReadDown(owner);
        }
        else if (encoding is PdfName name) _base = SimpleEncodings.Named(name.Decoded);
        else if (encoding is PdfDict custom)
        {
            if (reader.Resolve(custom.Get("BaseEncoding")) is PdfName @base) _base = SimpleEncodings.Named(@base.Decoded);
            int code = 0;
            if (reader.Resolve(custom.Get("Differences")) is PdfArray differences)
                foreach (PdfValue item in differences.Items)
                {
                    if (reader.Resolve(item) is PdfNumber n) code = n.IntValue;
                    else if (reader.Resolve(item) is PdfName glyph) { if (code is >= 0 and < 256) _names[code] = glyph.Decoded; if (code < 256) code++; }
                }
        }
        if (subtype == "Type3")
        {
            IsType3 = true;
            _procedures = reader.Resolve(dict.Get("CharProcs")) as PdfDict;
            Resources = reader.Resolve(dict.Get("Resources")) as PdfDict;
            if (PdfFunction.Numbers(reader, dict.Get("FontMatrix")) is { Length: 6 } m) _type3 = new(m[0], m[1], m[2], m[3], m[4], m[5]);
            return;
        }
        var descriptor = reader.Resolve(owner.Get("FontDescriptor")) as PdfDict;
        int flags = reader.Resolve(descriptor?.Get("Flags")) is PdfNumber f ? f.IntValue : 0;
        _symbolic = (flags & 4) != 0 && (flags & 32) == 0;
        _look = StandardFonts.Look.Of(info.Name, flags);
        _program = program(descriptor);
        _fromCff = _program is not TrueTypeOutlines;
        if (_program is null) _given = given(info.Name);
    }

    private byte[]? Decoded(PdfStream stream)
    {
        try { return _reader.Decode(stream); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
    }

    /// <summary>The next code of a string: its number, how many bytes it takes and what drawing it takes.</summary>
    public (int Code, int Length, RenderGlyph Glyph) Next(ReadOnlySpan<byte> text)
    {
        int code = 0, length = Math.Min(_info.CodeBytes, text.Length);
        if (_codes is not null) (code, length) = _codes.Next(text);
        else foreach (byte b in text[..length]) code = code << 8 | b;
        if (!_glyphs.TryGetValue(code, out RenderGlyph? glyph)) _glyphs[code] = glyph = Make(code);
        return (code, length, glyph);
    }

    private RenderGlyph Make(int code)
    {
        if (IsType3)
        {
            double wide = _info.HasWidth(code) ? _info.Width(code) * _type3.A : 0;
            return _names.TryGetValue(code, out string? name) && _procedures?.Find(name) is { } p && _reader.Resolve(p) is PdfStream drawing
                ? new(null, _type3, wide, Procedure: drawing) : new(null, _type3, wide);
        }
        int cid = _composite ? _codes?.CidOf(code) ?? code : code;
        double width = _info.Width(cid) / 1000;
        (double X, double Y) origin = default;
        double on = width;
        if (IsVertical) (on, origin.X, origin.Y) = _down.TryGetValue(cid, out var own) ? own : (_downDefault.Down, width / 2, _downDefault.Y);

        if (_program is not null)
        {
            // Drawing by a map that is not known would put other letters on the page: none are drawn, and the report says so.
            if (_codesUnknown) return new(null, Affine.Identity, on, origin, Missing: true);
            int glyph = _composite ? OfComposite(code, cid) : OfSimple(code);
            bool blank = _info.ToText(code) is "" or " ";
            // A glyph that is not there is drawn as the box a font has for that, except where the text says there is none.
            Outline? shape = glyph == 0 && blank ? new Outline() : _program.Glyph(glyph);
            // That box stands for a letter the font was asked for and does not have, unless the page asked for the box itself.
            bool boxForLetter = glyph == 0 && !blank && (!_composite || cid != 0);
            return new(shape, _program.Matrix(glyph), on, origin, Missing: shape is null || boxForLetter);
        }

        string text = _info.ToText(code);
        if (text.Length == 0 || string.IsNullOrWhiteSpace(text)) return new(null, Affine.Identity, on, origin);
        // The signs of ZapfDingbats are larger than those of the same meaning in a font of letters.
        if (_given is null && _info.Name is "ZapfDingbats" or "ZaDb" && StandardFonts.Dingbat(text) is { } dingbat) return new(dingbat, new Affine(0.001, 0, 0, 0.001, 0, 0), on, origin);
        foreach (GlyphProgram? face in (GlyphProgram?[])[_given, StandardFonts.FaceFor(_look)])
        {
            if (face is null || face.GlyphOfText(text) is not (> 0 and int glyph) || face.Glyph(glyph) is not { } shape) continue;
            Affine m = face.Matrix(glyph);
            // A letter wider than its place is made narrower, or it would run into the next.
            if (!IsVertical && face.Advance(glyph) is > 0 and double natural && width > 0 && natural > width * 1.02) m = m.Then(new Affine(width / natural, 0, 0, 1, 0, 0));
            if (_look is { Mono: true, Bold: true } && face != _given) shape = Bolder(shape);
            if (_look.Italic && face != _given) m = m.Then(new Affine(1, 0, 0.21, 1, 0, 0));
            return new(shape, m, on, origin);
        }
        return StandardFonts.Dingbat(text) is { } sign ? new(sign, new Affine(0.001, 0, 0, 0.001, 0, 0), on, origin) : new(null, Affine.Identity, on, origin, Missing: true);
    }

    /// <summary>The letter drawn twice, a little apart: there is no bold face of the letters that are all as wide.</summary>
    private static Outline Bolder(Outline shape)
    {
        var bold = new Outline();
        bold.Append(shape, new Affine(1, 0, 0, 1, -22, 0));
        bold.Append(shape, new Affine(1, 0, 0, 1, 22, 0));
        return bold;
    }

    private int OfComposite(int code, int cid)
    {
        if (_cidToGlyph is not null) return 2 * cid + 1 < _cidToGlyph.Length ? _cidToGlyph[2 * cid] << 8 | _cidToGlyph[2 * cid + 1] : 0;
        // A predefined map whose codes are characters: the font's own character map tells the glyph.
        if (_codes is null && _reader.Resolve(_dict.Get("Encoding")) is PdfName { Decoded: var name } && name.StartsWith("Uni", StringComparison.Ordinal))
            return _program!.GlyphOfText(_info.ToText(code));
        return _program!.GlyphOfCid(cid);
    }

    private int OfSimple(int code)
    {
        GlyphProgram program = _program!;
        int glyph = 0;
        if (_fromCff)
        {
            if (_names.TryGetValue(code, out string? name)) glyph = program.GlyphNamed(name) is > 0 and int exact ? exact : GlyphNames.ToText(name) is { Length: > 0 } t ? program.GlyphOfText(t) : 0;
            else if (_base is not null) glyph = _base[code & 255] is { } text ? program.GlyphOfText(text) : 0;
            return glyph > 0 ? glyph : _names.ContainsKey(code) ? 0 : program.GlyphOfCode(code);
        }
        // TrueType (ISO 32000-1, 9.6.6.4): by the encoding for a font of ordinary letters, else by the font's own map of codes.
        var font = (TrueTypeOutlines)program;
        if (_symbolic && _names.Count == 0 && font.GlyphOfCode(code) is > 0 and int own) return own;
        if (_names.TryGetValue(code, out string? given))
        {
            if (GlyphNames.ToText(given) is { Length: > 0 } t) glyph = font.GlyphOfText(t);
            if (glyph == 0) glyph = font.GlyphNamed(given);
        }
        else if ((_base ?? SimpleEncodings.WinAnsi)[code & 255] is { } text)
        {
            glyph = font.GlyphOfText(text);
            if (glyph == 0 && Array.IndexOf(SimpleEncodings.MacRoman, text) is >= 0 and int mac) glyph = font.GlyphOfMacCode(mac);
        }
        return glyph > 0 ? glyph : font.GlyphOfCode(code);
    }

    /// <summary>How far each glyph of vertical writing goes down, and where its origin lies: /DW2 and /W2.</summary>
    private (double Y, double Down) ReadDown(PdfDict font)
    {
        var usual = PdfFunction.Numbers(_reader, font.Get("DW2")) is { Length: 2 } d ? (d[0] / 1000, d[1] / 1000) : (0.88, -1.0);
        if (_reader.Resolve(font.Get("W2")) is not PdfArray { Items.Count: <= ReaderLimits.TreeEntries } list) return usual;
        List<PdfValue?> items = [.. list.Items.Select(_reader.Resolve)];
        for (int i = 0; i + 1 < items.Count;)
        {
            int first = items[i] is PdfNumber n ? n.IntValue : 0;
            double N(int k) => k < items.Count && items[k] is PdfNumber v ? v.Value / 1000 : 0;
            if (items[i + 1] is PdfArray { Items: var each })
            {
                double E(int k) => _reader.Resolve(each[k]) is PdfNumber v ? v.Value / 1000 : 0;
                for (int k = 0; k + 2 < each.Count; k += 3) _down[first + k / 3] = (E(k), E(k + 1), E(k + 2));
                i += 2;
            }
            else
            {
                int last = items[i + 1] is PdfNumber to ? Math.Min(to.IntValue, first + 65535) : first;
                for (int c = first; c <= last && _down.Count < 65536; c++) _down[c] = (N(i + 2), N(i + 3), N(i + 4));
                i += 5;
            }
        }
        return usual;
    }
}
