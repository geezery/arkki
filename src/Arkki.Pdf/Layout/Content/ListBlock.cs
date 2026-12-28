namespace Arkki.Pdf.Layout;

/// <summary>
/// A bulleted or numbered list with a hanging indent: each item's marker sits in the indent and the item's text
/// wraps under itself, not under the marker. An item can be any element (a nested list too) and splits across
/// pages like its content; the marker is drawn with the item's first part only. An item that is itself a list
/// is a nested list: indented, with no marker of its own.
/// <code>new ListBlock(body, ListMarker.Number).Add("First step").Add("Second step")</code>
/// </summary>
public sealed class ListBlock : Element
{
    private readonly List<Element> _items = [];

    /// <summary>An empty list; add its items with <see cref="Add(string)"/>.</summary>
    /// <param name="style">The style of the markers, and of items added as text.</param>
    /// <param name="marker">How items are marked.</param>
    /// <param name="indent">The width of the marker column in points; items start this far right.</param>
    public ListBlock(TextStyle style, ListMarker marker = ListMarker.Bullet, double indent = 14)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (!double.IsFinite(indent) || indent < 0) throw new ArgumentOutOfRangeException(nameof(indent), "The indent must be zero or more points.");
        if (!Enum.IsDefined(marker)) throw new ArgumentOutOfRangeException(nameof(marker));
        Style = style; Marker = marker; Indent = indent;
    }

    /// <summary>The style of the markers and of items added as text.</summary>
    public TextStyle Style { get; }
    /// <summary>How items are marked.</summary>
    public ListMarker Marker { get; }
    /// <summary>Width of the marker column in points.</summary>
    public double Indent { get; }

    /// <summary>Vertical space between items, in points.</summary>
    public double Spacing { get; init; }

    /// <summary>The number the first item gets in a numbered or lettered list; 1 by default.</summary>
    public int Start { get; init; } = 1;

    /// <summary>Alignment of items added as text.</summary>
    public HAlign Align { get; init; }

    internal override double NaturalWidth => Indent + _items.Select(i => i.NaturalWidth).DefaultIfEmpty(0).Max();

    /// <summary>The items, in order.</summary>
    public IReadOnlyList<Element> Items => _items;

    /// <summary>Adds an item in the list's style.</summary>
    public ListBlock Add(string text) => Add(new TextBlock(text, Style, Align));

    /// <summary>Adds an item of any content.</summary>
    public ListBlock Add(Element item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        return this;
    }

    /// <summary>The marker text of the item at <paramref name="index"/> (0-based).</summary>
    public string MarkerText(int index) => Marker switch
    {
        ListMarker.Bullet => "•",
        ListMarker.Dash => "–",
        ListMarker.Number => $"{Start + index}.",
        ListMarker.LowerLetter => Letters(Start + index) + ")",
        _ => "",
    };

    private static string Letters(int n)
    {
        // 1 → a, 26 → z, 27 → aa
        if (n < 1) return n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string s = "";
        for (; n > 0; n = (n - 1) / 26) s = (char)('a' + (n - 1) % 26) + s;
        return s;
    }

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

    internal override LayoutResult Layout(double width, double height, double page)
    {
        LayoutResult r = AsColumn().Layout(width, height, page);
        if (r.Fragment is { } fragment) fragment.Source = this;
        return r;
    }

    internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(AsColumn(), width, page)];

    private Column AsColumn()
    {
        // A nested list is indented under the item before it, with no marker or number of its own.
        int number = 0;
        return new Column(_items.Select(item => (Element)item.Unspaced is ListBlock ? new Item(item, "", Style, Indent) { IsNested = true } : new Item(item, MarkerText(number++), Style, Indent))) { Spacing = Spacing, List = Marker };
    }

    /// <summary>The marker's name in a tagged document. The standard has none for a dash; what counts is that the list is not a numbered one.</summary>
    internal static string Numbering(ListMarker marker) => marker switch
    {
        ListMarker.Number => "Decimal",
        ListMarker.LowerLetter => "LowerAlpha",
        // A list without markers says so: read as a bulleted one, a reader would look for bullets that are not there.
        ListMarker.None => "None",
        _ => "Disc",
    };

    /// <summary>One item and its marker, as the list's column holds them.</summary>
    internal sealed class Item(Element body, string marker, TextStyle style, double indent) : Element
    {
        /// <summary>The item's own element.</summary>
        public Element Body => body;

        /// <summary>True for a nested list, which belongs to the item before it.</summary>
        public bool IsNested { get; init; }

        /// <summary>What the parts of an item split over pages have in common, for the document's structure; null for one that is whole.</summary>
        public object? Identity { get; init; }

        // Only space asked for with Space: a paragraph's own SpaceBefore and SpaceAfter have never counted in a list.
        internal override double SpaceAbove => body is Spaced ? body.SpaceAbove : 0;
        internal override double SpaceBelow => body is Spaced ? body.SpaceBelow : 0;

        public override LayoutResult Layout(double width, double height) => Layout(width, height, double.PositiveInfinity);

        internal override LayoutResult Layout(double width, double height, double page)
        {
            double bodyWidth = Math.Max(1, width - indent);
            LayoutResult result = body.Layout(bodyWidth, height, page);
            if (result.Fragment is null) return LayoutResult.None(this) with { Note = result.Note };
            object? identity = result.Remainder is null ? Identity : Identity ?? new object();
            var fragment = new ItemFragment(result.Fragment, marker, style, indent, width) { Source = this, IsNested = IsNested, Identity = identity };
            Element? rest = result.Remainder is null ? null : new Item(result.Remainder, "", style, indent) { IsNested = IsNested, Identity = identity };
            return new LayoutResult(result.Status, fragment, rest) { Note = result.Note };
        }

        internal override IEnumerable<(Element, double, double)> Inside(double width, double page) => [(body, Math.Max(1, width - indent), page)];
    }

    private sealed class ItemFragment : Fragment
    {
        private readonly Fragment _body;
        private readonly string _marker;
        private readonly TextStyle _style;
        private readonly double _indent;

        public ItemFragment(Fragment body, string marker, TextStyle style, double indent, double width)
        {
            _body = body; _marker = marker; _style = style; _indent = indent;
            Width = width;
            Height = body.Height;
        }

        public bool IsNested { get; init; }
        public object? Identity { get; init; }

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            bool mirrored = canvas.Direction == TextDirection.RightToLeft;
            double bodyX = mirrored ? x : x + _indent;
            StructureElement? list = canvas.TakesTags ? canvas.OpenElement : null;
            if (IsNested && list?.LastBody is { } above)
            {
                canvas.Enter(above);
                _body.Draw(canvas, bodyX, y);
                canvas.EndTag();
                return;
            }
            StructureElement? item = canvas.Enter("LI", Identity, groups: true), label = _marker.Length > 0 ? canvas.Enter("Lbl") : null;
            if (_marker.Length > 0)
            {
                PdfFont font = _style.Font;
                double advance = _style.LineAdvance;
                double baseline = (advance - (font.Ascent - font.Descent) * _style.Size) / 2 + font.Ascent * _style.Size;
                // Right-aligned in the indent, a third of a line short of the text.
                double gap = _style.Size / 3;
                // Through the family's fallbacks: a bullet or a dash is just what a text font may lack.
                double width = TextRuns.Width(_style, _marker), markerX = Math.Max(0, _indent - gap - width);
                if (mirrored) TextRuns.DrawRightToLeft(canvas, _style, x + Width - markerX - width, y + baseline, _marker);
                else TextRuns.Draw(canvas, _style, x + markerX, y + baseline, _marker);
            }
            canvas.Leave(label);
            StructureElement? body = canvas.Enter("LBody", Identity is null ? null : (Identity, "body"), groups: true);
            if (list is not null) list.LastBody = body;
            _body.Draw(canvas, bodyX, y);
            canvas.Leave(body);
            canvas.Leave(item);
        }

        // The item is no element of its own to a reader of the report: what it holds is.
        internal override void Walk(LayoutWalk walk, double x, double y) => walk.Visit(_body, walk.Direction == TextDirection.RightToLeft ? x : x + _indent, y, Width - _indent);
    }
}
