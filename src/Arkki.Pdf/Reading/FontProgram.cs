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
    private Func<int, string?> _glyph = _ => null;

    /// <summary>The text of a one-byte code by the font's own encoding; null when it does not say.</summary>
    public string? TextOfCode(int code) => _codes is not null && (uint)code < 256 ? _codes[code] : null;

    /// <summary>The text of a glyph by its number; null when the program does not say.</summary>
    public string? TextOfGlyph(int glyph) => _glyph(glyph);

    /// <summary>Reads the program of a font's descriptor; null when the font is not embedded or cannot be read.</summary>
    public static FontProgram? Read(PdfReader reader, PdfDict? descriptor, Func<int, bool> keep)
    {
        foreach (string key in (string[])["FontFile", "FontFile2", "FontFile3"])
        {
            if (reader.Resolve(descriptor?.Get(key)) is not PdfStream stream) continue;
            try
            {
                byte[] data = reader.Decode(stream);
                return key == "FontFile" ? OfType1(data) : EmbeddedTrueType.TryRead(data, keep) is { } font ? OfTrueType(font) : OfCff(data);
            }
            catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
        }
        return null;
    }

    private static FontProgram OfTrueType(EmbeddedTrueType font)
    {
        var codes = new string?[256];
        for (int c = 0; c < 256; c++) codes[c] = font.GlyphOfCode(c) is > 0 and int glyph ? font.TextOfGlyph(glyph) : null;
        return new() { _codes = codes, _glyph = font.TextOfGlyph };
    }

    private static FontProgram? OfCff(byte[] data)
    {
        if (CffNames.TryRead(data) is not { } names) return null;
        return new()
        {
            _codes = names.Encoding is { } own ? [.. own.Select(n => n is null ? null : GlyphNames.ToText(n))] : SimpleEncodings.Standard,
            _glyph = g => (uint)g < (uint)names.Glyphs.Length ? GlyphNames.ToText(names.Glyphs[g]) : null,
        };
    }

    /// <summary>A Type 1 font begins with a part in plain text, and its encoding is there: "dup 65 /A put" for each code.</summary>
    private static FontProgram? OfType1(byte[] data)
    {
        // The part in plain text is some thousands of characters; a file that is no font is not made a string of whole.
        const int MostText = 1 << 20;
        int end = data.AsSpan().IndexOf("eexec"u8);
        string text = Encoding.Latin1.GetString(data, 0, Math.Min(end < 0 ? data.Length : end, MostText));
        int at = text.IndexOf("/Encoding", StringComparison.Ordinal);
        if (at < 0) return null;
        if (StandardEncoding().IsMatch(text, at)) return new() { _codes = SimpleEncodings.Standard };
        var codes = new string?[256];
        foreach (Match m in EncodingEntry().Matches(text, at))
            if (int.TryParse(m.Groups[1].ValueSpan, out int code) && code < 256) codes[code] = GlyphNames.ToText(m.Groups[2].Value);
        return new() { _codes = codes };
    }

    [GeneratedRegex(@"\G/Encoding\s+StandardEncoding\b")]
    private static partial Regex StandardEncoding();

    [GeneratedRegex(@"\bdup\s+(\d{1,3})\s*/([^\s/]+)\s+put\b")]
    private static partial Regex EncodingEntry();
}
