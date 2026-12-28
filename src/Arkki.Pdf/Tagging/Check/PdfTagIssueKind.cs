namespace Arkki.Pdf.Reading;

/// <summary>What a <see cref="PdfTagIssue"/> is about. Each is something a program can tell; whether the tags say the right things takes a person.</summary>
public enum PdfTagIssueKind
{
    /// <summary>The file has no tags, or tags that hold nothing of its pages. Nothing else is looked at.</summary>
    NotTagged,

    /// <summary>The file has tags but does not say that it is a tagged PDF (<c>/MarkInfo /Marked</c>), so a reader may not use them.</summary>
    NotMarkedAsTagged,

    /// <summary>The file says that its tags may be wrong or may not cover everything (<c>/Suspects</c>), as one merged with an untagged file does.</summary>
    Suspect,

    /// <summary>The document has no title, in its information or its metadata. A screen reader says the title first.</summary>
    NoTitle,

    /// <summary>The document does not ask for its title to be shown in the window (<c>/DisplayDocTitle</c>), so the file's name is shown.</summary>
    TitleNotShown,

    /// <summary>The language of some text is not said: neither the document nor the element or one above it gives one, or what is given is not a language tag.</summary>
    NoLanguage,

    /// <summary>A tag that is not one of the standard and that the file's role map does not lead to one. A reader cannot know what it is.</summary>
    UnknownTag,

    /// <summary>A picture or a formula with no words in its place (<c>/Alt</c> or <c>/ActualText</c>).</summary>
    FigureWithoutDescription,

    /// <summary>A heading whose level skips one, such as 3 after 1, or a first heading that is not of level 1.</summary>
    HeadingLevelSkipped,

    /// <summary>A part of a table in the wrong place: a row outside a table, a cell outside a row, or something else straight inside a table or a row.</summary>
    TableStructure,

    /// <summary>A header cell that does not say whether it heads its row or its column, in a table whose cells do not name their headers either.</summary>
    HeaderCellWithoutScope,

    /// <summary>A part of a list in the wrong place: an item outside a list, or something else straight inside a list or an item.</summary>
    ListStructure,

    /// <summary>Content of a page that is neither tagged nor marked as decoration. A screen reader passes it by, or reads it at a place of its own choosing.</summary>
    ContentNotTagged,

    /// <summary>Decoration marked inside tagged content, or tagged content inside decoration.</summary>
    ArtifactNesting,

    /// <summary>Content that is marked for the tags, with a number, but that no element holds.</summary>
    ContentWithoutElement,

    /// <summary>An element that holds marked content its page does not have.</summary>
    ElementWithoutContent,

    /// <summary>The table that leads from a page's content back to its elements (<c>/ParentTree</c>) is missing, or names another element than the one that holds the content.</summary>
    ParentTreeMismatch,

    /// <summary>A link, a form field or another annotation that is shown and that no element holds.</summary>
    AnnotationNotTagged,

    /// <summary>A link that is not in a Link element, a form field not in a Form element, or another annotation not in an Annot element.</summary>
    AnnotationInWrongTag,

    /// <summary>A form field without a name to say (<c>/TU</c>), a link without a description (<c>/Contents</c>), or another annotation with neither a description nor an alternative text on its element.</summary>
    AnnotationWithoutDescription,

    /// <summary>A page with annotations that does not ask for them to be gone through in the order of the tags (<c>/Tabs /S</c>).</summary>
    TabOrderNotByStructure,

    /// <summary>A page's content could not be decoded, so what is tagged on it could not be looked at.</summary>
    ContentNotRead,
}
