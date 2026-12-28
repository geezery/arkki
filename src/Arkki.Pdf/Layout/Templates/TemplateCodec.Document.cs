using System.Text.Json;

namespace Arkki.Pdf.Layout;

/// <content>The template as a whole: its version, the page set-up, the styles, the header, the footer and the content.</content>
internal static partial class TemplateCodec
{
    /// <summary>The version of the format this library reads and writes.</summary>
    private const int Version = 1;

    private const double MaxPageSide = 14400;

    private static readonly (string, (double Width, double Height))[] PageSizes =
    [
        ("A0", PageSize.A0), ("A1", PageSize.A1), ("A2", PageSize.A2), ("A3", PageSize.A3), ("A4", PageSize.A4),
        ("A5", PageSize.A5), ("A6", PageSize.A6), ("A7", PageSize.A7), ("B4", PageSize.B4), ("B5", PageSize.B5),
        ("C4", PageSize.C4), ("C5", PageSize.C5), ("C6", PageSize.C6), ("DL", PageSize.DL), ("Letter", PageSize.Letter),
        ("Legal", PageSize.Legal), ("Tabloid", PageSize.Tabloid), ("Executive", PageSize.Executive),
    ];

    /// <summary>
    /// Reads a whole template into a document ready to render. With no <paramref name="data"/> the template
    /// is only checked: every part of it is read, with every value counted as present.
    /// </summary>
    public static FlowDocument ReadDocument(JsonElement json, TemplateResources resources, TemplateData? data)
    {
        var root = new TemplateNode(json);
        if (!root.IsObject) throw root.Error("a template is a JSON object.");
        int version = root.Has("version") ? root.Int("version", 0, 1, int.MaxValue) : throw root.Error($"the key \"version\" is missing; this library writes {Version}.");
        if (version > Version)
            throw new NotSupportedException($"The template is of format version {version}; this version of Arkki reads up to {Version}.");

        // The theme comes first: anything below may refer to it with "@name".
        TemplateTheme? theme = ReadTheme(root.Child("theme"))?.With(resources.Theme) ?? resources.Theme;
        root.Theme = theme;
        var parts = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (root.Child("parts") is { } defined)
        {
            foreach (var (name, value) in defined.Members())
            {
                if (!TemplateText.IsName(name)) throw defined.Error($"'{Shorten(name)}' cannot name a part: use letters, digits, '_', '.' or '-'.");
                if (!value.IsObject) throw value.Error("a part is one element, written as a JSON object.");
                if (!parts.TryAdd(name, value.Json)) throw value.Error("the part is defined twice.");
            }
        }

        var styles = new Dictionary<string, TextStyle>(StringComparer.Ordinal);
        var scope = new TemplateScope(resources, data, styles, null) { Parts = parts, Theme = theme };
        scope.Numbers = ReadNumbers(root.Child("numbers"), scope) ?? resources.Numbers;
        if (root.Child("styles") is { } definedStyles)
        {
            // In the order written: a style may build on one above it, or on one the application supplies.
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (name, value) in definedStyles.Members())
            {
                if (!TemplateText.IsName(name)) throw definedStyles.Error($"'{Shorten(name)}' cannot name a style: use letters, digits, '_', '.' or '-'.");
                if (!names.Add(name)) throw value.Error("the style is defined twice.");
                if (value.IsString) throw value.Error("a style is defined by an object with a \"font\" or a \"base\".");
                scope.DefineStyle(name, ReadStyle(value, scope));
            }
        }

        // A check reads every part the template defines, also those nothing uses yet.
        // A part may be meant for the header or the footer, where {{page}} and {{pages}} are known, so it is read here as
        // if on a page; one the content uses is read again, as content, where it is used.
        if (scope.Check)
        {
            var asOnPage = new TemplateScope(resources, null, styles, new PageContext(1, 1)) { Parts = parts, Theme = theme, Numbers = scope.Numbers };
            foreach (var (name, part) in parts) ReadPartBody(asOnPage, root, name, part, $"$.parts.{name}");
        }

