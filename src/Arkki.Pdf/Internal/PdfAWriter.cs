using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Arkki.Pdf.Internal;

/// <summary>
/// Writes what PDF/A adds to a document, the XMP metadata packet and the sRGB output intent, and the packet alone
/// for a document that is not PDF/A but is PDF/UA or has XMP properties of its own.
/// </summary>
internal static class PdfAWriter
{
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace Pdf = "http://ns.adobe.com/pdf/1.3/";
    private static readonly XNamespace Xmp = "http://ns.adobe.com/xap/1.0/";
    private static readonly XNamespace Id = "http://www.aiim.org/pdfa/ns/id/";
    private static readonly XNamespace Ua = UaNamespace;
    private static readonly XNamespace Extension = "http://www.aiim.org/pdfa/ns/extension/";
    private static readonly XNamespace Schema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace Property = "http://www.aiim.org/pdfa/ns/property#";

    /// <summary>The namespace of the property that names the PDF/UA standard.</summary>
    public const string UaNamespace = "http://www.aiim.org/pdfua/ns/id/";

    /// <summary>The part of the PDF/A standard: 2 or 3.</summary>
    public static int Part(PdfAProfile profile) => profile is PdfAProfile.A2b or PdfAProfile.A2u or PdfAProfile.A2a ? 2 : 3;

    /// <summary>The level of conformance: B for how the pages look, U for text that can also be read out of them, A for tags too.</summary>
    public static string Conformance(PdfAProfile profile) => profile switch
    {
        PdfAProfile.A2u or PdfAProfile.A3u => "U",
        PdfAProfile.A2a or PdfAProfile.A3a => "A",
        _ => "B",
    };

    /// <summary>The profile as the standard names it, such as PDF/A-3b.</summary>
    public static string Name(PdfAProfile profile) => $"PDF/A-{Part(profile)}{Conformance(profile).ToLowerInvariant()}";

