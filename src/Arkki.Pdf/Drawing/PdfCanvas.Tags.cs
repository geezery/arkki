namespace Arkki.Pdf;

// Tags: which element of the document's structure each thing drawn belongs to.
public sealed partial class PdfCanvas
{
    // What the open marked-content sequence belongs to when it belongs to no element.
    private static readonly object ArtifactMark = new();

    /// <summary>A tag or an artifact scope that is open, and the element that was open around it.</summary>
    private readonly record struct Scope(bool IsArtifact, StructureElement? Around, string? Kind = null);

    /// <summary>What kinds of decoration the library itself draws, as the entries that say so in the file.</summary>
    internal const string HeaderArtifact = "/Type /Pagination /Subtype /Header", FooterArtifact = "/Type /Pagination /Subtype /Footer",
        RepeatArtifact = "/Type /Pagination", BackgroundArtifact = "/Type /Background";

    private readonly List<Scope> _scopes = [];
    private int _floor;                     // scopes opened outside the callback that is drawing, which it cannot end
    private int _artifacts;                 // artifact scopes that are open
    private StructureElement? _element;     // the innermost open element
    private object? _marked;                // what the sequence being written belongs to; null when none is open
    private bool _silent;                   // drawing a glyph that a reader is told to read as something else

    /// <summary>The element of each marked-content sequence drawn here. On a page of an opened file they are numbered after the page's own.</summary>
    internal List<StructureElement> Marks { get; } = [];

    private int NextMark => _page.OwnMarks + Marks.Count;

    /// <summary>True when what is drawn now can be given a tag: the document is tagged and no artifact scope is open.</summary>
    internal bool TakesTags => _document.Tagged && _artifacts == 0;

    /// <summary>True when the document is tagged, also inside an artifact scope.</summary>
    internal bool IsTagged => _document.Tagged;

    /// <summary>Where the headings of the content being drawn become bookmarks; null when they do not.</summary>
    internal Layout.HeadingBookmarks? Headings { get; set; }

    /// <summary>How many tags and artifact scopes are open.</summary>
    internal int OpenScopes => _scopes.Count;

    /// <summary>The innermost open element, or null.</summary>
    internal StructureElement? OpenElement => _element;

    /// <summary>
    /// Says that what is drawn until <see cref="EndTag"/> is a <paramref name="tag"/>: a paragraph, a heading, a cell. A
    /// tag begun inside another becomes a part of it. In a tagged document (<see cref="PdfDocument.Tagged"/>) what is
    /// drawn with no tag open is decoration, which a screen reader passes over, so text drawn on the canvas needs one.
    /// In any other document, and between <see cref="BeginArtifact"/> and <see cref="EndArtifact"/>, tags do nothing.
    /// </summary>
    /// <param name="tag">What it is.</param>
    /// <param name="alt">
    /// What a screen reader says instead of the content: the description of a <see cref="PdfTag.Figure"/>, which needs
    /// one, or of a <see cref="PdfTag.Link"/>.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// The tag does not belong where it is begun: a table holds rows and rows hold cells, a list holds items and an item
    /// holds its label and body.
    /// </exception>
    /// <remarks>
    /// <see cref="PdfTag.Sect"/>, <see cref="PdfTag.Div"/>, <see cref="PdfTag.L"/>, <see cref="PdfTag.LI"/>,
    /// <see cref="PdfTag.Table"/> and <see cref="PdfTag.TR"/> only group other tags. Lines and fills drawn straight into
    /// one are decoration, and text is refused with <see cref="InvalidOperationException"/>.
    /// </remarks>
    public void BeginTag(PdfTag tag, string? alt = null)
    {
        if (!Enum.IsDefined(tag)) throw new ArgumentOutOfRangeException(nameof(tag), tag, "Not a tag.");
        string type = tag.ToString();
        if (TakesTags) RequirePlace(type);
        if (Enter(type, groups: tag is PdfTag.Sect or PdfTag.Div or PdfTag.L or PdfTag.LI or PdfTag.Table or PdfTag.TR or PdfTag.TOC or PdfTag.Part or PdfTag.Art) is not { } element)
        {
            _scopes.Add(new(false, _element));
            return;
        }
        element.Alt = element.Description = string.IsNullOrWhiteSpace(alt) ? null : alt;
        if (tag == PdfTag.TH) element.Attributes = "/O /Table /Scope /Column";
    }

