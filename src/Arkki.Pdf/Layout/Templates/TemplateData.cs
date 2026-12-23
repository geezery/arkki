namespace Arkki.Pdf.Layout;

/// <summary>
/// The values a template is filled with, by name: texts and numbers for its placeholders and lists for its repeated rows.
/// A number is written as its placeholder asks, such as <c>{{total:money}}</c>, in the way of the template's language or of
/// <see cref="TemplateResources.Numbers"/>. Anything else, such as a date, arrives as a finished text.
/// <code>
/// var data = new TemplateData()
///     .Set("number", "1187")
///     .Set("lines", order.Lines.Select(l => new TemplateData()
///         .Set("name", l.Name)
///         .Set("total", l.Total)));      // a decimal, for {{total:money}}
/// </code>
/// Inside a repeated row a name is looked up in the row's item first and then in the data around it, so a
/// row can also show a value of the whole document.
/// </summary>
public sealed partial class TemplateData
{
    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);

    /// <summary>
    /// Sets the text for the placeholder <c>{{name}}</c>. Null counts as an empty text: the placeholder prints
    /// nothing and an element that is present <c>"when"</c> the value is, is left out.
    /// </summary>
    /// <param name="name">Letters, digits, '_', '.' and '-'; <c>page</c> and <c>pages</c> are taken by the page number and the page count.</param>
    /// <param name="value">The text, already formatted.</param>
    public TemplateData Set(string name, string? value)
    {
        _values[CheckName(name)] = value ?? "";
        return this;
    }

    /// <summary>
    /// Sets a number. The placeholder says what it is: <c>{{name:number}}</c>, <c>{{name:money}}</c> or <c>{{name:percent}}</c>,
    /// with the decimals after it when they matter, such as <c>{{name:number 0-3}}</c>. Without a format it prints as plain
    /// digits with a point, the same in every language. Null counts as an empty text, also with a format; zero does not.
    /// </summary>
    /// <param name="name">Letters, digits, '_', '.' and '-'.</param>
    /// <param name="value">The number. A percentage is given as it reads: 25.5 for 25.5 %.</param>
    public TemplateData Set(string name, decimal? value)
    {
        _values[CheckName(name)] = value is { } number ? new TemplateNumber(number, number.ToString(System.Globalization.CultureInfo.InvariantCulture)) : "";
        return this;
    }

    internal void Set(string name, TemplateNumber number) => _values[CheckName(name)] = number;

    /// <summary>
    /// Sets the list a <c>"repeat"</c> entry of the template goes through: one item for each row. An empty
    /// list gives no rows, and an element present <c>"when"</c> the list is, is left out.
    /// </summary>
    /// <param name="name">Letters, digits, '_', '.' and '-'.</param>
    /// <param name="items">The values of each row. The list is copied now; later changes to it are not seen.</param>
    public TemplateData Set(string name, IEnumerable<TemplateData> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        TemplateData[] copy = [.. items];
        if (Array.IndexOf(copy, null) >= 0) throw new ArgumentException("The list holds a null item.", nameof(items));
        _values[CheckName(name)] = copy;
        return this;
    }

    private static string CheckName(string name)
    {
        TemplateText.CheckName(name, nameof(name));
        if (name is TemplateText.PageNumber or TemplateText.PageCount)
            throw new ArgumentException($"'{name}' is the template's own name for the page {(name == TemplateText.PageNumber ? "number" : "count")}; pass the value under another name.", nameof(name));
        return name;
    }

    /// <summary>The value set for <paramref name="name"/>: a string, a <see cref="TemplateNumber"/> or a <see cref="TemplateData"/> array.</summary>
    internal bool TryGet(string name, out object value) => _values.TryGetValue(name, out value!);
}
