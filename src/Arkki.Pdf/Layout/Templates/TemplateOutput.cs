using System.Text.Json;

namespace Arkki.Pdf.Layout;

/// <summary>
/// Writes an element tree as template JSON: the mirror of <see cref="TemplateNode"/>. Objects become the
/// names the application gave them in its <see cref="TemplateResources"/>, and a value equal to the default
/// is left out so that a written template stays short enough to read and edit.
/// </summary>
internal sealed class TemplateOutput(Utf8JsonWriter json, TemplateResources resources, List<(string Name, TextStyle Style)> styles)
{
    private int _depth;
    private (double? Before, double? After) _space;

    /// <summary>The JSON being written.</summary>
    public Utf8JsonWriter Json => json;

    /// <summary>The styles that had no name in the resources and were given one here, in the order they were met.</summary>
    public IReadOnlyList<(string Name, TextStyle Style)> Styles => styles;

    /// <summary>Starts an element of the given type; close it with <see cref="End"/>.</summary>
    public void Begin(string type)
    {
        json.WriteStartObject();
        json.WriteString("type", type);
        Number("spaceBefore", _space.Before);
        Number("spaceAfter", _space.After);
        _space = default;
    }

    /// <summary>Gives the element begun next the space keys of the <see cref="Spaced"/> around it.</summary>
    public void SpaceNext(double? before, double? after) => _space = (before, after);

    /// <summary>Closes an object.</summary>
    public void End() => json.WriteEndObject();

    /// <summary>Writes an element as the value of a key.</summary>
    public void Element(string key, Element element)
    {
        json.WritePropertyName(key);
        Element(element);
    }

    /// <summary>Writes an element as the next value.</summary>
    public void Element(Element element)
    {
        // A tree built in code can hold itself; the limit turns that into a message instead of a stack overflow.
        if (++_depth > TemplateScope.MaxDepth)
            throw new ArgumentException($"The elements are nested more than {TemplateScope.MaxDepth} deep, which a template cannot hold.");
        TemplateCodec.Write(element ?? throw new ArgumentException("The tree holds a null element."), this);
        _depth--;
    }

    /// <summary>Writes a text that may hold placeholders.</summary>
    public void Text(string key, string text)
    {
        json.WritePropertyName(key);
        Text(text);
    }

    /// <summary>Writes a text that may hold placeholders as the next value.</summary>
    public void Text(string text)
    {
        try
        {
            TemplateText.Expand(text, 0, static (_, _, _) => "");
        }
        catch (FormatException e)
        {
            throw new ArgumentException($"The text \"{text}\" cannot be stored in a template: {e.Message}");
        }
        json.WriteStringValue(text);
    }

    /// <summary>Writes a number. Lengths are written in points.</summary>
    public void Number(string key, double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentException($"\"{key}\" is not a finite number and cannot be stored in a template.");
        json.WriteNumber(key, value);
    }

    /// <summary>Writes an array of numbers.</summary>
    public void Numbers(string key, ReadOnlySpan<double> values)
    {
        json.WriteStartArray(key);
        foreach (double v in values)
        {
            if (!double.IsFinite(v)) throw new ArgumentException($"\"{key}\" holds a number that is not finite and cannot be stored in a template.");
            json.WriteNumberValue(v);
        }
        json.WriteEndArray();
    }

    /// <summary>Writes a number unless it is the default.</summary>
    public void Number(string key, double value, double fallback)
    {
        if (value != fallback) Number(key, value);
    }

    /// <summary>Writes a number when there is one.</summary>
    public void Number(string key, double? value)
    {
        if (value is { } v) Number(key, v);
    }

    /// <summary>Writes a whole number unless it is the default.</summary>
    public void Int(string key, int value, int fallback)
    {
        if (value != fallback) json.WriteNumber(key, value);
    }

    /// <summary>Writes a whole number when there is one.</summary>
    public void Int(string key, int? value)
    {
        if (value is { } v) json.WriteNumber(key, v);
    }