    /// <summary>
    /// As <see cref="BeginTag(PdfTag, string?)"/>, with all a tag can say of its content: see <see cref="PdfTagOptions"/>.
    /// What does not go with the kind of tag, such as a scope on a paragraph, is left out.
    /// </summary>
    /// <param name="tag">What it is.</param>
    /// <param name="options">What it says of its content.</param>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun.</exception>
    public void BeginTag(PdfTag tag, PdfTagOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        bool takes = TakesTags;
        BeginTag(tag, options.Alt);
        if (!takes || _element is not { } element) return;
        (element.Language, element.ActualText, element.Expansion) = (options.Language, string.IsNullOrEmpty(options.ActualText) ? null : options.ActualText, string.IsNullOrEmpty(options.Expansion) ? null : options.Expansion);
        if (tag is PdfTag.TH or PdfTag.TD)
        {
            string attributes = (tag == PdfTag.TH ? $" /Scope /{options.Scope}" : "") + (options.ColSpan > 1 ? $" /ColSpan {options.ColSpan}" : "") + (options.RowSpan > 1 ? $" /RowSpan {options.RowSpan}" : "");
            element.Attributes = attributes.Length > 0 ? "/O /Table" + attributes : null;
        }
        else if (tag == PdfTag.Table && !string.IsNullOrWhiteSpace(options.Summary))
        {
            var summary = new Internal.ByteBuf(64);
            Internal.PdfSerializer.WriteString(summary.Ascii("/O /Table /Summary "), Internal.PdfSerializer.TextBytes(options.Summary), hex: true);
            element.Attributes = System.Text.Encoding.Latin1.GetString(summary.Span);
        }
    }

    private void RequirePlace(string type)
    {
        string? around = _element?.Type;
        string? needed = type switch
        {
            "LI" => "L",
            "Lbl" or "LBody" => "LI",
            "TR" => "Table",
            "TH" or "TD" => "TR",
            "TOCI" => "TOC",
            _ => null,
        };
        if (needed is not null && around != needed)
            throw new InvalidOperationException($"A {type} tag belongs directly inside a {needed} tag; {(around is null ? "no tag" : $"a {around} tag")} is open.");
        string? holds = around switch { "L" => "LI", "LI" => "Lbl and LBody", "Table" => "TR", "TR" => "TH and TD", "TOC" => "TOCI and TOC", _ => null };
        if (needed is null && holds is not null && !(type == "Caption" && around is "L" or "Table" or "TOC") && !(type == "TOC" && around == "TOC"))
            throw new InvalidOperationException($"A {around} tag holds only {holds} tags, not a {type} tag.");
    }

    /// <summary>Ends the tag begun last.</summary>
    /// <exception cref="InvalidOperationException">No tag is open, or an artifact scope begun after it still is.</exception>
    public void EndTag()
    {
        if (_scopes.Count <= _floor) throw new InvalidOperationException("No tag is open: call BeginTag first.");
        if (_scopes[^1].IsArtifact) throw new InvalidOperationException("An artifact scope is open: call EndArtifact before EndTag.");
        _element = _scopes[^1].Around;
        _scopes.RemoveAt(_scopes.Count - 1);
    }

    /// <summary>
    /// Says that what is drawn until <see cref="EndArtifact"/> is decoration, not content, also inside a tag: a page
    /// number, a watermark, a row of dots. Tags begun meanwhile are ignored.
    /// </summary>
    public void BeginArtifact()
    {
        _scopes.Add(new(true, _element));
        _artifacts++;
    }

    /// <summary>
    /// As <see cref="BeginArtifact()"/>, for decoration whose kind is known: a running head, a foot, a row that repeats.
    /// A screen reader passes over every kind alike; a program that turns the pages into flowing text drops these by
    /// their kind.
    /// </summary>
    internal void BeginArtifactOf(string kind)
    {
        _scopes.Add(new(true, _element, kind));
        _artifacts++;
    }

    /// <summary>The kind of the innermost artifact scope that has one.</summary>
    private string? ArtifactKind()
    {
        for (int i = _scopes.Count - 1; i >= 0; i--)
            if (_scopes[i] is { IsArtifact: true, Kind: { } kind }) return kind;
        return null;
    }

