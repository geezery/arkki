using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Arkki.Tests;

/// <summary>
/// Writes the API reference pages of the wiki (<c>docs/wiki/API-*.md</c>) from the public types of the two packages
/// and their XML documentation, so the reference lists every public member and says what its own comment says. The
/// test compares the pages with what the code gives; <c>dotnet run --project tests/Arkki.Tests -- --api-docs</c>
/// writes them after a change.
/// </summary>
internal static partial class ApiReference
{
    private static readonly Assembly[] Assemblies = [typeof(Arkki.Pdf.PdfDocument).Assembly, typeof(Arkki.Pdf.Signing.PdfSigner).Assembly];

    private static string WikiDir => Path.Combine(TestData.Root, "docs", "wiki");

    /// <summary>Every page, by file name, as the code gives them now.</summary>
    public static SortedDictionary<string, string> Pages()
    {
        var docs = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (Assembly a in Assemblies)
        {
            string xml = Path.ChangeExtension(a.Location, ".xml");
            foreach (XElement m in XDocument.Load(xml).Descendants("member")) docs[(string)m.Attribute("name")!] = m;
        }

        var byNamespace = Assemblies.SelectMany(a => a.GetExportedTypes())
            .GroupBy(t => t.Namespace!)
            .OrderBy(g => g.Key, StringComparer.Ordinal);
        var pages = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var index = new StringBuilder();
        index.Append("# API reference\n\n");
        index.Append("Every public type and member of `Arkki.Pdf` and `Arkki.Pdf.Signing`, with the documentation that ships in the packages. ");
        index.Append("The pages are generated from the code (`dotnet run --project tests/Arkki.Tests -- --api-docs`) and a test keeps them in step with it, ");
        index.Append("so nothing here can be out of date. For explanations and examples, start from the guides in the sidebar.\n\n");
        index.Append("| Namespace | Package | Types | What it holds |\n|---|---|---|---|\n");
        foreach (var group in byNamespace)
        {
            string page = "API-" + group.Key.Replace('.', '-');
            Type[] types = [.. group.OrderBy(t => TypeName(t), StringComparer.Ordinal)];
            pages[page + ".md"] = NamespacePage(group.Key, types, docs);
            string package = types[0].Assembly.GetName().Name!;
            // Not [[text|page]]: in a table its bar ends the cell.
            index.Append($"| [{group.Key}]({page}) | `{package}` | {types.Length} | {NamespaceBlurb(group.Key)} |\n");
        }
        pages["API-Reference.md"] = index.ToString();
        return pages;
    }

    private static string NamespaceBlurb(string ns) => ns switch
    {
        "Arkki.Pdf" => "Documents and pages, the canvas, colours, images, page graphics, forms, encryption",
        "Arkki.Pdf.Barcodes" => "Code 128, EAN-13, ITF-14, QR Code, Data Matrix and PDF417",
        "Arkki.Pdf.Fonts" => "TrueType and OpenType fonts",
        "Arkki.Pdf.Layout" => "The layout engine: text, tables, containers, pagination, templates",
        "Arkki.Pdf.Reading" => "Reading existing files: text, fields, bookmarks, attachments and more",
        "Arkki.Pdf.Security" => "Encryption settings",
        "Arkki.Pdf.Signing" => "PAdES signatures and their verification",
        _ => "",
    };

    private static string NamespacePage(string ns, Type[] types, Dictionary<string, XElement> docs)
    {
        var sb = new StringBuilder();
        sb.Append($"# {ns}\n\n");
        sb.Append($"Generated from the code; see [[API Reference]] for the other namespaces. `using {ns};`\n\n");
        sb.Append("| Type | Kind | Summary |\n|---|---|---|\n");
        foreach (Type t in types) sb.Append($"| [{Escape(TypeName(t))}](#{Anchor(TypeName(t) + " " + Kind(t))}) | {Kind(t)} | {Cell(FirstSentence(Summary(docs, "T:" + DocId(t))))} |\n");
        sb.Append('\n');
        foreach (Type t in types) TypeSection(sb, t, docs);
        return sb.ToString().TrimEnd('\n') + "\n";
    }

