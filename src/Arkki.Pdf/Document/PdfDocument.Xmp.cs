namespace Arkki.Pdf;

// Custom XMP metadata.
public sealed partial class PdfDocument
{
    // The prefixes and namespaces Arkki writes itself, or that XMP and PDF/A reserve for the packet's own structure.
    private static readonly string[] ReservedXmpPrefixes =
        ["x", "xml", "xmlns", "rdf", "dc", "xmp", "pdf", "pdfaid", "pdfaExtension", "pdfaSchema", "pdfaProperty"];
    private static readonly string[] ReservedXmpNamespaces =
    [
        "adobe:ns:meta/", "http://www.w3.org/1999/02/22-rdf-syntax-ns#", "http://purl.org/dc/elements/1.1/",
        "http://ns.adobe.com/xap/1.0/", "http://ns.adobe.com/pdf/1.3/", "http://www.aiim.org/pdfa/ns/id/",
        "http://www.aiim.org/pdfa/ns/extension/", "http://www.aiim.org/pdfa/ns/schema#", "http://www.aiim.org/pdfa/ns/property#",
    ];

    private readonly List<PdfXmpSchema> _xmpSchemas = [];

    /// <summary>The schemas of custom XMP properties added with <see cref="AddXmpSchema"/>.</summary>
    public IReadOnlyList<PdfXmpSchema> XmpSchemas => _xmpSchemas;

    /// <summary>
    /// Adds a schema of your own properties to the document's XMP metadata; set them on the returned schema. A
    /// document with such properties is saved with an XMP packet that also repeats its title, author and dates. In a
    /// PDF/A-3b document the packet describes the schema too, as PDF/A requires: <paramref name="description"/>
    /// and the properties' descriptions go there.
    /// </summary>
    /// <param name="namespaceUri">The namespace that identifies the schema; by convention it ends in '/' or '#'.</param>
    /// <param name="prefix">The short name the properties are written with, such as "ord".</param>
    /// <param name="description">What the schema is, in a few words.</param>
    /// <exception cref="ArgumentException">
    /// The prefix is not an XML name, the prefix or the namespace is one XMP itself uses, or the document already has
    /// a schema with the prefix or the namespace.
    /// </exception>
    public PdfXmpSchema AddXmpSchema(string namespaceUri, string prefix, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(namespaceUri);
        PdfXmpSchema.VerifyText(namespaceUri, nameof(namespaceUri));
        PdfXmpSchema.VerifyName(prefix, nameof(prefix), "a prefix");
        if (description is not null) PdfXmpSchema.VerifyText(description, nameof(description));
        if (ReservedXmpPrefixes.Contains(prefix, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"The prefix '{prefix}' is used by XMP itself; choose another.", nameof(prefix));
        if (ReservedXmpNamespaces.Contains(namespaceUri))
            throw new ArgumentException($"The namespace '{namespaceUri}' is one Arkki writes itself; custom properties need a namespace of their own.", nameof(namespaceUri));
        if (_xmpSchemas.Any(s => s.Prefix == prefix))
            throw new ArgumentException($"The document already has a schema with the prefix '{prefix}'.", nameof(prefix));
        if (_xmpSchemas.Any(s => s.NamespaceUri == namespaceUri))
            throw new ArgumentException($"The document already has a schema for the namespace '{namespaceUri}'.", nameof(namespaceUri));
        var schema = new PdfXmpSchema(namespaceUri, prefix, description);
        _xmpSchemas.Add(schema);
        return schema;
    }
}
