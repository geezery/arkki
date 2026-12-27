namespace Arkki.Pdf.Layout;

/// <content>Paragraphs and lists.</content>
internal static partial class TemplateCodec
{
    // {"type": "text", "text": "Invoice {{number}}", "style": "body", "align": "right"}
    // {"type": "text", "style": "body", "spans": [{"text": "Due "}, {"text": "{{due}}", "style": {"base": "body", "bold": true}}]}
    // {"type": "text", "text": "Terms\t12", "style": "body", "tabStops": [{"position": "170mm", "align": "right", "leader": "."}]}
    private static TextBlock ReadText(TemplateNode n, TemplateScope s)
    {
        TextStyle? style = Style(n, "style", s);
        var spans = new List<TextSpan>();
        if (n.Child("text") is { } text)
        {
            if (n.Has("spans")) throw n.Error("give either \"text\" or \"spans\", not both.");
            spans.Add(new TextSpan(s.Expand(text), style ?? throw n.Error("a text needs a \"style\".")) { Link = Link(n, s), LinkDescription = LinkDescription(n, s) });
        }
        else if (!n.Has("spans")) throw n.Error("a text needs \"text\" or \"spans\".");
        else
        {
            if (n.Has("link") || n.Has("linkDescription")) throw n.Error("with \"spans\", give the \"link\" on a span.");
            foreach (TemplateNode span in n.Items("spans"))
            {
                TextStyle spanStyle = Style(span, "style", s) ?? style ?? throw span.Error("a span needs a \"style\" when the text has none.");
                // "language": "sv", "actualText": "yes", "expansion": "value added tax": what a screen reader is told of the span.
                spans.Add(new TextSpan(s.Text(span, "text"), spanStyle)
                {
                    Link = Link(span, s), LinkDescription = LinkDescription(span, s), Language = Language(span, s),
                    ActualText = span.Child("actualText") is { } actual ? s.Expand(actual) : null, Expansion = span.Child("expansion") is { } expansion ? s.Expand(expansion) : null,
                });
                span.Done();
            }
        }
        if (n.AllRead) return new TextBlock(spans);
        var tabStops = new List<TabStop>();
        foreach (TemplateNode stop in n.Items("tabStops"))
        {
            try
            {
                tabStops.Add(new TabStop(stop.RequiredLength("position"), stop.Choice("align", TabAlign.Left, TabAligns), stop.String("leader")));
            }
            catch (ArgumentException e)
            {
                throw stop.Error(e.Message, e);
            }
            stop.Done();
        }
        return new TextBlock(spans, n.Choice("align", HAlign.Left, Aligns))
        {
            Hyphenator = Hyphenator(n, "hyphenator", s),
            SpaceBefore = n.Length("spaceBefore", 0),
            SpaceAfter = n.Length("spaceAfter", 0),
            TabStops = tabStops,
            KeepSpaces = n.Bool("keepSpaces", false),
            MinLinesAtBreak = n.Int("minLinesAtBreak", 1, 1, 1000),
            HeadingLevel = n.Int("heading", 1, 6),
            Language = Language(n, s),
            Direction = n.Choice("direction", TextDirection.Auto, AllDirections),
        };
    }

    private static void WriteText(TextBlock e, TemplateOutput w)
    {
        w.Begin("text");
        if (e.Spans.Count == 1)
        {
            w.Text("text", e.Spans[0].Text);
            w.Style("style", e.Style);
            WriteLink(e.Spans[0], w);
        }
        else
        {
            w.Json.WriteStartArray("spans");
            foreach (TextSpan span in e.Spans)
            {
                w.Json.WriteStartObject();
                w.Text("text", span.Text);
                w.Style("style", span.Style);
                WriteLink(span, w);
                if (span.Language is { } spoken) w.Text("language", spoken);
                if (span.ActualText is { Length: > 0 } read) w.Text("actualText", read);
                if (span.Expansion is { Length: > 0 } full) w.Text("expansion", full);
                w.End();
            }
            w.Json.WriteEndArray();
        }
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.Hyphenator("hyphenator", e.Hyphenator);
        w.Number("spaceBefore", e.SpaceBefore, 0);
        w.Number("spaceAfter", e.SpaceAfter, 0);
        w.Bool("keepSpaces", e.KeepSpaces, false);
        w.Choice("direction", e.Direction, TextDirection.Auto, AllDirections);
        if (e.TabStops.Count > 0)
        {
            w.Json.WriteStartArray("tabStops");
            foreach (TabStop stop in e.TabStops)
            {
                w.Json.WriteStartObject();
                // A stop past the right edge sits at the edge, so the longest length a template holds says the same as any longer one.
                w.Number("position", Math.Min(stop.Position, TemplateNode.MaxLength));
                w.Choice("align", stop.Align, TabAlign.Left, TabAligns);
                if (stop.Leader is not null) w.Json.WriteString("leader", stop.Leader);
                w.End();
            }
            w.Json.WriteEndArray();
        }
        w.Int("minLinesAtBreak", e.MinLinesAtBreak, 1);
        w.Int("heading", e.HeadingLevel);
        if (e.Language is { } language) w.Text("language", language);
        w.End();
    }

