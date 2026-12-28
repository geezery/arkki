using System.Globalization;

namespace Arkki.Pdf.Reading;

/// <summary>One thing wrong with the tags of a file. See <see cref="PdfReader.GetTagReport"/>.</summary>
public sealed class PdfTagIssue
{
    internal PdfTagIssue() { }

    /// <summary>What is wrong.</summary>
    public required PdfTagIssueKind Kind { get; init; }

    /// <summary>The page, counted from zero; null for what is about the whole document, and for an element that has nothing on a page.</summary>
    public int? PageIndex { get; init; }

    /// <summary>How many: pieces of content, annotations, or elements when one finding stands for several.</summary>
    public required int Count { get; init; }

    /// <summary>
    /// The element, as the way to it from the top of the tree, such as <c>Document &gt; Table[2] &gt; TR[1] &gt; TH[3]</c>: each
    /// tag as the file writes it, with its number among the elements of that tag under the same parent when there are several.
    /// Null for what is not about one element.
    /// </summary>
    public string? Element { get; init; }

    /// <summary>More about the finding in words, such as the tag that is not known or the name of the field; null when there is no more to say.</summary>
    public string? Detail { get; init; }

    /// <summary>The finding in words, for a log.</summary>
    public override string ToString()
    {
        string what = Kind switch
        {
            PdfTagIssueKind.NotTagged => "the file has no tags",
            PdfTagIssueKind.NotMarkedAsTagged => "the file does not say that it is tagged",
            PdfTagIssueKind.Suspect => "the file says that its tags may be wrong",
            PdfTagIssueKind.NoTitle => "the document has no title",
            PdfTagIssueKind.TitleNotShown => "the title is not shown in the window",
            PdfTagIssueKind.NoLanguage => "the language is not said",
            PdfTagIssueKind.UnknownTag => "a tag that is not standard and not explained",
            PdfTagIssueKind.FigureWithoutDescription => "no words in place of a picture or a formula",
            PdfTagIssueKind.HeadingLevelSkipped => "a heading level is skipped",
            PdfTagIssueKind.TableStructure => "a part of a table is in the wrong place",
            PdfTagIssueKind.HeaderCellWithoutScope => "a header cell does not say what it heads",
            PdfTagIssueKind.ListStructure => "a part of a list is in the wrong place",
            PdfTagIssueKind.ContentNotTagged => "content that is neither tagged nor decoration",
            PdfTagIssueKind.ArtifactNesting => "decoration and tagged content inside one another",
            PdfTagIssueKind.ContentWithoutElement => "marked content that no element holds",
            PdfTagIssueKind.ElementWithoutContent => "an element holds content the page does not have",
            PdfTagIssueKind.ParentTreeMismatch => "the parent tree does not lead back to the element",
            PdfTagIssueKind.AnnotationNotTagged => "an annotation that no element holds",
            PdfTagIssueKind.AnnotationInWrongTag => "an annotation in an element of the wrong kind",
            PdfTagIssueKind.AnnotationWithoutDescription => "an annotation without a description",
            PdfTagIssueKind.TabOrderNotByStructure => "the tab order does not follow the tags",
            _ => "content could not be read",
        };
        return string.Create(CultureInfo.InvariantCulture, $"{(PageIndex is { } page ? $"page index {page}: " : "")}{what}")
            + (Count > 1 ? string.Create(CultureInfo.InvariantCulture, $" ({Count})") : "") + (Element is null ? "" : $", at {Element}") + (Detail is null ? "" : $": {Detail}");
    }
}