    /// <summary>Writes true or false unless it is the default.</summary>
    public void Bool(string key, bool value, bool fallback)
    {
        if (value != fallback) json.WriteBoolean(key, value);
    }

    /// <summary>Writes a width: points as a number, a share of the rest as "*" or "2*", the content's width as "auto".</summary>
    public void Width(string key, Len width)
    {
        if (width.IsAuto) json.WriteString(key, "auto");
        else if (!width.IsStar) Number(key, width.Value);
        else if (!double.IsFinite(width.Value)) throw new ArgumentException($"\"{key}\" is not a finite share of the width.");
        else json.WriteString(key, width.Value == 1 ? "*" : width.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "*");
    }

    /// <summary>Writes a colour when there is one: "#rrggbb" when that says it exactly, the three numbers otherwise.</summary>
    public void Color(string key, Color? color)
    {
        if (color is not { } c) return;
        int r = (int)Math.Round(c.R * 255), g = (int)Math.Round(c.G * 255), b = (int)Math.Round(c.B * 255);
        if (new Color(r / 255.0, g / 255.0, b / 255.0) == c)
        {
            json.WriteString(key, $"#{r:x2}{g:x2}{b:x2}");
            return;
        }
        if (!(c.R is >= 0 and <= 1 && c.G is >= 0 and <= 1 && c.B is >= 0 and <= 1))
            throw new ArgumentException($"The colour of \"{key}\" has a part outside 0 to 1 and cannot be stored in a template.");
        json.WriteStartArray(key);
        json.WriteNumberValue(c.R);
        json.WriteNumberValue(c.G);
        json.WriteNumberValue(c.B);
        json.WriteEndArray();
    }

    /// <summary>Writes one of a fixed set of words unless it is the default.</summary>
    public void Choice<T>(string key, T value, T fallback, (string Name, T Value)[] choices)
    {
        EqualityComparer<T> same = EqualityComparer<T>.Default;
        if (same.Equals(value, fallback)) return;
        foreach (var (name, candidate) in choices)
        {
            if (!same.Equals(candidate, value)) continue;
            json.WriteString(key, name);
            return;
        }
        throw new ArgumentException($"\"{key}\" has the value {value}, which a template cannot hold.");
    }

    /// <summary>Writes a text style by name. A style the resources do not name gets a name and a definition under "styles".</summary>
    public void Style(string key, TextStyle style)
    {
        string? name = resources.Styles.NameOf(style);
        if (name is null)
        {
            foreach (var (given, candidate) in styles)
                if (candidate == style) { name = given; break; }
        }
        if (name is null)
        {
            // style1, style2, … in the order met, stepping over names the application uses.
            int number = styles.Count;
            do name = "style" + ++number;
            while (resources.Styles.Contains(name) || styles.Exists(s => s.Name == name));
            styles.Add((name, style));
        }
        json.WriteString(key, name);
    }

    /// <summary>Writes a font family by the name the resources give it.</summary>
    public void Font(string key, FontFamily family) => json.WriteString(key, NameOf(resources.Fonts, family));

    /// <summary>Writes an image by the name the resources give it.</summary>
    public void Image(string key, PdfImage image) => json.WriteString(key, NameOf(resources.Images, image));

    /// <summary>Writes a page graphic by the name the resources give it.</summary>
    public void Graphic(string key, PdfGraphic graphic) => json.WriteString(key, NameOf(resources.Graphics, graphic));

    /// <summary>Writes a hyphenator, when there is one, by the name the resources give it.</summary>
    public void Hyphenator(string key, IHyphenator? hyphenator)
    {
        if (hyphenator is not null) json.WriteString(key, NameOf(resources.Hyphenators, hyphenator));
    }

    private static string NameOf<T>(TemplateResources.Named<T> named, T value) where T : class =>
        named.NameOf(value) ?? throw new ArgumentException(
            $"The tree uses a {named.Kind} that the resources do not name. A template stores names only: add the {named.Kind} to the TemplateResources first.");
}
