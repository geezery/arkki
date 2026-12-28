using System.Text;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>What annotations need while a document is saved: the writer, page numbers, and the form's shared fonts.</summary>
internal sealed class SaveContext(PdfWriter writer, Func<PdfPage, int?> pageId) : IAppearanceTarget
{
    private int _helvetica, _zapf;
    private AppearanceFont? _fieldFont;

    public PdfWriter Writer { get; } = writer;

    /// <summary>The font field text is drawn in (<see cref="PdfForm.FieldFont"/>), or null for Helvetica.</summary>
    public Fonts.TrueTypeFont? FieldFace { get; init; }

    /// <summary>True in PDF/A, which wants every annotation to say that it prints.</summary>
    public bool Archival { get; init; }

    /// <summary>Gives annotations their place in the structure of a tagged document; null in any other.</summary>
    public StructureWriter? Structure { get; set; }

    /// <summary>True in a tagged document.</summary>
    public bool Tagged => Structure is not null;

    /// <inheritdoc/>
    public bool EmbedsAll => Tagged || Archival;

    /// <summary>True when CFF fonts are subset.</summary>
    public bool SubsetCff { get; init; }

    /// <inheritdoc/>
    public AppearanceFont? FieldFont => FieldFace is null ? null : _fieldFont ??= new AppearanceFont(FieldFace, Writer.Reserve());

    /// <summary>True once an appearance has used <see cref="FieldFont"/>, which must then be written.</summary>
    public bool UsedFieldFont => _fieldFont is not null;

    /// <summary>Writes the field font's subset, after the last appearance that adds glyphs to it.</summary>
    public void WriteFieldFont()
    {
        if (_fieldFont is { } f) f.Font.Write(Writer, f.Id, SubsetCff);
    }

    public Func<PdfPage, int?> PageId { get; } = pageId;

    /// <summary>The top of the tree of fields created in this document, in creation order, for the form's /Fields.</summary>
    public List<int> NewFields { get; } = [];

    // A dotted name is a path: "customer.name" is the field "name" under the node "customer".
    private readonly List<(string Path, int Id, int Parent, List<int> Kids)> _fieldNodes = [];
    private readonly Dictionary<string, int> _nodeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<int, List<int>> _nodeKids = [];

    /// <summary>
    /// Where a field with this full name goes: the object number of its parent node (0 at the top) and its own
    /// partial name, the part after the last dot. Nodes are reserved here and written by <see cref="WriteFieldTree"/>.
    /// </summary>
    public (int Parent, string Partial) FieldPlace(string fullName)
    {
        int dot = fullName.LastIndexOf('.');
        return dot < 0 ? (0, fullName) : (Node(fullName[..dot]), fullName[(dot + 1)..]);
    }

    /// <summary>Puts a written field under its parent node, or at the top of the form.</summary>
    public void AddField(int id, int parent)
    {
        if (parent == 0) NewFields.Add(id);
        else _nodeKids[parent].Add(id);
    }

    private int Node(string path)
    {
        if (_nodeIds.TryGetValue(path, out int known)) return known;
        var (parent, _) = FieldPlace(path);
        int id = Writer.Reserve();
        var kids = new List<int>();
        _fieldNodes.Add((path, id, parent, kids));
        _nodeIds.Add(path, id);
        _nodeKids.Add(id, kids);
        AddField(id, parent);
        return id;
    }

    /// <summary>Helvetica in WinAnsiEncoding, the font of generated field appearances.</summary>
    public int Helvetica => _helvetica != 0 ? _helvetica : _helvetica = WriteFont("Helvetica", " /Encoding /WinAnsiEncoding");

    /// <summary>ZapfDingbats, for the tick of a check box.</summary>
    public int ZapfDingbats => _zapf != 0 ? _zapf : _zapf = WriteFont("ZapfDingbats", "");

    /// <summary>True once a signature field is written: the form then says so in its /SigFlags.</summary>
    public bool HasSignatureFields { get; set; }

    /// <summary>True once something has used Helvetica.</summary>
    public bool UsedHelvetica => _helvetica != 0;

    private readonly List<(RadioGroup Group, int Id, List<(int Id, string Value)> Kids)> _radioGroups = [];
    private readonly Dictionary<RadioGroup, int> _radioIndex = [];

    /// <summary>The object number of a radio group's field, reserved when its first button is written.</summary>
    public int RadioParent(RadioGroup group)
    {
        if (_radioIndex.TryGetValue(group, out int known)) return _radioGroups[known].Id;
        int id = Writer.Reserve();
        _radioIndex.Add(group, _radioGroups.Count);
        _radioGroups.Add((group, id, []));
        AddField(id, FieldPlace(group.Name).Parent);
        return id;
    }

    /// <summary>The buttons of a radio group written so far.</summary>
    public List<(int Id, string Value)> RadioKids(RadioGroup group) => _radioGroups[_radioIndex[group]].Kids;

