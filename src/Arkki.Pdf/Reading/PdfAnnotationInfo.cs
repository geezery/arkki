namespace Arkki.Pdf.Reading;

/// <summary>
/// An annotation of a page: a reviewer's comment, marked text, a link, or a form field's place. Everything in it is what
/// the file says; the author's name, for one, is proof of nothing. See <see cref="PdfReader.GetAnnotations"/>.
/// </summary>
public sealed class PdfAnnotationInfo
{
    internal PdfAnnotationInfo() { }

    /// <summary>What the annotation is.</summary>
    public required PdfAnnotationKind Kind { get; init; }

    /// <summary>The kind as the file names it, such as "Highlight" or "Stamp"; empty when it names none.</summary>
    public required string Subtype { get; init; }

    /// <summary>The rectangle the annotation takes, in the page's canvas coordinates.</summary>
    public required PdfBox Bounds { get; init; }

    /// <summary>
    /// The places marked, in the page's canvas coordinates: a highlight over three lines has three boxes. The bounds
    /// alone when the file does not list them. <see cref="PdfReader.ExtractText(int, PdfBox)"/> gives the text in one.
    /// </summary>
    public required IReadOnlyList<PdfBox> Boxes { get; init; }

    /// <summary>The comment's text, or the description of what has none; null when not given.</summary>
    public string? Contents { get; init; }

    /// <summary>Who made it, as the program that wrote it put it; null when not given. For a form field, null.</summary>
    public string? Author { get; init; }

    /// <summary>What it is about; null when not given.</summary>
    public string? Subject { get; init; }

    /// <summary>When it was last changed, exactly as the file writes it, which can be in any form; null when not given.</summary>
    public string? ModifiedText { get; init; }

    /// <summary>When it was last changed; null when not given or not written as a PDF date.</summary>
    public DateTimeOffset? Modified { get; init; }

    /// <summary>Its colour; null when it has none. A grey or CMYK colour is converted to RGB.</summary>
    public Color? Color { get; init; }

    /// <summary>Whether it is hidden, printed, locked and so on.</summary>
    public PdfAnnotationFlags Flags { get; init; }

    /// <summary>Whether it is shown open, for a note or its pop-up window; null when the file does not say.</summary>
    public bool? IsOpen { get; init; }

    /// <summary>The index, in the same list, of the annotation this one replies to; null when it is not a reply.</summary>
    public int? ReplyTo { get; init; }

    /// <summary>
    /// The address a link opens; null when it opens none. It is as the file writes it and may be of any kind, a
    /// <c>javascript:</c> or <c>file:</c> address included: check it before opening or showing it as a link.
    /// </summary>
    public string? Uri { get; init; }

    /// <summary>The place in this document a link leads to; null when it leads to none.</summary>
    public PdfDestination? Destination { get; init; }

    /// <summary>The kind and the text, for debugging.</summary>
    public override string ToString() => $"{Subtype}: {Contents ?? Uri ?? Destination?.ToString()}";
}