    private static void TypeSection(StringBuilder sb, Type t, Dictionary<string, XElement> docs)
    {
        sb.Append($"## {TypeName(t)} {Kind(t)}\n\n");
        sb.Append("```csharp\n").Append(Declaration(t)).Append("\n```\n\n");
        XElement? doc = docs.GetValueOrDefault("T:" + DocId(t));
        AppendDoc(sb, doc, t.IsEnum ? null : t);

        if (t.IsEnum)
        {
            sb.Append("| Value | Meaning |\n|---|---|\n");
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
                sb.Append($"| `{f.Name}` | {Cell(Summary(docs, "F:" + DocId(t) + "." + f.Name))} |\n");
            sb.Append('\n');
            return;
        }

        const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var members = new List<(string Group, string Signature, string Id)>();
        foreach (ConstructorInfo c in t.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            // A record struct's copy and parameterless constructors, and a class's implicit one, need no words.
            string id = "M:" + DocId(t) + ".#ctor" + ParameterIds(c);
            if (!docs.ContainsKey(id) && (c.GetParameters().Length == 0 || c.GetParameters() is [{ } only] && only.ParameterType == t)) continue;
            members.Add(("Constructors", $"{TypeName(t, bare: true)}({Parameters(c)})", id));
        }
        foreach (PropertyInfo p in t.GetProperties(Own))
        {
            if (p.GetMethod is not { IsPublic: true } && p.SetMethod is not { IsPublic: true }) continue;
            if (IsRecordNoise(t, p.Name)) continue;
            string accessors = (p.GetMethod?.IsPublic == true ? "get; " : "") + (p.SetMethod?.IsPublic == true ? (IsInit(p) ? "init; " : "set; ") : "");
            string name = p.GetIndexParameters().Length > 0 ? $"this[{Parameters(p.GetIndexParameters())}]" : p.Name;
            string id = "P:" + DocId(t) + "." + (p.GetIndexParameters().Length > 0 ? "Item" + ParameterIds(p.GetIndexParameters()) : p.Name);
            members.Add(("Properties", $"{(p.GetMethod?.IsStatic == true ? "static " : "")}{Friendly(p.PropertyType, p)} {name} {{ {accessors}}}", id));
        }
        foreach (FieldInfo f in t.GetFields(Own))
            members.Add(("Fields", $"{(f.IsLiteral ? "const " : f.IsStatic ? "static readonly " : "")}{Friendly(f.FieldType, f)} {f.Name}", "F:" + DocId(t) + "." + f.Name));
        foreach (EventInfo e in t.GetEvents(Own))
            members.Add(("Events", $"event {Friendly(e.EventHandlerType!)} {e.Name}", "E:" + DocId(t) + "." + e.Name));
        foreach (MethodInfo m in t.GetMethods(Own))
        {
            if (m.IsSpecialName && !m.Name.StartsWith("op_", StringComparison.Ordinal)) continue;
            // What the compiler writes for a record (equality, ToString, Deconstruct) works as for every record.
            if (m.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute))) continue;
            if (IsRecordNoise(t, m.Name)) continue;
            string generic = m.IsGenericMethodDefinition ? "<" + string.Join(", ", m.GetGenericArguments().Select(a => a.Name)) + ">" : "";
            string id = "M:" + DocId(t) + "." + m.Name + (m.IsGenericMethodDefinition ? "``" + m.GetGenericArguments().Length : "") + ParameterIds(m);
            if (m.Name is "op_Implicit" or "op_Explicit") id += "~" + TypeId(m.ReturnType);
            string name = m.Name.StartsWith("op_", StringComparison.Ordinal) ? "operator " + Operator(m.Name) : m.Name;
            members.Add(("Methods", $"{(m.IsStatic ? "static " : "")}{Friendly(m.ReturnType, m.ReturnParameter)} {name}{generic}({Parameters(m)})", id));
        }

        foreach (var group in members.GroupBy(m => m.Group))
        {
            sb.Append($"### {group.Key}\n\n");
            foreach (var (_, signature, id) in group.OrderBy(m => MemberName(m.Signature), StringComparer.Ordinal).ThenBy(m => m.Signature, StringComparer.Ordinal))
            {
                sb.Append("```csharp\n").Append(signature).Append("\n```\n\n");
                XElement? own = docs.GetValueOrDefault(id);
                // A positional record's property is described by the record's own <param> of the same name.
                if (own is null && id.StartsWith("P:", StringComparison.Ordinal) && doc?.Elements("param")
                        .FirstOrDefault(p => (string?)p.Attribute("name") == id[(id.LastIndexOf('.') + 1)..]) is { } param)
                    own = new XElement("member", new XElement("summary", param.Nodes()));
                AppendDoc(sb, own, null);
            }
        }
    }

    // A record's compiler-made members (EqualityContract, Deconstruct, <Clone>$, PrintMembers) are not part of what a user writes.
    private static bool IsRecordNoise(Type t, string name) =>
        name is "EqualityContract" or "<Clone>$" or "PrintMembers" || (name == "Deconstruct" && t.GetMethod("<Clone>$") is not null)
        || (name == "Deconstruct" && t.IsValueType && t.GetMethods().Any(m => m.Name == "PrintMembers"));

    /// <summary>The member's name in a signature, for sorting: the word before the parameters or the braces.</summary>
    private static string MemberName(string signature)
    {
        int end = signature.IndexOfAny(['(', '{']);
        string head = (end < 0 ? signature : signature[..end]).TrimEnd();
        int generic = head.LastIndexOf('<');
        if (generic > 0 && head.EndsWith('>') && !head.Contains(' ', StringComparison.Ordinal)) head = head[..generic];
        return head[(head.LastIndexOf(' ') + 1)..];
    }

    private static bool IsInit(PropertyInfo p) =>
        p.SetMethod?.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit") == true;

    private static void AppendDoc(StringBuilder sb, XElement? doc, Type? type)
    {
        if (doc is null)
        {
            sb.Append("*No documentation.*\n\n");
            return;
        }
        if (doc.Element("summary") is { } summary) sb.Append(Text(summary)).Append("\n\n");
        var parameters = doc.Elements("param").ToList();
        if (parameters.Count > 0)
        {
            foreach (XElement p in parameters) sb.Append($"- `{(string)p.Attribute("name")!}`: {Inline(Text(p))}\n");
            sb.Append('\n');
        }
        if (doc.Element("returns") is { } returns) sb.Append("**Returns:** ").Append(Text(returns)).Append("\n\n");
        foreach (XElement e in doc.Elements("exception"))
            sb.Append($"**Throws** `{CrefName((string)e.Attribute("cref")!)}`: {Inline(Text(e))}\n\n");
        if (doc.Element("remarks") is { } remarks) sb.Append(Text(remarks)).Append("\n\n");
    }

    private static string Summary(Dictionary<string, XElement> docs, string id) =>
        docs.TryGetValue(id, out XElement? m) && m.Element("summary") is { } s ? Text(s) : "";

    /// <summary>The documentation of one element as Markdown: references as code, paragraphs and code blocks kept.</summary>
    private static string Text(XElement e)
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
                    if (x.Attribute("cref") is { } cref) sb.Append('`').Append(CrefName(cref.Value)).Append('`');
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
                    sb.Append("\n\n").Append(Text(x).Trim()).Append("\n\n");
                    break;
                case XElement x when x.Name == "code":
                    sb.Append("\n\n```csharp\n").Append(Dedent(x.Value)).Append("\n```\n\n");
                    break;
                case XElement x when x.Name == "list":
                    sb.Append("\n\n");
                    foreach (XElement item in x.Elements("item")) sb.Append("- ").Append(Text(item).Trim()).Append('\n');
                    sb.Append('\n');
                    break;
                case XElement x:
                    sb.Append(Text(x));
                    break;
            }
        }
        string result = Regex.Replace(sb.ToString(), @"[ \t]*\n[ \t]*\n[\s]*", "\n\n");
        return Regex.Replace(result, "^ +| +$", "", RegexOptions.Multiline).Trim();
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
        int dot = first.IndexOf(". ", StringComparison.Ordinal);
        return dot > 0 ? first[..(dot + 1)] : first;
    }

    private static string Cell(string text) => Inline(text).Replace("|", "\\|");

    private static string Escape(string text) => text.Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>The anchor GitHub gives a heading: lower case, letters, digits, spaces as hyphens.</summary>
    private static string Anchor(string heading) =>
        Regex.Replace(heading.ToLowerInvariant(), @"[^\p{L}\p{N} _-]", "").Replace(' ', '-');

    /// <summary>The short name a cref points at: "M:Arkki.Pdf.PdfPage.AddTextField(…)" becomes "PdfPage.AddTextField".</summary>
    private static string CrefName(string cref)
    {
        string name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
        int paren = name.IndexOf('(');
        if (paren >= 0) name = name[..paren];
        name = Regex.Replace(name, @"`+\d+", "");
        string[] parts = name.Split('.');
        bool member = cref.StartsWith("M:", StringComparison.Ordinal) || cref.StartsWith("P:", StringComparison.Ordinal)
            || cref.StartsWith("F:", StringComparison.Ordinal) || cref.StartsWith("E:", StringComparison.Ordinal);
        string shown = member && parts.Length >= 2 ? parts[^2] + "." + parts[^1] : parts[^1];
        return shown.Replace("#ctor", "new");
    }

    private static string Operator(string name) => name switch
    {
        "op_Equality" => "==", "op_Inequality" => "!=", "op_Implicit" => "implicit", "op_Explicit" => "explicit",
        "op_Addition" => "+", "op_Subtraction" => "-", "op_Multiply" => "*", "op_Division" => "/",
        "op_LessThan" => "<", "op_GreaterThan" => ">", "op_LessThanOrEqual" => "<=", "op_GreaterThanOrEqual" => ">=",
        _ => name,
    };
}