    /// <summary>
    /// Writes what the fields hang from, once the pages have written the fields themselves: the radio groups whose
    /// buttons were written, and the nodes of dotted names.
    /// </summary>
    public void WriteFieldTree()
    {
        foreach (var (group, id, kids) in _radioGroups) RadioButtonAnnotation.WriteGroup(this, group, id, kids);
        _radioGroups.Clear();
        _radioIndex.Clear();
        foreach (var (path, id, parent, kids) in _fieldNodes)
        {
            var b = new ByteBuf(96);
            b.Ascii("<< /T ");
            PdfSerializer.WriteString(b, PdfSerializer.TextBytes(path[(path.LastIndexOf('.') + 1)..]), hex: true);
            if (parent != 0) b.Ascii(" /Parent ").Int(parent).Ascii(" 0 R");
            b.Ascii(" /Kids [");
            foreach (int kid in kids) b.Int(kid).Ascii(" 0 R ");
            b.Ascii("] >>");
            Writer.WriteObject(id, b);
        }
        _fieldNodes.Clear();
        _nodeIds.Clear();
        _nodeKids.Clear();
    }

    public int AddStream(string dictEntries, ReadOnlySpan<byte> data)
    {
        int id;
        if (!Writer.PackObjects)
        {
            // As files were always written: one stream for each appearance.
            Writer.WriteStream(id = Writer.Reserve(), dictEntries, data, compress: false);
            return id;
        }
        // In a file that was asked to be small, the boxes of a form that look alike share their picture: a hundred
        // radio buttons have two between them, not two hundred.
        string same = dictEntries + "\n" + System.Text.Encoding.Latin1.GetString(data);
        if (_appearances.TryGetValue(same, out id)) return id;
        _appearances.Add(same, id = Writer.Reserve());
        Writer.WriteStream(id, dictEntries, data, compress: false);
        return id;
    }

    private readonly Dictionary<string, int> _appearances = new(StringComparer.Ordinal);

    private int WriteFont(string baseFont, string extra)
    {
        int id = Writer.Reserve();
        Writer.WriteObject(id, Encoding.ASCII.GetBytes($"<< /Type /Font /Subtype /Type1 /BaseFont /{baseFont}{extra} >>"));
        return id;
    }
}

/// <summary>An annotation added to a page in this document: a link or a form field.</summary>
internal abstract class PageAnnotation(PdfPage page, double x, double y, double width, double height)
{
    public PdfPage Page { get; } = page;

    /// <summary>The element of the document's structure that holds the annotation; null in a document that is not tagged.</summary>
    public StructureElement? Element { get; set; }

    private readonly double x = Finite(x, nameof(x)), y = Finite(y, nameof(y)), width = Finite(width, nameof(width)), height = Finite(height, nameof(height));

    private static double Finite(double value, string name) =>
        double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(name, value, "Coordinates and sizes must be finite numbers.");

    /// <summary>Writes the annotation and returns its object number, or 0 when it has nothing to write.</summary>
    public abstract int Write(SaveContext ctx, int pageId);

    /// <summary>True for a field that was flattened: it is drawn into the page and not written as an annotation.</summary>
    public virtual bool IsFlattened => Flattened;

    /// <summary>Set when the form flattens the field this annotation belongs to.</summary>
    public bool Flattened { get; set; }

    /// <summary>Writes what a flattened field shows, as a form the size of its box; 0 when it shows nothing.</summary>
    public virtual int WriteFlattened(SaveContext ctx) => 0;

    /// <summary>The annotation's box in PDF space.</summary>
    public (double X1, double Y1, double X2, double Y2) PdfRect => Page.ToPdfRect(x, y, width, height);

    /// <summary>Writes the box, and in a tagged document the key that leads to the annotation's element.</summary>
    protected ByteBuf Rect(ByteBuf b, SaveContext ctx)
    {
        if (ctx.Structure is { } structure) b.Ascii("/StructParent ").Int(structure.KeyOf(this)).Sp();
        var (x1, y1, x2, y2) = Page.ToPdfRect(x, y, width, height);
        return b.Ascii("/Rect [").Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Ascii("]");
    }

    protected double Width => width;
    protected double Height => height;
}

internal sealed class LinkAnnotation(PdfPage page, double x, double y, double width, double height, string? uri, PdfPage? target, double top)
    : PageAnnotation(page, x, y, width, height)
{
    /// <summary>The address the link opens; null for a link inside the document.</summary>
    public string? Uri => uri;
    /// <summary>The page the link leads to; null for a link to an address.</summary>
    public PdfPage? Target => target;

    public override int Write(SaveContext ctx, int pageId)
    {
        var b = new ByteBuf(160);
        b.Ascii("<< /Type /Annot /Subtype /Link ");
        Rect(b, ctx).Ascii(" /Border [0 0 0] /P ").Int(pageId).Ascii(ctx.Archival ? " 0 R /F 4" : " 0 R");
        if (uri is not null)
        {
            b.Ascii(" /A << /S /URI /URI ");
            PdfSerializer.WriteString(b, Encoding.ASCII.GetBytes(uri), hex: false);
            b.Ascii(" >>");
        }
        else
        {
            if (ctx.PageId(target!) is not int targetId) return 0; // the target page was removed
            b.Ascii(" /Dest [").Int(targetId).Ascii(" 0 R /XYZ null ").Num(target!.OriginY + target.Height - top).Ascii(" null]");
        }
        if (ctx.Structure is { } structure)
        {
            b.Ascii(" /Contents ");
            PdfSerializer.WriteString(b, PdfSerializer.TextBytes(structure.DescriptionOf(this)), hex: true);
        }
        b.Ascii(" >>");
        int id = ctx.Writer.Reserve();
        ctx.Writer.WriteObject(id, b);
        return id;
    }
}
