namespace Arkki.Pdf.Invoicing;

/// <summary>Checks and formats account numbers and payment references.</summary>
internal static class Iban
{
    public static string Compact(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>True for a number whose check digits are right (ISO 13616).</summary>
    public static bool IsValid(string text)
    {
        string s = Compact(text);
        return s.Length is >= 15 and <= 34 && char.IsAsciiLetter(s[0]) && char.IsAsciiLetter(s[1]) && (!s.StartsWith("FI", StringComparison.Ordinal) || s.Length == 18) && Mod97(s[4..] + s[..4]) == 1;
    }

    public static bool IsRf(string reference) => Compact(reference) is { Length: >= 5 and <= 25 } s && s.StartsWith("RF", StringComparison.Ordinal) && Mod97(s[4..] + s[..4]) == 1;

    /// <summary>True for a Finnish reference number: up to 20 digits, of which the last checks the others with the weights 7, 3, 1.</summary>
    public static bool IsFinnishReference(string reference)
    {
        string s = Compact(reference).TrimStart('0');
        if (s.Length is < 4 or > 20 || !s.All(char.IsAsciiDigit)) return false;
        int sum = 0;
        for (int i = s.Length - 2, k = 0; i >= 0; i--, k++) sum += (s[i] - '0') * (k % 3) switch { 0 => 7, 1 => 3, _ => 1 };
        return (10 - sum % 10) % 10 == s[^1] - '0';
    }

    /// <summary>
    /// In groups of four from the left; a Finnish reference in groups of five from the right. Other countries have numbers with
    /// the same check digit and write them in one piece, so the groups of five are for a Finnish seller only.
    /// </summary>
    public static string Grouped(string text, bool finnish = true)
    {
        string s = Compact(text);
        bool national = IsFinnishReference(s);
        if (national && !finnish) return s;
        if (national) s = s.TrimStart('0');
        else if (!IsRf(s) && !IsValid(s)) return text.Trim();
        int size = national ? 5 : 4, first = national ? s.Length % 5 : 0;
        return string.Concat(s.Select((c, i) => i > 0 && (i - first) % size == 0 ? " " + c : c.ToString()));
    }

    private static int Mod97(string text)
    {
        int rest = 0;
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) rest = (rest * 10 + (c - '0')) % 97;
            else if (char.IsAsciiLetterUpper(c)) rest = (rest * 100 + (c - 'A' + 10)) % 97;
            else return -1;
        }
        return rest;
    }
}
