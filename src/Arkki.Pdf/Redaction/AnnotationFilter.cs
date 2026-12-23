using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Decides which annotations and form fields leave the redacted file: an annotation whose box touches an area, one
/// whose text holds a marked text, the popup of one that goes, and every widget of a form field that goes. A field
/// goes with its value when a widget of it touches an area or its value holds a marked text; signature fields always
/// go, because a redacted file is a new file. An annotation that cannot be read goes too.
/// </summary>
internal sealed class AnnotationFilter(PdfReader reader, IReadOnlyList<RedactionArea>[] areas, TextMatcher texts, bool keepAttachments)
{
    /// <summary>Annotation dictionaries that go, by identity (direct ones have no number).</summary>
    public HashSet<PdfDict> Dropped { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Terminal fields that go, with all their widgets.</summary>
    public HashSet<PdfDict> DroppedFields { get; } = new(ReferenceEqualityComparer.Instance);

    public int AnnotationsWithText { get; private set; }
    public int FieldsWithText { get; private set; }
    public bool HadSignatures { get; private set; }
    public bool HadAttachments { get; private set; }

    public void Decide()
    {
        // Fields first: a field that goes takes its widgets on every page.
        foreach (PdfDict field in TerminalFields())
        {
            if (Inherited(field, "FT") is PdfName { Encoded: "Sig" })
            {
                HadSignatures = true;
                DroppedFields.Add(field);
            }
            else if (FieldText(field).Any(texts.Holds) || HoldsText(field))
            {
                FieldsWithText++;
                DroppedFields.Add(field);
            }
        }
        var popups = new List<(PdfDict Popup, PdfDict? Parent)>();
        for (int i = 0; i < reader.PageCount; i++)
        {
            foreach (PdfDict? annotation in Annotations(reader.Pages[i]))
            {
                if (annotation is null) continue;
                if (reader.Resolve(annotation.Get("Subtype")) is PdfName { Encoded: "Popup" })
                    popups.Add((annotation, reader.Resolve(annotation.Get("Parent")) as PdfDict));
                if (Touches(annotation, areas[i]) is { } area)
                {
                    Dropped.Add(annotation);
                    area.Report.Annotations++;
                    if (Field(annotation) is { } field && DroppedFields.Add(field)) area.Report.Fields++;
                }
                else if (!keepAttachments && reader.Resolve(annotation.Get("Subtype")) is PdfName { Decoded: "FileAttachment" })
                {
                    HadAttachments = true;
                    Dropped.Add(annotation);
                }
                else if (Field(annotation) is { } its && DroppedFields.Contains(its)) { } // it goes with its field, below
                else if (HoldsText(annotation) || ShowsText(annotation))
                {
                    Dropped.Add(annotation);
                    AnnotationsWithText++;
                }
            }
        }
        for (int i = 0; i < reader.PageCount; i++)
            foreach (PdfDict? annotation in Annotations(reader.Pages[i]))
                if (annotation is not null && Field(annotation) is { } field && DroppedFields.Contains(field)) Dropped.Add(annotation);
        foreach (var (popup, parent) in popups)
            if (parent is null || Dropped.Contains(parent)) Dropped.Add(popup);
    }

    /// <summary>A page's annotations; null for an entry that cannot be read, which goes.</summary>
    public IEnumerable<PdfDict?> Annotations(ReaderPage page)
    {
        if (reader.Resolve(page.Dict.Get("Annots")) is not PdfArray list) yield break;
        int n = 0;
        foreach (PdfValue item in list.Items)
        {
            if (++n > ReaderLimits.AnnotationsPerPage) yield break;
            PdfDict? d;
            try { d = reader.Resolve(item) as PdfDict; }
            catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { d = null; }
            yield return d;
        }
    }

    private static RedactionArea? Touches(PdfDict annotation, IReadOnlyList<RedactionArea> pageAreas, PdfReader reader)
    {
        var boxes = new List<Pt[]>();
        if (reader.ReadRect(annotation.Get("Rect")) is { } r) boxes.Add(Corners(r[0], r[1], r[2], r[3]));
        if (reader.Resolve(annotation.Get("QuadPoints")) is PdfArray quads)
        {
            var numbers = quads.Items.Select(v => reader.Resolve(v) is PdfNumber n && double.IsFinite(n.Value) ? n.Value : double.NaN).ToList();
            for (int k = 0; k + 7 < numbers.Count && k < 8 * 10_000; k += 8)
            {
                Pt[] quad = [new(numbers[k], numbers[k + 1]), new(numbers[k + 2], numbers[k + 3]), new(numbers[k + 4], numbers[k + 5]), new(numbers[k + 6], numbers[k + 7])];
                if (!quad.All(p => double.IsFinite(p.X) && double.IsFinite(p.Y))) continue;
                Rect b = Rect.Around(quad);
                boxes.Add(Corners(b.X0, b.Y0, b.X1, b.Y1));
            }
        }
        // An annotation with no box a viewer agrees on could stand anywhere: it goes with the first area of the page.
        if (boxes.Count == 0) return pageAreas.Count > 0 ? pageAreas[0] : null;
        foreach (RedactionArea a in pageAreas)
            foreach (Pt[] box in boxes)
                if (Geom.Overlaps(box, a.Rect)) return a;
        return null;
    }

    private RedactionArea? Touches(PdfDict annotation, IReadOnlyList<RedactionArea> pageAreas) => Touches(annotation, pageAreas, reader);

    private static Pt[] Corners(double x0, double y0, double x1, double y1) =>
        [new(Math.Min(x0, x1), Math.Min(y0, y1)), new(Math.Max(x0, x1), Math.Min(y0, y1)), new(Math.Max(x0, x1), Math.Max(y0, y1)), new(Math.Min(x0, x1), Math.Max(y0, y1))];

    /// <summary>The terminal field a widget belongs to: itself when it is one, else its parent.</summary>
    public PdfDict? Field(PdfDict annotation)
    {
        if (reader.Resolve(annotation.Get("Subtype")) is not PdfName { Encoded: "Widget" }) return null;
        if (annotation.Get("T") is not null || annotation.Get("FT") is not null || annotation.Get("Parent") is null) return annotation;
        return reader.Resolve(annotation.Get("Parent")) as PdfDict;
    }

    /// <summary>Every terminal field of the form: a field whose kids are widgets only, or that has none.</summary>
    private IEnumerable<PdfDict> TerminalFields()
    {
        if (reader.Resolve(reader.AcroForm?.Get("Fields")) is not PdfArray fields) yield break;
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(PdfDict Field, int Depth)>();
        foreach (PdfValue f in fields.Items) if (reader.Resolve(f) is PdfDict d) stack.Push((d, 0));
        while (stack.Count > 0)
        {
            var (field, depth) = stack.Pop();
            if (!seen.Add(field) || depth > 32 || seen.Count > 100_000) continue;
            var kids = (reader.Resolve(field.Get("Kids")) as PdfArray)?.Items.Select(reader.Resolve).OfType<PdfDict>().ToList() ?? [];
            var subfields = kids.Where(k => k.Get("T") is not null).ToList();
            if (subfields.Count == 0) yield return field;
            foreach (PdfDict k in subfields) stack.Push((k, depth + 1));
        }
    }

    private PdfValue? Inherited(PdfDict field, string key)
    {
        PdfDict? d = field;
        for (int i = 0; d is not null && i < 32; i++)
        {
            if (reader.Resolve(d.Get(key)) is { } v) return v;
            d = reader.Resolve(d.Get("Parent")) as PdfDict;
        }
        return null;
    }

    private IEnumerable<string> FieldText(PdfDict field)
    {
        foreach (string key in new[] { "V", "DV", "TU", "TM", "T" })
            foreach (string s in Strings(Inherited(field, key), 0)) yield return s;
        foreach (string s in Strings(Inherited(field, "Opt"), 0)) yield return s;
    }

    // Links to what is looked at by itself or is not the annotation's own, and strings that are not words.
    private static readonly HashSet<string> NotOwn = ["P", "Parent", "Kids", "Popup", "IRT", "AP", "DA", "EF", "M", "CreationDate"];

    // Names that say what kind of thing something is, and are never the author's words.
    private static readonly HashSet<string> Kinds = ["Type", "Subtype", "S", "FT", "H", "Filter", "BaseFont", "Encoding", "ColorSpace"];

    /// <summary>
    /// True when a string or a name anywhere in the annotation or field holds a marked text: its contents, its caption, an address
    /// or script it opens. One too large to look through counts as holding it.
    /// </summary>
    private bool HoldsText(PdfDict annotation)
    {
        if (!texts.Any) return false;
        var seen = new HashSet<PdfValue>(ReferenceEqualityComparer.Instance) { annotation };
        var left = new Stack<PdfValue>([annotation]);
        while (left.TryPop(out PdfValue? value))
        {
            if (seen.Count > 100_000) return true;
            if (value is PdfString or PdfStream && Strings(value, 0).Any(texts.Holds)) return true;
            IEnumerable<PdfValue> parts = value switch
            {
                PdfArray a => a.Items,
                PdfDict d when d.IsType("Page") || d.IsType("Pages") || d.IsType("Catalog") => [],
                PdfDict d => d.Entries.Where(e => !NotOwn.Contains(e.Key)).Select(e => e.Value),
                _ => [],
            };
            if (value is PdfDict named && named.Entries.Any(e => !NotOwn.Contains(e.Key) && !Kinds.Contains(e.Key) && reader.Resolve(e.Value) is PdfName n && texts.Holds(n.Decoded))) return true;
            if (value is PdfArray list && list.Items.Any(v => reader.Resolve(v) is PdfName n && texts.Holds(n.Decoded))) return true;
            foreach (PdfValue part in parts)
                if (reader.Resolve(part) is { } next and (PdfString or PdfArray or PdfDict) && seen.Add(next)) left.Push(next);
        }
        return false;
    }

    /// <summary>True when an appearance of the annotation shows a marked text, or cannot be read.</summary>
    private bool ShowsText(PdfDict annotation)
    {
        if (!texts.Any || reader.Resolve(annotation.Get("AP")) is not PdfDict appearances) return false;
        foreach (var kind in appearances.Entries)
        {
            PdfValue? look = reader.Resolve(kind.Value);
            // The names of a check box's or radio button's states are the values it can have.
            if (look is not PdfStream && look is PdfDict states && states.Entries.Any(e => texts.Holds(AttachmentReader.DecodeName(e.Key)))) return true;
            IEnumerable<PdfValue?> looks = look is PdfStream ? [look] : (look as PdfDict)?.Entries.Select(e => reader.Resolve(e.Value)) ?? [];
            foreach (PdfStream form in looks.OfType<PdfStream>())
            {
                if (new ResourceNames(reader).Of(form) is null) return true;
                // A page that paints nothing but the appearance, searched as any page is.
                var resources = new PdfDict([new("XObject", new PdfDict([new("A", form)]))]);
                var page = new PdfDict([new("Contents", new PdfStream([], "/A Do"u8.ToArray()))]);
                List<PdfTextRun> runs = new TextExtractor(reader).ExtractRuns(new ReaderPage(new PdfRef(0, 0), page, resources, null, null, null, [0, 0, 612, 792]));
                if (texts.Searched.Any(t => new TextSearch(t, PdfRedactor.Search).Find(0, runs).Count > 0)) return true;
            }
        }
        return false;
    }

    private IEnumerable<string> Strings(PdfValue? value, int depth)
    {
        switch (value)
        {
            case PdfString s:
                yield return Internal.PdfSerializer.DecodeText(s.Bytes);
                break;
            case PdfStream stream:
                byte[]? data = null;
                try { data = reader.Decode(stream); }
                catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { }
                if (data is not null) yield return System.Text.Encoding.UTF8.GetString(data);
                break;
            case PdfArray a when depth < 4:
                foreach (PdfValue item in a.Items.Take(10_000))
                    foreach (string s in Strings(reader.Resolve(item), depth + 1)) yield return s;
                break;
        }
    }
}

/// <summary>
/// Tells whether a text holds one of the marked texts, with case, character forms and runs of white space ignored, as
/// the marked texts are searched for on the pages.
/// </summary>
internal sealed class TextMatcher(IEnumerable<string> texts)
{
    /// <summary>The marked texts as they were given.</summary>
    public IReadOnlyList<string> Searched { get; } = [.. texts];

    private readonly List<string> _folded = [.. texts.Select(Fold).Where(t => t.Length > 0)];

    public bool Any => _folded.Count > 0;

    public bool Holds(string text)
    {
        if (_folded.Count == 0) return false;
        string folded = Fold(text);
        return _folded.Any(t => folded.Contains(t, StringComparison.Ordinal));
    }

    private static string Fold(string text)
    {
        string s = UnicodeFolding.Decompose(text, []).ToUpperInvariant();
        var b = new System.Text.StringBuilder(s.Length);
        bool white = false;
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c)) { white = true; continue; }
            if (UnicodeFolding.CombiningClass(c) != 0) continue;
            if (white && b.Length > 0) b.Append(' ');
            white = false;
            b.Append(c);
        }
        return b.ToString();
    }
}
