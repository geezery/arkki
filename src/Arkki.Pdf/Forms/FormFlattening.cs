using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// What flattening does to one save: the appearance of every flattened field is drawn into its page as a form
/// XObject, after the page's own content and anything stamped on it, and the field and its widgets are left out of
/// the form and the pages' annotations.
/// </summary>
internal sealed class FormFlattening
{
    private readonly SaveContext _ctx;
    private readonly PageImporter? _importer;
    private readonly FlattenedTags? _tags;
    private IReadOnlyList<PdfPage> _pages = [];
    private readonly Dictionary<int, ByteBuf> _content = [];
    private readonly Dictionary<int, string> _names = [];
    private readonly HashSet<string> _takenNames = [];
    private readonly StringBuilder _xobjects = new();
    private readonly HashSet<(PdfReader, int)> _removedFields = [];
    private readonly HashSet<(PdfReader, int)> _goneFromTop = [];
    private readonly Dictionary<(PdfReader, int), Drawn?> _appearances = [];
    private int _nextName;

    /// <summary>An appearance to paint: the form's object number, its /BBox and its /Matrix.</summary>
    private sealed record Drawn(int Id, double[] Box, double[] Matrix);

    private static readonly double[] Identity = [1, 0, 0, 1, 0, 0];

    private FormFlattening(SaveContext ctx, PageImporter? importer, FlattenedTags? tags)
    {
        _tags = tags;
        _ctx = ctx;
        _importer = importer;
    }

    /// <summary>The entries the flattened appearances add to the pages' /XObject resources.</summary>
    public string XObjects => _xobjects.ToString();

    /// <summary>The operators that paint the flattened fields of a page; empty when it has none.</summary>
    public ReadOnlySpan<byte> Content(int pageIndex) => _content.TryGetValue(pageIndex, out ByteBuf? b) ? b.Span : default;

    /// <summary>True for an entry of a read form's /Fields that has no field left under it.</summary>
    public bool IsGone(PdfReader reader, PdfValue topLevelField) => topLevelField is PdfRef r && _goneFromTop.Contains((reader, r.Number));

    /// <summary>
    /// Writes the appearances and works out what each page paints. Null when no field was flattened, so a document
    /// that does not use flattening is saved exactly as before.
    /// </summary>
    public static FormFlattening? Build(SaveContext ctx, IReadOnlyList<PdfPage> pages, PdfForm form, PageImporter? importer, FlattenedTags? tags)
    {
        if (!form.HasFlattened) return null;
        var flat = new FormFlattening(ctx, importer, tags) { _pages = pages };

        // A page may already use a name like ours, when a file flattened here before is flattened again.
        foreach (PdfPage page in pages)
            if (page.Source is { } r && r.Resolve(page.SourcePage!.Resources) is PdfDict resources && r.Resolve(resources.Get("XObject")) is PdfDict used)
                foreach (var e in used.Entries) flat._takenNames.Add(e.Key);

        var widgets = new Dictionary<(PdfReader, int), PdfFormField>();
        foreach (PdfFormField f in form.FlattenedImports)
        {
            flat._removedFields.Add((f.Reader!, f.ObjectNumber));
            foreach (int w in f.Widgets) widgets.TryAdd((f.Reader!, w), f);
        }

        for (int i = 0; i < pages.Count; i++)
        {
            PdfPage page = pages[i];
            if (page.Source is { } reader && widgets.Count > 0 && reader.Resolve(page.SourcePage!.Dict.Get("Annots")) is PdfArray annots)
            {
                var seen = new HashSet<int>();
                foreach (PdfValue item in annots.Items)
                    if (item is PdfRef a && widgets.TryGetValue((reader, a.Number), out PdfFormField? field) && seen.Add(a.Number))
                        flat.DrawImported(i, reader, field, a.Number);
            }
            foreach (PageAnnotation a in page.Annotations)
            {
                if (!a.IsFlattened) continue;
                int id = a.WriteFlattened(ctx);
                var (x1, y1, x2, y2) = a.PdfRect;
                if (id > 0) flat.Paint(i, new Drawn(id, [0, 0, x2 - x1, y2 - y1], Identity), x1, y1, x2 - x1, y2 - y1);
            }
        }

        if (importer is not null)
        {
            importer.DroppedAnnotations = [.. widgets.Keys];
            if (tags is not null) tags.Dropped = importer.DroppedAnnotations;
            foreach (PdfReader r in form.FlattenedImports.Select(f => f.Reader!).Distinct())
            {
                if (r.Resolve(r.AcroForm?.Get("Fields")) is not PdfArray top) continue;
                var visited = new HashSet<int>();
                foreach (PdfValue item in top.Items)
                    if (item is PdfRef tr && flat.Prune(r, tr, visited, 0)) flat._goneFromTop.Add((r, tr.Number));
            }
        }
        return flat;
    }

