namespace Arkki.Pdf.Layout;

/// <summary>
/// Named colours, sizes and fonts that templates refer to instead of writing them out: <c>"color": "@primary"</c>,
/// <c>"size": "@heading"</c>, <c>"spacing": "@gap"</c>, <c>"font": "@heading"</c>. One template then serves several
/// brands, or every tenant of a system, with each one's look supplied by the application through
/// <see cref="TemplateResources.Theme"/>. A template may name defaults of its own under <c>"theme"</c>; the
/// application's theme takes their place where it names the same value. A font role names a font family the
/// application supplies (<see cref="TemplateResources.AddFont"/>), never a file.
/// <para>A theme can be stored as data beside the templates: <see cref="Parse"/> reads the JSON of a template's own
/// <c>"theme"</c> block and <see cref="ToJson"/> writes it.</para>
/// <para>Fill a theme once and then share it: any number of documents may bind with it at the same time, as long as
/// nothing changes it meanwhile.</para>
/// <code>
/// var theme = new TemplateTheme().SetColor("primary", new Color(0.1, 0.25, 0.43)).SetSize("heading", 18);
/// var resources = new TemplateResources { Theme = theme }.AddFont("sans", fonts);
/// </code>
/// </summary>
public sealed class TemplateTheme
{
    private readonly Dictionary<string, Color> _colors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _sizes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _fonts = new(StringComparer.Ordinal);

    /// <summary>
    /// Names a font role, used in a template's style as <c>"font": "@role"</c>: the role stands for the font family the
    /// application supplied as <paramref name="font"/>, as in <c>SetFont("heading", "serif")</c>. A second call with
    /// the role replaces it.
    /// </summary>
    public TemplateTheme SetFont(string role, string font)
    {
        TemplateText.CheckName(role, nameof(role));
        TemplateText.CheckName(font, nameof(font));
        _fonts[role] = font;
        return this;
    }

    /// <summary>The font roles named so far and the fonts they stand for, in role order.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Fonts => [.. _fonts.OrderBy(c => c.Key, StringComparer.Ordinal)];

    internal bool TryGetFont(string role, out string font) => _fonts.TryGetValue(role, out font!);

    /// <summary>
    /// Reads a theme stored as JSON, in the form of a template's <c>"theme"</c> block:
    /// <c>{"colors": {"primary": "#19416e"}, "sizes": {"heading": 18, "gap": "4mm"}, "fonts": {"heading": "serif"}}</c>.
    /// A theme is untrusted input like a template: a mistake ends in <see cref="InvalidDataException"/> with its place as
    /// a JSON path.
    /// </summary>
    /// <exception cref="InvalidDataException">The text is not such a theme, or is larger than 4 MiB.</exception>
    public static TemplateTheme Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return TemplateCodec.ReadTheme(new TemplateNode(DocumentTemplate.ParseElement(json, "theme"), "$", null))!;
    }

    /// <summary>The theme as indented JSON, in the form <see cref="Parse"/> reads, with names in order.</summary>
    public string ToJson()
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var json = new System.Text.Json.Utf8JsonWriter(buffer, new System.Text.Json.JsonWriterOptions
            { Indented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            var w = new TemplateOutput(json, new TemplateResources(), []);
            json.WriteStartObject();
            if (_colors.Count > 0)
            {
                json.WriteStartObject("colors");
                foreach (var (name, color) in Colors) w.Color(name, color);
                json.WriteEndObject();
            }
            if (_sizes.Count > 0)
            {
                json.WriteStartObject("sizes");
                foreach (var (name, size) in Sizes) json.WriteNumber(name, size);
                json.WriteEndObject();
            }
            if (_fonts.Count > 0)
            {
                json.WriteStartObject("fonts");
                foreach (var (role, font) in Fonts) json.WriteString(role, font);
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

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
        foreach (var (k, v) in _fonts) merged._fonts[k] = v;
        foreach (var (k, v) in over._colors) merged._colors[k] = v;
        foreach (var (k, v) in over._sizes) merged._sizes[k] = v;
        foreach (var (k, v) in over._fonts) merged._fonts[k] = v;
        return merged;
    }

    /// <summary>The names for a message, sorted so that it reads the same on every run.</summary>
    internal string Describe(bool colors) => Describe(colors ? _colors.Keys : _sizes.Keys, colors ? "colours" : "sizes");

    internal string DescribeFonts() => Describe(_fonts.Keys, "font roles");

    private static string Describe(IEnumerable<string> names, string what)
    {
        string[] sorted = [.. names.Order(StringComparer.Ordinal).Take(20)];
        return sorted.Length == 0 ? $"the theme names no {what}" : $"the theme names: {string.Join(", ", sorted)}";
    }
}
