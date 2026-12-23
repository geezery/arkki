namespace Arkki.Pdf.Layout;

/// <content>How a template's numbers are written.</content>
internal static partial class TemplateCodec
{
    // By language tag and not by name: the tag is what the data has for "language" too, so one placeholder serves both.
    private static readonly (string Tag, NumberStyle Style)[] NumberStyles =
    [
        ("fi", NumberStyle.Finnish), ("sv", NumberStyle.Swedish), ("nb", NumberStyle.Norwegian), ("nn", NumberStyle.Norwegian), ("no", NumberStyle.Norwegian),
        ("da", NumberStyle.Danish), ("et", NumberStyle.Estonian), ("de", NumberStyle.German), ("en", NumberStyle.English),
    ];

    // Each number of a long document repeats these, so they stay as short as any real one is.
    private const int MaxSeparator = 4, MaxSign = 12;

    // "numbers": "fi"
    // "numbers": {"language": "{{language}}", "currency": "{{currency}}", "currencyFirst": true, "groupSeparator": "", "decimalSeparator": ",", "negativeSign": "-", "percentSign": "%"}
    private static NumberStyle? ReadNumbers(TemplateNode? n, TemplateScope s)
    {
        if (n is null) return null;
        if (n.IsString) return StyleOf(n, s);
        if (!n.IsObject) throw n.Error("must be a language such as \"fi\", or an object that says how numbers are written.");
        NumberStyle style = n.Child("language") is { } language ? StyleOf(language, s)
            : s.Numbers ?? throw n.Error("needs a \"language\" to start from, such as \"fi\"; the application gives none either (TemplateResources.Numbers).");
        style = style with
        {
            GroupSeparator = Sign("groupSeparator", MaxSeparator) ?? style.GroupSeparator,
            NegativeSign = Sign("negativeSign", MaxSeparator) ?? style.NegativeSign,
            Currency = Sign("currency", MaxSign) ?? style.Currency,
            CurrencyFirst = n.Bool("currencyFirst", style.CurrencyFirst),
            PercentSign = Sign("percentSign", MaxSign) ?? style.PercentSign,
        };
        if (Sign("decimalSeparator", 1) is { } separator && !(s.Check && separator.Length == 0))
            style = separator.Length == 1 && !char.IsDigit(separator[0]) && !char.IsControl(separator[0]) && !char.IsSurrogate(separator[0])
                ? style with { DecimalSeparator = separator[0] }
                : throw n.Error("decimalSeparator", "is one character, such as \",\" or \".\".");
        n.Done();
        return style;

        string? Sign(string key, int longest)
        {
            if (n.Child(key) is not { } given) return null;
            string text = s.Expand(given);
            return text.Length <= longest ? text : throw given.Error($"must be at most {longest} character{(longest == 1 ? "" : "s")}.");
        }
    }

    private static NumberStyle StyleOf(TemplateNode language, TemplateScope s)
    {
        string tag = s.Expand(language);
        // In a check a placeholder is empty: any style will do to read the rest with.
        if (s.Check && tag != language.Text) return NumberStyle.Finnish;
        int dash = tag.IndexOf('-');
        ReadOnlySpan<char> primary = dash < 0 ? tag : tag.AsSpan(0, dash);
        foreach (var (known, style) in NumberStyles)
            if (primary.Equals(known, StringComparison.OrdinalIgnoreCase)) return style;
        throw language.Error($"the numbers of '{Shorten(tag)}' are not known: use {string.Join(", ", NumberStyles.Select(k => k.Tag))}, or an object that says how they are written.");
    }
}
