using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Arkki.Tests;

/// <summary>The words of the reference: XML comments as Markdown, with links to the types and members they name.</summary>
internal static partial class ApiReference
{
    /// <summary>Where every type and member stands: its page and the anchor GitHub gives its heading.</summary>
    private sealed class Places
    {
        private readonly Dictionary<string, (string Page, string Anchor)> _places = new(StringComparer.Ordinal);

        public static string Page(string ns) => "API-" + ns.Replace('.', '-');

        /// <summary>Walks a page's headings in the order <see cref="NamespacePage"/> writes them.</summary>
        public void Add(string ns, Type[] types, Dictionary<Type, List<Member>> members)
        {
            string page = Page(ns);
            var anchors = new HeadingAnchors();
            anchors.Next(ns);
            anchors.Next("Types");
            foreach (Type t in types)
            {
                string type = anchors.Next(TypeHeading(t));
                _places["T:" + DocId(t)] = (page, type);
                if (t.IsEnum)
                    foreach (string value in Enum.GetNames(t)) _places["F:" + DocId(t) + "." + value] = (page, type);
                foreach (var group in members[t].GroupBy(m => m.Group))
                {
                    string heading = anchors.Next(group.Key);
                    foreach (var named in group.GroupBy(m => m.Name))
                    {
                        if (group.Key != "Constructors") heading = anchors.Next(named.Key);
                        foreach (Member m in named) _places[m.Id] = (page, heading);
                    }
                }
            }
        }

        public string Anchor(string id) => _places[id].Anchor;

        /// <summary>A link target seen from a page, or null for what is not in the reference.</summary>
        public string? Link(string id, string ns) => !_places.TryGetValue(id, out var place) ? null
            : place.Page == Page(ns) ? "#" + place.Anchor : place.Page + "#" + place.Anchor;

        /// <summary>Whether several public methods have the name, so that it alone does not say which is meant.</summary>
        public bool IsOverloaded(string id)
        {
            string name = id.Split('(')[0] + "(";
            return _places.Keys.Count(k => k == name[..^1] || k.StartsWith(name, StringComparison.Ordinal)) > 1;
        }
    }

    /// <summary>Writes comments for one place of the reference: a page's table, a type's section or a member.</summary>
    private sealed class DocText(Places places, string ns, string? type, string? member = null)
    {
        public const string Missing = "*No documentation.*";

        public void Append(StringBuilder sb, XElement? doc, bool withParameters = true, bool parametersOnly = false)
        {
            int start = sb.Length;
            if (!parametersOnly && doc?.Element("summary") is { } summary) sb.Append(Text(summary)).Append("\n\n");
            if (withParameters && doc?.Elements("param").ToList() is { Count: > 0 } parameters)
            {
                foreach (XElement p in parameters) sb.Append($"- `{(string)p.Attribute("name")!}`: {Inline(Text(p))}\n");
                sb.Append('\n');
            }
            if (parametersOnly) return;
            if (sb.Length == start || doc?.Element("summary") is null) sb.Append(Missing).Append("\n\n");
            if (doc?.Element("returns") is { } returns) sb.Append("**Returns:** ").Append(Text(returns)).Append("\n\n");
            foreach (XElement e in doc?.Elements("exception") ?? [])
                sb.Append($"**Throws** {Cref((string)e.Attribute("cref")!)}: {Inline(Text(e))}\n\n");
            if (doc?.Element("remarks") is { } remarks) sb.Append(Text(remarks)).Append("\n\n");
        }

