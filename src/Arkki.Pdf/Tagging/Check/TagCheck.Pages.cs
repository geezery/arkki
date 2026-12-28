using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// The pages: whether their content and their annotations are in the tree, and whether the way back from them holds.
internal sealed partial class TagCheck
{
    private void Pages()
    {
        Dictionary<int, PdfValue>? parents = ParentTree();
        if (parents is null) Add(_pages, PdfTagIssueKind.ParentTreeMismatch, detail: "the file has no parent tree, or one that cannot be read");
        for (int i = 0; i < _reader.PageCount; i++)
        {
            ReaderPage page = _reader.Pages[i];
            var scan = new MarkScan(_reader, _objects.ContainsKey);
            scan.Page(page);
            if (scan.Unreadable.Count > 0)
            {
                _complete = false;
                Add(_pages, PdfTagIssueKind.ContentNotRead, i, scan.Unreadable.Count, detail: scan.Unreadable[0]);
            }
            if (scan.Text + scan.Pictures + scan.Shapes > 0)
                Add(_pages, PdfTagIssueKind.ContentNotTagged, i, scan.Text + scan.Pictures + scan.Shapes, detail: Parts((scan.Text, "of text"), (scan.Pictures, "of pictures"), (scan.Shapes, "of shapes")));
            if (scan.Nested > 0) Add(_pages, PdfTagIssueKind.ArtifactNesting, i, scan.Nested);
            if (scan.Marks.Count(m => !_held.Contains((i, m.Form, m.Mark))) is > 0 and var loose) Add(_pages, PdfTagIssueKind.ContentWithoutElement, i, loose);

            List<(int Form, int Mark, SourceStructure.Element Element)> held = _onPage.GetValueOrDefault(i) ?? [];
            // Content that could not be read may hold what seems to be missing, and a form that was not gone through its own.
            if (scan.Unreadable.Count == 0)
                foreach (var (form, mark, element) in held)
                    if ((form == 0 || scan.Forms.Contains(form)) && !scan.Marks.Contains((form, mark)))
                        Add(_pages, PdfTagIssueKind.ElementWithoutContent, i, element: element, detail: string.Create(CultureInfo.InvariantCulture, $"marked content {mark}"));

            if (parents is not null)
            {
                PdfArray? back = Get(page.Dict.Get("StructParents")) is PdfNumber key && parents.TryGetValue(key.IntValue, out PdfValue? listed) ? Get(listed) as PdfArray : null;
                // An element written inside its parent has no number to be named by, and is not looked for.
                int wrong = held.Count(h => h.Form == 0 && h.Element.Number != 0 && !(back is not null && h.Mark < back.Items.Count && back.Items[h.Mark] is PdfRef r && r.Number == h.Element.Number));
                if (wrong > 0) Add(_pages, PdfTagIssueKind.ParentTreeMismatch, i, wrong, detail: back is null ? "the page has no list in the parent tree" : null);
            }
            Annotations(i, page, parents);
        }
    }

    private Dictionary<int, PdfValue>? ParentTree()
    {
        if (_tree.Root.Get("ParentTree") is null) return null;
        var byKey = new Dictionary<int, PdfValue>();
        try { foreach (var (key, value) in NameTree.ReadNumbers(_reader, _tree.Root.Get("ParentTree"))) byKey.TryAdd(key, value); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { return null; }
        return byKey;
    }

    private static string Parts(params (int Count, string What)[] parts) =>
        string.Join(", ", parts.Where(p => p.Count > 0).Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Count} {p.What}")));

    private void Annotations(int index, ReaderPage page, Dictionary<int, PdfValue>? parents)
    {
        if (Get(page.Dict.Get("Annots")) is not PdfArray annotations) return;
        var loose = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int shown = 0, astray = 0;
        foreach (PdfValue item in annotations.Items.Take(ReaderLimits.AnnotationsPerPage))
        {
            if (Get(item) is not PdfDict a) continue;
            string kind = (Get(a.Get("Subtype")) as PdfName)?.Decoded ?? "";
            // What is not shown is not read either: a pop-up belongs to its note, a printer's mark is decoration, and a
            // hidden annotation or one of no size, as the field of a signature that is not seen, is not on the page.
            if (kind is "Popup" or "PrinterMark" || Get(a.Get("F")) is PdfNumber flags && (flags.IntValue & 2) != 0 || !HasSize(a)) continue;
            shown++;
            if (item is not PdfRef r || !_objects.TryGetValue(r.Number, out SourceStructure.Element? element))
            {
                loose[Short(kind)] = loose.GetValueOrDefault(Short(kind)) + 1;
                continue;
            }
            string wanted = kind switch { "Link" => "Link", "Widget" => "Form", _ => "Annot" }, role = Role(element.Type);
            if (role != wanted)
                Add(_pages, PdfTagIssueKind.AnnotationInWrongTag, index, element: element, detail: $"{Named(kind)} in {role}, not in {wanted}");
            if (kind == "Widget")
            {
                if (!FieldSays(a, "TU")) Add(_pages, PdfTagIssueKind.AnnotationWithoutDescription, index, element: element, detail: $"the form field '{Short(FieldName(a))}' has no name to say");
            }
            else if (!Says(a, "Contents") && (kind == "Link" || !Says(element.Dict, "Alt")))
                Add(_pages, PdfTagIssueKind.AnnotationWithoutDescription, index, element: element, detail: Named(kind));
            if (parents is not null && element.Number != 0
                && !(Get(a.Get("StructParent")) is PdfNumber key && parents.TryGetValue(key.IntValue, out PdfValue? back) && back is PdfRef named && named.Number == element.Number)) astray++;
        }
        if (loose.Count > 0) Add(_pages, PdfTagIssueKind.AnnotationNotTagged, index, loose.Values.Sum(), detail: string.Join(", ", loose.Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.Value} {l.Key}"))));
        if (astray > 0) Add(_pages, PdfTagIssueKind.ParentTreeMismatch, index, astray, detail: "annotations");
        if (shown > 0 && Get(page.Dict.Get("Tabs")) is not PdfName { Encoded: "S" }) Add(_pages, PdfTagIssueKind.TabOrderNotByStructure, index);
    }

    private static string Named(string kind) => kind switch { "Link" => "a link", "Widget" => "a form field", "" => "an annotation", _ => $"an annotation ({Short(kind)})" };

    private bool HasSize(PdfDict annotation)
    {
        if (Get(annotation.Get("Rect")) is not PdfArray { Items.Count: 4 } rect) return false;
        double N(int i) => Get(rect.Items[i]) is PdfNumber n ? n.Value : 0;
        return N(0) != N(2) && N(1) != N(3);
    }

    /// <summary>A field says its name on itself or on a field above it.</summary>
    private bool FieldSays(PdfDict field, string key)
    {
        PdfDict? at = field;
        for (int depth = 0; at is not null && depth < ReaderLimits.FieldDepth; depth++, at = Get(at.Get("Parent")) as PdfDict)
            if (Says(at, key)) return true;
        return false;
    }

    private string FieldName(PdfDict field)
    {
        var names = new List<string>();
        PdfDict? at = field;
        for (int depth = 0; at is not null && depth < ReaderLimits.FieldDepth; depth++, at = Get(at.Get("Parent")) as PdfDict)
            if (Text(at, "T") is { } name) names.Add(name);
        names.Reverse();
        return string.Join('.', names);
    }
}