    /// <summary>Ends the artifact scope begun last.</summary>
    /// <exception cref="InvalidOperationException">No artifact scope is open, or a tag begun after it still is.</exception>
    public void EndArtifact()
    {
        if (_scopes.Count <= _floor) throw new InvalidOperationException("No artifact scope is open: call BeginArtifact first.");
        if (!_scopes[^1].IsArtifact) throw new InvalidOperationException("A tag is open: call EndTag before EndArtifact.");
        _artifacts--;
        _scopes.RemoveAt(_scopes.Count - 1);
    }

    /// <summary>
    /// Opens the element of <paramref name="type"/> known by <paramref name="identity"/>, or a new one inside the open
    /// one, until <see cref="Leave"/>. Null, with nothing opened, when what is drawn takes no tags.
    /// </summary>
    internal StructureElement? Enter(string type, object? identity = null, bool groups = false)
    {
        if (!TakesTags) return null;
        StructureTree tree = _document.Structure;
        return Enter(tree.Element(type, _element ?? tree.Root, _page, identity, groups));
    }

    /// <summary>Opens an element that exists.</summary>
    internal StructureElement Enter(StructureElement element)
    {
        _scopes.Add(new(false, _element));
        return _element = element;
    }

    /// <summary>Closes what <see cref="Enter(string, object?, bool)"/> opened; nothing when it opened nothing.</summary>
    internal void Leave(StructureElement? entered)
    {
        if (entered is not null) EndTag();
    }

    /// <summary>
    /// Opens a picture of the layout, whose class is <paramref name="name"/>, until <see cref="CloseFigure"/>: a figure
    /// with a description and the box it is seen in, or decoration.
    /// </summary>
    internal void OpenFigure(string name, string? alt, bool decorative, double x, double y, double width, double height)
    {
        if (decorative || Enter("Figure") is not { } figure)
        {
            BeginArtifact();
            return;
        }
        (figure.Name, figure.Alt) = (name, alt);
        figure.Frame(x, y, width, height);
    }

    internal void CloseFigure()
    {
        if (_scopes[^1].IsArtifact) EndArtifact();
        else EndTag();
    }

    /// <summary>
    /// Called before an application's drawing code runs on the canvas, and <see cref="EndCallback"/> after it with what
    /// this returned: the code ends every tag and artifact scope it begins, and no others.
    /// </summary>
    internal int BeginCallback()
    {
        int outer = _floor;
        _floor = _scopes.Count;
        return outer;
    }

    internal void EndCallback(int outer)
    {
        if (_scopes.Count != _floor)
            throw new InvalidOperationException("A drawing callback must end every tag and artifact scope it begins: call EndTag for each BeginTag and EndArtifact for each BeginArtifact.");
        _floor = outer;
    }

    /// <summary>
    /// Until <see cref="EndActualText"/>, what is drawn stands for <paramref name="character"/> to a reader: a hyphen
    /// added at a line break is a soft hyphen, so the word is read as one.
    /// </summary>
    internal void BeginActualText(char character)
    {
        Mark();
        _b.Ascii("/Span << /ActualText <FEFF").Hex16(character).Ascii("> >> BDC\n");
        _silent = true;
    }

    internal void EndActualText()
    {
        _silent = false;
        _b.Ascii("EMC\n");
    }

    /// <summary>Called before anything is drawn: opens a marked-content sequence for the open tag, unless one is open already.</summary>
    private void Mark()
    {
        if (!_document.Tagged) return;
        object owner = _artifacts > 0 ? (object?)ArtifactKind() ?? ArtifactMark : _element is null || _element.Groups ? ArtifactMark : _element;
        if (ReferenceEquals(owner, _marked)) return;
        EndMark();
        _marked = owner;
        if (owner is not StructureElement element)
        {
            if (owner is string kind) _b.Ascii("/Artifact << ").Ascii(kind).Ascii(" >> BDC\n");
            else _b.Ascii("/Artifact BMC\n");
            return;
        }
        element.Kids.Add(new(null, _page, NextMark, null));
        _b.Byte((byte)'/').Ascii(element.Type).Ascii(" << /MCID ").Int(NextMark).Ascii(" >> BDC\n");
        Marks.Add(element);
    }

