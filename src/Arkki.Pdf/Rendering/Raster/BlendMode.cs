namespace Arkki.Pdf.Rendering;

/// <summary>How a colour is mixed with what is under it (ISO 32000-1, 11.3.5).</summary>
internal enum BlendMode
{
    Normal, Multiply, Screen, Overlay, Darken, Lighten, ColorDodge, ColorBurn, HardLight, SoftLight, Difference, Exclusion,
    Hue, Saturation, Color, Luminosity,
}

internal static class Blending
{
    public static BlendMode? Named(string name) => name switch
    {
        "Compatible" => BlendMode.Normal,
        _ => Enum.TryParse(name, out BlendMode mode) && Enum.IsDefined(mode) && !char.IsAsciiDigit(name[0]) ? mode : null,
    };

    /// <summary>The mixed colour of two that are not multiplied by their opacity: <paramref name="s"/> over <paramref name="b"/>.</summary>
    public static (int R, int G, int B) Mix(BlendMode mode, (int R, int G, int B) b, (int R, int G, int B) s)
    {
        if (mode < BlendMode.Hue) return (One(mode, b.R, s.R), One(mode, b.G, s.G), One(mode, b.B, s.B));
        return mode switch
        {
            BlendMode.Hue => WithLight(WithSpread(s, Spread(b)), Light(b)),
            BlendMode.Saturation => WithLight(WithSpread(b, Spread(s)), Light(b)),
            BlendMode.Color => WithLight(s, Light(b)),
            _ => WithLight(b, Light(s)),
        };
    }

    private static int One(BlendMode mode, int b, int s) => mode switch
    {
        BlendMode.Multiply => Pixels.Times(b, s),
        BlendMode.Screen => b + s - Pixels.Times(b, s),
        BlendMode.Overlay => HardLight(s, b),
        BlendMode.Darken => Math.Min(b, s),
        BlendMode.Lighten => Math.Max(b, s),
        BlendMode.ColorDodge => b == 0 ? 0 : s == 255 ? 255 : Math.Min(255, b * 255 / (255 - s)),
        BlendMode.ColorBurn => b == 255 ? 255 : s == 0 ? 0 : 255 - Math.Min(255, (255 - b) * 255 / s),
        BlendMode.HardLight => HardLight(b, s),
        BlendMode.SoftLight => SoftLight(b / 255.0, s / 255.0),
        BlendMode.Difference => Math.Abs(b - s),
        BlendMode.Exclusion => b + s - 2 * Pixels.Times(b, s),
        _ => s,
    };

    private static int HardLight(int b, int s) => s < 128 ? Pixels.Times(b, 2 * s) : b + (2 * s - 255) - Pixels.Times(b, 2 * s - 255);

    private static int SoftLight(double b, double s)
    {
        double v = s <= 0.5 ? b - (1 - 2 * s) * b * (1 - b)
            : b + (2 * s - 1) * ((b <= 0.25 ? ((16 * b - 12) * b + 4) * b : Math.Sqrt(b)) - b);
        return Pixels.FromUnit(v);
    }

    private static int Light((int R, int G, int B) c) => (30 * c.R + 59 * c.G + 11 * c.B + 50) / 100;

    private static int Spread((int R, int G, int B) c) => Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));

    private static (int R, int G, int B) WithSpread((int R, int G, int B) c, int spread)
    {
        int low = Math.Min(c.R, Math.Min(c.G, c.B)), range = Spread(c);
        return range == 0 ? default : ((c.R - low) * spread / range, (c.G - low) * spread / range, (c.B - low) * spread / range);
    }

    private static (int R, int G, int B) WithLight((int R, int G, int B) c, int light)
    {
        int d = light - Light(c), r = c.R + d, g = c.G + d, b = c.B + d;
        int low = Math.Min(r, Math.Min(g, b)), high = Math.Max(r, Math.Max(g, b)), l = Light((r, g, b));
        if (low < 0 && l > low) (r, g, b) = (l + (r - l) * l / (l - low), l + (g - l) * l / (l - low), l + (b - l) * l / (l - low));
        if (high > 255 && high > l) (r, g, b) = (l + (r - l) * (255 - l) / (high - l), l + (g - l) * (255 - l) / (high - l), l + (b - l) * (255 - l) / (high - l));
        return (Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
    }
}
