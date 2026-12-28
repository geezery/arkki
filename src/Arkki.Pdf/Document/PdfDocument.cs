using System.IO.Compression;
using System.Text;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// A PDF document: built from scratch, or opened from an existing file to be stamped, filled, reordered or merged.
/// Add fonts, images and pages, draw on the page canvases, then call <see cref="Save"/>. A document instance is not
/// thread-safe, but any number of documents can be built in parallel and they can share <see cref="TrueTypeFont"/> and
/// <see cref="PdfImage"/> instances.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>The /Producer written into every document's metadata.</summary>
    public const string Producer = "Arkki 1.0";

    private readonly List<PdfPage> _pages = [];
    private readonly List<PdfFont> _fonts = [];
    private readonly List<PdfImage> _images = [];
    private readonly Dictionary<PdfImage, int> _imageIndex = new(ReferenceEqualityComparer.Instance);
    private readonly List<PdfAttachment> _attachments = [];
    private readonly List<double> _opacities = [];

    /// <summary>Title, author and the other metadata written to the file.</summary>
    public PdfInfo Info { get; } = new();
    /// <summary>The pages in order.</summary>
    public IReadOnlyList<PdfPage> Pages => _pages;

    /// <summary>
    /// Natural language of the document as a BCP 47 tag, e.g. "fi-FI". A font may draw some letters, digits or signs
    /// otherwise for one language written from right to left, as the four, six and seven of Urdu ("ur"), and does so for
    /// text that is measured and drawn after that language is set here.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>How hard content streams and fonts are compressed: Optimal (default) or Fastest for speed.</summary>
    public CompressionLevel Compression { get; set; } = CompressionLevel.Optimal;

    /// <summary>
    /// Compresses the objects that describe the document too (pages, links, form fields, and the tags of a tagged
    /// document), not only its contents, fonts and images: they are written in object streams with a cross-reference stream (PDF 1.5).
    /// It makes a tagged document (<see cref="Tagged"/>) much smaller, and one of many pages or links somewhat smaller.
    /// False by default, which writes files as before. Every reader of the last twenty years opens such a file, and it
    /// can be PDF/A, PDF/UA, encrypted and signed; leave it false for a program that reads PDF 1.4 only. Form fields
    /// that look alike then share one appearance, which makes a form of many boxes a fraction of its size. It does nothing
    /// when <see cref="Compression"/> is <see cref="CompressionLevel.NoCompression"/>.
    /// </summary>
    public bool CompressObjects { get; set; }

    /// <summary>
    /// When true (default) viewers are told not to scale the page when printing, which keeps
    /// forms and barcodes at their exact physical size. False for a document made from existing files with Open, Merge,
    /// ExtractPages or Split.
    /// </summary>
    public bool PrintAtActualSize { get; set; } = true;

    /// <summary>The bookmarks viewers show beside the pages.</summary>
    public PdfOutline Outline { get; } = new();

    /// <summary>The form fields: the imported pages' and the ones added to pages of this document.</summary>
    public PdfForm Form { get; } = new();

    /// <summary>Files embedded in the document.</summary>
    public IReadOnlyList<PdfAttachment> Attachments => _attachments;

    /// <summary>Password protection and permissions; null (default) saves the file unencrypted.</summary>
    public PdfEncryption? Encryption { get; set; }

    /// <summary>
    /// Writes a new document as an archival file of this profile, with an sRGB output intent; <see cref="PdfAProfile.None"/>
    /// (the default) writes an ordinary PDF. Supports embedded fonts, RGB and grayscale images, links, and in part 3 XML
    /// attachments. Saving throws <see cref="InvalidOperationException"/> when the document has something the profile
    /// does not allow or Arkki cannot vouch for: imported pages, page graphics, encryption, form fields, a character
    /// the font has no glyph for. A CFF font is embedded as a subset, whatever <see cref="SubsetCffFonts"/> says. Level A
    /// makes the document <see cref="Tagged"/>, so set it before drawing.
    /// </summary>
    public PdfAProfile PdfA
    {
        get => _pdfA;
        set => SetTagging(_taggedAsked, _pdfUA1, Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a PDF/A profile."));
    }

    /// <summary>True when <see cref="PdfA"/> is <see cref="PdfAProfile.A3b"/>. Setting it to false ends that profile and leaves any other.</summary>
    public bool PdfA3b
    {
        get => PdfA == PdfAProfile.A3b;
        set
        {
            if (value) PdfA = PdfAProfile.A3b;
            else if (PdfA3b) PdfA = PdfAProfile.None;
        }
    }

    /// <summary>
    /// When true (the default), an OpenType font with CFF outlines (.otf) is embedded with only the glyphs the document
    /// draws, as a TrueType font always is. When false the whole font is embedded, which is several hundred kilobytes
    /// for a Latin font and megabytes for one with Chinese, Japanese or Korean characters: set it for a file whose text
    /// someone will edit in another program. A font whose outlines cannot be read is embedded whole either way. PDF/A
    /// always subsets, and a CID-keyed font whose character ids are not its glyph numbers is always subset, since
    /// viewers would draw wrong glyphs from the whole one.
    /// </summary>
    /// <remarks>Until 1.4.0 the default was false.</remarks>
    public bool SubsetCffFonts { get; set; } = true;

    /// <summary>True when CFF fonts are subset: asked for, or because the document is archival.</summary>
    internal bool SubsetsCff => SubsetCffFonts || PdfA != PdfAProfile.None;

    /// <summary>Adds a font to the document; only the glyphs used are embedded (for a CFF font, see <see cref="SubsetCffFonts"/>).</summary>
    public PdfFont AddFont(TrueTypeFont face)
    {
        ArgumentNullException.ThrowIfNull(face);
        var font = new PdfFont(face, "AkF" + (_fonts.Count + 1), this);
        _fonts.Add(font);
        return font;
    }

    /// <summary>Parses a .ttf or .otf file and adds it. Parse once with <see cref="Fonts.TrueTypeFont.Load"/> to share a font between documents.</summary>
    public PdfFont AddFont(byte[] trueTypeData) => AddFont(TrueTypeFont.Load(trueTypeData));

    /// <summary>
    /// Embeds a file in the document. Viewers list it among the document's attachments. What the file is to the
    /// document can be set on the returned attachment's <see cref="PdfAttachment.Relationship"/>.
    /// </summary>
    public PdfAttachment Attach(string name, byte[] data, string? mimeType = null, string? description = null)
    {
        var a = new PdfAttachment(name, data, mimeType, description);
        _attachments.Add(a);
        return a;
    }

    /// <summary>Resource name of an image in this document; registers the image on first use.</summary>
    internal string ImageName(PdfImage image)
    {
        // A dictionary beside the list: a photo book draws thousands of images, and a search of the list for each
        // would compare every pair.
        if (!_imageIndex.TryGetValue(image, out int index))
        {
            index = _images.Count;
            _images.Add(image);
            _imageIndex.Add(image, index);
        }
        return "AkI" + (index + 1);
    }

    /// <summary>Resource name of a graphics state with the given fill and stroke opacity.</summary>
    internal string OpacityName(double opacity)
    {
        int index = _opacities.IndexOf(opacity);
        if (index < 0) { _opacities.Add(opacity); index = _opacities.Count - 1; }
        return "AkG" + (index + 1);
    }

    // ---- Pages -------------------------------------------------------------------------------

    /// <summary>Adds a page of the given size in points.</summary>
    public PdfPage AddPage(double width, double height)
    {
        var page = new PdfPage(this, width, height);
        _pages.Add(page);
        return page;
    }

    /// <summary>Adds a page of the given size, such as <see cref="PageSize.A4"/> or <c>PageSize.Landscape(PageSize.A5)</c>.</summary>
    public PdfPage AddPage((double Width, double Height) size) => AddPage(size.Width, size.Height);

    /// <summary>Adds an A4 page.</summary>
    public PdfPage AddPage() => AddPage(PageSize.A4);

    /// <summary>Inserts a new page at <paramref name="index"/> (zero-based); the pages from there on move one down.</summary>
    public PdfPage InsertPage(int index, (double Width, double Height) size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _pages.Count);
        var page = new PdfPage(this, size.Width, size.Height);
        _pages.Insert(index, page);
        return page;
    }

    /// <summary>Removes the page at <paramref name="index"/>. Links and bookmarks to it are dropped when saving.</summary>
    public void RemovePageAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pages.Count);
        _pages.RemoveAt(index);
    }

    /// <summary>Moves a page from one position to another (both zero-based).</summary>
    public void MovePage(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, _pages.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(to);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(to, _pages.Count);
        PdfPage p = _pages[from];
        _pages.RemoveAt(from);
        _pages.Insert(to, p);
    }

    /// <summary>
    /// Appends copies of all pages of <paramref name="source"/>. The pages keep their content,
    /// resources and annotations exactly; nothing is re-rendered. The reader must stay alive until
    /// the document is saved.
    /// </summary>
    public IReadOnlyList<PdfPage> ImportPages(PdfReader source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var added = new List<PdfPage>(source.PageCount);
        for (int i = 0; i < source.PageCount; i++) added.Add(ImportPage(source, i));
        return added;
    }

    /// <summary>Appends a copy of one page of <paramref name="source"/> (zero-based <paramref name="index"/>).</summary>
    public PdfPage ImportPage(PdfReader source, int index)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, source.PageCount);
        var page = new PdfPage(this, source, index);
        _pages.Add(page);
        if (_readers.Add(source)) Form.AddRange(source.GetFormFields());
        return page;
    }

    private readonly HashSet<PdfReader> _readers = [];

    /// <summary>
    /// Combines whole PDF files into one, in order. Resources that are identical across the
    /// inputs, such as a logo or a font subset repeated in every invoice of a batch, are stored once.
    /// </summary>
    public static PdfDocument Merge(IEnumerable<byte[]> pdfs)
    {
        ArgumentNullException.ThrowIfNull(pdfs);
        var doc = new PdfDocument { PrintAtActualSize = false };
        foreach (byte[] pdf in pdfs) doc.ImportPages(PdfReader.Open(pdf));
        return doc;
    }

    /// <summary>A new document of the chosen pages (zero-based, in the order given) of <paramref name="pdf"/>.</summary>
    public static PdfDocument ExtractPages(byte[] pdf, params int[] pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        PdfReader reader = PdfReader.Open(pdf);
        var doc = new PdfDocument { PrintAtActualSize = false };
        foreach (int i in pages) doc.ImportPage(reader, i);
        return doc;
    }

    /// <summary>One document per page of <paramref name="pdf"/>.</summary>
    public static IReadOnlyList<PdfDocument> Split(byte[] pdf)
    {
        PdfReader reader = PdfReader.Open(pdf);
        return [.. Enumerable.Range(0, reader.PageCount).Select(i =>
        {
            var doc = new PdfDocument { PrintAtActualSize = false };
            doc.ImportPage(reader, i);
            return doc;
        })];
    }

    // ---- Saving ------------------------------------------------------------------------------

    /// <summary>Writes the document and returns its bytes.</summary>
    /// <exception cref="InvalidOperationException">As for <see cref="Save(Stream)"/>.</exception>
    public byte[] ToArray()
    {
        using var ms = new MemoryStream(64 * 1024);
        Save(ms);
        return ms.ToArray();
    }

    /// <summary>Writes the document to <paramref name="output"/>, which stays open.</summary>
    /// <exception cref="InvalidOperationException">
    /// The document has no pages, or something that <see cref="PdfA"/>, <see cref="PdfUA1"/> or <see cref="Tagged"/>
    /// does not allow; the message says what.
    /// </exception>
    public void Save(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (_pages.Count == 0) throw new InvalidOperationException("A PDF document needs at least one page.");
        new DocumentSaver(this, output).Save();
    }

    // What saving reads of the model besides the public properties (DocumentSaver).
    internal IReadOnlyList<PdfFont> AddedFonts => _fonts;
    internal IReadOnlyList<PdfImage> AddedImages => _images;
    internal IReadOnlyList<double> Opacities => _opacities;
    internal IReadOnlyCollection<PdfReader> Readers => _readers;

    internal static string EncodeName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (byte c in Encoding.UTF8.GetBytes(name))
        {
            if (c is > 0x20 and < 0x7F && !PdfParser.IsDelimiter(c) && c != '#') sb.Append((char)c);
            else sb.Append('#').Append(c.ToString("X2"));
        }
        return sb.ToString();
    }

    internal static string FormatDate(DateTimeOffset d)
    {
        TimeSpan o = d.Offset;
        char sign = o < TimeSpan.Zero ? '-' : '+';
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"D:{d:yyyyMMddHHmmss}{sign}{Math.Abs(o.Hours):00}'{Math.Abs(o.Minutes):00}'");
    }
}

/// <summary>This document's resource entries (the bodies of /Font, /XObject and /ExtGState), for pages that merge them with their own.</summary>
internal sealed record OwnResources(string Fonts, string XObjects, string States);

/// <summary>What an imported page gets on top of its copy: its rotation, a stamp, annotations made here, and its key in the structure (-1 for none).</summary>
internal sealed record PageExtras(int Rotation, int OverlayContentId, OwnResources Resources, List<int> Annotations, int StructureKey = -1);