        Element content = ReadOne(root.Required("content"), scope);
        var plain = new FlowDocument { Content = content };
        var (width, height) = (plain.PageWidth, plain.PageHeight);
        Margins margins = plain.Margins;
        double headerGap = plain.HeaderGap, reserve = plain.LastPageReserve;
        double? footerGap = plain.FooterGap;
        if (root.Child("page") is { } page)
        {
            // "size": "A4", or "width" and "height"; "landscape" turns either on its side.
            if (page.Has("size"))
            {
                if (page.Has("width") || page.Has("height")) throw page.Error("give either \"size\" or \"width\" and \"height\", not both.");
                (width, height) = page.Choice("size", PageSize.A4, PageSizes);
            }
            else if (page.Has("width") || page.Has("height"))
            {
                // A theme changes how a document looks, not the paper it is printed on: the margins take theme sizes, the page does not.
                foreach (string side in (string[])["width", "height"])
                    if (page.IsThemeValue(side)) throw page.Error(side, "the page's width and height take no theme size; the margins do.");
                (width, height) = (page.RequiredLength("width"), page.RequiredLength("height"));
            }
            if (page.Bool("landscape", false)) (width, height) = PageSize.Landscape((width, height));
            // What PdfDocument.AddPage accepts; found here, a wrong size has a place in the template to point at.
            if (width > MaxPageSide || height > MaxPageSide) throw page.Error($"a page is at most {MaxPageSide} points (200 inches) on a side.");

            // "margins": "15mm" for all four, or an object naming the sides that differ from the usual ones.
            if (page.Child("margins") is { } m)
            {
                if (!m.IsObject) margins = new Margins(m.AsLength(), m.AsLength(), m.AsLength(), m.AsLength());
                else
                {
                    margins = new Margins(m.Length("left", margins.Left), m.Length("top", margins.Top), m.Length("right", margins.Right), m.Length("bottom", margins.Bottom));
                    m.Done();
                }
            }
            headerGap = page.Length("headerGap", headerGap);
            footerGap = page.Length("footerGap") ?? footerGap;
            reserve = page.Length("lastPageReserve", reserve);
            page.Done();
            // A page with no room would only fail later, in the middle of rendering.
            if (width - margins.Left - margins.Right < 1 || height - margins.Top - margins.Bottom - reserve < 1)
                throw page.Error("the size and the margins leave no room for content.");
        }

