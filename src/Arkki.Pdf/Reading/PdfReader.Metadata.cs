namespace Arkki.Pdf.Reading;

// The metadata a file carries about itself, besides the document information.
public sealed partial class PdfReader
{
    /// <summary>
    /// The document's XMP metadata as the file has it: the XML packet in which a file says, among other things, which standards
    /// it claims to follow (PDF/A, PDF/UA, Factur-X). The bytes are the file's own and are not looked at, so read them as XML
    /// from a stranger: without a document type, and with a limit on the nesting.
    /// </summary>
    /// <returns>The packet, usually UTF-8; null when the document has none.</returns>
    /// <exception cref="InvalidDataException">The metadata is damaged, or decodes past the reader's limits.</exception>
    /// <exception cref="NotSupportedException">The metadata is stored with a filter Arkki does not decode.</exception>
    public byte[]? GetXmpMetadata() => Resolve(Catalog?.Get("Metadata")) is PdfStream stream ? Decode(stream) : null;
}
