using System.Text;

namespace Arkki.Pdf.Svg;

/// <summary>
/// The style sheets of an SVG file: rules whose selectors are types, classes, ids and <c>*</c>, joined by a space or
/// <c>&gt;</c>. A rule with another selector (a state such as :hover, an attribute) does not count, and neither do blocks
/// for certain media. Values are given to the elements once, before drawing.
/// </summary>
internal static class SvgCss
{
    private sealed record Part(string? Type, string? Id, string[] Classes, bool Child);

    private sealed record Rule(Part[] Selector, int Weight, List<(string Name, string Value, bool Important)> Values);

    public static void Apply(SvgNode root)
    {
        var rules = new List<Rule>();
        foreach (SvgNode style in root.All().Where(n => n.Name == "style" && n.Attribute("type") is null or "text/css"))
            Read(style, string.Concat(style.Children.Select(c => c.Text)), rules);
        List<Rule> sorted = [.. rules.OrderBy(r => r.Weight)]; // later rules of the same weight stay later
        long work = 0;
        const string TooMany = "The SVG file has more style rules for its elements than any drawing has.";
        // The classes of an element, cut once: every element under it asks for them.
        var classes = new Dictionary<SvgNode, string[]>(ReferenceEqualityComparer.Instance);
        string[] ClassesOf(SvgNode n)
        {
            if (classes.TryGetValue(n, out string[]? known)) return known;
            string text = n.Attribute("class") ?? "";
            if ((work += text.Length) > 20_000_000) throw new InvalidDataException(TooMany);
            return classes[n] = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        }
        foreach (SvgNode node in root.All())
        {
            if (node.Name[0] == '#') continue;
            var important = new List<(string, string)>();
            void Set(List<(string Name, string Value, bool Important)> values)
            {
                // Every declaration that is set is work, and one rule can have ten thousand for every element.
                if ((work += values.Count) > 20_000_000) throw new InvalidDataException(TooMany);
                foreach (var (name, value, strong) in values)
                    if (strong) important.Add((name, value));
                    else node.Style[name] = value;
            }
            // From the element up, with the classes of each.
            var up = new List<(SvgNode Node, string[] Classes)>();
            for (SvgNode? n = sorted.Count == 0 ? null : node; n is not null; n = n.Parent) up.Add((n, ClassesOf(n)));
            if ((work += sorted.Count + up.Count) > 20_000_000) throw new InvalidDataException(TooMany);
            foreach (Rule rule in sorted) if (Matches(rule.Selector, up, ref work)) Set(rule.Values);
            if (node.Attribute("style") is { } own) Set(Values(node, own));
            foreach (var (name, value) in important) node.Style[name] = value;
        }
    }

    private static void Read(SvgNode style, string css, List<Rule> rules, int depth = 0)
    {
        css = WithoutComments(css);
        int at = 0;
        while (true)
        {
            // The end of a rule without braces is looked for only where one starts, or every rule would look through the rest of the sheet.
            bool atRule = css.AsSpan(at).TrimStart().StartsWith("@");
            int open = css.IndexOf('{', at), end = atRule ? css.IndexOf(';', at) : -1;
            string head;
            if (atRule && end >= 0 && (open < 0 || end < open))
            {
                head = css[at..end].Trim();
                if (head.StartsWith("@import", StringComparison.OrdinalIgnoreCase)) throw style.Unsupported("a style sheet in another file (@import)");
                at = end + 1; // @charset, @namespace
                continue;
            }
            if (open < 0) return;
            head = css[at..open].Trim();
            int close = Close(css, open);
            string body = css[(open + 1)..close];
            at = Math.Min(close + 1, css.Length);
            if (head.StartsWith("@keyframes", StringComparison.OrdinalIgnoreCase) || head.StartsWith("@-webkit-keyframes", StringComparison.OrdinalIgnoreCase))
                throw style.Unsupported("an animation (@keyframes)");
            if (head.StartsWith("@media", StringComparison.OrdinalIgnoreCase))
            {
                // Rules for every screen count as if they stood alone, and rules for paper do not. Any other condition
                // would be left out or let in by a guess.
                string media = head[6..].Trim().ToLowerInvariant();
                if (media is "" or "all" or "screen" && depth < 8) Read(style, body, rules, depth + 1);
                else if (media != "print") throw style.Unsupported($"style rules for some screens only (@media {SvgNode.Short(media)})");
                continue;
            }
            if (head.StartsWith("@supports", StringComparison.OrdinalIgnoreCase)) throw style.Unsupported("style rules under a condition (@supports)");
            if (head.StartsWith('@')) continue;
            List<(string, string, bool)> values = Values(style, body);
            foreach (string selector in head.Split(','))
                if (Selector(style, selector.Trim()) is { } parts)
                    rules.Add(new Rule(parts, parts.Sum(p => (p.Id is null ? 0 : 10_000) + p.Classes.Length * 100 + (p.Type is null ? 0 : 1)), values));
        }
    }

