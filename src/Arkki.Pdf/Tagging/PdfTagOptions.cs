namespace Arkki.Pdf;

/// <summary>
/// What a tag on the canvas says of its content beyond its kind: a description, a language, a text to read in its place,
/// and for the cells of a table drawn by hand, what a header heads and how many rows and columns a cell takes.
/// </summary>
public sealed class PdfTagOptions
{
    /// <summary>What a screen reader says instead of the content: the description of a figure, a formula or a link.</summary>
    public string? Alt { get; init; }

    /// <summary>The language of the content when it is not the document's, as a tag such as "sv" or "en-GB".</summary>
    /// <exception cref="ArgumentException">The value is not a language tag.</exception>
    public string? Language { get => _language; init => _language = LanguageTag.Checked(value, nameof(Language)); }
    private readonly string? _language;

    /// <summary>What a screen reader says in place of the text that is drawn: "yes" for a tick.</summary>
    public string? ActualText { get; init; }

    /// <summary>What an abbreviation in the content stands for, such as "value added tax" for "VAT".</summary>
    public string? Expansion { get; init; }

    /// <summary>For <see cref="PdfTag.TH"/>: what the header cell heads. A column, by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a scope.</exception>
    public PdfHeaderScope Scope
    {
        get => _scope;
        init => _scope = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Scope), value, "Not a scope.");
    }
    private readonly PdfHeaderScope _scope;

    /// <summary>For <see cref="PdfTag.TH"/> and <see cref="PdfTag.TD"/>: how many rows the cell takes; 1 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int RowSpan { get => _rows; init => _rows = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(RowSpan), value, "A cell takes at least one row."); }
    private readonly int _rows = 1;

    /// <summary>For <see cref="PdfTag.TH"/> and <see cref="PdfTag.TD"/>: how many columns the cell takes; 1 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int ColSpan { get => _columns; init => _columns = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(ColSpan), value, "A cell takes at least one column."); }
    private readonly int _columns = 1;

    /// <summary>For <see cref="PdfTag.Table"/>: what the table is about and how it is laid out, for someone who cannot glance over it.</summary>
    public string? Summary { get; init; }
}
