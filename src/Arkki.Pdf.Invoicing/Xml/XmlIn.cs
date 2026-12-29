using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// An element of a message that is being read. It remembers what has been asked for, so that in the end it can say what was
/// there and nobody asked about.
/// </summary>
internal sealed class XmlIn
{
    private const int MaxDepth = 64;
    private const long MaxCharacters = 128L << 20;
    private readonly XElement _element;
    private readonly HashSet<XElement> _used;

    private XmlIn(XElement element, HashSet<XElement> used, bool commas = false) => (_element, _used, _commas) = (element, used, commas);

    private readonly bool _commas;

    /// <summary>The same message with a comma taken for the decimal point, as Finvoice writes its numbers. In the others a comma is no part of a number.</summary>
    public XmlIn WithDecimalCommas() => new(_element, _used, true);

    public string Name => _element.Name.LocalName;
    public string Namespace => _element.Name.NamespaceName;

    /// <summary>Parses a message. Entities, outside files and nesting without end are refused.</summary>
    public static XmlIn Parse(ReadOnlySpan<byte> xml)
    {
        // Three bytes at the most make a character of the limit below: more bytes than that are not made a string of first.
        if (xml.Length > 3 * MaxCharacters) throw new InvalidDataException("The invoice is larger than any message is.");
        string text = XmlText.Decode(xml);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxCharacters, IgnoreComments = true, IgnoreProcessingInstructions = true };
        try
        {
            using (var depth = XmlReader.Create(new StringReader(text), settings))
                while (depth.Read())
                    if (depth.Depth > MaxDepth) throw new InvalidDataException("The invoice nests its elements deeper than any message does.");
            using var reader = XmlReader.Create(new StringReader(text), settings);
            return new XmlIn(XElement.Load(reader), []);
        }
        catch (XmlException e) { throw new InvalidDataException("The invoice is not well-formed XML: " + e.Message, e); }
    }

    /// <summary>The first element at a path such as <c>PartyLegalEntity/CompanyID</c>.</summary>
    public XmlIn? this[string path]
    {
        get
        {
            XElement? at = _element;
            foreach (string name in path.Split('/')) at = at?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
            return at is null ? null : new XmlIn(at, _used, _commas);
        }
    }

    public IEnumerable<XmlIn> All(string name) => _element.Elements().Where(e => e.Name.LocalName == name).Select(e => new XmlIn(e, _used, _commas));

    /// <summary>The text of this element, or null when it is empty.</summary>
    public string? Value
    {
        get
        {
            _used.Add(_element);
            string text = _element.HasElements ? "" : _element.Value.Trim();
            return text.Length == 0 ? null : text;
        }
    }

    public string? Text(string path) => this[path]?.Value;

    /// <summary>The text at a path without counting it as read: for a value that is taken only when it is of the right kind.</summary>
    public string? Peek(string path) => this[path]?._element is { HasElements: false } element && element.Value.Trim() is { Length: > 0 } text ? text : null;

    public string? Attribute(string name) => _element.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value.Trim() is { Length: > 0 } text ? text : null;

    public decimal? Number(string path) => this[path]?.Decimal;

    public decimal? Decimal => Value is not { } text ? null
        : decimal.TryParse(_commas ? text.Replace(',', '.') : text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number) ? number
        : throw new InvalidDataException($"{Name} of the invoice is '{Short(text)}', which is not a number.");

    /// <summary>A date as 2026-12-27, with or without a time zone, or as 20261227.</summary>
    public DateOnly? Date(string path)
    {
        if (this[path] is not { } element || element.Value is not { } text) return null;
        if (DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)) return date;
        if (text.Length >= 10 && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return date;
        throw new InvalidDataException($"{element.Name} of the invoice is '{Short(text)}', which is not a date.");
    }

    /// <summary>Counts everything at a path as read: it says again what is read elsewhere.</summary>
    public void Skip(params ReadOnlySpan<string> paths)
    {
        foreach (string path in paths)
            if (this[path] is { } found)
                _used.UnionWith(found._element.DescendantsAndSelf());
    }

    /// <summary>Counts this element, with what is in it, as read.</summary>
    public void SkipSelf() => _used.UnionWith(_element.DescendantsAndSelf());

    /// <summary>Counts every element of a name, with what is in it, as read.</summary>
    public void SkipAll(string name) => _used.UnionWith(_element.Elements().Where(e => e.Name.LocalName == name).SelectMany(e => e.DescendantsAndSelf()));

    /// <summary>The paths of the elements that have text and were not asked for, each path once.</summary>
    public List<string> Unread() =>
        [.. _element.DescendantsAndSelf().Where(e => !e.HasElements && !_used.Contains(e) && e.Value.Trim().Length > 0).Select(PathOf).Distinct()];

    private static string PathOf(XElement element) => string.Join('/', element.AncestorsAndSelf().Reverse().Select(e => e.Name.LocalName));

    private static string Short(string text) => text.Length > 40 ? text[..40] + "…" : text;
}