    private PdfDict? Current(PdfReader r, int number) =>
        (_importer!.Overrides.TryGetValue((r, number), out PdfValue? o) ? o : r.GetObject(number)) as PdfDict;

    private void DrawImported(int pageIndex, PdfReader r, PdfFormField field, int widgetNumber)
    {
        if (Current(r, widgetNumber) is not { } widget) return;
        // Hidden (bit 2) and NoView (bit 6): the reader did not see the field on the page, so the paper does not show it.
        int flags = (r.Resolve(widget.Get("F")) as PdfNumber)?.IntValue ?? 0;
        if ((flags & (2 | 32)) != 0) return;
        if (r.ReadRect(widget.Get("Rect")) is not { } rect) return;
        double x = Math.Min(rect[0], rect[2]), y = Math.Min(rect[1], rect[3]);
        double width = Math.Abs(rect[2] - rect[0]), height = Math.Abs(rect[3] - rect[1]);
        if (!(width > 0 && height > 0)) return;

        if (!_appearances.TryGetValue((r, widgetNumber), out Drawn? drawn))
            _appearances[(r, widgetNumber)] = drawn = Appearance(r, field, widget, width, height);
        if (drawn is not null) Paint(pageIndex, drawn, x, y, width, height, (r, widgetNumber, field));
    }

    /// <summary>The appearance a widget shows now: the one it has, or for a field without one, a new one.</summary>
    private Drawn? Appearance(PdfReader r, PdfFormField field, PdfDict widget, double width, double height)
    {
        Drawn Own(int id) => new(id, [0, 0, width, height], Identity);

        PdfValue? normal = (r.Resolve(widget.Get("AP")) as PdfDict)?.Get("N");
        // A field filled in this document already has its new appearance.
        if (normal is PdfOutputRef filled) return Own(filled.Id);

        PdfValue? target = normal;
        if (r.Resolve(normal) is PdfDict states and not PdfStream)
        {
            // One appearance per state, as buttons have: the widget's /AS names the one that shows.
            target = r.Resolve(widget.Get("AS")) is PdfName state ? states.Get(state.Encoded) : null;
        }
        PdfStream? stream = r.Resolve(target) as PdfStream;

        if (field.Kind is PdfFieldKind.Text or PdfFieldKind.Choice)
        {
            // /NeedAppearances tells viewers to draw the values themselves: the stored appearances may be stale.
            bool stale = r.Resolve(r.AcroForm?.Get("NeedAppearances")) is PdfBool { Value: true };
            if (stream is null || stale) return Own(PdfForm.WriteAppearance(_ctx, r, field, widget, width, height));
        }
        if (stream is null || target is not PdfRef source)
        {
            // A check box with no appearances at all still shows its tick. A radio button without them cannot say
            // which button of its group it is, so it shows nothing.
            if (field.Kind != PdfFieldKind.CheckBox || normal is not null) return null;
            FieldFrame? frame = PdfForm.Frame(r, widget);
            return field.IsChecked || frame is not null ? Own(FieldAppearance.Check(_ctx, width, height, field.IsChecked, frame)) : null;
        }

        // Painted with Do, the stream has to say it is a form; some producers leave that to the annotation.
        if (stream.Get("Subtype") is not PdfName { Encoded: "Form" })
        {
            var entries = stream.Entries.Where(e => e.Key != "Subtype").ToList();
            entries.Add(new("Subtype", new PdfName("Form")));
            _importer!.Overrides[(r, source.Number)] = new PdfStream(entries, stream.Data);
        }
        double[] box = r.ReadRect(stream.Get("BBox")) ?? [0, 0, width, height];
        double[] matrix = r.Resolve(stream.Get("Matrix")) is PdfArray { Items.Count: 6 } m && m.Items.All(v => r.Resolve(v) is PdfNumber)
            ? [.. m.Items.Select(v => ((PdfNumber)r.Resolve(v)!).Value)]
            : Identity;
        return new Drawn(_importer!.ImportObject(r, source.Number), box, matrix);
    }

