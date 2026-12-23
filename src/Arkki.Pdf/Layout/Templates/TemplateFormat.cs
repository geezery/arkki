using System.Globalization;

namespace Arkki.Pdf.Layout;

/// <summary>
/// How a placeholder writes a number: what follows the colon in <c>{{total:money}}</c>, <c>{{quantity:number 0-3}}</c> or
/// <c>{{vat:percent 1}}</c>. It says what the number is and how many decimals it has; the <see cref="NumberStyle"/> says how
/// that looks. There is no more to it: no patterns, and nothing is calculated.
/// </summary>
internal readonly record struct TemplateFormat(TemplateFormat.Kind What, int MinDecimals, int MaxDecimals)
{
    /// <summary>What the number is.</summary>
    public enum Kind
    {
        /// <summary>A plain number, with two decimals unless it says otherwise.</summary>
        Number,
        /// <summary>An amount with its currency, with two decimals unless it says otherwise.</summary>
        Money,
        /// <summary>A percentage, with at most two decimals unless it says otherwise.</summary>
        Percent,
    }

    /// <summary>What a mistyped format is answered with.</summary>
    public const string Expected = "a format is number, money or percent, with the decimals after it when they matter, such as \"number 0\", \"number 0-3\" or \"money 0\"";

    /// <summary>Reads a format: a word, then one count of decimals or the fewest and the most.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out TemplateFormat format)
    {
        format = default;
        text = text.Trim(' ');
        int space = text.IndexOf(' ');
        ReadOnlySpan<char> word = space < 0 ? text : text[..space], decimals = space < 0 ? default : text[(space + 1)..].Trim(' ');
        Kind kind;
        if (word.SequenceEqual("number")) kind = Kind.Number;
        else if (word.SequenceEqual("money")) kind = Kind.Money;
        else if (word.SequenceEqual("percent")) kind = Kind.Percent;
        else return false;
        int min = kind == Kind.Percent ? 0 : 2, max = 2;
        if (!decimals.IsEmpty)
        {
            int dash = decimals.IndexOf('-');
            // An amount has a fixed number of decimals; the others may leave out zeros at the end.
            if (dash >= 0 && kind == Kind.Money) return false;
            if (!Count(dash < 0 ? decimals : decimals[..dash], out min) || !Count(dash < 0 ? decimals : decimals[(dash + 1)..], out max) || max < min) return false;
        }
        format = new TemplateFormat(kind, min, max);
        return true;
    }

    private static bool Count(ReadOnlySpan<char> text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count <= 28;

    /// <summary>The number as the style writes it.</summary>
    public string Write(decimal value, NumberStyle style) => What switch
    {
        Kind.Money => style.Money(value, decimals: MaxDecimals),
        Kind.Percent => style.Percent(value, MinDecimals, MaxDecimals),
        _ => style.Number(value, MinDecimals, MaxDecimals),
    };
}

/// <summary>A number in a template's data: its value for a format, and the text it prints as without one.</summary>
internal sealed record TemplateNumber(decimal Value, string Text);
