namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads the annotations of a page. The file is not trusted: an entry of the wrong kind counts as missing, an
/// annotation that cannot be read is passed over, and what many annotations share is read once.
/// </summary>
internal sealed class AnnotationReader(PdfReader reader, ReaderPage page)
{
    private readonly Dictionary<PdfArray, IReadOnlyList<PdfBox>> _quads = new(ReferenceEqualityComparer.Instance);

    public List<PdfAnnotationInfo> Read()
    {
        var found = new List<(PdfDict Dict, int Number)>();
        if (reader.Resolve(page.Dict.Get("Annots")) is not PdfArray annotations) return [];
        // The same annotation listed twice is one annotation.
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var index = new Dictionary<int, int>();
        foreach (PdfValue item in annotations.Items)
        {
            if (found.Count >= ReaderLimits.AnnotationsPerPage) break;
            PdfDict? d;
            try { d = reader.Resolve(item) as PdfDict; }
            catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { continue; }
            if (d is null || !seen.Add(d)) continue;
            int number = (item as PdfRef)?.Number ?? 0;
            if (number > 0) index[number] = found.Count;
            found.Add((d, number));
        }

        var list = new List<PdfAnnotationInfo>(found.Count);
        for (int i = 0; i < found.Count; i++)
        {
            // Its place in the list is what replies refer to, so one that cannot be read is listed with what is known.
            try { list.Add(One(found[i].Dict, i, index)); }
            catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e))
            {
                list.Add(new PdfAnnotationInfo { Kind = PdfAnnotationKind.Other, Subtype = "", Bounds = default, Boxes = [default(PdfBox)] });
            }
        }
        return list;
    }

    private PdfAnnotationInfo One(PdfDict d, int self, Dictionary<int, int> index)
    {
        string subtype = reader.Resolve(d.Get("Subtype")) is PdfName n ? AttachmentReader.DecodeName(n.Encoded) : "";
        PdfAnnotationKind kind = subtype switch
        {
            "Text" => PdfAnnotationKind.Text,
            "FreeText" => PdfAnnotationKind.FreeText,
            "Link" => PdfAnnotationKind.Link,
            "Highlight" => PdfAnnotationKind.Highlight,
            "Underline" => PdfAnnotationKind.Underline,
            "StrikeOut" => PdfAnnotationKind.StrikeOut,
            "Squiggly" => PdfAnnotationKind.Squiggly,
            "Widget" => PdfAnnotationKind.Widget,
            _ => PdfAnnotationKind.Other,
        };
        PdfBox bounds = reader.ReadRect(d.Get("Rect")) is { } r ? Finite(ToCanvas(r[0], r[1], r[2], r[3])) : default;
        string? modified = Text(d, "M");
        var (uri, destination) = kind == PdfAnnotationKind.Link ? Target(d) : (null, null);
        return new PdfAnnotationInfo
        {
            Kind = kind,
            Subtype = subtype,
            Bounds = bounds,
            Boxes = Quads(d) ?? [bounds],
            Contents = Text(d, "Contents"),
            Author = kind == PdfAnnotationKind.Widget ? null : Text(d, "T"), // a widget's /T is its field's name
            Subject = Text(d, "Subj"),
            ModifiedText = modified,
            Modified = modified is { Length: < 64 } ? PdfReader.ParseDate(modified) : null,
            Color = ReadColor(d.Get("C")),
            Flags = reader.Resolve(d.Get("F")) is PdfNumber f ? (PdfAnnotationFlags)(f.IntValue & 0x3FF) : PdfAnnotationFlags.None,
            IsOpen = Flag(d.Get("Open")) ?? (reader.Resolve(d.Get("Popup")) is PdfDict popup ? Flag(popup.Get("Open")) : null),
            // /RT /Group ties annotations into one; only /R, the default, is a reply.
            ReplyTo = d.Get("IRT") is PdfRef to && index.TryGetValue(to.Number, out int target) && target != self
                && reader.Resolve(d.Get("RT")) is not PdfName { Encoded: "Group" } ? target : null,
            Uri = uri,
            Destination = destination,
        };
    }

    private string? Text(PdfDict d, string key) => reader.Resolve(d.Get(key)) is PdfString s ? reader.TextOf(s) : null;

    private bool? Flag(PdfValue? value) => (reader.Resolve(value) as PdfBool)?.Value;

    private (string? Uri, PdfDestination? Destination) Target(PdfDict link)
    {
        if (link.Get("Dest") is { } direct) return (null, reader.Destinations.Describe(direct));
        if (reader.Resolve(link.Get("A")) is not PdfDict action) return (null, null);
        return (reader.Resolve(action.Get("S")) as PdfName)?.Encoded switch
        {
            "URI" when reader.Resolve(action.Get("URI")) is PdfString uri => (reader.TextOf(uri), null),
            "GoTo" when action.Get("D") is { } place => (null, reader.Destinations.Describe(place)),
            _ => (null, null),
        };
    }

    /// <summary>
    /// The boxes of /QuadPoints: eight numbers for the corners of each. The standard's order of the corners and the
    /// one programs use differ, and the box around them is the same.
    /// </summary>
    private IReadOnlyList<PdfBox>? Quads(PdfDict d)
    {
        if (reader.Resolve(d.Get("QuadPoints")) is not PdfArray quads || quads.Items.Count < 8) return null;
        if (_quads.TryGetValue(quads, out var known)) return known;
        var boxes = new List<PdfBox>();
        Span<double> at = stackalloc double[8];
        for (int i = 0; i + 8 <= quads.Items.Count; i += 8)
        {
            bool numbers = true;
            for (int k = 0; k < 8 && numbers; k++)
            {
                numbers = reader.Resolve(quads.Items[i + k]) is PdfNumber;
                if (numbers) at[k] = ((PdfNumber)reader.Resolve(quads.Items[i + k])!).Value;
            }
            if (!numbers) continue;
            PdfBox box = ToCanvas(at[0], at[1], at[2], at[3]).Union(ToCanvas(at[4], at[5], at[6], at[7]));
            if (Finite(box) == box) boxes.Add(box);
        }
        return boxes.Count == 0 ? null : _quads[quads] = boxes;
    }

    private Color? ReadColor(PdfValue? value)
    {
        if (reader.Resolve(value) is not PdfArray { Items.Count: 1 or 3 or 4 } a) return null;
        var c = new double[a.Items.Count];
        for (int i = 0; i < c.Length; i++)
        {
            if (reader.Resolve(a.Items[i]) is not PdfNumber n || !double.IsFinite(n.Value)) return null;
            c[i] = Math.Clamp(n.Value, 0, 1);
        }
        return c.Length switch
        {
            1 => Arkki.Pdf.Color.Gray(c[0]),
            3 => new Color(c[0], c[1], c[2]),
            _ => new Color((1 - c[0]) * (1 - c[3]), (1 - c[1]) * (1 - c[3]), (1 - c[2]) * (1 - c[3])),
        };
    }

    private PdfBox ToCanvas(double x0, double y0, double x1, double y1)
    {
        double left = Math.Min(page.Box[0], page.Box[2]), top = Math.Max(page.Box[1], page.Box[3]);
        return PdfBox.FromCorners(x0 - left, top - y0, x1 - left, top - y1);
    }

    private static PdfBox Finite(PdfBox box) => double.IsFinite(box.X + box.Y + box.Width + box.Height) ? box : default;
}
