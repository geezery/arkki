using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Reading;

/// <summary>
/// What a font program inside the PDF says of its characters: what each one-byte code shows by the font's own encoding,
/// and what each glyph stands for. Neither answers when the program does not tell.
/// </summary>
internal sealed partial class FontProgram
{
    private string?[]? _codes;
    private bool[]? _named; // the codes that the program gives a glyph by a name, whatever the name tells
    private Func<int, string?> _glyph = _ => null;
    private IReadOnlyDictionary<int, int>? _cids;

    /// <summary>The text of a one-byte code by the font's own encoding; null when it does not say.</summary>
    public string? TextOfCode(int code) => _codes is not null && (uint)code < 256 ? _codes[code] : null;

    /// <summary>
    /// True when the program gives the code a glyph whose name tells no character, such as "g23". Then no table knows
    /// better: the letter that a standard encoding has at that code would be a guess.
    /// </summary>
    public bool HidesCode(int code) => _named is not null && (uint)code < 256 && _named[code] && _codes![code] is null;

    /// <summary>The text of a glyph by its number; null when the program does not say.</summary>
    public string? TextOfGlyph(int glyph) => _glyph(glyph);

    /// <summary>What the glyph of a CID stands for: the CID is the glyph's number unless the font says otherwise.</summary>
    public string? TextOfCid(int cid) => _cids is null ? _glyph(cid) : _cids.TryGetValue(cid, out int glyph) ? _glyph(glyph) : null;

    /// <summary>Reads the program of a font's descriptor; null when the font is not embedded or cannot be read.</summary>
    /// <param name="reader">The file.</param>
    /// <param name="descriptor">The font's descriptor.</param>
    /// <param name="keep">Counts characters.</param>
    /// <param name="dingbats">True for the font ZapfDingbats, whose glyph names are read by their own list.</param>
    public static FontProgram? Read(PdfReader reader, PdfDict? descriptor, Func<int, bool> keep, bool dingbats = false)
    {
        foreach (string key in (string[])["FontFile", "FontFile2", "FontFile3"])
        {
            if (reader.Resolve(descriptor?.Get(key)) is not PdfStream stream) continue;
            try
            {
                byte[] data = reader.Decode(stream);
                return key == "FontFile" ? OfType1(data, dingbats) : EmbeddedTrueType.TryRead(data, keep) is { } font ? OfTrueType(font) : OfCff(data, dingbats);
            }
            catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
        }
        return null;
    }

    private static FontProgram OfTrueType(EmbeddedTrueType font)
    {
        var codes = new string?[256];
        for (int c = 0; c < 256; c++) codes[c] = font.GlyphOfCode(c) is > 0 and int glyph ? font.TextOfGlyph(glyph) : null;
        // With CFF outlines the font can number its glyphs otherwise than the file's CIDs do, and says how.
        var cids = font.Bytes("CFF ") is { Length: > 0 } cff ? CffTable.TryRead(cff)?.GlyphsOfCids : null;
        return new() { _codes = codes, _glyph = font.TextOfGlyph, _cids = cids };
    }

    private static FontProgram? OfCff(byte[] data, bool dingbats)
    {
        if (CffNames.TryRead(data) is not { } names) return null;
        return new()
        {
            _codes = names.Encoding is { } own ? [.. own.Select(n => n is null ? null : GlyphNames.ToText(n, dingbats))] : SimpleEncodings.Standard,
            _named = names.Encoding is { } given ? [.. given.Select(n => n is not null and not ".notdef")] : null,
            _glyph = g => (uint)g < (uint)names.Glyphs.Length ? GlyphNames.ToText(names.Glyphs[g], dingbats) : null,
        };
    }

    /// <summary>A Type 1 font begins with a part in plain text, and its encoding is there: "dup 65 /A put" for each code.</summary>
    private static FontProgram? OfType1(byte[] data, bool dingbats)
    {
        // The part in plain text is some thousands of characters; a file that is no font is not made a string of whole.
        const int MostText = 1 << 20;
        int end = data.AsSpan().IndexOf("eexec"u8);
        string text = Encoding.Latin1.GetString(data, 0, Math.Min(end < 0 ? data.Length : end, MostText));
        int at = text.IndexOf("/Encoding", StringComparison.Ordinal);
        if (at < 0) return null;
        if (StandardEncoding().IsMatch(text, at)) return new() { _codes = SimpleEncodings.Standard };
        var codes = new string?[256];
        var named = new bool[256];
        foreach (Match m in EncodingEntry().Matches(text, at))
            if (int.TryParse(m.Groups[1].ValueSpan, out int code) && code < 256) (codes[code], named[code]) = (GlyphNames.ToText(m.Groups[2].Value, dingbats), m.Groups[2].Value != ".notdef");
        return new() { _codes = codes, _named = named };
    }

    [GeneratedRegex(@"\G/Encoding\s+StandardEncoding\b")]
    private static partial Regex StandardEncoding();

    [GeneratedRegex(@"\bdup\s+(\d{1,3})\s*/([^\s/]+)\s+put\b")]
    private static partial Regex EncodingEntry();
}
