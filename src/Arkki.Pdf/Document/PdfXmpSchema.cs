using System.Xml;

namespace Arkki.Pdf;

/// <summary>
/// Properties of your own in the document's XMP metadata: a namespace, the prefix its properties are written with,
/// and the properties, each a name and a text value. Standards that mark a PDF as one of theirs, such as hybrid
/// invoices, ask for these. Create one with <see cref="PdfDocument.AddXmpSchema"/>. In a PDF/A-3b document Arkki also
/// writes the description of the schema that PDF/A requires for properties it does not know.
/// </summary>
public sealed class PdfXmpSchema
{
    private readonly List<PdfXmpProperty> _properties = [];

    internal PdfXmpSchema(string namespaceUri, string prefix, string? description)
    {
        NamespaceUri = namespaceUri; Prefix = prefix; Description = description;
    }

    /// <summary>The namespace that identifies the schema, such as "http://example.com/ns/orders/1.0/".</summary>
    public string NamespaceUri { get; }
    /// <summary>The short name the properties are written with, as in "ord:Number".</summary>
    public string Prefix { get; }
    /// <summary>What the schema is, for the schema description a PDF/A file carries; null uses the prefix.</summary>
    public string? Description { get; }
    /// <summary>The properties, in the order they were first set.</summary>
    public IReadOnlyList<PdfXmpProperty> Properties => _properties;

    /// <summary>
    /// Sets a property to a text value and returns the schema, so calls chain. Setting a name again replaces its
    /// value. <paramref name="description"/> says what the property means; a PDF/A file carries it in its description
    /// of the schema.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not an XML name, or the value has characters XML cannot hold.</exception>
    public PdfXmpSchema Set(string name, string value, string? description = null)
    {
        VerifyName(name, nameof(name), "a property name");
        VerifyText(value, nameof(value));
        if (description is not null) VerifyText(description, nameof(description));
        var property = new PdfXmpProperty(name, value, description);
        int existing = _properties.FindIndex(p => p.Name == name);
        if (existing >= 0) _properties[existing] = property;
        else _properties.Add(property);
        return this;
    }

    internal static void VerifyName(string name, string parameter, string what)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, parameter);
        try { XmlConvert.VerifyNCName(name); }
        catch (XmlException e) { throw new ArgumentException($"'{name}' cannot be {what}: use letters, digits, '.', '-' and '_', starting with a letter.", parameter, e); }
    }

    internal static void VerifyText(string text, string parameter)
    {
        ArgumentNullException.ThrowIfNull(text, parameter);
        try { XmlConvert.VerifyXmlChars(text); }
        catch (XmlException e) { throw new ArgumentException("The text has a character XML cannot hold, such as a control character.", parameter, e); }
    }
}
