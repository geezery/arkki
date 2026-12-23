using System.Globalization;
using System.Text.Json;

namespace Arkki.Pdf.Layout;

/// <summary>
/// One value of a template's JSON, with its place in the file. A tenant writes the template, so every value is
/// checked as it is read and every complaint says where: <c>$.content.children[2].text</c>. An object remembers
/// which of its keys were asked for, and <see cref="Done"/> refuses the ones nobody asked for: a mistyped key
/// must not be dropped in silence.
/// </summary>
internal sealed class TemplateNode
{
    /// <summary>The largest length a template may give, in points: 35 metres, far beyond any page.</summary>
    public const double MaxLength = 100_000;

    // Keys are tracked in a 64-bit mask; no element has anywhere near that many.
    private const int MaxKeys = 64;

    private readonly JsonElement _json;
    private readonly TemplateNode? _parent;
    private readonly string? _key;
    private readonly int _index;
    private readonly string _rootName = "$";
    private ulong _used;
    private int _keys = -1;   // how many keys the object has, once one has been looked for

    /// <summary>The root of a template.</summary>
    public TemplateNode(JsonElement root) => (_json, _index) = (root, -1);

    /// <summary>The root of a part of a template, named in messages as <paramref name="rootName"/>, read with <paramref name="theme"/>.</summary>
    public TemplateNode(JsonElement root, string rootName, TemplateTheme? theme) => (_json, _index, _rootName, Theme) = (root, -1, rootName, theme);

    private TemplateNode(JsonElement json, TemplateNode parent, string key, int index) =>
        (_json, _parent, _key, _index, Theme) = (json, parent, key, index, parent.Theme);

    /// <summary>
    /// The colours and sizes <c>"@name"</c> stands for; set on the root before anything below it is read, and passed
    /// on to every value below.
    /// </summary>
    public TemplateTheme? Theme { get; set; }

    /// <summary>A fresh view of the same value, for reading it again: a repeated row is read once for each item.</summary>
    public TemplateNode Again() => _parent is null ? new TemplateNode(_json, _rootName, Theme) : new TemplateNode(_json, _parent, _key!, _index);

    /// <summary>Where the value is, as a JSON path. Built only for a message, since most templates are fine.</summary>
    public string Path => _parent is null ? _rootName : _index < 0 ? $"{_parent.Path}.{_key}" : $"{_parent.Path}.{_key}[{_index}]";

    /// <summary>A complaint about this value.</summary>
    public InvalidDataException Error(string message, Exception? inner = null) => new($"Template, at {Path}: {message}", inner);

    /// <summary>A complaint about the value of one of this object's keys.</summary>
    public InvalidDataException Error(string key, string message) => new($"Template, at {Path}.{key}: {message}");

    private InvalidDataException ErrorAt(string? key, string message) => key is null ? Error(message) : Error(key, message);

    /// <summary>True when the key's value refers to the theme ("@name"), for a place that takes no theme value.</summary>
    public bool IsThemeValue(string key) => Find(key, out JsonElement v) && ThemeName(v) is not null;

    /// <summary>The JSON value itself, to keep a part of the template for reading later.</summary>
    public JsonElement Json => _json;

    /// <summary>True for a JSON string.</summary>
    public bool IsString => _json.ValueKind == JsonValueKind.String;
    /// <summary>True for a JSON object.</summary>
    public bool IsObject => _json.ValueKind == JsonValueKind.Object;

    // ---- an object's keys ----

    private bool Find(string key, out JsonElement value)
    {
        if (!IsObject) throw Error("must be an object.");
        value = default;
        bool found = false;
        int i = 0;
        foreach (JsonProperty property in _json.EnumerateObject())
        {
            if (i >= MaxKeys) throw Error($"has more than {MaxKeys} keys.");
            if (property.NameEquals(key))
            {
                if (found) throw Error(key, "the key is given twice.");
                found = true;
                value = property.Value;
                _used |= 1UL << i;
            }
            i++;
        }
        _keys = i;
        return found;
    }

    /// <summary>
    /// True when every key of the object has been asked for, so there is no other to look for. Each look goes through all
    /// the keys, and most texts have two of the many they may have.
    /// </summary>
    public bool AllRead => _keys >= 0 && System.Numerics.BitOperations.PopCount(_used) == _keys;

    /// <summary>True when the object has the key. The key counts as asked for.</summary>
    public bool Has(string key) => Find(key, out _);

    /// <summary>The value of a key, of any kind; null when the key is absent.</summary>
    public TemplateNode? Child(string key) => Find(key, out JsonElement value) ? new TemplateNode(value, this, key, -1) : null;

