namespace Arkki.Pdf.Reading;

/// <summary>A place where searched text was found: see <see cref="PdfReader.SearchText(string, PdfTextSearchOptions?)"/>.</summary>
public sealed class PdfTextMatch
{
    internal PdfTextMatch(int pageIndex, string text, IReadOnlyList<PdfBox> boxes) { PageIndex = pageIndex; Text = text; Boxes = boxes; }

    /// <summary>The page the text is on, counted from zero.</summary>
    public int PageIndex { get; }

    /// <summary>The text as the page has it, with a line break (<c>\n</c>) where it wraps.</summary>
    public string Text { get; }

    /// <summary>
    /// Where the text is, in the page's canvas coordinates: one box for each line it touches, in reading order. There
    /// is always at least one.
    /// </summary>
    public IReadOnlyList<PdfBox> Boxes { get; }

    /// <summary>The text and its page, for debugging.</summary>
    public override string ToString() => $"page {PageIndex}: {Text}";
}
