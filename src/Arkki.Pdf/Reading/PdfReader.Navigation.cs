using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

// How a document names its pages and places, and what the boxes of a page are.
public sealed partial class PdfReader
{
    /// <summary>
    /// The label of every page as viewers show it, in page order: "iv" for the fourth page of a book whose preface has
    /// roman numbers, "A-1" for the first page of an appendix. Null when the document does not label its pages; they are
    /// then known by their numbers. A label can be empty, and two pages can have the same one.
    /// </summary>
    /// <exception cref="InvalidDataException">The labels are damaged.</exception>
    public IReadOnlyList<string>? GetPageLabels() => PageLabelReader.Read(this)?.ConvertAll(l => l.ToString());

    /// <summary>
    /// The places of the document that have a name, which links from inside and outside use ("manual.pdf#chapter-3"), in
    /// the order the file lists them. One that leads nowhere is listed without a page. When a name is given twice, the
    /// first counts. Empty when the document names no places.
    /// </summary>
    /// <exception cref="InvalidDataException">The list is damaged.</exception>
    public IReadOnlyList<PdfDestination> GetNamedDestinations() => Destinations.All();

    /// <summary>
    /// The annotations of a page (zero-based), in the order the file lists them, which is the order they are drawn in:
    /// reviewers' comments and marked text, links, and the places of form fields. One that is damaged is listed as
    /// <see cref="PdfAnnotationKind.Other"/> with nothing in it. At most 100 000 are listed.
    /// </summary>
    /// <exception cref="InvalidDataException">The page's list is damaged.</exception>
    public IReadOnlyList<PdfAnnotationInfo> GetAnnotations(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        return new AnnotationReader(this, _pages[pageIndex]).Read();
    }

    /// <summary>
    /// The boxes of a page (zero-based): the sheet, the visible page, and what a printer cuts and keeps. A box that is
    /// missing or damaged has the value the standard gives a missing one.
    /// </summary>
    /// <exception cref="InvalidDataException">An object the page refers to is damaged.</exception>
    public PdfPageBoxes GetPageBoxes(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        ReaderPage p = _pages[pageIndex];
        return new PdfPageBoxes(ReadBox(p.MediaBox), ReadBox(p.CropBox), ReadBox(p.Dict.Get("BleedBox")), ReadBox(p.Dict.Get("TrimBox")),
            ReadBox(p.Dict.Get("ArtBox")), p.Box, GetPageRotation(pageIndex));
    }

    /// <summary>
    /// Reports what the document could make a viewer do beyond showing its pages: scripts, programs it would start,
    /// addresses and files it opens, and the files inside it, each with its place and what sets it off. For checking a
    /// file from outside before a person opens it. Nothing is run, opened or fetched.
    /// <para>Every object of the file is looked at, so on a large file this takes as long as reading all of it.</para>
    /// </summary>
    /// <exception cref="InvalidDataException">The file is over a limit set in <see cref="PdfReaderOptions"/>. Damage does
    /// not throw: it makes <see cref="PdfActiveContent.IsComplete"/> false.</exception>
    public PdfActiveContent GetActiveContent() => new ActiveContentReader(this).Read();

    /// <summary>The numbers of the file's objects, in order.</summary>
    internal IEnumerable<int> ObjectNumbers => _xref.Where(e => e.Value.Type != 0).Select(e => e.Key).Order();

    /// <summary>Destinations and the names that stand for them, looked up once for the reader.</summary>
    internal DestinationReader Destinations => field ??= new DestinationReader(this);

    private readonly Dictionary<PdfString, string> _texts = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// A text string's text. A long one is decoded once: a file can refer to the same string from thousands of places,
    /// and each would otherwise cost, and keep, a copy.
    /// </summary>
    internal string TextOf(PdfString s)
    {
        if (s.Bytes.Length < 256) return PdfSerializer.DecodeText(s.Bytes);
        if (!_texts.TryGetValue(s, out string? text)) _texts[s] = text = PdfSerializer.DecodeText(s.Bytes);
        return text;
    }
}