    /// <summary>The value of a key that must be there.</summary>
    public TemplateNode Required(string key) => Child(key) ?? throw Error($"the key \"{key}\" is missing.");

    /// <summary>The items of the array under a key; none when the key is absent and not <paramref name="required"/>.</summary>
    public IEnumerable<TemplateNode> Items(string key, bool required = false)
    {
        if (!Find(key, out JsonElement array))
        {
            if (required) throw Error($"the key \"{key}\" is missing.");
            yield break;
        }
        if (array.ValueKind != JsonValueKind.Array) throw Error(key, "must be an array.");
        int i = 0;
        foreach (JsonElement item in array.EnumerateArray()) yield return new TemplateNode(item, this, key, i++);
    }

    /// <summary>
    /// The members of an object whose keys are names the template chose, such as its styles, in the order
    /// written. Such an object has no unknown keys, so <see cref="Done"/> is not for it.
    /// </summary>
    public IEnumerable<(string Name, TemplateNode Value)> Members()
    {
        if (!IsObject) throw Error("must be an object.");
        foreach (JsonProperty property in _json.EnumerateObject())
            yield return (property.Name, new TemplateNode(property.Value, this, property.Name, -1));
    }

    /// <summary>Refuses a key that was never asked for. Called when everything the element knows has been read.</summary>
    public void Done()
    {
        if (!IsObject) return;
        int i = 0;
        foreach (JsonProperty property in _json.EnumerateObject())
        {
            if (i >= MaxKeys) throw Error($"has more than {MaxKeys} keys.");
            if ((_used & (1UL << i)) == 0) throw Error($"the key \"{Shorten(property.Name)}\" is not known here.");
            i++;
        }
    }

    // A mistyped key is echoed so it can be found, but a megabyte of it is not.
    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "…";

    // ---- values under a key ----

    /// <summary>A text; null when the key is absent.</summary>
    public string? String(string key) => Find(key, out JsonElement v) ? ParseString(v, key) : null;

    /// <summary>A text that must be there.</summary>
    public string RequiredString(string key) => String(key) ?? throw Error($"the key \"{key}\" is missing.");