    /// <summary>
    /// The first words or picture drawn with no tag open and outside every artifact scope, or null. They are written as
    /// decoration, which is right for a line or a fill and wrong for what someone is meant to read: no reader says them,
    /// and no validator can tell. PDF/UA-1 refuses them when the document is saved.
    /// </summary>
    internal string? Untagged { get; private set; }

    /// <summary>Notes a picture drawn where nothing says what it is.</summary>
    private void Picture(string what)
    {
        if (_document.Tagged && _artifacts == 0 && _element is null) Untagged ??= what;
    }

    /// <summary>As <see cref="Mark()"/>, for a shape whose rectangle is known: the box of a figure it is in grows to hold it.</summary>
    private void Mark(double x, double y, double width, double height)
    {
        Mark();
        for (var e = _marked as StructureElement; e is not null; e = e.Parent)
            if (e.Type == "Figure") e.Cover(x, y, width, height);
    }

    /// <summary>As <see cref="Mark()"/>, for text along a baseline that rises by the angle of this cosine and sine.</summary>
    private void Mark(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, double cos = 1, double sin = 0)
    {
        if (!_document.Tagged) return;
        // Lines and fills in a group are its decoration, but words there would be lost to a reader without a sign.
        if (_artifacts == 0 && _element is { Groups: true } group && !text.IsWhiteSpace())
            throw new InvalidOperationException($"Text is drawn straight into a {group.Type} tag, which only groups other tags, so no reader would say it. Begin the tag that holds it (such as P, Lbl, LBody or TD) first, or BeginArtifact when it is decoration.");
        if (_artifacts == 0 && _element is null && !text.IsWhiteSpace()) Untagged ??= $"the text \"{(text.Length <= 40 ? text : text[..40].ToString() + "…")}\"";
        Mark();
        if (_marked is not StructureElement element) return;
        if (!_silent && element.Text is { } heard) heard.Append(text);
        double width = font.Width(text, size), up = font.Ascent * size, down = font.Descent * size;
        // The four corners of the line: along the baseline, and up and down from it.
        foreach (double along in (ReadOnlySpan<double>)[0, width])
            foreach (double off in (ReadOnlySpan<double>)[up, down])
                Mark(x + along * cos - off * sin, y - along * sin - off * cos, 0, 0);
    }

    /// <summary>Ends the open marked-content sequence, if there is one; the next thing drawn opens its own.</summary>
    private void EndMark()
    {
        if (_marked is null) return;
        _b.Ascii("EMC\n");
        _marked = null;
    }

    // A list or a table and its rows and items hold only their own parts, so an annotation cannot hang from one.
    private StructureElement? Holder => _element is { Type: "L" or "LI" or "Table" or "TR" } ? null : _element;

    /// <summary>
    /// Gives a link's area its place in the structure: in <paramref name="element"/>, else in the open link, else in a
    /// link of its own. In an artifact scope, such as a footer, the areas that lead to one address share one link, so a
    /// reader meets the address once and not on every page.
    /// </summary>
    internal void Tag(LinkAnnotation area, StructureElement? element, string? description)
    {
        if (!_document.Tagged) return;
        StructureTree tree = _document.Structure;
        if (element is null)
        {
            element = _artifacts > 0 ? tree.Element("Link", tree.Root, _page, area.Uri is null ? null : ("link", area.Uri), groups: false)
                : _element is { Type: "Link" } ? _element
                : tree.Element("Link", Holder ?? tree.Root, _page, null, groups: false);
            element.Description ??= description;
        }
        element.Kids.Add(new(null, null, 0, area));
        area.Element = element;
    }

    /// <summary>Gives a form field's box its place: in the open tag, else after the content of the page.</summary>
    internal void Tag(PageAnnotation field)
    {
        if (!_document.Tagged) return;
        StructureTree tree = _document.Structure;
        StructureElement element;
        if (TakesTags && Holder is { } holder) element = tree.Element("Form", holder, _page, null, groups: true);
        else tree.LooseFields.Add(element = new StructureElement("Form", tree.Root, _page) { Groups = true });
        element.Kids.Add(new(null, null, 0, field));
        field.Element = element;
    }
}
