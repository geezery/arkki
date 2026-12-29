namespace Arkki.Pdf.Invoicing;

/// <summary>
/// The check digits of company numbers and addresses, counted as the published checks of Peppol count them: a number that fails
/// here is refused at the receiver's access point.
/// </summary>
internal static class CheckDigits
{
    private static bool Digits(string text, int length) => text.Length == length && text.All(char.IsAsciiDigit);
    private static int D(string text, int index) => text[index] - '0';

    /// <summary>A number as XPath reads one: digits with at most one point, and a minus before them.</summary>
    public static bool IsNumber(string text)
    {
        string s = text.Trim();
        if (s.StartsWith('-')) s = s[1..];
        string[] parts = s.Split('.');
        return parts.Length <= 2 && s.Length > 0 && s != "." && parts.All(p => p.All(char.IsAsciiDigit));
    }

    /// <summary>A GLN of GS1: 13 digits, the last of which checks the others with the weights 3 and 1.</summary>
    public static bool Gln(string text)
    {
        if (!Digits(text, 13)) return false;
        int sum = 0;
        for (int i = 0; i < 12; i++) sum += D(text, 11 - i) * (i % 2 == 0 ? 3 : 1);
        return (10 - sum % 10) % 10 == D(text, 12);
    }

    /// <summary>A Norwegian organisation number: 9 digits, the last by modulus 11 with the weights 2 to 7 from the right.</summary>
    public static bool Norwegian(string text)
    {
        if (!Digits(text, 9) || text.All(c => c == '0')) return false;
        int sum = 0;
        for (int i = 0; i < 8; i++) sum += D(text, 7 - i) * (i % 6 + 2);
        return (11 - sum % 11) % 11 == D(text, 8);
    }

    /// <summary>A Swedish organisation number: the tenth digit checks the nine before it by the Luhn algorithm.</summary>
    public static bool Swedish(string text)
    {
        if (text.Length < 10 || !text.All(char.IsAsciiDigit)) return false;
        int sum = 0;
        for (int i = 0; i < 9; i++) sum += i % 2 == 0 ? D(text, 8 - i) * 2 % 10 + D(text, 8 - i) * 2 / 10 : D(text, 8 - i);
        return (10 - sum % 10) % 10 == D(text, 9);
    }

    /// <summary>A Belgian enterprise number: 10 digits that begin with 0 or 1, the last two being 97 less the rest of the first eight.</summary>
    public static bool Belgian(string text) =>
        Digits(text, 10) && text[0] is '0' or '1' && 97 - int.Parse(text[..8], System.Globalization.CultureInfo.InvariantCulture) % 97 == int.Parse(text[8..], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A Greek tax number (TIN): the ninth digit checks the eight before it with the powers of two.</summary>
    public static bool Greek(string text)
    {
        if (text.Length < 9 || text.AsSpan(0, 9).ContainsAnyExceptInRange('0', '9')) return false;
        int sum = 0;
        for (int i = 0; i < 8; i++) sum += D(text, 7 - i) << (i + 1);
        return sum % 11 % 10 == D(text, 8);
    }

    /// <summary>An Australian business number: 11 digits whose weighted sum, with one taken off the first, divides by 89.</summary>
    public static bool Australian(string text)
    {
        if (!Digits(text, 11)) return false;
        int sum = (D(text, 0) - 1) * 10;
        for (int i = 1; i < 11; i++) sum += D(text, i) * (2 * i - 1);
        return sum % 89 == 0;
    }

    /// <summary>A VAT number of Luxembourg: LU and 8 digits, the last two being the rest of the first six divided by 89.</summary>
    public static bool LuxembourgVat(string text) =>
        text.Length == 10 && text.StartsWith("LU", StringComparison.Ordinal) && Digits(text[2..], 8)
        && int.Parse(text[2..8], System.Globalization.CultureInfo.InvariantCulture) % 89 == int.Parse(text[8..], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A number of the register of legal persons of Luxembourg (matricule): 11 digits, checked by modulus 11.</summary>
    public static bool LuxembourgRegister(string text)
    {
        if (!Digits(text, 11)) return false;
        int kind = D(text, 4) * 10 + D(text, 5), sum = 0;
        if (kind < 20) return false;
        ReadOnlySpan<int> weights = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        for (int i = 0; i < 10; i++) sum += D(text, i) * weights[i];
        int rest = sum % 11, check = D(text, 10), plain = rest == 0 ? 0 : 11 - rest, other = rest == 0 ? 1 : rest == 1 ? 0 : 12 - rest;
        return check == plain || kind == 24 && check == other;
    }

    /// <summary>An Italian tax code (codice fiscale) by its form: 11 digits for a company, or the 16 characters of a person.</summary>
    public static bool ItalianTaxCode(string text)
    {
        if (text.Length == 11) return text.All(char.IsAsciiDigit);
        return text.Length == 16 && text.AsSpan(0, 6).IndexOfAnyExcept(Letters) < 0 && char.IsAsciiDigit(text[6]) && char.IsAsciiDigit(text[7]) && char.IsAsciiLetter(text[8])
            && char.IsAsciiDigit(text[9]) && char.IsAsciiDigit(text[10]) && char.IsAsciiDigit(text[14]) && char.IsAsciiLetter(text[15]);
    }

    private static readonly System.Buffers.SearchValues<char> Letters = System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");

    /// <summary>An Italian VAT number (partita IVA) when it begins with IT: 11 digits by the Luhn algorithm. Any other beginning passes.</summary>
    public static bool ItalianVat(string text)
    {
        if (!text.StartsWith("IT", StringComparison.OrdinalIgnoreCase)) return true;
        string code = text[2..];
        if (!Digits(code, 11)) return false;
        int sum = 0;
        for (int i = 0; i < 11; i++) sum += i % 2 == 0 ? D(code, i) : D(code, i) * 2 % 10 + D(code, i) * 2 / 10;
        return sum % 10 == 0;
    }
}
