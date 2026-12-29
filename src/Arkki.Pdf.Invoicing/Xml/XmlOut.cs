using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Arkki.Pdf.Invoicing;

/// <summary>Builds the elements of a message. An element with nothing in it is left out, for the rules forbid empty ones.</summary>
internal static class XmlOut
{
    /// <summary>An element with its attributes, texts and children in order; null when there would be no text in it.</summary>
    public static XElement? Node(XName name, params ReadOnlySpan<object?> content)
    {
        var element = new XElement(name);
        bool any = false;
        foreach (object? item in content)
            switch (item)
            {
                case null: break;
                case XAttribute attribute: element.Add(attribute); break;
                case string text: if (text.Trim() is { Length: > 0 } trimmed) { element.Add(trimmed); any = true; } break;
                case XElement child: element.Add(child); any = true; break;
                // A text given as a node is written as it is, with the spaces and line breaks at its ends.
                case XText exact: if (exact.Value.Length > 0) { element.Add(exact); any = true; } break;
                case IEnumerable<XElement?> children: foreach (XElement? child in children) if (child is not null) { element.Add(child); any = true; } break;
                default: throw new ArgumentException($"A {item.GetType().Name} cannot be written into an invoice.");
            }
        return any ? element : null;
    }

    public static XAttribute? Attribute(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : new XAttribute(name, value.Trim());

    /// <summary>
    /// The terms of payment as a message carries them. A German cash discount is a row of its own that begins and ends with #, and
    /// the checks of XRechnung want a line break after the last one, which trimming would take away.
    /// </summary>
    public static object? Terms(string? terms) =>
        terms?.Trim() is { Length: > 0 } text ? text.EndsWith('#') && text[(text.LastIndexOf('\n') + 1)..].TrimStart().StartsWith('#') ? new XText(text + "\n") : text : null;

    public static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>A quantity, a price or a percentage, with as many decimals as it has.</summary>
    public static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Compact(DateOnly date) => date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    /// <summary>
    /// UTF-8 without a byte order mark and with LF, so that the same invoice is the same bytes everywhere. TEAPPSXML is in
    /// ISO-8859-1 instead, where a character that has no byte of its own is written as a character reference.
    /// </summary>
    public static byte[] Bytes(XElement root, bool latin1 = false)
    {
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = latin1 ? Encoding.Latin1 : new UTF8Encoding(false), Indent = true, NewLineChars = "\n", NewLineHandling = NewLineHandling.Entitize }))
            new XDocument(root).Save(writer);
        return stream.ToArray();
    }

    /// <summary>The first text that XML cannot carry, such as one with a control character; null when there is none.</summary>
    public static string? Unwritable(XElement root)
    {
        foreach (XElement element in root.DescendantsAndSelf())
            foreach (string text in element.Attributes().Select(a => a.Value).Concat(element.Nodes().OfType<XText>().Select(t => t.Value)))
                try { XmlConvert.VerifyXmlChars(text); }
                catch (XmlException) { return element.Name.LocalName; }
        return null;
    }
}
