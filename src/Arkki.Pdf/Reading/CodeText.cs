namespace Arkki.Pdf.Reading;

/// <summary>
/// What a font's character codes stand for where its /ToUnicode map does not say: by the encoding the font names, by
/// the names of its glyphs, and by the font program inside the file. A code none of them explains has no text here;
/// it is not guessed.
/// </summary>
internal sealed class CodeText
{
    private readonly PdfReader _reader;
    private readonly Func<int, bool> _keep;
    private readonly PdfDict? _descriptor;
    private readonly bool _composite;
    private readonly Dictionary<PdfStream, FontProgram?> _programs;

    // A simple font: the names its encoding changes, and the encoding they change.
    private readonly Dictionary<int, string?> _differences = [];
    private readonly string?[]? _base;
    private readonly bool _programFirst, _dingbats;

    // A composite font: how a code becomes a character or a glyph.
    private readonly bool _unicode, _identity;
    private readonly byte[]? _glyphs;

    private FontProgram? _program;
    private bool _programRead;

    /// <summary>How many bytes make a code, when the font's encoding is one that tells; otherwise 0.</summary>
    public int CodeBytes { get; }

    /// <param name="reader">The file the font is in.</param>
    /// <param name="font">The font's dictionary.</param>
    /// <param name="programs">The font programs read so far: fonts can share one, and it is read once.</param>
    /// <param name="keep">Counts what is about to be kept; false when there is too much.</param>
    public CodeText(PdfReader reader, PdfDict font, Dictionary<PdfStream, FontProgram?> programs, Func<int, bool> keep)
    {
        (_reader, _programs, _keep) = (reader, programs, keep);
        PdfValue? encoding = reader.Resolve(font.Get("Encoding"));
        string subtype = (reader.Resolve(font.Get("Subtype")) as PdfName)?.Decoded ?? "";
        _composite = subtype == "Type0";
        if (_composite)
        {
            var cid = reader.Resolve((reader.Resolve(font.Get("DescendantFonts")) as PdfArray)?.Items.FirstOrDefault()) as PdfDict;
            _descriptor = reader.Resolve(cid?.Get("FontDescriptor")) as PdfDict;
            string name = (encoding as PdfName)?.Decoded ?? "";
            _identity = name is "Identity-H" or "Identity-V";
            // The codes of these predefined CMaps are the characters themselves.
            bool utf32 = name.StartsWith("Uni", StringComparison.Ordinal) && name.Contains("-UTF32-", StringComparison.Ordinal);
            _unicode = utf32 || (name.StartsWith("Uni", StringComparison.Ordinal) && (name.Contains("-UCS2-", StringComparison.Ordinal) || name.Contains("-UTF16-", StringComparison.Ordinal)));
            CodeBytes = utf32 ? 4 : _identity || _unicode ? 2 : 0;
            if (_identity && reader.Resolve(cid?.Get("CIDToGIDMap")) is PdfStream map)
            {
                try { _glyphs = reader.Decode(map, 2 * 65536); }
                catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { _identity = false; }
            }
            return;
        }

        CodeBytes = 1;
        _descriptor = reader.Resolve(font.Get("FontDescriptor")) as PdfDict;
        // The name with a style after it, as in Symbol,Bold, is the same font.
        string family = NameOf(reader, font).Split(',', '-')[0];
        _dingbats = family == "ZapfDingbats";
        string? named = (encoding as PdfName)?.Decoded;
        if (encoding is PdfDict custom)
        {
            named = (reader.Resolve(custom.Get("BaseEncoding")) as PdfName)?.Decoded;
            if (reader.Resolve(custom.Get("Differences")) is PdfArray differences) ReadDifferences(differences, keep);
        }
        _base = named is null ? null : SimpleEncodings.Named(named);
        if (_base is not null || subtype == "Type3") return;

        // No encoding: the font's own. When the font is not in the file either, or is and does not say, the standard
        // tells what a font of ordinary letters has; a font of other signs is known only by its name.
        _programFirst = true;
        bool symbolic = reader.Resolve(_descriptor?.Get("Flags")) is PdfNumber flags && (flags.IntValue & 4) != 0;
        _base = family is "Symbol" or "SymbolMT" ? SimpleEncodings.Symbol
            : _dingbats ? SimpleEncodings.ZapfDingbats
            // A font of signs that is not one of those two: its codes are not letters, whether it is in the file or not.
            : named is not null || symbolic ? null
            : subtype == "TrueType" ? SimpleEncodings.WinAnsi : SimpleEncodings.Standard;
    }

    /// <summary>The font's name without the six letters that mark a subset; empty when it has none.</summary>
    public static string NameOf(PdfReader reader, PdfDict font)
    {
        string name = (reader.Resolve(font.Get("BaseFont")) as PdfName ?? reader.Resolve(font.Get("Name")) as PdfName)?.Decoded ?? "";
        return name.Length > 7 && name[6] == '+' && name.AsSpan(0, 6).IndexOfAnyExceptInRange('A', 'Z') < 0 ? name[7..] : name;
    }

    /// <summary>The text of a code: empty when it draws no character, null when the file does not tell.</summary>
    public string? ToText(int code)
    {
        if (_composite)
        {
            if (_unicode) return code is >= 0 and <= 0xFFFF ? ((char)code).ToString() : code is > 0xFFFF and <= 0x10FFFF ? char.ConvertFromUtf32(code) : null;
            if (!_identity) return null;
            if (code == 0) return ""; // .notdef
            if (_glyphs is null) return Program?.TextOfCid(code);
            int glyph = 2 * code + 1 < _glyphs.Length ? _glyphs[2 * code] << 8 | _glyphs[2 * code + 1] : 0;
            return glyph == 0 ? null : Program?.TextOfGlyph(glyph);
        }
        if (_differences.TryGetValue(code, out string? named)) return named;
        if (_programFirst && Program is { } program)
        {
            if (program.TextOfCode(code) is { } own) return own;
            if (program.HidesCode(code)) return null;
        }
        return (uint)code < 256 ? _base?[code] : null;
    }

    /// <summary>The font program, read when a code first needs it: most fonts have a /ToUnicode map that explains them all.</summary>
    private FontProgram? Program
    {
        get
        {
            if (_programRead) return _program;
            _programRead = true;
            PdfStream? stream = new[] { "FontFile", "FontFile2", "FontFile3" }.Select(k => _reader.Resolve(_descriptor?.Get(k))).OfType<PdfStream>().FirstOrDefault();
            if (stream is null) return null;
            if (!_programs.TryGetValue(stream, out _program)) _programs[stream] = _program = FontProgram.Read(_reader, _descriptor, _keep, _dingbats);
            return _program;
        }
    }

    /// <summary>Reads "65 /A /B 97 /a": a number is the code of the name after it, and each further name has the next code.</summary>
    private void ReadDifferences(PdfArray differences, Func<int, bool> keep)
    {
        int code = 0;
        foreach (PdfValue item in differences.Items)
        {
            switch (_reader.Resolve(item))
            {
                case PdfNumber n: code = n.IntValue; break;
                case PdfName name:
                    if (!keep(1)) return;
                    if (code is >= 0 and < 256) _differences[code] = GlyphNames.ToText(name.Decoded, _dingbats);
                    if (code < 256) code++;
                    break;
            }
        }
    }
}
