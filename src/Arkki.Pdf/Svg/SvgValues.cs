using System.Globalization;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

/// <summary>Reads the values of attributes and properties: numbers, lengths, colours, transformations and lists.</summary>
internal static class SvgValues
{
    /// <summary>What a length is measured against: the font size, and the size of the viewport for percentages.</summary>
    internal readonly record struct Units(double FontSize, double Width, double Height)
    {
        public double Diagonal => Math.Sqrt((Width * Width + Height * Height) / 2);
    }

    internal enum Side { X, Y, Other }

    /// <summary>A number at <paramref name="at"/>, which moves past it; null when there is none. Numbers may stand without a space between them.</summary>
    public static double? Number(string s, ref int at)
    {
        int i = at;
        if (i < s.Length && s[i] is '+' or '-') i++;
        int digits = i;
        while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
        bool any = i > digits;
        if (i < s.Length && s[i] == '.')
        {
            int fraction = ++i;
            while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
            any |= i > fraction;
        }
        if (!any) return null;
        if (i < s.Length && s[i] is 'e' or 'E')
        {
            int e = i + 1;
            if (e < s.Length && s[e] is '+' or '-') e++;
            if (e < s.Length && char.IsAsciiDigit(s[e])) // else the e begins a unit, such as em
            {
                while (e < s.Length && char.IsAsciiDigit(s[e])) e++;
                i = e;
            }
        }
        double value = double.Parse(s.AsSpan(at, i - at), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!double.IsFinite(value) || Math.Abs(value) > 1e9) return null;
        at = i;
        return value;
    }

    public static void Skip(string s, ref int at)
    {
        while (at < s.Length && (char.IsWhiteSpace(s[at]) || s[at] == ',')) at++;
    }

    public static double[] Numbers(SvgNode node, string text)
    {
        var list = new List<double>();
        int at = 0;
        for (Skip(text, ref at); at < text.Length; Skip(text, ref at))
            list.Add(Number(text, ref at) ?? throw node.Damaged($"'{SvgNode.Short(text)}' is not a list of numbers"));
        return [.. list];
    }

    public static double Length(SvgNode node, string text, Units units, Side side = Side.Other)
    {
        text = text.Trim();
        int at = 0;
        if (Number(text, ref at) is not { } value)
            throw text.Contains('(') ? node.Unsupported($"a computed length ('{SvgNode.Short(text)}')") : node.Damaged($"'{SvgNode.Short(text)}' is not a length");
        double unit = text[at..].Trim().ToLowerInvariant() switch
        {
            "" or "px" => 1,
            "pt" => 96 / 72.0,
            "pc" => 16,
            "mm" => 96 / 25.4,
            "cm" => 96 / 2.54,
            "q" => 96 / 101.6,
            "in" => 96,
            "em" => units.FontSize,
            "ex" or "ch" => units.FontSize / 2,
            "rem" => 16,
            "%" => (side switch { Side.X => units.Width, Side.Y => units.Height, _ => units.Diagonal }) / 100,
            _ => throw node.Unsupported($"the length '{SvgNode.Short(text)}'"),
        };
        return value * unit;
    }

    public static double Length(SvgNode node, string attribute, Units units, Side side, double missing) =>
        node.Property(attribute) is { } text && text != "auto" ? Length(node, text, units, side) : missing;

    /// <summary>A number between 0 and 1, or a percentage.</summary>
    public static double Share(SvgNode node, string text)
    {
        int at = 0;
        text = text.Trim();
        double value = Number(text, ref at) ?? throw node.Damaged($"'{SvgNode.Short(text)}' is not a number");
        return Math.Clamp(text.EndsWith('%') ? value / 100 : value, 0, 1);
    }

    /// <summary>Follows a transform attribute, or the same as a CSS property with its units.</summary>
    public static Affine Transform(SvgNode node, string? text)
    {
        Affine m = Affine.Identity;
        if (text is null or "none") return m;
        int at = 0;
        for (Skip(text, ref at); at < text.Length; Skip(text, ref at))
        {
            int open = text.IndexOf('(', at), close = text.IndexOf(')', at);
            if (open < 0 || close < open) throw node.Damaged($"'{SvgNode.Short(text)}' is not a transformation");
            string name = text[at..open].Trim();
            double[] v = Arguments(node, name, text[(open + 1)..close]);
            at = close + 1;
            double V(int i) => i < v.Length ? v[i] : 0;
            Affine one = (name.ToLowerInvariant(), v.Length) switch
            {
                ("matrix", 6) => new Affine(v[0], v[1], v[2], v[3], v[4], v[5]),
                ("translate", 1 or 2) => new Affine(1, 0, 0, 1, v[0], V(1)),
                ("translatex", 1) => new Affine(1, 0, 0, 1, v[0], 0),
                ("translatey", 1) => new Affine(1, 0, 0, 1, 0, v[0]),
                ("scale", 1) => new Affine(v[0], 0, 0, v[0], 0, 0),
                ("scale", 2) => new Affine(v[0], 0, 0, v[1], 0, 0),
                ("scalex", 1) => new Affine(v[0], 0, 0, 1, 0, 0),
                ("scaley", 1) => new Affine(1, 0, 0, v[0], 0, 0),
                ("rotate", 1) => Rotation(v[0]),
                ("rotate", 3) => new Affine(1, 0, 0, 1, -v[1], -v[2]).Then(Rotation(v[0])).Then(new Affine(1, 0, 0, 1, v[1], v[2])),
                ("skewx", 1) => new Affine(1, 0, Math.Tan(v[0] * Math.PI / 180), 1, 0, 0),
                ("skewy", 1) => new Affine(1, Math.Tan(v[0] * Math.PI / 180), 0, 1, 0, 0),
                _ => throw node.Unsupported($"the transformation '{SvgNode.Short(text)}'"),
            };
            m = one.Then(m);
        }
        return m;
    }

