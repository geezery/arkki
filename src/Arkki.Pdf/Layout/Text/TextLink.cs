namespace Arkki.Pdf.Layout;

/// <summary>
/// What a span is beyond its text and its style: where it leads, and what a screen reader is told of it. A span with a
/// language, a text to read in its place or an expansion has one without an address.
/// </summary>
internal sealed record TextLink(Uri? Target, string? Description, string? Language = null, string? ActualText = null, string? Expansion = null);
