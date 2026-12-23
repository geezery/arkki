using System.Text;

namespace Arkki.Pdf.Layout;

/// <summary>
/// Placeholders in a template's texts: <c>{{name}}</c>, or <c>{{name:format}}</c> for a number, with spaces allowed inside
/// the braces. That is the whole language: there are no expressions, and a format says what a number is and not how a
/// country writes it (<see cref="TemplateFormat"/>).
/// </summary>
internal static class TemplateText
{
    /// <summary>The placeholder for the page number, known in a header and a footer.</summary>
    public const string PageNumber = "page";
    /// <summary>The placeholder for the number of pages, known in a header and a footer.</summary>
    public const string PageCount = "pages";

    private const int MaxNameLength = 64;

    /// <summary>True for a name a template can use: letters, digits, '_', '.' and '-', at most 64 of them.</summary>
    public static bool IsName(ReadOnlySpan<char> name)
    {
        if (name.Length is 0 or > MaxNameLength) return false;
        foreach (char c in name)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '.' or '-')) return false;
        return true;
    }

    /// <summary>Refuses a name that a template could not write.</summary>
    public static void CheckName(string name, string parameter)
    {
        ArgumentNullException.ThrowIfNull(name, parameter);
        if (!IsName(name))
            throw new ArgumentException($"'{name}' cannot be used as a name: use 1 to {MaxNameLength} letters, digits, '_', '.' or '-'.", parameter);
    }

    /// <summary>The name when the text is one placeholder without a format and nothing else, so its value can be passed on as it is; null otherwise.</summary>
    public static string? OnlyName(string text)
    {
        if (!text.StartsWith("{{", StringComparison.Ordinal) || !text.EndsWith("}}", StringComparison.Ordinal) || text.Length < 5) return null;
        ReadOnlySpan<char> name = text.AsSpan(2, text.Length - 4).Trim(' ');
        return IsName(name) ? name.ToString() : null;
    }

    /// <summary>
    /// Puts values in the place of the placeholders. A value is not read again, so braces in the data stay
    /// as they are. Throws <see cref="FormatException"/> for "{{" that does not start a placeholder: a typing
    /// mistake should not end up printed on an invoice.
    /// </summary>
    public static string Expand<TState>(string text, TState state, Func<TState, string, TemplateFormat?, string> value)
    {
        int open = text.IndexOf("{{", StringComparison.Ordinal);
        if (open < 0) return text;
        var result = new StringBuilder(text.Length + 16);
        int from = 0;
        while (open >= 0)
        {
            int close = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
            ReadOnlySpan<char> name = close < 0 ? default : text.AsSpan(open + 2, close - open - 2), format = default;
            int colon = name.IndexOf(':');
            if (colon >= 0)
            {
                format = name[(colon + 1)..];
                name = name[..colon];
            }
            name = name.Trim(' ');
            if (!IsName(name))
                throw new FormatException($"'{{{{' at character {open + 1} does not start a placeholder of the form {{{{name}}}}; a text cannot hold '{{{{' itself, so pass it in the data.");
            TemplateFormat? asked = null;
            if (colon >= 0)
                asked = TemplateFormat.TryParse(format, out TemplateFormat read) ? read
                    : throw new FormatException($"'{{{{{name}:…}}}}' has a format that is not known: {TemplateFormat.Expected}.");
            result.Append(text, from, open - from).Append(value(state, name.ToString(), asked));
            from = close + 2;
            open = text.IndexOf("{{", from, StringComparison.Ordinal);
        }
        return result.Append(text, from, text.Length - from).ToString();
    }
}