        /// <summary>One element as Markdown: references as links or code, paragraphs and code blocks kept.</summary>
        public string Text(XElement e)
        {
            var sb = new StringBuilder();
            foreach (XNode node in e.Nodes())
            {
                switch (node)
                {
                    case XText text:
                        sb.Append(Regex.Replace(text.Value, @"\s+", " "));
                        break;
                    case XElement x when x.Name == "see" || x.Name == "seealso":
                        if (x.Attribute("cref") is { } cref) sb.Append(Cref(cref.Value));
                        else if (x.Attribute("langword") is { } word) sb.Append('`').Append(word.Value).Append('`');
                        else if (x.Attribute("href") is { } href) sb.Append('<').Append(href.Value).Append('>');
                        break;
                    case XElement x when x.Name == "paramref" || x.Name == "typeparamref":
                        sb.Append('`').Append((string)x.Attribute("name")!).Append('`');
                        break;
                    case XElement x when x.Name == "c":
                        sb.Append('`').Append(x.Value).Append('`');
                        break;
                    case XElement x when x.Name == "para":
                        sb.Append("\n\n").Append(Text(x)).Append("\n\n");
                        break;
                    case XElement x when x.Name == "code":
                        sb.Append("\n\n```csharp\n").Append(Dedent(x.Value)).Append("\n```\n\n");
                        break;
                    case XElement x when x.Name == "list":
                        sb.Append("\n\n");
                        foreach (XElement item in x.Elements("item")) sb.Append("- ").Append(Text(item)).Append('\n');
                        sb.Append('\n');
                        break;
                    case XElement x:
                        sb.Append(Text(x));
                        break;
                }
            }
            // Only the words are tidied: the lines of a code block keep their indentation.
            return string.Concat(Regex.Split(sb.ToString(), @"(```csharp\n.*?\n```)", RegexOptions.Singleline).Select((part, i) => i % 2 == 1
                ? part
                : Regex.Replace(Regex.Replace(part, @"[ \t]*\n[ \t]*\n[\s]*", "\n\n"), "^ +(?=\\S)|(?<=\\n) +| +$", "", RegexOptions.None))).Trim();
        }

        /// <summary>What a cref names, as code; a link, unless the reader is already there.</summary>
        private string Cref(string cref)
        {
            string code = $"`{CrefName(cref)}`";
            string? link = places.Link(cref, ns);
            bool here = cref == type || (type is not null && link == places.Link(type, ns)) || (member is not null && link == places.Link(member, ns));
            return link is null || here ? code : $"[{code}]({link})";
        }

        /// <summary>The short name: "M:Arkki.Pdf.PdfPage.AddTextField(…)" becomes "PdfPage.AddTextField", and an overload keeps its parameters' types.</summary>
        private string CrefName(string cref)
        {
            string name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
            int paren = name.IndexOf('(');
            string parameters = paren >= 0 ? name[(paren + 1)..name.LastIndexOf(')')] : "";
            if (paren >= 0) name = name[..paren];
            name = Regex.Replace(name, @"`+\d+", "");
            string[] parts = name.Split('.');
            bool isMember = cref.Length > 2 && cref[1] == ':' && cref[0] is 'M' or 'P' or 'F' or 'E';
            string shown = isMember && parts.Length >= 2 ? parts[^2] + "." + parts[^1] : parts[^1];
            shown = shown.Replace("#ctor", "new");
            return cref.StartsWith("M:", StringComparison.Ordinal) && places.IsOverloaded(cref) ? $"{shown}({ShortTypes(parameters)})" : shown;
        }

        // "System.IO.Stream,System.Nullable{System.Double}" becomes "Stream, double?".
        private static string ShortTypes(string ids)
        {
            string types = Regex.Replace(ids, @"(?:\w+\.)*(\w+)", m => m.Groups[1].Value switch
            {
                "String" => "string", "Boolean" => "bool", "Byte" => "byte", "Int32" => "int", "Int64" => "long",
                "Double" => "double", "Char" => "char", "Object" => "object", var other => other,
            });
            types = Regex.Replace(types, @"Nullable\{([^{}]*)\}", "$1?");
            return types.Replace("@", "").Replace("{", "<").Replace("}", ">").Replace(",", ", ");
        }
    }

    private static string Dedent(string code)
    {
        string[] lines = code.Replace("\r\n", "\n").Split('\n');
        int start = 0, end = lines.Length;
        while (start < end && string.IsNullOrWhiteSpace(lines[start])) start++;
        while (end > start && string.IsNullOrWhiteSpace(lines[end - 1])) end--;
        lines = lines[start..end];
        int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..] : l.TrimStart()));
    }

    private static string Inline(string text) => text.Replace("\n\n", " ").Replace('\n', ' ');

    private static string FirstSentence(string text)
    {
        string first = text.Split("\n\n")[0];
        Match end = Regex.Match(first, @"(?<!\be\.g|\bi\.e)\. ");
        return end.Success ? first[..(end.Index + 1)] : first;
    }

    private static string Cell(string text) => Inline(text).Replace("|", "\\|");

    private static string Escape(string text) => text.Replace("<", "&lt;").Replace(">", "&gt;");
}
