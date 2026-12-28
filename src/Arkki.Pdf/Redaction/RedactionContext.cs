using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>A marked area of one page, in the page's default space, with the report of what it removed.</summary>
internal sealed class RedactionArea(Rect rect, Color color, PdfRedactionAreaReport report)
{
    public Rect Rect { get; } = rect;
    public Color Color { get; } = color;
    public PdfRedactionAreaReport Report { get; } = report;
}

/// <summary>
/// What the rewriting of one page shares across its content and the forms it paints: the areas, the fonts, the output
/// (null when the page is only checked) and the budgets that end hostile nesting in a refusal.
/// </summary>
internal sealed class RedactionContext(PdfReader reader, IReadOnlyList<RedactionArea> areas, RedactionOutput? output)
{
    public PdfReader Reader { get; } = reader;

    /// <summary>The page that is rewritten.</summary>
    public int PageIndex { get; init; }

    public IReadOnlyList<RedactionArea> Areas { get; } = areas;
    public RedactionFonts Fonts { get; } = new(reader);

    /// <summary>Where new objects go; null when an already redacted page is read back and only checked.</summary>
    public RedactionOutput? Output { get; } = output;

    public bool Checking => Output is null;

    /// <summary>The texts that were marked by their words; null when there are none.</summary>
    public TextMatcher? Texts { get; init; }

    /// <summary>The forms being painted now, to refuse one that paints itself.</summary>
    public HashSet<PdfStream> ActiveForms { get; } = new(ReferenceEqualityComparer.Instance);

    public int FormDepth { get; set; }

    /// <summary>Every painting of a form counts, so forms that paint each other over and over end in time.</summary>
    public int FormPaintings { get; set; }

    /// <summary>What decoding the page's content and forms may cost together.</summary>
    public long DecodeBudget { get; set; } = ReaderLimits.DecodedStreamBytes;

    /// <summary>Glyphs the page shows, counted against the extractor's limit.</summary>
    public long Glyphs { get; set; }

    /// <summary>Decodes a content stream or form; one that cannot be read to its end fails the call.</summary>
    public byte[] Decode(PdfStream stream, string what)
    {
        byte[] data;
        try { data = Reader.Decode(stream); }
        catch (NotSupportedException e) { throw new NotSupportedException($"{what} is coded with a filter Arkki does not decode, so it cannot be redacted.", e); }
        if ((DecodeBudget -= Math.Max(stream.Data.Length, data.Length)) < 0)
            throw new InvalidDataException("A page's content and forms decode to more than 256 MB together; it is refused.");
        return data;
    }

    /// <summary>The first area the polygon reaches into, or null.</summary>
    public RedactionArea? Hit(ReadOnlySpan<Pt> polygon)
    {
        foreach (RedactionArea a in Areas) if (Geom.Overlaps(polygon, a.Rect)) return a;
        return null;
    }
}

/// <summary>Thrown inside the read-back check when the redacted page still holds something in an area.</summary>
internal sealed class RedactionCheckException(string message) : Exception(message);
