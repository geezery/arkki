using System.Globalization;

namespace Arkki.Pdf.Svg;

/// <summary>Reads CSS colours: names, #rgb, rgb() and hsl(), each with or without an opacity.</summary>
internal static class SvgColors
{
    // The names of CSS Color Module 4 with their values.
    private const string Names =
        "aliceblue f0f8ff antiquewhite faebd7 aqua 00ffff aquamarine 7fffd4 azure f0ffff beige f5f5dc bisque ffe4c4 black 000000 blanchedalmond ffebcd blue 0000ff " +
        "blueviolet 8a2be2 brown a52a2a burlywood deb887 cadetblue 5f9ea0 chartreuse 7fff00 chocolate d2691e coral ff7f50 cornflowerblue 6495ed cornsilk fff8dc crimson dc143c " +
        "cyan 00ffff darkblue 00008b darkcyan 008b8b darkgoldenrod b8860b darkgray a9a9a9 darkgreen 006400 darkgrey a9a9a9 darkkhaki bdb76b darkmagenta 8b008b darkolivegreen 556b2f " +
        "darkorange ff8c00 darkorchid 9932cc darkred 8b0000 darksalmon e9967a darkseagreen 8fbc8f darkslateblue 483d8b darkslategray 2f4f4f darkslategrey 2f4f4f darkturquoise 00ced1 darkviolet 9400d3 " +
        "deeppink ff1493 deepskyblue 00bfff dimgray 696969 dimgrey 696969 dodgerblue 1e90ff firebrick b22222 floralwhite fffaf0 forestgreen 228b22 fuchsia ff00ff gainsboro dcdcdc " +
        "ghostwhite f8f8ff gold ffd700 goldenrod daa520 gray 808080 green 008000 greenyellow adff2f grey 808080 honeydew f0fff0 hotpink ff69b4 indianred cd5c5c " +
        "indigo 4b0082 ivory fffff0 khaki f0e68c lavender e6e6fa lavenderblush fff0f5 lawngreen 7cfc00 lemonchiffon fffacd lightblue add8e6 lightcoral f08080 lightcyan e0ffff " +
        "lightgoldenrodyellow fafad2 lightgray d3d3d3 lightgreen 90ee90 lightgrey d3d3d3 lightpink ffb6c1 lightsalmon ffa07a lightseagreen 20b2aa lightskyblue 87cefa lightslategray 778899 lightslategrey 778899 " +
        "lightsteelblue b0c4de lightyellow ffffe0 lime 00ff00 limegreen 32cd32 linen faf0e6 magenta ff00ff maroon 800000 mediumaquamarine 66cdaa mediumblue 0000cd mediumorchid ba55d3 " +
        "mediumpurple 9370db mediumseagreen 3cb371 mediumslateblue 7b68ee mediumspringgreen 00fa9a mediumturquoise 48d1cc mediumvioletred c71585 midnightblue 191970 mintcream f5fffa mistyrose ffe4e1 moccasin ffe4b5 " +
        "navajowhite ffdead navy 000080 oldlace fdf5e6 olive 808000 olivedrab 6b8e23 orange ffa500 orangered ff4500 orchid da70d6 palegoldenrod eee8aa palegreen 98fb98 " +
        "paleturquoise afeeee palevioletred db7093 papayawhip ffefd5 peachpuff ffdab9 peru cd853f pink ffc0cb plum dda0dd powderblue b0e0e6 purple 800080 rebeccapurple 663399 " +
        "red ff0000 rosybrown bc8f8f royalblue 4169e1 saddlebrown 8b4513 salmon fa8072 sandybrown f4a460 seagreen 2e8b57 seashell fff5ee sienna a0522d silver c0c0c0 " +
        "skyblue 87ceeb slateblue 6a5acd slategray 708090 slategrey 708090 snow fffafa springgreen 00ff7f steelblue 4682b4 tan d2b48c teal 008080 thistle d8bfd8 " +
        "tomato ff6347 turquoise 40e0d0 violet ee82ee wheat f5deb3 white ffffff whitesmoke f5f5f5 yellow ffff00 yellowgreen 9acd32";

    private static readonly Dictionary<string, string> ByName = Names.Split(' ').Chunk(2).ToDictionary(p => p[0], p => p[1]);

    /// <summary>A colour and its opacity.</summary>
    public static (Color Color, double Alpha) Parse(SvgNode node, string text, Color current)
    {
        string s = text.Trim().ToLowerInvariant();
        if (s == "currentcolor") return (current, 1);
        if (s == "transparent") return (Color.Black, 0);
        if (ByName.TryGetValue(s, out string? hex)) return (Hex(hex, 0, 2), 1);
        if (s.StartsWith('#') && s.Length is 4 or 5 or 7 or 9 && s.AsSpan(1).IndexOfAnyExcept("0123456789abcdef") < 0)
        {
            string digits = s.Length < 6 ? string.Concat(s.Skip(1).Select(c => $"{c}{c}")) : s[1..];
            return (Hex(digits, 0, 2), digits.Length == 8 ? Convert.ToInt32(digits[6..], 16) / 255.0 : 1);
        }
        int open = s.IndexOf('(');
        if (open > 0 && s.IndexOf(')') is var close && close > open && s[..open] is "rgb" or "rgba" or "hsl" or "hsla")
        {
            string[] v = s[(open + 1)..close].Split([' ', ',', '/', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            if (v.Length is 3 or 4)
            {
                double alpha = v.Length == 4 ? SvgValues.Share(node, v[3]) : 1;
                if (s.StartsWith("rgb", StringComparison.Ordinal)) return (new Color(Part(v[0]), Part(v[1]), Part(v[2])), alpha);
                return (Hsl(Value(v[0].Replace("deg", "")), SvgValues.Share(node, v[1]), SvgValues.Share(node, v[2])), alpha);
            }
        }
        throw node.Unsupported($"the colour '{SvgNode.Short(text)}'");

        double Value(string part)
        {
            int at = 0;
            return SvgValues.Number(part, ref at) is { } n && (at == part.Length || part[at..] == "%") ? n : throw node.Unsupported($"the colour '{SvgNode.Short(text)}'");
        }
        double Part(string part) => Math.Clamp(Value(part) / (part.EndsWith('%') ? 100 : 255), 0, 1);
    }

    private static Color Hex(string digits, int from, int length)
    {
        double At(int i) => int.Parse(digits.AsSpan(from + i * length, length), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return new Color(At(0), At(1), At(2));
    }

    private static Color Hsl(double hue, double saturation, double lightness)
    {
        hue = (hue % 360 + 360) % 360;
        double a = saturation * Math.Min(lightness, 1 - lightness);
        double At(double n)
        {
            double k = (n + hue / 30) % 12;
            return Math.Clamp(lightness - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)), 0, 1);
        }
        return new Color(At(0), At(8), At(4));
    }
}