    /// <summary>
    /// Paints an appearance into a rectangle of the page the way a viewer does (ISO 32000-1, 12.5.5): the form's box,
    /// moved by its matrix, is scaled and shifted to cover the rectangle.
    /// </summary>
    private void Paint(int pageIndex, Drawn drawn, double x, double y, double width, double height, (PdfReader Reader, int Widget, PdfFormField Field)? source = null)
    {
        double[] b = drawn.Box, m = drawn.Matrix;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (cx, cy) in new[] { (b[0], b[1]), (b[0], b[3]), (b[2], b[1]), (b[2], b[3]) })
        {
            double tx = m[0] * cx + m[2] * cy + m[4], ty = m[1] * cx + m[3] * cy + m[5];
            minX = Math.Min(minX, tx); maxX = Math.Max(maxX, tx);
            minY = Math.Min(minY, ty); maxY = Math.Max(maxY, ty);
        }
        double boxWidth = maxX - minX, boxHeight = maxY - minY;
        // An appearance without an area (or with numbers that are not numbers) paints nothing.
        if (!(boxWidth > 0 && boxHeight > 0) || double.IsInfinity(boxWidth) || double.IsInfinity(boxHeight)) return;
        double sx = width / boxWidth, sy = height / boxHeight;

        if (!_content.TryGetValue(pageIndex, out ByteBuf? c)) _content[pageIndex] = c = new ByteBuf(128);
        // A scale keeps six decimals: a small appearance stretched over a large box would drift with fewer.
        static string Scale(double v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        // On a page with tags the field's element holds what the field became; without one, it is decoration like before.
        bool tagged = _tags is not null && _pages[pageIndex].Source?.Structure is not null;
        if (tagged)
        {
            if (source is { } s && _importer!.StructureKeys!.ContainsKey((s.Reader, s.Widget)))
                c.Ascii("/Form << /MCID ").Int(_tags!.Add(s.Reader, s.Widget, pageIndex, _pages[pageIndex], s.Field)).Ascii(" >> BDC\n");
            else c.Ascii("/Artifact BMC\n");
        }
        c.Ascii("q ").Ascii(Scale(sx)).Ascii(" 0 0 ").Ascii(Scale(sy)).Sp().Num(x - minX * sx).Sp().Num(y - minY * sy)
            .Ascii(" cm /").Ascii(Name(drawn.Id)).Ascii(tagged ? " Do Q\nEMC\n" : " Do Q\n");
    }

    /// <summary>The resource name of an appearance; one written once is named once, wherever it is painted.</summary>
    private string Name(int id)
    {
        if (_names.TryGetValue(id, out string? name)) return name;
        do name = "AkW" + (++_nextName).ToString(System.Globalization.CultureInfo.InvariantCulture);
        while (_takenNames.Contains(name));
        _names[id] = name;
        _xobjects.Append(System.Globalization.CultureInfo.InvariantCulture, $" /{name} {id} 0 R");
        return name;
    }

    /// <summary>
    /// Takes the flattened fields out of the tree under a node. True when the node itself goes: it is a flattened
    /// field, or every field under it went. A node that keeps some of its fields gets a shorter /Kids.
    /// </summary>
    private bool Prune(PdfReader r, PdfRef node, HashSet<int> visited, int depth)
    {
        if (_removedFields.Contains((r, node.Number))) return true;
        // The same limits as the reader's walk of the tree: what it did not list is left as it is.
        if (depth > 32 || !visited.Add(node.Number) || Current(r, node.Number) is not { } dict) return false;
        if (r.Resolve(dict.Get("Kids")) is not PdfArray kids) return false;

        var kept = new List<PdfValue>(kids.Items.Count);
        bool removed = false, fieldsLeft = false;
        foreach (PdfValue kid in kids.Items)
        {
            bool isField = r.Resolve(kid) is PdfDict k && k.Get("T") is not null;
            if (isField && kid is PdfRef kr && Prune(r, kr, visited, depth + 1)) { removed = true; continue; }
            fieldsLeft |= isField;
            kept.Add(kid);
        }
        if (!removed) return false;
        if (!fieldsLeft) return true;
        _importer!.Overrides[(r, node.Number)] = PdfForm.With(dict, ("Kids", new PdfArray(kept)));
        return false;
    }
}
