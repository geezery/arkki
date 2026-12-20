namespace Arkki.Pdf.Layout;

/// <content>Paragraphs and lists.</content>
internal static partial class TemplateCodec
{
    // {"type": "text", "text": "Invoice {{number}}", "style": "body", "align": "right"}
    // {"type": "text", "style": "body", "spans": [{"text": "Due "}, {"text": "{{due}}", "style": {"base": "body", "bold": true}}]}
    private static TextBlock ReadText(TemplateNode n, TemplateScope s)
    {
        TextStyle? style = Style(n, "style", s);
        var spans = new List<TextSpan>();
        if (n.Child("text") is { } text)
        {
            if (n.Has("spans")) throw n.Error("give either \"text\" or \"spans\", not both.");
            spans.Add(new TextSpan(s.Expand(text), style ?? throw n.Error("a text needs a \"style\".")));
        }
        else if (!n.Has("spans")) throw n.Error("a text needs \"text\" or \"spans\".");
        else
        {
            foreach (TemplateNode span in n.Items("spans"))
            {
                TextStyle spanStyle = Style(span, "style", s) ?? style ?? throw span.Error("a span needs a \"style\" when the text has none.");
                spans.Add(new TextSpan(s.Text(span, "text"), spanStyle));
                span.Done();
            }
        }
        return new TextBlock(spans, n.Choice("align", HAlign.Left, Aligns))
        {
            Hyphenator = Hyphenator(n, "hyphenator", s),
            SpaceBefore = n.Length("spaceBefore", 0),
            SpaceAfter = n.Length("spaceAfter", 0),
        };
    }

    private static void WriteText(TextBlock e, TemplateOutput w)
    {
        w.Begin("text");
        if (e.Spans.Count == 1)
        {
            w.Text("text", e.Spans[0].Text);
            w.Style("style", e.Style);
        }
        else
        {
            w.Json.WriteStartArray("spans");
            foreach (TextSpan span in e.Spans)
            {
                w.Json.WriteStartObject();
                w.Text("text", span.Text);
                w.Style("style", span.Style);
                w.End();
            }
            w.Json.WriteEndArray();
        }
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.Hyphenator("hyphenator", e.Hyphenator);
        w.Number("spaceBefore", e.SpaceBefore, 0);
        w.Number("spaceAfter", e.SpaceAfter, 0);
        w.End();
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