    /// <summary>
    /// The XMP packet: for a PDF/A document (<paramref name="profile"/>), for a PDF/UA one (<paramref name="pdfUA1"/>)
    /// and for any document with custom properties. Null when the document needs none.
    /// </summary>
    public static byte[]? Metadata(PdfInfo info, DateTimeOffset created, PdfAProfile profile, bool pdfUA1, IReadOnlyList<PdfXmpSchema> schemas)
    {
        bool archival = profile != PdfAProfile.None;
        var custom = schemas.Where(s => s.Properties.Count > 0).ToList();
        if (!archival && !pdfUA1 && custom.Count == 0) return null;
        var description = new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""),
            archival ? new XAttribute(XNamespace.Xmlns + "pdfaid", Id) : null,
            new XAttribute(XNamespace.Xmlns + "dc", Dc),
            new XAttribute(XNamespace.Xmlns + "xmp", Xmp),
            new XAttribute(XNamespace.Xmlns + "pdf", Pdf),
            archival ? new XElement(Id + "part", Part(profile)) : null, archival ? new XElement(Id + "conformance", Conformance(profile)) : null,
            new XElement(Dc + "format", "application/pdf"),
            new XElement(Pdf + "Producer", PdfDocument.Producer),
            new XElement(Xmp + "CreateDate", XmlConvert.ToString(created)),
            new XElement(Xmp + "ModifyDate", XmlConvert.ToString(created)));
        if (XmlText(info.Title) is { Length: > 0 } title) description.Add(Localized(Dc + "title", title));
        if (XmlText(info.Subject) is { Length: > 0 } subject) description.Add(Localized(Dc + "description", subject));
        if (XmlText(info.Author) is { Length: > 0 } author)
            description.Add(new XElement(Dc + "creator", new XElement(Rdf + "Seq", new XElement(Rdf + "li", author))));
        if (XmlText(info.Keywords) is { Length: > 0 } keywords) description.Add(new XElement(Pdf + "Keywords", keywords));
        if (XmlText(info.Creator) is { Length: > 0 } creator) description.Add(new XElement(Xmp + "CreatorTool", creator));

        XNamespace adobe = "adobe:ns:meta/";
        var rdf = new XElement(Rdf + "RDF", new XAttribute(XNamespace.Xmlns + "rdf", Rdf), description);
        if (pdfUA1) rdf.Add(new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""), new XAttribute(XNamespace.Xmlns + "pdfuaid", Ua), new XElement(Ua + "part", 1)));
        // PDF/A accepts a property it does not know only when the packet describes its schema, also PDF/UA's.
        if (archival && (pdfUA1 || custom.Count > 0)) rdf.Add(SchemaDescriptions(custom, pdfUA1));
        foreach (PdfXmpSchema schema in custom)
        {
            XNamespace ns = schema.NamespaceUri;
            rdf.Add(new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""), new XAttribute(XNamespace.Xmlns + schema.Prefix, ns),
                schema.Properties.Select(p => new XElement(ns + p.Name, p.Value))));
        }
        var packet = new XElement(adobe + "xmpmeta", new XAttribute(XNamespace.Xmlns + "x", adobe), rdf);
        // The XML is laid out with the platform's line ending, which on Windows is CR LF. The packet is written with
        // line feeds alone, so the same document is the same bytes on Windows, Linux and macOS.
        string xml = packet.ToString().Replace("\r\n", "\n");
        return Encoding.UTF8.GetBytes($"<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n{xml}\n<?xpacket end=\"w\"?>");
    }

    /// <summary>
    /// The PDF/A extension schema description (ISO 19005-1, 6.7.8): every custom schema with its namespace and prefix,
    /// and every property as text that the document's maker supplies; and the schema of PDF/UA.
    /// </summary>
    private static XElement SchemaDescriptions(List<PdfXmpSchema> schemas, bool pdfUA1)
    {
        static XAttribute Resource() => new(Rdf + "parseType", "Resource");
        static XElement DescribeSchema(string schema, string namespaceUri, string prefix, IEnumerable<XElement> properties) =>
            new(Rdf + "li", Resource(), new XElement(Schema + "schema", schema), new XElement(Schema + "namespaceURI", namespaceUri),
                new XElement(Schema + "prefix", prefix), new XElement(Schema + "property", new XElement(Rdf + "Seq", properties)));
        static XElement DescribeProperty(string name, string type, string category, string description) =>
            new(Rdf + "li", Resource(), new XElement(Property + "name", name), new XElement(Property + "valueType", type),
                new XElement(Property + "category", category), new XElement(Property + "description", description));
        return new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""),
            new XAttribute(XNamespace.Xmlns + "pdfaExtension", Extension),
            new XAttribute(XNamespace.Xmlns + "pdfaSchema", Schema),
            new XAttribute(XNamespace.Xmlns + "pdfaProperty", Property),
            new XElement(Extension + "schemas", new XElement(Rdf + "Bag",
                pdfUA1 ? DescribeSchema("PDF/UA identification", UaNamespace, "pdfuaid",
                    [DescribeProperty("part", "Integer", "internal", "The part of ISO 14289 the document follows")]) : null,
                schemas.Select(s => DescribeSchema(s.Description ?? s.Prefix, s.NamespaceUri, s.Prefix,
                    s.Properties.Select(p => DescribeProperty(p.Name, "Text", "external", p.Description ?? p.Name)))))));
    }

    /// <summary>Writes the metadata stream and, for PDF/A, the output intent, and names them in the catalog.</summary>
    public static void WriteCatalogEntries(PdfWriter writer, ByteBuf catalog, byte[] metadata, bool outputIntent)
    {
        if (!outputIntent)
        {
            int id = writer.Reserve();
            writer.WriteStream(id, "/Type /Metadata /Subtype /XML", metadata, compress: false);
            catalog.Ascii(" /Metadata ").Int(id).Ascii(" 0 R");
            return;
        }
        int metadataId = writer.Reserve(), profileId = writer.Reserve();
        writer.WriteStream(metadataId, "/Type /Metadata /Subtype /XML", metadata, compress: false);
        using Stream profile = typeof(PdfAWriter).Assembly.GetManifestResourceStream("Arkki.Pdf.sRGB-v2-micro.icc")
            ?? throw new InvalidOperationException("The PDF/A sRGB output profile is missing.");
        using var data = new MemoryStream();
        profile.CopyTo(data);
        writer.WriteStream(profileId, "/N 3", data.GetBuffer().AsSpan(0, (int)data.Length), compress: true);
        catalog.Ascii(" /Metadata ").Int(metadataId).Ascii(" 0 R /OutputIntents [<< /Type /OutputIntent /S /GTS_PDFA1")
            .Ascii(" /OutputConditionIdentifier (sRGB) /Info (sRGB) /DestOutputProfile ").Int(profileId).Ascii(" 0 R >>]");
    }

    /// <summary>
    /// The text without what XML cannot hold: control characters and half surrogate pairs. An opened file's title may
    /// have them, and a zero byte at its end is common.
    /// </summary>
    private static string? XmlText(string? text)
    {
        if (text is null) return null;
        var kept = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i])) kept.Append(text[i]);
            else if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i])) kept.Append(text, i++, 2);
        }
        return kept.ToString();
    }

    private static XElement Localized(XName name, string value) =>
        new(name, new XElement(Rdf + "Alt", new XElement(Rdf + "li", new XAttribute(XNamespace.Xml + "lang", "x-default"), value)));
}
