namespace Arkki.Pdf.Layout;

/// <summary>
/// The objects a template names: font families, text styles, images, page graphics and hyphenators. A template
/// holds names only, never a file path; the application loads the objects and hands them over here. Fonts
/// belong to one <see cref="PdfDocument"/>, so a set of resources is made for each document. What only code can
/// draw, the page background and the overlays, is given here too.
/// <code>var resources = new TemplateResources().AddFont("sans", fonts).AddImage("logo", logo);</code>
/// </summary>
public sealed class TemplateResources
{
    private readonly Named<FontFamily> _fonts = new("font");
    private readonly Named<TextStyle> _styles = new("style");
    private readonly Named<PdfImage> _images = new("image");
    private readonly Named<PdfGraphic> _graphics = new("graphic");
    private readonly Named<IHyphenator> _hyphenators = new("hyphenator");

    /// <summary>Supplies the font family a template calls <paramref name="name"/>.</summary>
    public TemplateResources AddFont(string name, FontFamily family) { _fonts.Add(name, family); return this; }

    /// <summary>
    /// Supplies a ready text style a template may use by <paramref name="name"/>. A template can also define
    /// styles of its own from the fonts; one of those with the same name takes the place of this one.
    /// </summary>
    public TemplateResources AddStyle(string name, TextStyle style) { _styles.Add(name, style); return this; }

    /// <summary>Supplies the image a template calls <paramref name="name"/>.</summary>
    public TemplateResources AddImage(string name, PdfImage image) { _images.Add(name, image); return this; }

    /// <summary>Supplies the page graphic, such as a vector logo, that a template calls <paramref name="name"/>.</summary>
    public TemplateResources AddGraphic(string name, PdfGraphic graphic) { _graphics.Add(name, graphic); return this; }

    /// <summary>Supplies the hyphenation rules a template calls <paramref name="name"/>.</summary>
    public TemplateResources AddHyphenator(string name, IHyphenator hyphenator) { _hyphenators.Add(name, hyphenator); return this; }

    /// <summary>
    /// The colours, sizes and font roles that <c>"@name"</c> stands for in a template; they take the place of the template's own
    /// <c>"theme"</c> values of the same name. Null (the default) leaves the template's own.
    /// </summary>
    public TemplateTheme? Theme { get; set; }

    /// <summary>
    /// How numbers are written where a placeholder has a format, such as <c>{{total:money}}</c>: <see cref="NumberStyle.Finnish"/>
    /// or a style of your own. A template that says <c>"numbers"</c> itself is written that way. Null (the default) leaves it to
    /// the template, and one that has a format but no <c>"numbers"</c> is then refused.
    /// </summary>
    public NumberStyle? Numbers { get; set; }

    /// <summary>
    /// Supplies a part that templates use by <paramref name="name"/> with <c>{"type": "part", "name": "…"}</c>: an
    /// element kept once and shared by many templates, such as a letterhead, an address block or a footer with the
    /// company's details. <paramref name="json"/> is one element as a template writes it, and may use placeholders,
    /// repeats, <c>"when"</c>, theme values and other parts. A template's own <c>"parts"</c> of the same name take its
    /// place. The part is checked when a template that uses it is validated or bound; only its JSON is checked here.
    /// </summary>
    /// <exception cref="InvalidDataException">The text is not a JSON object, or is larger than 4 MiB.</exception>
    public TemplateResources AddPart(string name, string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        TemplateText.CheckName(name, nameof(name));
        if (_parts.ContainsKey(name)) throw new ArgumentException($"A part named '{name}' has been added already.", nameof(name));
        _parts.Add(name, DocumentTemplate.ParseElement(json, $"part '{name}'"));
        return this;
    }

    private readonly Dictionary<string, System.Text.Json.JsonElement> _parts = new(StringComparer.Ordinal);

    internal bool TryGetPart(string name, out System.Text.Json.JsonElement part) => _parts.TryGetValue(name, out part);

    internal string DescribeParts() =>
        _parts.Count == 0 ? "the application supplies no parts" : $"the application supplies: {string.Join(", ", _parts.Keys.Order(StringComparer.Ordinal).Take(20))}";

    /// <summary>Becomes <see cref="FlowDocument.PageBackground"/> of the bound document: drawn on every page under its content, such as a letterhead.</summary>
    public Action<PdfCanvas, PageContext>? PageBackground { get; set; }

    /// <summary>Becomes <see cref="FlowDocument.PageOverlay"/> of the bound document: drawn on every page over its content, such as a watermark.</summary>
    public Action<PdfCanvas, PageContext>? PageOverlay { get; set; }

    /// <summary>
    /// Becomes <see cref="FlowDocument.LastPageOverlay"/> of the bound document: drawn on the last page, such as
    /// a payment slip in the space the template keeps free with <c>"lastPageReserve"</c>.
    /// </summary>
    public Action<PdfCanvas, PageContext>? LastPageOverlay { get; set; }

    internal Named<FontFamily> Fonts => _fonts;
    internal Named<TextStyle> Styles => _styles;
    internal Named<PdfImage> Images => _images;
    internal Named<PdfGraphic> Graphics => _graphics;
    internal Named<IHyphenator> Hyphenators => _hyphenators;

    /// <summary>Objects of one kind by name, in the order they were added, so that every answer and message is the same on each run.</summary>
    internal sealed class Named<T>(string kind) where T : class
    {
        private readonly List<(string Name, T Value)> _order = [];
        private readonly Dictionary<string, T> _byName = new(StringComparer.Ordinal);

        /// <summary>What the objects are called in messages: "font", "image".</summary>
        public string Kind => kind;

        public void Add(string name, T value)
        {
            TemplateText.CheckName(name, nameof(name));
            ArgumentNullException.ThrowIfNull(value);
            if (!_byName.TryAdd(name, value)) throw new ArgumentException($"A {kind} named '{name}' has been added already.", nameof(name));
            _order.Add((name, value));
        }

        public bool TryGet(string name, out T value) => _byName.TryGetValue(name, out value!);

        public bool Contains(string name) => _byName.ContainsKey(name);

        /// <summary>The name of the first object equal to <paramref name="value"/>; null when there is none.</summary>
        public string? NameOf(T value)
        {
            foreach (var (name, candidate) in _order)
                if (EqualityComparer<T>.Default.Equals(candidate, value)) return name;
            return null;
        }

        /// <summary>The names for a message, so that whoever wrote the template sees what there is to choose from.</summary>
        public string Describe() =>
            _order.Count == 0 ? $"the application supplies no {kind}s" : $"the application supplies: {string.Join(", ", _order.Take(20).Select(e => e.Name))}";
    }
}
