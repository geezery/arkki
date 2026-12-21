namespace Arkki.Pdf.Reading;

/// <summary>
/// How <see cref="PdfReader.SearchText(string, PdfTextSearchOptions?)"/> compares letters. With nothing set, letters
/// must be the same characters. No option depends on a language or on the machine's settings.
/// </summary>
public sealed class PdfTextSearchOptions
{
    /// <summary>Upper and lower case match each other.</summary>
    public bool IgnoreCase { get; init; }

    /// <summary>
    /// Characters that differ only in form match each other (Unicode's compatibility equivalence, NFKC): the ligature
    /// "ﬁ" matches "fi", a full-width "１" matches "1", and "ä" matches an "a" followed by a combining diaeresis, which
    /// is how some programs write it. An "a" still does not match "ä".
    /// </summary>
    public bool IgnoreCharacterForms { get; init; }

    /// <summary>
    /// The text is found only as whole words: no letter, digit or underscore may stand next to a letter or digit at
    /// either end of it.
    /// </summary>
    public bool WholeWords { get; init; }
}