    /// <summary>True or false.</summary>
    public bool Bool(string key, bool fallback) => !Find(key, out JsonElement v) ? fallback : v.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw Error(key, "must be true or false."),
    };

    /// <summary>A whole number in a range.</summary>
    public int Int(string key, int fallback, int min, int max)
    {
        if (!Find(key, out JsonElement v)) return fallback;
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out int n) || n < min || n > max)
            throw Error(key, $"must be a whole number from {min} to {max}.");
        return n;
    }

    /// <summary>A whole number in a range; null when the key is absent.</summary>
    public int? Int(string key, int min, int max) => Has(key) ? Int(key, min, min, max) : null;

    /// <summary>A plain number in a range, such as a line height.</summary>
    public double Number(string key, double fallback, double min, double max) =>
        Find(key, out JsonElement v) ? ParseNumber(v, key, min, max) : fallback;

    /// <summary>A plain number in a range; null when the key is absent.</summary>
    public double? Number(string key, double min, double max) => Find(key, out JsonElement v) ? ParseNumber(v, key, min, max) : null;

    /// <summary>A length in points: a number, or a text with a unit such as "20mm" or "12pt".</summary>
    public double Length(string key, double fallback) => Find(key, out JsonElement v) ? ParseLength(v, key) : fallback;

    /// <summary>A length in points; null when the key is absent.</summary>
    public double? Length(string key) => Find(key, out JsonElement v) ? ParseLength(v, key) : null;

    /// <summary>A length that must be there.</summary>
    public double RequiredLength(string key) => Length(key) ?? throw Error($"the key \"{key}\" is missing.");

    /// <summary>A width that must be there: a length, a share of what is left such as "*" or "2*", or "auto".</summary>
    public Len RequiredWidth(string key)
    {
        if (!Find(key, out JsonElement v)) throw Error($"the key \"{key}\" is missing.");
        if (v.ValueKind == JsonValueKind.String && v.ValueEquals("auto")) return Len.Auto();
        if (v.ValueKind == JsonValueKind.String && v.GetString() is { } text && text.EndsWith('*'))
        {
            if (text.Length == 1) return Len.Star();
            if (!TryNumber(text.AsSpan(0, text.Length - 1), out double weight) || weight <= 0 || weight > 1000)
                throw Error(key, "a share of the width is \"*\" or a weight from above 0 to 1000 before it, such as \"2*\".");
            return Len.Star(weight);
        }
        return Len.Pt(ParseLength(v, key));
    }

    /// <summary>A colour: "#RRGGBB", or [red, green, blue] from 0 to 1. Null when the key is absent.</summary>
    public Color? Color(string key)
    {
        if (!Find(key, out JsonElement v)) return null;
        if (ThemeName(v) is { } name)
            return Theme is not null && Theme.TryGetColor(name, out Color themed) ? themed
                : throw Error(key, $"no colour is named '{name}'; {Theme?.Describe(colors: true) ?? "there is no theme"}.");
        if (v.ValueKind == JsonValueKind.String && v.GetString() is ['#', _, _, _, _, _, _] hex
            && int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
            return new Color(((rgb >> 16) & 255) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0);
        if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() == 3)
            return new Color(ParseNumber(v[0], key, 0, 1), ParseNumber(v[1], key, 0, 1), ParseNumber(v[2], key, 0, 1));
        throw Error(key, "a colour is \"#RRGGBB\" or [red, green, blue] with numbers from 0 to 1.");
    }

    /// <summary>One of a fixed set of words, such as an alignment.</summary>
    public T Choice<T>(string key, T fallback, (string Name, T Value)[] choices)
    {
        return Find(key, out JsonElement v) ? ParseChoice(v, key, choices) : fallback;
    }

    private T ParseChoice<T>(JsonElement v, string? key, (string Name, T Value)[] choices)
    {
        if (v.ValueKind == JsonValueKind.String)
            foreach (var (name, value) in choices)
                if (v.ValueEquals(name)) return value;
        throw ErrorAt(key, $"must be one of: {string.Join(", ", choices.Select(c => c.Name))}.");
    }

    // ---- this value itself, where a key takes more than one kind of value ----

    /// <summary>This value as a text.</summary>
    public string Text => ParseString(_json, null);

    /// <summary>This value as a length in points.</summary>
    public double AsLength() => ParseLength(_json, null);

    /// <summary>This value as a plain number in a range.</summary>
    public double AsNumber(double min, double max) => ParseNumber(_json, null, min, max);

    /// <summary>This value as one of a fixed set of words.</summary>
    public T AsChoice<T>((string Name, T Value)[] choices) => ParseChoice(_json, null, choices);

    private string ParseString(JsonElement v, string? key) =>
        v.ValueKind == JsonValueKind.String ? v.GetString()! : throw ErrorAt(key, "must be a text.");

    /// <summary>The name after the '@' of a value that refers to the theme, such as "@primary"; null for any other value.</summary>
    private static string? ThemeName(JsonElement v) =>
        v.ValueKind == JsonValueKind.String && v.GetString() is ['@', .. var name] ? name : null;

    private double ThemeSize(string name, string? key) =>
        Theme is not null && Theme.TryGetSize(name, out double points) ? points
            : throw ErrorAt(key, $"no size is named '{name}'; {Theme?.Describe(colors: false) ?? "there is no theme"}.");

    private double ParseNumber(JsonElement v, string? key, double min, double max)
    {
        if (ThemeName(v) is { } name)
        {
            double themed = ThemeSize(name, key);
            return themed >= min && themed <= max ? themed
                : throw ErrorAt(key, $"the theme's '{name}' is {Invariant(themed)}; this must be a number from {Invariant(min)} to {Invariant(max)}.");
        }
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out double n) || !(n >= min && n <= max))
            throw ErrorAt(key, $"must be a number from {Invariant(min)} to {Invariant(max)}.");
        return n;
    }

    private double ParseLength(JsonElement v, string? key)
    {
        double points = double.NaN;
        if (ThemeName(v) is { } name) points = ThemeSize(name, key);
        else if (v.ValueKind == JsonValueKind.Number) v.TryGetDouble(out points);
        else if (v.ValueKind == JsonValueKind.String)
        {
            ReadOnlySpan<char> text = v.GetString();
            if (text.EndsWith("mm", StringComparison.Ordinal) && TryNumber(text[..^2], out double mm)) points = Unit.Mm(mm);
            else if (text.EndsWith("pt", StringComparison.Ordinal) && TryNumber(text[..^2], out double pt)) points = pt;
        }
        if (!(points >= 0 && points <= MaxLength))
            throw ErrorAt(key, $"a length is a number of points or a text such as \"20mm\" or \"12pt\", from 0 to {Invariant(MaxLength)} points.");
        return points;
    }

    // Digits and a decimal point only: no sign, no exponent, no spaces, and the same in every culture.
    private static bool TryNumber(ReadOnlySpan<char> text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);
}
