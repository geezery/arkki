namespace Arkki.Pdf.Layout;

/// <summary>
/// The values a template is filled with, by name: texts for its placeholders and lists for its repeated rows.
/// Texts arrive formatted. Dates, numbers and money look different in every country and a template has no
/// formatting language, so the application formats them and passes strings.
/// <code>
/// var data = new TemplateData()
///     .Set("number", "1187")
///     .Set("lines", order.Lines.Select(l => new TemplateData()
///         .Set("name", l.Name)
///         .Set("total", l.Total.ToString("N2", fi))));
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

    /// <summary>The value set for <paramref name="name"/>: a string or a <see cref="TemplateData"/> array.</summary>
    internal bool TryGet(string name, out object value) => _values.TryGetValue(name, out value!);
}
