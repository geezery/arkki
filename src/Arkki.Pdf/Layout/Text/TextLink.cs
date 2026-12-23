namespace Arkki.Pdf.Layout;

/// <summary>Where a span's text leads, and what a screen reader says of it when that is not the text itself.</summary>
internal sealed record TextLink(Uri Target, string? Description);
