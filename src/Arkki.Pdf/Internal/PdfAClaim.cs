using System.Xml;
using System.Xml.Linq;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Internal;

/// <summary>
/// The PDF/A claim of an existing file, and what an update of the file would do that its part of the standard does not
/// allow. Filling and signing collect the reasons here before they write, and refuse when there are any: a file that
/// says it is an archival one and is not is worse than none. Only what the update adds is looked at; whether the file
/// was right to begin with is for a validator.
/// </summary>
internal sealed class PdfAClaim
{
    private static readonly XNamespace Id = "http://www.aiim.org/pdfa/ns/id/";
    private readonly string? _colors; // the output intent's colour space, as its ICC profile names it
    private readonly List<string> _reasons = [];

    private PdfAClaim(int part, string level, string? colors) => (Part, Level, _colors) = (part, level, colors);

    /// <summary>The part of the standard, 1 to 4.</summary>
    public int Part { get; }

    /// <summary>The conformance level in upper case, such as B; empty in part 4, which has none.</summary>
    public string Level { get; }

    public string Name => $"PDF/A-{Part}{Level.ToLowerInvariant()}";

    /// <summary>What the update would do that ends the conformance, in words.</summary>
    public IReadOnlyList<string> Reasons => _reasons;

    /// <summary>
    /// The part and the conformance level that metadata states, each as an element or as an attribute. The packet is read
    /// as it comes and never built as a tree: it is the file's, and elements nested by the hundred thousand would end the
    /// process where a tree is walked.
    /// </summary>
    private static (string? Part, string? Level) Stated(byte[] packet)
    {
        const int MostDepth = 64;
        using var input = new MemoryStream(packet);
        using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        string? partElement = null, levelElement = null, partAttribute = null, levelAttribute = null, open = null;
        var text = new System.Text.StringBuilder();
        while (xml.Read())
        {
            if (xml.Depth > MostDepth) throw new XmlException("The metadata is nested deeper than any is.");
            switch (xml.NodeType)
            {
                case XmlNodeType.Element:
                    partAttribute ??= xml.GetAttribute("part", Id.NamespaceName);
                    levelAttribute ??= xml.GetAttribute("conformance", Id.NamespaceName);
                    if (open is not null || xml.IsEmptyElement || xml.NamespaceURI != Id.NamespaceName || xml.LocalName is not ("part" or "conformance")) break;
                    open = xml.LocalName;
                    text.Clear();
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when open is not null:
                    text.Append(xml.Value);
                    break;
                case XmlNodeType.EndElement when open is not null && xml.NamespaceURI == Id.NamespaceName && xml.LocalName == open:
                    if (open == "part") partElement ??= text.ToString(); else levelElement ??= text.ToString();
                    open = null;
                    break;
            }
        }
        return (partElement ?? partAttribute, levelElement ?? levelAttribute);
    }

    /// <summary>The claim in the file's metadata; null for a file that makes none.</summary>
    public static PdfAClaim? Read(PdfReader reader)
    {
        if (reader.Resolve(reader.Catalog?.Get("Metadata")) is not PdfStream stream) return null;
        try
        {
            var (stated, level) = Stated(reader.Decode(stream));
            return int.TryParse(stated, out int part) && part is >= 1 and <= 4
                ? new PdfAClaim(part, level?.Trim().ToUpperInvariant() ?? "", IntentColors(reader)) : null;
        }
        // Metadata that cannot be read claims nothing.
        catch (Exception e) when (e is XmlException or NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
    }

    private static string? IntentColors(PdfReader reader)
    {
        if (reader.Resolve(reader.Catalog?.Get("OutputIntents")) is not PdfArray intents) return null;
        foreach (PdfValue item in intents.Items)
        {
            if (reader.Resolve(item) is not PdfDict intent || reader.Resolve(intent.Get("S")) is not PdfName { Decoded: "GTS_PDFA1" }) continue;
            if (reader.Resolve(intent.Get("DestOutputProfile")) is not PdfStream profile) continue;
            byte[] icc = reader.Decode(profile);
            if (icc.Length >= 20) return System.Text.Encoding.ASCII.GetString(icc, 16, 4).TrimEnd();
        }
        return null;
    }

    public void Add(string reason)
    {
        if (!_reasons.Contains(reason)) _reasons.Add(reason);
    }

    /// <summary>Notes a device colour of this many components (1, 3 or 4) that the file's output intent does not give a meaning.</summary>
    public void Colors(string what, int components)
    {
        if (_colors is null) Add($"{what} is painted in device colours, and the file has no output intent that says what they look like");
        else if (components == 3 && _colors != "RGB") Add($"{what} is painted in RGB, and the file's output intent is {_colors}");
        else if (components == 4 && _colors != "CMYK") Add($"{what} is painted in CMYK, and the file's output intent is {_colors}");
    }

    /// <summary>Notes what is wrong with a font embedded for <paramref name="what"/>, which has drawn all it will.</summary>
    public void Font(string what, PdfFont font)
    {
        // A character that is no letter and has no glyph, such as a tab, is drawn as the font's sign for a missing one.
        if (font.HasMissingGlyph) Add($"{font.Face.PostScriptName} has no glyph for a character of {what}");
        if (!font.IsUsed) return;
        if (Part == 1) Add($"{what} needs an embedded font subset with a list of its characters (CIDSet), which Arkki does not write");
        if (font.Face.IsCff && font.CffProgram(subset: true) is null) Add($"{font.Face.PostScriptName}, the font of {what}, cannot be subset");
        if (Level is "U" or "A" && font.DrawnCharacters.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE') >= 0) Add($"{what} has a glyph that stands for no character");
    }

    /// <summary>Refuses the update when there is a reason to; <paramref name="setting"/> is the property that allows it all the same.</summary>
    /// <exception cref="InvalidOperationException">The update would end the file's conformance.</exception>
    public void RefuseBreaking(string setting)
    {
        if (_reasons.Count == 0) return;
        throw new InvalidOperationException($"The file is {Name}, and would no longer be: {string.Join("; ", _reasons)}. Set {setting} to do it all the same.");
    }
}