        TemplateNode? header = root.Child("header"), footer = root.Child("footer");
        TextDirection direction = root.Choice("direction", TextDirection.Auto, AllDirections);
        // "bookmarkHeadings": 2 makes bookmarks of the headings of levels 1 and 2.
        int bookmarks = root.Int("bookmarkHeadings", 0, 0, 6);
        root.Done();
        return new FlowDocument
        {
            PageWidth = width, PageHeight = height, Margins = margins,
            Header = PageElement(header, "the header", scope, resources, data, styles),
            Footer = PageElement(footer, "the footer", scope, resources, data, styles),
            Content = content, Direction = direction,
            HeaderGap = headerGap, FooterGap = footerGap, LastPageReserve = reserve, BookmarkHeadings = bookmarks,
            PageBackground = resources.PageBackground, PageOverlay = resources.PageOverlay, LastPageOverlay = resources.LastPageOverlay,
        };
    }

    /// <summary>
    /// A header or footer: the element is read again for each page, since <c>{{page}}</c> and
    /// <c>{{pages}}</c> differ from page to page. It is read once here too, so that a mistake in it stops
    /// the binding and not the rendering.
    /// </summary>
    private static Func<PageContext, Element?>? PageElement(TemplateNode? node, string place, TemplateScope content, TemplateResources resources, TemplateData? data, Dictionary<string, TextStyle> styles)
    {
        if (node is null) return null;
        Element? Build(PageContext page) => Read(node.Again(),
            new TemplateScope(resources, data, styles, page) { Parts = content.Parts, Theme = content.Theme, Numbers = content.Numbers, RepeatedPlace = place });
        Build(new PageContext(1, 1));
        return Build;
    }

    // "theme": {"colors": {"primary": "#19416e"}, "sizes": {"heading": 18, "gap": "4mm"}, "fonts": {"heading": "serif"}}
    internal static TemplateTheme? ReadTheme(TemplateNode? n)
    {
        if (n is null) return null;
        var theme = new TemplateTheme();
        if (n.Child("colors") is { } colors)
            foreach (var (name, _) in colors.Members())
            {
                if (!TemplateText.IsName(name)) throw colors.Error($"'{Shorten(name)}' cannot name a colour: use letters, digits, '_', '.' or '-'.");
                theme.SetColor(name, colors.Color(name)!.Value);
            }
        if (n.Child("sizes") is { } sizes)
            foreach (var (name, _) in sizes.Members())
            {
                if (!TemplateText.IsName(name)) throw sizes.Error($"'{Shorten(name)}' cannot name a size: use letters, digits, '_', '.' or '-'.");
                theme.SetSize(name, sizes.Length(name)!.Value);
            }
        if (n.Child("fonts") is { } fonts)
            foreach (var (role, value) in fonts.Members())
            {
                if (!TemplateText.IsName(role)) throw fonts.Error($"'{Shorten(role)}' cannot name a font role: use letters, digits, '_', '.' or '-'.");
                string font = fonts.RequiredString(role);
                if (!TemplateText.IsName(font)) throw value.Error("must be the name of a font the application supplies.");
                theme.SetFont(role, font);
            }
        n.Done();
        return theme;
    }

    // {"type": "part", "name": "address", "with": {"name": "{{buyerName}}", "street": "{{buyerStreet}}"}}
    private static Element ReadPart(TemplateNode n, TemplateScope s)
    {
        string name = n.RequiredString("name");
        if (!TemplateText.IsName(name)) throw n.Error("name", "must be the name of a part.");
        JsonElement json;
        string where;
        if (s.Parts.TryGetValue(name, out json)) where = $"$.parts.{name}";
        else if (s.Resources.TryGetPart(name, out json)) where = $"part '{name}'";
        else
        {
            string own = s.Parts.Count == 0 ? "the template defines no parts" : $"the template defines: {string.Join(", ", s.Parts.Keys.Take(20))}";
            throw n.Error("name", $"no part is named '{Shorten(name)}'; {own}, and {s.Resources.DescribeParts()}.");
        }

        // "with" gives the part values of its own, filled in where it is used: one address block for the seller and the buyer.
        TemplateData? with = null;
        if (n.Child("with") is { } given)
        {
            with = new TemplateData();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (key, value) in given.Members())
            {
                if (!TemplateText.IsName(key)) throw given.Error($"'{Shorten(key)}' cannot name a value: use letters, digits, '_', '.' or '-'.");
                // JSON lets a key come twice; everywhere else a template refuses that, and so does "with".
                if (!seen.Add(key)) throw given.Error(key, "the key is given twice.");
                with.Set(key, s.Expand(value));
                // A number stays one, so the part can say how it is written.
                if (s.PassedNumber(value) is { } number) with.Set(key, number);
            }
        }
        if (with is not null) s.PushData(with);
        try
        {
            return ReadPartBody(s, n, name, json, where);
        }
        finally
        {
            if (with is not null) s.PopData();
        }
    }

    private static Element ReadPartBody(TemplateScope s, TemplateNode use, string name, JsonElement json, string where)
    {
        s.EnterPart(use, name);
        try
        {
            return ReadOne(new TemplateNode(json, where, s.Theme), s);
        }
        catch (InvalidDataException e) when (!e.Message.Contains(" The part is used at ", StringComparison.Ordinal))
        {
            // A part shared by many templates: the place inside it is not enough to find which use went wrong.
            throw new InvalidDataException($"{e.Message} The part is used at {use.Path}.", e);
        }
        finally
        {
            s.LeavePart();
        }
    }

    /// <summary>Writes a document as a template. The header and footer come as elements, because the document's own are code.</summary>
    public static void WriteDocument(FlowDocument document, Element? header, Element? footer, TemplateOutput w)
    {
        if (document.Header is not null || document.Footer is not null)
            throw new NotSupportedException(
                "FlowDocument.Header and FlowDocument.Footer are code, which a template cannot store. Leave them unset and pass the header and footer as elements; {{page}} and {{pages}} in their texts stand for the page number and the page count.");
        if (document.PageBackground is not null || document.PageOverlay is not null || document.LastPageOverlay is not null)
            throw new NotSupportedException(
                "FlowDocument.PageBackground, FlowDocument.PageOverlay and FlowDocument.LastPageOverlay are code, which a template cannot store. Leave them unset and set them on the TemplateResources the template is bound with.");

        var plain = new FlowDocument { Content = document.Content };
        w.Json.WriteStartObject();
        w.Json.WriteNumber("version", Version);

        w.Choice("direction", document.Direction, TextDirection.Auto, AllDirections);
        w.Int("bookmarkHeadings", document.BookmarkHeadings, 0);
        w.Json.WriteStartObject("page");
        w.Number("width", document.PageWidth);
        w.Number("height", document.PageHeight);
        w.Json.WriteStartObject("margins");
        w.Number("left", document.Margins.Left);
        w.Number("top", document.Margins.Top);
        w.Number("right", document.Margins.Right);
        w.Number("bottom", document.Margins.Bottom);
        w.End();
        w.Number("headerGap", document.HeaderGap, plain.HeaderGap);
        w.Number("footerGap", document.FooterGap);
        w.Number("lastPageReserve", document.LastPageReserve, plain.LastPageReserve);
        w.End();

        // The styles come first in the file but are only known once everything that uses one has been
        // written, so DocumentTemplate writes the template twice and keeps the second.
        if (w.Styles.Count > 0)
        {
            w.Json.WriteStartObject("styles");
            for (int i = 0; i < w.Styles.Count; i++)
            {
                w.Json.WritePropertyName(w.Styles[i].Name);
                WriteStyle(w.Styles[i].Style, w);
            }
            w.End();
        }
        if (header is not null) w.Element("header", header);
        if (footer is not null) w.Element("footer", footer);
        w.Element("content", document.Content ?? throw new ArgumentException("The document has no content."));
        w.End();
    }
}
