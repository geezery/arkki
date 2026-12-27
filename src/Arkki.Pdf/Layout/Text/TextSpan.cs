namespace Arkki.Pdf.Layout;

/// <summary>A run of text in one style, for paragraphs that mix styles: <c>new TextBlock([new("Due ", body), new("today", body with { Bold = true })])</c>.</summary>
/// <param name="Text">The text of the run.</param>
/// <param name="Style">How the run looks.</param>
public sealed record TextSpan(string Text, TextStyle Style)
{
    /// <summary>
    /// The address the text opens when clicked, e.g. <c>new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev") }</c>.
    /// The link covers exactly the span's text, on every line it wraps to. It must be an absolute URI.
    /// </summary>
    public Uri? Link
    {
        get => _link;
        init => _link = value is null || value.IsAbsoluteUri ? value
            : throw new ArgumentException("A link must be an absolute URI such as https://example.com/ or mailto:name@example.com.", nameof(Link));
    }
    private readonly Uri? _link;

    /// <summary>
    /// What a screen reader says of the link instead of its text, for a text that says little by itself such as "here";
    /// null (the default) for the text. Used in a tagged document (<see cref="PdfDocument.Tagged"/>) and only with a
    /// <see cref="Link"/>.
    /// </summary>
    public string? LinkDescription { get; init; }

    /// <summary>
    /// The language of the span when it is not the paragraph's, as a tag such as "sv" or "en-GB": a screen reader then
    /// says the words as that language says them. Null (the default) for the language around it. Used in a tagged document.
    /// </summary>
    /// <exception cref="ArgumentException">The value is not a language tag.</exception>
    public string? Language { get => _language; init => _language = LanguageTag.Checked(value, nameof(Language)); }
    private readonly string? _language;

    /// <summary>
    /// What a screen reader says in place of the span's text: "yes" for a tick, "minus 3" for "−3". The text is still what
    /// is seen and copied. Null (the default) for the text itself. Keep such a span short enough to stay on one page.
    /// </summary>
    public string? ActualText { get; init; }

    /// <summary>
    /// What an abbreviation stands for, such as "value added tax" for "VAT": a screen reader can say it in full. Null (the
    /// default) for none.
    /// </summary>
    public string? Expansion { get; init; }

    /// <summary>The link and what a reader is told of the span, together; null for a span that has none of them.</summary>
    internal TextLink? Target => _link is null && _language is null && string.IsNullOrEmpty(ActualText) && string.IsNullOrEmpty(Expansion) ? null
        : new TextLink(_link, _link is null || string.IsNullOrWhiteSpace(LinkDescription) ? null : LinkDescription, _language,
            string.IsNullOrEmpty(ActualText) ? null : ActualText, string.IsNullOrEmpty(Expansion) ? null : Expansion);
}
