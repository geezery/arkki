using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// What a glyph's name says it stands for: "Adieresis" is Ä and "uni20AC" is €. Names follow the rules of the Adobe
/// Glyph List Specification; one that says nothing, such as "g23", has no text.
/// </summary>
/// <remarks>
/// The names are the Adobe Glyph List 2.0 (THIRD-PARTY-NOTICES.md). glyph-names.bin is zlib-compressed text: on each
/// line a name and the characters it stands for, in hexadecimal.
/// </remarks>
internal static class GlyphNames
{
    // No real name is longer; one in a hostile file can be megabytes.
    private const int MaxLength = 256;

    private static readonly Lazy<Dictionary<string, string>> Names = new(Load);

    /// <summary>The text of a glyph with this name: empty for one that draws no character (".notdef"), null when the name does not tell.</summary>
    /// <param name="name">The name.</param>
    /// <param name="dingbats">True in the font ZapfDingbats, whose signs have names of their own (a1 to a206).</param>
    public static string? ToText(string name, bool dingbats = false)
    {
        if (name.Length is 0 or > MaxLength) return null;
        if (name is "nonmarkingreturn" or "NULL" or "CR") return "";
        // What follows a period is the variant of the letter: "a.sc" is an a in small capitals.
        int period = name.IndexOf('.', StringComparison.Ordinal);
        if (period >= 0) name = name[..period];
        if (name.Length == 0) return "";
        if (!name.Contains('_', StringComparison.Ordinal)) return Component(name, dingbats);
        var text = new StringBuilder();
        foreach (string part in name.Split('_')) // a ligature: "f_f_i"
        {
            if (Component(part, dingbats) is not { } letters) return null;
            text.Append(letters);
        }
        return text.ToString();
    }

    private static string? Component(string name, bool dingbats)
    {
        if (name.Length == 0) return null; // "f__i" and "_" have a part of nothing
        if (dingbats && DingbatNames.Of(name) is { } sign) return sign;
        if (Names.Value.TryGetValue(name, out string? text)) return text;
        if (name.StartsWith("uni", StringComparison.Ordinal) && name.Length >= 7 && (name.Length - 3) % 4 == 0)
        {
            var units = new StringBuilder();
            for (int i = 3; i < name.Length; i += 4)
            {
                if (Scalar(name.AsSpan(i, 4)) is not { } c) return null;
                units.Append(c);
            }
            return units.ToString();
        }
        return name[0] == 'u' && name.Length is >= 5 and <= 7 ? Scalar(name.AsSpan(1)) : null;
    }

    /// <summary>The character of a number in capital hexadecimal digits; null for anything else, such as half of a surrogate pair.</summary>
    private static string? Scalar(ReadOnlySpan<char> digits)
    {
        foreach (char c in digits) if (!char.IsAsciiHexDigitUpper(c)) return null;
        int value = int.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return value > 0 && Rune.IsValid(value) ? new Rune(value).ToString() : null;
    }

    private static Dictionary<string, string> Load()
    {
        using Stream resource = typeof(GlyphNames).Assembly.GetManifestResourceStream("Arkki.Pdf.glyph-names.bin")!;
        using var lines = new StreamReader(new ZLibStream(resource, CompressionMode.Decompress), Encoding.ASCII);
        var names = new Dictionary<string, string>(4300, StringComparer.Ordinal);
        while (lines.ReadLine() is { } line)
        {
            string[] parts = line.Split(' ');
            names[parts[0]] = string.Concat(parts.Skip(1).Select(p => (char)int.Parse(p, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)));
        }
        return names;
    }
}
