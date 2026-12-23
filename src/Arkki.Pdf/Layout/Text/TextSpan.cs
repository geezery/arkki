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

    /// <summary>The link and its description together; null for a span with no link.</summary>
    internal TextLink? Target => _link is null ? null : new TextLink(_link, string.IsNullOrWhiteSpace(LinkDescription) ? null : LinkDescription);
}
