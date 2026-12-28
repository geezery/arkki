using System.Xml;

namespace Arkki.Pdf.Svg;

/// <summary>An element of an SVG file, or a piece of text in one (named <c>#text</c>), with the values its style sheets give it.</summary>
internal sealed class SvgNode(string name, SvgNode? parent, int line)
{
    /// <summary>More elements nested in one another than any drawing has.</summary>
    private const int MaxDepth = 200;

    public string Name { get; } = name;
    public SvgNode? Parent { get; } = parent;
    public int Line { get; } = line;
    public List<SvgNode> Children { get; } = [];
    public Dictionary<string, string> Attributes { get; } = new(StringComparer.Ordinal);

    /// <summary>The properties of style sheets and the style attribute, which come before attributes of the same name.</summary>
    public Dictionary<string, string> Style { get; } = new(StringComparer.Ordinal);
    public string Text { get; init; } = "";
    public bool PreservesSpace { get; private set; }

    /// <summary>An attribute as written; null when it is not there or empty.</summary>
    public string? Attribute(string name) => Attributes.TryGetValue(name, out string? v) && v.Trim() is { Length: > 0 } t ? t : null;

    /// <summary>A property: from the style, else from the attribute of its name. Null when it is not set here.</summary>
    public string? Property(string name) => Style.TryGetValue(name, out string? v) ? v : Attribute(name);

    /// <summary>The id a link inside the file leads to; null when the element has no link.</summary>
    public string? Href
    {
        get
        {
            if (Attribute("href") is not { } link) return null;
            return link.StartsWith('#') ? link[1..] : throw Unsupported($"a link to another file ('{Short(link)}')");
        }
    }

    public string Where => $"line {Line}, <{Name}>";

    public InvalidDataException Damaged(string what) => new($"The SVG file is damaged ({Where}): {what}.");

    public NotSupportedException Unsupported(string what) => new($"The SVG file uses {what}, which Arkki does not draw ({Where}).");

    public static string Short(string text) => text.Length <= 60 ? text : text[..60] + "…";

    /// <summary>Reads the elements of a file. Entities a file defines for itself are followed, within a limit; nothing outside the file is.</summary>
    public static SvgNode Parse(TextReader text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse, XmlResolver = null, MaxCharactersFromEntities = 1_000_000, MaxCharactersInDocument = 100_000_000,
            IgnoreComments = true,
        };
        SvgNode? root = null, open = null;
        try
        {
            using XmlReader xml = XmlReader.Create(text, settings);
            var lines = (IXmlLineInfo)xml;
            while (xml.Read())
            {
                switch (xml.NodeType)
                {
                    case XmlNodeType.ProcessingInstruction when xml.Name == "xml-stylesheet":
                        throw new NotSupportedException($"The SVG file uses a style sheet in another file (xml-stylesheet), which Arkki does not draw (line {lines.LineNumber}).");
                    case XmlNodeType.Element:
                        bool own = xml.NamespaceURI is "http://www.w3.org/2000/svg" or "";
                        if (root is null && (!own || xml.LocalName != "svg")) throw new InvalidDataException("The file is not an SVG file: its first element is not <svg>.");
                        if (xml.Depth > MaxDepth) throw new InvalidDataException("The SVG file nests its elements deeper than any drawing does.");
                        // Elements of drawing programs hold what they need for editing.
                        var node = new SvgNode(own ? xml.LocalName : "#other", open, lines.LineNumber);
                        node.PreservesSpace = xml.XmlSpace == XmlSpace.Preserve;
                        bool empty = xml.IsEmptyElement;
                        while (xml.MoveToNextAttribute())
                            if (xml.NamespaceURI is "" || xml.LocalName == "href" && xml.NamespaceURI == "http://www.w3.org/1999/xlink" && !node.Attributes.ContainsKey("href"))
                                node.Attributes[xml.LocalName] = xml.Value;
                        open?.Children.Add(node);
                        root ??= node;
                        if (!empty) open = node;
                        break;
                    case XmlNodeType.EndElement:
                        open = open!.Parent;
                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when open is not null:
                        open.Children.Add(new SvgNode("#text", open, lines.LineNumber) { Text = xml.Value, PreservesSpace = open.PreservesSpace });
                        break;
                }
            }
        }
        catch (XmlException e) { throw new InvalidDataException("The SVG file is not well-formed XML: " + e.Message, e); }
        return root ?? throw new InvalidDataException("The SVG file is empty.");
    }

    /// <summary>This element and all inside it, each before what it holds.</summary>
    public IEnumerable<SvgNode> All()
    {
        var open = new Stack<SvgNode>([this]);
        while (open.TryPop(out SvgNode? n))
        {
            yield return n;
            for (int i = n.Children.Count - 1; i >= 0; i--) open.Push(n.Children[i]);
        }
    }
}
