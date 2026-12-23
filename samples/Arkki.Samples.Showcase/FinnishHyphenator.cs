using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Hyphenates Finnish by its one simple rule: a syllable begins at a consonant that has a vowel after it. Words with other
/// breaks, such as loan words and compounds, need a word list; this is enough for a contract's plain text.
/// </summary>
internal sealed class FinnishHyphenator : IHyphenator
{
    private const string Vowels = "aeiouyåäö";

    public IEnumerable<int> BreakPoints(string word)
    {
        // The comma or full stop after a word comes with it.
        int end = word.Length;
        while (end > 0 && !char.IsLetter(word[end - 1])) end--;
        if (end < 6 || !word[..end].All(char.IsLetter)) yield break;
        // At least three letters stay on either side: a shorter piece looks like a mistake.
        for (int i = 3; i <= end - 3; i++)
            if (!Vowel(word[i]) && Vowel(word[i + 1]) && word[..i].Any(Vowel)) yield return i;
    }

    private static bool Vowel(char c) => Vowels.Contains(char.ToLowerInvariant(c));
}