    private static double[] Arguments(SvgNode node, string name, string text)
    {
        bool angles = name.StartsWith("rotate", StringComparison.OrdinalIgnoreCase) || name.StartsWith("skew", StringComparison.OrdinalIgnoreCase);
        var values = new List<double>();
        foreach (string word in text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            int at = 0;
            while (at < word.Length)
            {
                double value = Number(word, ref at) ?? throw node.Damaged($"'{SvgNode.Short(text)}' is not a list of numbers");
                int unit = at;
                while (at < word.Length && (char.IsAsciiLetter(word[at]) || word[at] == '%')) at++;
                string u = word[unit..at].ToLowerInvariant();
                values.Add(u switch
                {
                    "" or "px" or "deg" => value,
                    "rad" when angles => value * 180 / Math.PI,
                    "turn" when angles => value * 360,
                    _ when !angles && u != "%" => Length(node, value.ToString("R", CultureInfo.InvariantCulture) + u, new Units(16, 0, 0)),
                    _ => throw node.Unsupported($"the transformation '{name}({SvgNode.Short(text)})'"),
                });
            }
        }
        return [.. values];
    }

    public static Affine Rotation(double degrees)
    {
        // The quarter turns are exact, whatever a machine's sine of them is.
        double turn = (degrees % 360 + 360) % 360;
        (double sin, double cos) = turn switch { 0 => (0.0, 1.0), 90 => (1, 0), 180 => (0, -1), 270 => (-1, 0), _ => Math.SinCos(degrees * Math.PI / 180) };
        return new Affine(cos, sin, -sin, cos, 0, 0);
    }

    /// <summary>
    /// How a view box is placed into a viewport (<c>preserveAspectRatio</c>); the identity without a view box.
    /// </summary>
    public static Affine Fit(SvgNode node, Rect? viewBox, double width, double height)
    {
        if (viewBox is not { } box) return Affine.Identity;
        double sx = width / (box.X1 - box.X0), sy = height / (box.Y1 - box.Y0);
        string[] how = (node.Attribute("preserveAspectRatio") ?? "xMidYMid").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        double dx = 0, dy = 0;
        if (how[0] != "none")
        {
            sx = sy = how.Contains("slice") ? Math.Max(sx, sy) : Math.Min(sx, sy);
            double Share(string min, string mid) => how[0].Contains(min) ? 0 : how[0].Contains(mid) ? 0.5 : 1;
            dx = (width - (box.X1 - box.X0) * sx) * Share("xMin", "xMid");
            dy = (height - (box.Y1 - box.Y0) * sy) * Share("YMin", "YMid");
        }
        return new Affine(sx, 0, 0, sy, dx - box.X0 * sx, dy - box.Y0 * sy);
    }

    public static Rect? ViewBox(SvgNode node)
    {
        if (node.Attribute("viewBox") is not { } text) return null;
        double[] v = Numbers(node, text);
        if (v.Length != 4 || v[2] < 0 || v[3] < 0) throw node.Damaged($"the view box '{SvgNode.Short(text)}' is not four numbers with a size");
        return new Rect(v[0], v[1], v[0] + v[2], v[1] + v[3]);
    }

    /// <summary>The properties that the short form <c>font: italic bold 12px/1.5 Inter, sans-serif</c> stands for.</summary>
    public static IEnumerable<(string Name, string Value)> Font(SvgNode node, string text)
    {
        if (text is "inherit") yield break;
        string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i].ToLowerInvariant();
            if (w is "normal" or "small-caps") continue;
            if (w is "italic" or "oblique") yield return ("font-style", w);
            else if (w is "bold" or "bolder" or "lighter" || w.Length == 3 && w.All(char.IsAsciiDigit)) yield return ("font-weight", w);
            else
            {
                yield return ("font-size", words[i].Split('/')[0]);
                if (i + 1 < words.Length) yield return ("font-family", string.Join(' ', words[(i + 1)..]));
                yield break;
            }
        }
        throw node.Unsupported($"the font '{SvgNode.Short(text)}'");
    }
}