    private static int Close(string css, int open)
    {
        int depth = 0;
        for (int i = open; i < css.Length; i++)
            if (css[i] == '{') depth++;
            else if (css[i] == '}' && --depth == 0) return i;
        return css.Length;
    }

    private static string WithoutComments(string css)
    {
        var b = new StringBuilder(css.Length);
        for (int at = 0; ;)
        {
            int start = css.IndexOf("/*", at, StringComparison.Ordinal);
            if (start < 0) return b.Append(css, at, css.Length - at).Replace("<!--", "").Replace("-->", "").ToString();
            b.Append(css, at, start - at).Append(' ');
            int end = css.IndexOf("*/", start + 2, StringComparison.Ordinal);
            if (end < 0) return b.ToString();
            at = end + 2;
        }
    }

    /// <summary>The declarations of a block, such as <c>fill: red; stroke-width: 2</c>.</summary>
    private static List<(string, string, bool)> Values(SvgNode node, string body)
    {
        var values = new List<(string, string, bool)>();
        foreach (string one in Split(WithoutComments(body)))
        {
            int colon = one.IndexOf(':');
            if (colon < 0) continue;
            string name = one[..colon].Trim().ToLowerInvariant(), value = one[(colon + 1)..].Trim();
            bool important = value.EndsWith("!important", StringComparison.OrdinalIgnoreCase);
            if (important) value = value[..^10].TrimEnd();
            if (value.Length == 0) continue;
            if (name is "animation" or "animation-name" && value != "none") throw node.Unsupported("an animation");
            if (name == "font") values.AddRange(SvgValues.Font(node, value).Select(f => (f.Name, f.Value, important)));
            else if (name == "marker") foreach (string m in (string[])["marker-start", "marker-mid", "marker-end"]) values.Add((m, value, important));
            else values.Add((name, value, important));
        }
        return values;
    }

    /// <summary>The parts between semicolons, but not those inside brackets or quotes, as in a data address.</summary>
    private static IEnumerable<string> Split(string body)
    {
        int start = 0, depth = 0;
        char quote = '\0';
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
            else if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ';' && depth <= 0)
            {
                yield return body[start..i];
                start = i + 1;
            }
        }
        yield return body[start..];
    }

    // What an element is only while someone points at it or follows a link: never, in a drawing on paper.
    private static readonly string[] Passing = [":hover", ":active", ":focus", ":visited", ":link", ":target", "::"];

    /// <summary>
    /// The parts of a selector; null for one that matches nothing in a drawing that stands still, whose rule then does not
    /// count. One that chooses by something else than names, classes and ids is refused: left out, its rule would be
    /// missing from the drawing without a word.
    /// </summary>
    private static Part[]? Selector(SvgNode style, string text)
    {
        var parts = new List<Part>();
        bool child = false;
        foreach (string word in text.Replace(">", " > ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (word == ">") { child = true; continue; }
            if (word == ":root") { parts.Add(new Part("svg", null, [], child)); child = false; continue; }
            if (Passing.Any(p => word.Contains(p, StringComparison.OrdinalIgnoreCase))) return null;
            if (word.AsSpan().IndexOfAny(":[+~()") >= 0) throw style.Unsupported($"the selector '{SvgNode.Short(text)}'");
            string? type = null, id = null;
            var classes = new List<string>();
            for (int i = 0; i < word.Length;)
            {
                char kind = word[i] is '.' or '#' ? word[i++] : ' ';
                int end = word.AsSpan(i).IndexOfAny('.', '#');
                string name = end < 0 ? word[i..] : word[i..(i + end)];
                i += name.Length;
                if (name.Length == 0) return null;
                if (kind == '.') classes.Add(name);
                else if (kind == '#') id = name;
                else if (name != "*") type = name;
            }
            parts.Add(new Part(type, id, [.. classes], child));
            child = false;
        }
        return parts.Count == 0 || parts.Count > 20 ? null : [.. parts];
    }

    private static bool Matches(Part[] selector, List<(SvgNode Node, string[] Classes)> up, ref long work)
    {
        if (!Matches(selector[^1], up[0])) return false;
        if (selector.Length == 1) return true;
        // Which of the elements around can stand for the part looked at, part by part: never more than their product.
        var may = new bool[up.Count];
        may[0] = true;
        for (int part = selector.Length - 2; part >= 0; part--)
        {
            var next = new bool[up.Count];
            bool below = false, any = false;
            for (int i = 1; i < up.Count; i++)
            {
                below = selector[part + 1].Child ? may[i - 1] : below || may[i - 1];
                any |= next[i] = below && Matches(selector[part], up[i]);
            }
            work += up.Count;
            if (!any) return false;
            may = next;
        }
        return true;
    }

    private static bool Matches(Part part, (SvgNode Node, string[] Classes) at) =>
        (part.Type is null || part.Type == at.Node.Name) && (part.Id is null || part.Id == at.Node.Attribute("id")) && part.Classes.All(at.Classes.Contains);
}
