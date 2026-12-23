using System.Globalization;

namespace Arkki.Pdf;

/// <summary>
/// How numbers and amounts of money are written: <c>NumberStyle.Finnish.Money(1234.5m)</c> is 1 234,50 €. The rules are held
/// here and not read from the culture data of the machine, so a document is the same wherever it is made, also in a container
/// without that data. Arkki never picks a style: the program does. The ready ones can be changed with <c>with</c>.
/// </summary>
/// <remarks>Spaces inside a number, and before a currency or a percent sign, are no-break spaces, so nothing is split at the end of a line.</remarks>
public sealed record NumberStyle
{
    private const string Nbsp = "\u00A0";

    private readonly string _group = Nbsp, _negative = "\u2212", _currency = "\u20AC", _percent = Nbsp + "%";
    private readonly char _decimal = ',';

    /// <summary>1 234,50 € and 25,5 %.</summary>
    public static NumberStyle Finnish { get; } = new();
    /// <summary>1 234,50 kr and 25,5 %.</summary>
    public static NumberStyle Swedish { get; } = new() { Currency = "kr" };
    /// <summary>kr 1 234,50 and 25,5 %.</summary>
    public static NumberStyle Norwegian { get; } = new() { Currency = "kr", CurrencyFirst = true };
    /// <summary>1.234,50 kr. and 25,5 %.</summary>
    public static NumberStyle Danish { get; } = new() { GroupSeparator = ".", Currency = "kr." };
    /// <summary>1 234,50 € and 25,5%.</summary>
    public static NumberStyle Estonian { get; } = new() { PercentSign = "%" };
    /// <summary>1.234,50 € and 25,5 %.</summary>
    public static NumberStyle German { get; } = new() { GroupSeparator = "." };
    /// <summary>€1,234.50 and 25.5%. For pounds or dollars set <see cref="Currency"/>, or give it to <see cref="Money"/>.</summary>
    public static NumberStyle English { get; } = new() { GroupSeparator = ",", DecimalSeparator = '.', CurrencyFirst = true, PercentSign = "%" };

    /// <summary>What stands between groups of three digits: a no-break space by default, "" for none.</summary>
    public string GroupSeparator { get => _group; init => _group = NotNull(value); }

    /// <summary>What stands before the decimals: a comma by default. A table column lines up on it when it is given as <see cref="Layout.TableColumn.DecimalSeparator"/>.</summary>
    public char DecimalSeparator
    {
        get => _decimal;
        init => _decimal = char.IsDigit(value) || char.IsControl(value) ? throw new ArgumentException("A decimal separator is a character such as a comma.", nameof(value)) : value;
    }

    /// <summary>What stands before a negative number: the minus sign (U+2212) by default. Set "-" for a font without it, or for a program that reads the text.</summary>
    public string NegativeSign { get => _negative; init => _negative = NotNull(value); }

    /// <summary>The currency <see cref="Money"/> writes unless it is given another: € by default.</summary>
    public string Currency { get => _currency; init => _currency = NotNull(value); }

    /// <summary>Whether the currency stands before the number. False by default.</summary>
    public bool CurrencyFirst { get; init; }

    /// <summary>What follows a percentage, with its space when it has one: a no-break space and % by default.</summary>
    public string PercentSign { get => _percent; init => _percent = NotNull(value); }

    /// <summary>Which way a number exactly halfway is rounded: away from zero by default, as invoices do (0.125 is 0.13).</summary>
    public MidpointRounding Rounding { get; init; } = MidpointRounding.AwayFromZero;

    /// <summary>A number rounded to <paramref name="decimals"/> decimals, always written out: 1 234,50.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimals"/> is not 0 to 28.</exception>
    public string Number(decimal value, int decimals = 2) => Number(value, decimals, decimals);

    /// <summary>
    /// A number rounded to <paramref name="maxDecimals"/> decimals, without the zeros at its end past <paramref name="minDecimals"/>:
    /// with 0 and 3, a quantity of 2.500 is 2,5 and one of 3 is 3.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A count is not 0 to 28, or the largest is below the smallest.</exception>
    public string Number(decimal value, int minDecimals, int maxDecimals)
    {
        decimal rounded = Rounded(value, minDecimals, maxDecimals);
        return (rounded < 0 ? NegativeSign : "") + Digits(rounded, minDecimals, maxDecimals);
    }

    /// <summary>
    /// An amount with its currency: 1 234,50 €, €1,234.50, kr 1 234,50. A currency placed first that ends in a letter gets a
    /// space after it, and one placed last always gets one before it. "" writes the number alone.
    /// </summary>
    /// <param name="value">The amount.</param>
    /// <param name="currency">A symbol or a code, such as "£" or "USD"; <see cref="Currency"/> when null.</param>
    /// <param name="decimals">How many decimals: 0 for whole crowns or yen.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimals"/> is not 0 to 28.</exception>
    public string Money(decimal value, string? currency = null, int decimals = 2)
    {
        currency ??= Currency;
        string number = Number(value, decimals);
        if (currency.Length == 0) return number;
        if (!CurrencyFirst) return number + Nbsp + currency;
        if (char.IsLetterOrDigit(currency[^1]) || currency[^1] == '.') return currency + Nbsp + number;
        // A symbol joins the digits, and the sign goes before both: −€5.00.
        return number.StartsWith(NegativeSign, StringComparison.Ordinal) ? NegativeSign + currency + number[NegativeSign.Length..] : currency + number;
    }

    /// <summary>A percentage: 25.5 is 25,5 %. The number is written as it is and not multiplied by a hundred.</summary>
    /// <param name="value">The percentage.</param>
    /// <param name="minDecimals">The fewest decimals.</param>
    /// <param name="maxDecimals">The most decimals; zeros at the end are left out down to <paramref name="minDecimals"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A count is not 0 to 28, or the largest is below the smallest.</exception>
    public string Percent(decimal value, int minDecimals = 0, int maxDecimals = 2) => Number(value, minDecimals, maxDecimals) + PercentSign;

    private decimal Rounded(decimal value, int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min, "minDecimals");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(max, 28, "maxDecimals");
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min, "maxDecimals");
        return decimal.Round(value, max, Rounding);
    }

    private string Digits(decimal value, int min, int max)
    {
        string s = Math.Abs(value).ToString("F" + max.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        int end = s.Length, whole = max == 0 ? s.Length : s.Length - max - 1;
        while (end - whole - 1 > min && s[end - 1] == '0') end--;
        var text = new System.Text.StringBuilder(s.Length + 12);
        for (int i = 0; i < whole; i++)
        {
            if (i > 0 && (whole - i) % 3 == 0) text.Append(GroupSeparator);
            text.Append(s[i]);
        }
        if (end > whole + 1) text.Append(DecimalSeparator).Append(s, whole + 1, end - whole - 1);
        return text.ToString();
    }

    private static string NotNull(string value) => value ?? throw new ArgumentNullException(nameof(value));
}