    // The addresses a template's text may open. A tenant writes the template and its readers click the link,
    // so only what a document needs is let through: a web page, an e-mail, a phone number.
    private static readonly string[] LinkSchemes = ["https", "http", "mailto", "tel"];

    // "link": "https://example.com/pay/{{number}}"
    private static Uri? Link(TemplateNode owner, TemplateScope s)
    {
        if (owner.Child("link") is not { } link) return null;
        string address = s.Expand(link);
        // In a check the placeholders are empty, so only an address without them can be judged.
        if (s.Check && address != link.Text) return null;
        if (address.Length > 2000 || !Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) || Array.IndexOf(LinkSchemes, uri.Scheme) < 0)
            throw link.Error("a link is an address of at most 2000 characters that starts with https:, http:, mailto: or tel:.");
        return uri;
    }

    // "linkDescription": "Pay invoice {{number}}"
    private static string? LinkDescription(TemplateNode owner, TemplateScope s)
    {
        if (owner.AllRead || owner.Child("linkDescription") is not { } description) return null;
        if (!owner.Has("link")) throw description.Error("a \"linkDescription\" goes with a \"link\".");
        return s.Expand(description);
    }

    private static void WriteLink(TextSpan span, TemplateOutput w)
    {
        if (span.Link is null) return;
        w.Text("link", span.Link.OriginalString);
        if (span.LinkDescription is { } description) w.Text("linkDescription", description);
    }

    // "language": "sv", also from the data, "{{language}}", which may leave it empty.
    private static string? Language(TemplateNode owner, TemplateScope s)
    {
        if (owner.Child("language") is not { } language) return null;
        string tag = s.Expand(language);
        return tag.Length == 0 ? null : LanguageTag.IsWellFormed(tag) ? tag
            : throw language.Error("a language is a tag such as \"sv\" or \"en-GB\".");
    }

    private static IHyphenator? Hyphenator(TemplateNode owner, string key, TemplateScope s)
    {
        if (owner.Child(key) is not { } name) return null;
        return s.Resources.Hyphenators.TryGet(name.Text, out IHyphenator? hyphenator) ? hyphenator
            : throw name.Error($"no hyphenator is named '{Shorten(name.Text)}'; {s.Resources.Hyphenators.Describe()}.");
    }

    // {"type": "list", "style": "body", "marker": "number", "items": ["Check the parts", {"repeat": "steps", "item": "{{text}}"}]}
    private static ListBlock ReadList(TemplateNode n, TemplateScope s)
    {
        var list = new ListBlock(RequiredStyle(n, "style", s), n.Choice("marker", ListMarker.Bullet, Markers), n.Length("indent", 14))
        {
            Spacing = n.Length("spacing", 0),
            Start = n.Int("start", 1, -1_000_000, 1_000_000),
            Align = n.Choice("align", HAlign.Left, Aligns),
        };
        s.Each(n, "items", item =>
        {
            // A text is an item in the list's own style; anything else is an element.
            if (item.IsString) list.Add(s.Expand(item));
            else if (Read(item, s) is { } element) list.Add(element);
        }, required: true);
        return list;
    }

    private static void WriteList(ListBlock e, TemplateOutput w)
    {
        w.Begin("list");
        w.Style("style", e.Style);
        w.Choice("marker", e.Marker, ListMarker.Bullet, Markers);
        w.Number("indent", e.Indent, 14);
        w.Number("spacing", e.Spacing, 0);
        w.Int("start", e.Start, 1);
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.Json.WriteStartArray("items");
        foreach (Element item in e.Items) w.Element(item);
        w.Json.WriteEndArray();
        w.End();
    }
}
