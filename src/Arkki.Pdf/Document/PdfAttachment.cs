using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// A file embedded in the document, listed by viewers among its attachments: one added with
/// <see cref="PdfDocument.Attach"/>, or one found in a file that was read.
/// </summary>
public sealed class PdfAttachment
{
    private byte[]? _data;

    internal PdfAttachment(string name, byte[] data, string? mimeType, string? description)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(data);
        Name = name; _data = data; MimeType = mimeType; Description = description;
    }

    /// <summary>An attachment of a read file: its bytes stay in the file until they are asked for.</summary>
    internal PdfAttachment(string name, string? mimeType, string? description, PdfAttachmentRelationship? relationship,
        PdfReader source, PdfValue specification, PdfStream stream, bool associated)
    {
        Name = name; MimeType = mimeType; Description = description; Relationship = relationship;
        Source = source; SourceSpecification = specification; SourceStream = stream; SourceAssociated = associated;
    }

    /// <summary>The file name shown in the viewer.</summary>
    public string Name { get; }

    /// <summary>
    /// The file's contents. Those of an attachment found in a read file are decoded when first asked for, so listing
    /// attachments costs nothing; a damaged attachment then fails with <see cref="InvalidDataException"/>, one stored
    /// with a filter Arkki does not decode with <see cref="NotSupportedException"/>, and one that decodes past 256 MB
    /// is refused.
    /// </summary>
    public byte[] Data => _data ??= StreamDecoder.Decode(SourceStream!, Source!.Resolve);

    /// <summary>The MIME type, such as application/xml.</summary>
    public string? MimeType { get; }
    /// <summary>A description shown with the attachment.</summary>
    public string? Description { get; }

    /// <summary>
    /// What the file is to the document. Null (the default) writes <see cref="PdfAttachmentRelationship.Data"/> in a
    /// PDF/A-3b document and <see cref="PdfAttachmentRelationship.Unspecified"/> in any other; a hybrid invoice
    /// usually wants <see cref="PdfAttachmentRelationship.Alternative"/>. For an attachment found in a read file it is
    /// what the file states, or null when it states nothing.
    /// </summary>
    public PdfAttachmentRelationship? Relationship { get; set; }

    internal PdfReader? Source { get; }
    internal PdfValue? SourceSpecification { get; }
    internal PdfStream? SourceStream { get; }
    /// <summary>True when the read file's catalog lists the attachment among its associated files.</summary>
    internal bool SourceAssociated { get; }

    internal static string RelationshipName(PdfAttachmentRelationship relationship) => relationship switch
    {
        PdfAttachmentRelationship.Source => "Source",
        PdfAttachmentRelationship.Data => "Data",
        PdfAttachmentRelationship.Alternative => "Alternative",
        PdfAttachmentRelationship.Supplement => "Supplement",
        PdfAttachmentRelationship.Unspecified => "Unspecified",
        _ => throw new ArgumentOutOfRangeException(nameof(relationship), relationship, "Use one of the named relationships."),
    };

    internal static PdfAttachmentRelationship? ParseRelationship(string? name) => name switch
    {
        "Source" => PdfAttachmentRelationship.Source,
        "Data" => PdfAttachmentRelationship.Data,
        "Alternative" => PdfAttachmentRelationship.Alternative,
        "Supplement" => PdfAttachmentRelationship.Supplement,
        "Unspecified" => PdfAttachmentRelationship.Unspecified,
        _ => null,
    };
}
