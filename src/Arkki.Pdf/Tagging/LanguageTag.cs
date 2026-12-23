namespace Arkki.Pdf;

/// <summary>The form of a language tag (BCP 47): "fi", "en-GB", "sr-Latn-RS".</summary>
internal static class LanguageTag
{
    /// <summary>True for parts of one to eight ASCII letters and digits joined by hyphens, the first of letters alone.</summary>
    public static bool IsWellFormed(string tag)
    {
        string[] parts = tag.Split('-');
        return parts[0].All(char.IsAsciiLetter) && parts.All(p => p.Length is >= 1 and <= 8 && p.All(char.IsAsciiLetterOrDigit));
    }

    /// <summary>The tag, or an exception that names <paramref name="property"/>; null stays null.</summary>
    public static string? Checked(string? tag, string property) => tag is null || IsWellFormed(tag) ? tag
        : throw new ArgumentException($"'{tag}' is not a language tag such as \"fi\" or \"en-GB\".", property);
}
