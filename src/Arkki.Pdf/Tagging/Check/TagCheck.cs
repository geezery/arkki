using System.Globalization;
using System.Xml;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// Looks at the tags of an opened file for what a program can tell is wrong. It reads the tree through
/// <see cref="SourceStructure"/>, which keeps the limits, and judges nothing that takes a person: only what is missing,
/// what is in the wrong place, and what does not lead where it says.
/// </summary>
internal sealed partial class TagCheck
{
    /// <summary>A file can have the same fault a million times; after this many of a kind the rest are counted in one finding.</summary>
    private const int MostOfAKind = 200;

    private const string DublinCore = "http://purl.org/dc/elements/1.1/", UaId = "http://www.aiim.org/pdfua/ns/id/";

    private readonly PdfReader _reader;
    private readonly SourceStructure _tree;
    private readonly List<PdfTagIssue> _document = [], _elements = [], _pages = [];
    private readonly Dictionary<PdfTagIssueKind, int> _listed = [], _more = [];
    private bool _complete = true;

    private TagCheck(PdfReader reader, SourceStructure tree) => (_reader, _tree) = (reader, tree);

    public static PdfTagReport Run(PdfReader reader)
    {
        (string? title, int? part) = Metadata(reader);
        if (SourceStructure.Read(reader) is not { } tree)
            return new PdfTagReport(false, [new PdfTagIssue { Kind = PdfTagIssueKind.NotTagged, Count = 1 }], true, part);
        var check = new TagCheck(reader, tree);
        check.Document(title);
        check.Elements();
        check.Pages();
        List<PdfTagIssue> all = [.. check._document, .. check._elements, .. check._pages];
        foreach (var (kind, count) in check._more.OrderBy(m => m.Key)) all.Add(new PdfTagIssue { Kind = kind, Count = count, Detail = "more of the same, not listed one by one" });
        return new PdfTagReport(true, all, check._complete, part);
    }

    private void Add(List<PdfTagIssue> to, PdfTagIssueKind kind, int? page = null, int count = 1, SourceStructure.Element? element = null, string? detail = null)
    {
        if (_listed.GetValueOrDefault(kind) >= MostOfAKind)
        {
            _more[kind] = (int)Math.Min(int.MaxValue, (long)_more.GetValueOrDefault(kind) + count);
            return;
        }
        _listed[kind] = _listed.GetValueOrDefault(kind) + 1;
        to.Add(new PdfTagIssue { Kind = kind, PageIndex = page, Count = count, Element = element is null ? null : Path(element), Detail = detail });
    }

    /// <summary>A value of the file, or null when it is damaged: what cannot be read is not there.</summary>
    private PdfValue? Get(PdfValue? value)
    {
        try { return _reader.Resolve(value); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { return null; }
    }

    private string? Text(PdfDict? dict, string key) => Get(dict?.Get(key)) is PdfString s ? PdfSerializer.DecodeText(s.Bytes) : null;

    private bool Says(PdfDict? dict, string key) => !string.IsNullOrWhiteSpace(Text(dict, key));

    private string? _language;

    private void Document(string? metadataTitle)
    {
        PdfDict? catalog = Get(_reader.Catalog) as PdfDict;
        if (!_tree.IsMarked) Add(_document, PdfTagIssueKind.NotMarkedAsTagged);
        if (Get((Get(catalog?.Get("MarkInfo")) as PdfDict)?.Get("Suspects")) is PdfBool { Value: true }) Add(_document, PdfTagIssueKind.Suspect);
        string? title = null;
        try { title = _reader.Info.Title; }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(metadataTitle)) Add(_document, PdfTagIssueKind.NoTitle);
        if (Get((Get(catalog?.Get("ViewerPreferences")) as PdfDict)?.Get("DisplayDocTitle")) is not PdfBool { Value: true }) Add(_document, PdfTagIssueKind.TitleNotShown);
        _language = Text(catalog, "Lang");
        if (!string.IsNullOrEmpty(_language) && !LanguageTag.IsWellFormed(_language))
        {
            Add(_document, PdfTagIssueKind.NoLanguage, detail: $"the document's language is '{Short(_language)}', which is not a language tag such as en or fi-FI");
            _language = null;
        }
    }

    private static string Short(string text) => text.Length <= 40 ? text : text[..40] + "…";

    /// <summary>
    /// The title and the part of PDF/UA that the metadata states. The packet is read as it comes and never built as a tree,
    /// since it is the file's and may be nested without end.
    /// </summary>
    private static (string? Title, int? Part) Metadata(PdfReader reader)
    {
        const int MostDepth = 64;
        try
        {
            if (reader.Resolve(reader.Catalog?.Get("Metadata")) is not PdfStream stream) return default;
            using var input = new MemoryStream(reader.Decode(stream));
            using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            string? title = null, part = null;
            int inTitle = -1, inPart = -1;
            while (xml.Read())
            {
                if (xml.Depth > MostDepth) throw new XmlException("The metadata is nested deeper than any is.");
                switch (xml.NodeType)
                {
                    case XmlNodeType.Element:
                        part ??= xml.GetAttribute("part", UaId);
                        if (xml.IsEmptyElement) break;
                        if (inTitle < 0 && xml.NamespaceURI == DublinCore && xml.LocalName == "title") inTitle = xml.Depth;
                        else if (inPart < 0 && xml.NamespaceURI == UaId && xml.LocalName == "part") inPart = xml.Depth;
                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA:
                        if (inPart >= 0) part ??= xml.Value;
                        else if (inTitle >= 0 && string.IsNullOrWhiteSpace(title)) title = xml.Value;
                        break;
                    case XmlNodeType.EndElement:
                        if (xml.Depth == inTitle) inTitle = -1;
                        if (xml.Depth == inPart) inPart = -1;
                        break;
                }
            }
            return (title, int.TryParse(part?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null);
        }
        // Metadata that cannot be read says nothing.
        catch (Exception e) when (e is XmlException or NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return default; }
    }

    // The way to an element, for a finding.

    private readonly Dictionary<SourceStructure.Element, SourceStructure.Element?> _parent = new(ReferenceEqualityComparer.Instance);

    private string Path(SourceStructure.Element element)
    {
        var steps = new List<string>();
        for (SourceStructure.Element? e = element; e is not null; e = _parent.GetValueOrDefault(e))
        {
            IEnumerable<SourceStructure.Element> beside = _parent.GetValueOrDefault(e) is { } parent ? parent.Kids.Where(k => k.Element is not null).Select(k => k.Element!) : _tree.Tops;
            int number = 0, same = 0;
            foreach (SourceStructure.Element other in beside)
            {
                if (other.Type != e.Type) continue;
                same++;
                if (ReferenceEquals(other, e)) number = same;
            }
            string name = PdfName(e.Type);
            steps.Add(same > 1 ? string.Create(CultureInfo.InvariantCulture, $"{name}[{number}]") : name);
        }
        steps.Reverse();
        return string.Join(" > ", steps);
    }

    private static string PdfName(string encoded) => Short(AttachmentReader.DecodeName(encoded));

    /// <summary>The first page an element has something on; null when it has nothing, or nothing near its start.</summary>
    private static int? PageOf(SourceStructure.Element element)
    {
        int looked = 0;
        return First(element);

        int? First(SourceStructure.Element e)
        {
            foreach (SourceStructure.Kid kid in e.Kids)
            {
                if (++looked > 10_000) return null;
                if (kid.Element is null) return kid.Page;
                if (First(kid.Element) is { } page) return page;
            }
            return null;
        }
    }
}
