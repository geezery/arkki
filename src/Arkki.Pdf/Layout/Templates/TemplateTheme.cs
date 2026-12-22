namespace Arkki.Pdf.Layout;

/// <summary>
/// Named colours and sizes that templates refer to instead of writing them out: <c>"color": "@primary"</c>,
/// <c>"size": "@heading"</c>, <c>"spacing": "@gap"</c>. One template then serves several brands, or every tenant of a
/// system, with each one's colours and sizes supplied by the application through <see cref="TemplateResources.Theme"/>.
/// A template may name defaults of its own under <c>"theme"</c>; the application's theme takes their place where it
/// names the same value. Fonts are themed the same way already: a template names a font family, and the application
/// decides which family that name is (<see cref="TemplateResources.AddFont"/>).
/// <code>
/// var theme = new TemplateTheme().SetColor("primary", new Color(0.1, 0.25, 0.43)).SetSize("heading", 18);
/// var resources = new TemplateResources { Theme = theme }.AddFont("sans", fonts);
/// </code>
/// </summary>
public sealed class TemplateTheme
{
    private readonly Dictionary<string, Color> _colors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _sizes = new(StringComparer.Ordinal);

    /// <summary>Names a colour, used in a template as <c>"@name"</c> wherever a colour goes. A second call with the name replaces it.</summary>
    public TemplateTheme SetColor(string name, Color color)
    {
        TemplateText.CheckName(name, nameof(name));
        if (!(color.R is >= 0 and <= 1 && color.G is >= 0 and <= 1 && color.B is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(color), color, "A theme colour has red, green and blue from 0 to 1.");
        _colors[name] = color;
        return this;
    }

    /// <summary>
    /// Names a size in points, used in a template as <c>"@name"</c> wherever a length or a number goes: a font size, a
    /// spacing, a column width, a margin. A second call with the name replaces it.
    /// </summary>
    public TemplateTheme SetSize(string name, double points)
    {
        TemplateText.CheckName(name, nameof(name));
        if (!double.IsFinite(points) || points < 0 || points > TemplateNode.MaxLength)
            throw new ArgumentOutOfRangeException(nameof(points), points, $"A theme size is from 0 to {TemplateNode.MaxLength} points.");
        _sizes[name] = points;
        return this;
    }

    /// <summary>The colours named so far, in name order.</summary>
    public IReadOnlyList<KeyValuePair<string, Color>> Colors => [.. _colors.OrderBy(c => c.Key, StringComparer.Ordinal)];

    /// <summary>The sizes named so far, in name order.</summary>
    public IReadOnlyList<KeyValuePair<string, double>> Sizes => [.. _sizes.OrderBy(c => c.Key, StringComparer.Ordinal)];

    internal bool TryGetColor(string name, out Color color) => _colors.TryGetValue(name, out color);

    internal bool TryGetSize(string name, out double points) => _sizes.TryGetValue(name, out points);

    /// <summary>This theme with <paramref name="over"/> laid on top: its values win.</summary>
    internal TemplateTheme With(TemplateTheme? over)
    {
        if (over is null) return this;
        var merged = new TemplateTheme();
        foreach (var (k, v) in _colors) merged._colors[k] = v;
        foreach (var (k, v) in _sizes) merged._sizes[k] = v;
        foreach (var (k, v) in over._colors) merged._colors[k] = v;
        foreach (var (k, v) in over._sizes) merged._sizes[k] = v;
        return merged;
    }

    /// <summary>The names for a message, sorted so that it reads the same on every run.</summary>
    internal string Describe(bool colors)
    {
        IEnumerable<string> names = colors ? _colors.Keys : _sizes.Keys;
        string[] sorted = [.. names.Order(StringComparer.Ordinal).Take(20)];
        return sorted.Length == 0 ? $"the theme names no {(colors ? "colours" : "sizes")}" : $"the theme names: {string.Join(", ", sorted)}";
    }
}
