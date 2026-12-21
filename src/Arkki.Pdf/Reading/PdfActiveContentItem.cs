using System.Globalization;

namespace Arkki.Pdf.Reading;

/// <summary>One piece of active content: what it is, where it is and what sets it off. See <see cref="PdfReader.GetActiveContent"/>.</summary>
public sealed class PdfActiveContentItem
{
    internal PdfActiveContentItem() { }

    /// <summary>What it does.</summary>
    public required PdfActiveContentKind Kind { get; init; }

    /// <summary>The kind as the file names it, such as "JavaScript", "GoToR" or "FileAttachment".</summary>
    public required string Type { get; init; }

    /// <summary>Where it was found.</summary>
    public required PdfActiveContentPlace Place { get; init; }

    /// <summary>The page, counted from zero, for a page, an annotation, or a form field seen on a page; otherwise null.</summary>
    public int? PageIndex { get; init; }

    /// <summary>The name of the form field, bookmark or listed script it belongs to; null when it has none.</summary>
    public string? Name { get; init; }

    /// <summary>What sets it off, in words, such as "the page is opened" or "a key is typed"; null when it is a click, or not known.</summary>
    public string? Trigger { get; init; }

    /// <summary>
    /// What it is about: the address, the file's name, the viewer command, or for a script its length ("120 characters").
    /// Null when there is nothing to tell. It is text from the file: do not open it, or show it as a link, unchecked.
    /// </summary>
    public string? Detail { get; init; }

    /// <summary>
    /// True when it needs no click: it is set off by opening the document or one of its pages, in a viewer that allows it.
    /// </summary>
    public bool RunsOnOpen { get; init; }

    /// <summary>The number of the object it was found in, for <see cref="PdfActiveContentPlace.Elsewhere"/>; otherwise null.</summary>
    public int? ObjectNumber { get; init; }

    /// <summary>The finding in words, for a log.</summary>
    public override string ToString()
    {
        string where = Place switch
        {
            PdfActiveContentPlace.DocumentOpen or PdfActiveContentPlace.DocumentEvent => "document",
            PdfActiveContentPlace.ScriptList => "script list",
            PdfActiveContentPlace.Attachments => "attachments",
            PdfActiveContentPlace.Form => "form",
            PdfActiveContentPlace.FormField => "form field",
            PdfActiveContentPlace.Page => "page",
            PdfActiveContentPlace.Annotation => "annotation",
            PdfActiveContentPlace.Bookmark => "bookmark",
            _ => "object " + ObjectNumber?.ToString(CultureInfo.InvariantCulture),
        };
        if (Name is not null) where += $" \"{Name}\"";
        if (PageIndex is int page) where += string.Create(CultureInfo.InvariantCulture, $" (page index {page})");
        return $"{Type} in {where}{(Trigger is null ? "" : $", when {Trigger}")}{(Detail is null ? "" : ": " + Detail)}";
    }
}
