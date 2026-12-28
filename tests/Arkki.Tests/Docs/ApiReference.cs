using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;

namespace Arkki.Tests;

/// <summary>
/// Writes the API reference pages of the wiki (<c>docs/wiki/API-*.md</c>) from the public types of the packages
/// and their XML documentation, so the reference lists every public member and says what its own comment says. The
/// test compares the pages with what the code gives; <c>dotnet run --project tests/Arkki.Tests -- --api-docs</c>
/// writes them after a change.
/// </summary>
internal static partial class ApiReference
{
    private static readonly Assembly[] Assemblies = [typeof(Arkki.Pdf.PdfDocument).Assembly, typeof(Arkki.Pdf.Invoicing.InvoiceXml).Assembly, typeof(Arkki.Pdf.Signing.PdfSigner).Assembly];

    /// <summary>A longer signature is written with one parameter to a line: a wiki page is about this wide.</summary>
    private const int SignatureWidth = 100;

    private static string WikiDir => Path.Combine(TestData.Root, "docs", "wiki");

    /// <summary>One member of a type: its overloads share the name, and with it the heading.</summary>
    private sealed record Member(string Group, string Name, string Signature, string Id, XElement? Doc);

    /// <summary>Every page, by file name, as the code gives them now.</summary>
    public static SortedDictionary<string, string> Pages()
    {
        var docs = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (Assembly a in Assemblies)
        {
            string xml = Path.ChangeExtension(a.Location, ".xml");
            foreach (XElement m in XDocument.Load(xml).Descendants("member")) docs[(string)m.Attribute("name")!] = m;
        }

        (string Namespace, Type[] Types)[] namespaces = [.. Assemblies.SelectMany(a => a.GetExportedTypes())
            .GroupBy(t => t.Namespace!)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.OrderBy(t => TypeName(t), StringComparer.Ordinal).ToArray()))];

        // The places of all types and members come first, because the text of one page links to the others.
        var members = new Dictionary<Type, List<Member>>();
        var places = new Places();
        foreach (var (ns, types) in namespaces)
        {
            foreach (Type t in types) members[t] = Members(t, docs);
            places.Add(ns, types, members);
        }

        var pages = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var index = new StringBuilder();
        index.Append("# API reference\n\n");
        index.Append("Every public type and member of `Arkki.Pdf`, `Arkki.Pdf.Signing` and `Arkki.Pdf.Invoicing`, with the documentation that ships in the packages. ");
        index.Append("The pages are generated from the code (`dotnet run --project tests/Arkki.Tests -- --api-docs`) and a test keeps them in step with it, ");
        index.Append("so no member is missing and every signature is current. For explanations and examples, start from the guides in the sidebar.\n\n");
        index.Append("| Namespace | Package | Types | What it holds |\n|---|---|---|---|\n");
        foreach (var (ns, types) in namespaces)
        {
            pages[Places.Page(ns) + ".md"] = NamespacePage(ns, types, members, docs, places);
            string package = types[0].Assembly.GetName().Name!;
            // Not [[text|page]]: in a table its bar ends the cell.
            index.Append($"| [{ns}]({Places.Page(ns)}) | `{package}` | {types.Length} | {NamespaceBlurb(ns)} |\n");
        }
        pages["API-Reference.md"] = index.ToString();
        return pages;
    }

    private static string NamespaceBlurb(string ns) => ns switch
    {
        "Arkki.Pdf" => "Documents and pages, the canvas, colours, images, page graphics, forms, tagged PDF, PDF/A, redaction, encryption",
        "Arkki.Pdf.Barcodes" => "Code 128, EAN-13, ITF-14, QR Code, Data Matrix and PDF417",
        "Arkki.Pdf.Fonts" => "TrueType and OpenType fonts",
        "Arkki.Pdf.Invoicing" => "E-invoices: Finvoice, Peppol BIS, XRechnung and Factur-X, written, read, checked and printed",
        "Arkki.Pdf.Layout" => "The layout engine: text, tables, containers, pagination, templates",
        "Arkki.Pdf.Reading" => "Reading existing files: text, fields, bookmarks, attachments and more",
        "Arkki.Pdf.Signing" => "PAdES signatures and their verification",
        _ => throw new InvalidOperationException($"Say in NamespaceBlurb what {ns} holds."),
    };

    private static string NamespacePage(string ns, Type[] types, Dictionary<Type, List<Member>> members, Dictionary<string, XElement> docs, Places places)
    {
        var sb = new StringBuilder();
        var top = new DocText(places, ns, null);
        sb.Append($"# {ns}\n\n");
        sb.Append($"Generated from the code; see [[API Reference]] for the other namespaces. `using {ns};`\n\n");
        sb.Append("## Types\n\n| Type | Kind | Summary |\n|---|---|---|\n");
        foreach (Type t in types)
        {
            string summary = docs.GetValueOrDefault("T:" + DocId(t))?.Element("summary") is { } s ? top.Text(s) : "";
            sb.Append($"| [{Escape(TypeName(t))}](#{places.Anchor("T:" + DocId(t))}) | {Kind(t)} | {Cell(FirstSentence(summary))} |\n");
        }
        sb.Append('\n');
        foreach (Type t in types) TypeSection(sb, t, members[t], docs, places);
        return sb.ToString().TrimEnd('\n') + "\n";
    }

    private static void TypeSection(StringBuilder sb, Type t, List<Member> members, Dictionary<string, XElement> docs, Places places)
    {
        string typeId = "T:" + DocId(t);
        bool flags = t.IsEnum && t.IsDefined(typeof(FlagsAttribute));
        sb.Append($"## {Escape(TypeHeading(t))}\n\n");
        sb.Append("```csharp\n").Append(flags ? "[Flags]\n" : "").Append(Declaration(t)).Append("\n```\n\n");
        XElement? doc = docs.GetValueOrDefault(typeId);
        // A primary constructor has the type's own comment: its parameters are told there, the rest here.
        bool primary = members.Any(m => IsPrimary(m, doc));
        var text = new DocText(places, t.Namespace!, typeId);
        text.Append(sb, doc, withParameters: !primary);

        if (t.IsEnum)
        {
            sb.Append(flags ? "| Value | Number | Meaning |\n|---|---|---|\n" : "| Value | Meaning |\n|---|---|\n");
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                string meaning = docs.GetValueOrDefault("F:" + DocId(t) + "." + f.Name)?.Element("summary") is { } s ? Cell(text.Text(s)) : "";
                sb.Append($"| `{f.Name}` | {(flags ? $"{f.GetRawConstantValue()} | " : "")}{meaning} |\n");
            }
            sb.Append("\n[All types](#types)\n\n");
            return;
        }

        string[] links = [.. members.Where(m => m.Group != "Constructors").DistinctBy(m => (m.Group, m.Name))
            .Select(m => $"[`{m.Name}`](#{places.Anchor(m.Id)})")];
        sb.Append("[All types](#types)").Append(links.Length > 3 ? " · Members: " + string.Join(", ", links) : "").Append("\n\n");

        foreach (var group in members.GroupBy(m => m.Group))
        {
            sb.Append($"### {group.Key}\n\n");
            foreach (var named in group.GroupBy(m => m.Name))
            {
                if (group.Key != "Constructors") sb.Append($"#### `{named.Key}`\n\n");
                foreach (Member m in named)
                {
                    sb.Append("```csharp\n").Append(m.Signature).Append("\n```\n\n");
                    new DocText(places, t.Namespace!, typeId, m.Id).Append(sb, m.Doc, parametersOnly: IsPrimary(m, doc));
                }
            }
        }
    }

    private static bool IsPrimary(Member m, XElement? type) => m.Group == "Constructors" && type is not null && m.Doc is not null
        && type.Elements().Select(e => e.ToString()).SequenceEqual(m.Doc.Elements().Select(e => e.ToString()));

    private static string TypeHeading(Type t) => $"{TypeName(t)} {Kind(t)}";

    /// <summary>The members a type declares, in the order the page lists them.</summary>
    private static List<Member> Members(Type t, Dictionary<string, XElement> docs)
    {
        const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var members = new List<Member>();
        if (t.IsEnum) return members;
        XElement? typeDoc = docs.GetValueOrDefault("T:" + DocId(t));
        foreach (ConstructorInfo c in t.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            // A record struct's copy and parameterless constructors, and a class's implicit one, need no words.
            string id = "M:" + DocId(t) + ".#ctor" + ParameterIds(c);
            if (!docs.ContainsKey(id) && (c.GetParameters().Length == 0 || c.GetParameters() is [{ } only] && only.ParameterType == t)) continue;
            string name = TypeName(t, bare: true);
            members.Add(new("Constructors", name, Call(name, c), id, docs.GetValueOrDefault(id)));
        }
        foreach (PropertyInfo p in t.GetProperties(Own))
        {
            if (p.GetMethod is not { IsPublic: true } && p.SetMethod is not { IsPublic: true }) continue;
            if (IsRecordNoise(t, p.Name)) continue;
            bool indexer = p.GetIndexParameters().Length > 0;
            string accessors = Accessor(t, p.GetMethod, "get") + Accessor(t, p.SetMethod, IsInit(p) ? "init" : "set");
            string written = indexer ? $"this[{Parameters(p.GetIndexParameters())}]" : p.Name;
            string id = "P:" + DocId(t) + "." + (indexer ? "Item" + ParameterIds(p.GetIndexParameters()) : p.Name);
            string modifiers = Modifiers(t, p.GetMethod ?? p.SetMethod!) + (p.IsDefined(typeof(RequiredMemberAttribute)) ? "required " : "");
            // A positional record's property is described by the record's own <param> of the same name.
            XElement? doc = Inherited(t, p.GetMethod ?? p.SetMethod!, docs.GetValueOrDefault(id), docs, property: p.Name);
            if (doc is null && typeDoc?.Elements("param").FirstOrDefault(e => (string?)e.Attribute("name") == p.Name) is { } param)
                doc = new XElement("member", new XElement("summary", param.Nodes()));
            members.Add(new("Properties", indexer ? "this[]" : p.Name, $"{modifiers}{Friendly(p.PropertyType, p)} {written} {{ {accessors}}}", id, doc));
        }
        foreach (FieldInfo f in t.GetFields(Own))
        {
            string id = "F:" + DocId(t) + "." + f.Name;
            string value = f.IsLiteral ? " = " + Default(f.GetRawConstantValue(), f.FieldType) : "";
            string modifiers = f.IsLiteral ? "const " : (f.IsStatic ? "static " : "") + (f.IsInitOnly ? "readonly " : "");
            members.Add(new("Fields", f.Name, $"{modifiers}{Friendly(f.FieldType, f)} {f.Name}{value}", id, docs.GetValueOrDefault(id)));
        }
        foreach (EventInfo e in t.GetEvents(Own))
        {
            string id = "E:" + DocId(t) + "." + e.Name;
            members.Add(new("Events", e.Name, $"event {Friendly(e.EventHandlerType!)} {e.Name}", id, docs.GetValueOrDefault(id)));
        }
        foreach (MethodInfo m in t.GetMethods(Own))
        {
            if (m.IsSpecialName && !m.Name.StartsWith("op_", StringComparison.Ordinal)) continue;
            // What the compiler writes for a record (equality, ToString, Deconstruct) works as for every record.
            if (m.IsDefined(typeof(CompilerGeneratedAttribute))) continue;
            if (IsRecordNoise(t, m.Name)) continue;
            string id = MethodId(m);
            string type = Friendly(m.ReturnType, m.ReturnParameter);
            string generic = m.IsGenericMethodDefinition ? "<" + string.Join(", ", m.GetGenericArguments().Select(a => a.Name)) + ">" : "";
            (string name, string head) = m.Name switch
            {
                "op_Implicit" or "op_Explicit" => ($"{Operator(m.Name)} operator {type}", $"{Operator(m.Name)} operator {type}"),
                _ when m.Name.StartsWith("op_", StringComparison.Ordinal) => ($"operator {Operator(m.Name)}", $"{type} operator {Operator(m.Name)}"),
                _ => (m.Name, $"{type} {m.Name}{generic}"),
            };
            members.Add(new("Methods", name, Call(Modifiers(t, m) + head, m), id, Inherited(t, m, docs.GetValueOrDefault(id), docs)));
        }
        return [.. members.GroupBy(m => m.Group).SelectMany(g => g.OrderBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.Signature, StringComparer.Ordinal))];
    }

    /// <summary>The comment of a member; for one that says only <c>inheritdoc</c>, that of the member it overrides or implements.</summary>
    private static XElement? Inherited(Type t, MethodInfo m, XElement? doc, Dictionary<string, XElement> docs, string? property = null)
    {
        if (doc?.Element("inheritdoc") is null) return doc;
        var sources = new List<MethodInfo>();
        if (m.GetBaseDefinition() is { } definition && definition != m) sources.Add(definition);
        foreach (Type i in t.IsInterface ? [] : t.GetInterfaces())
        {
            InterfaceMapping map = t.GetInterfaceMap(i);
            int at = Array.IndexOf(map.TargetMethods, m);
            if (at >= 0) sources.Add(map.InterfaceMethods[at]);
        }
        return sources.Select(s => docs.GetValueOrDefault(property is null ? MethodId(s) : $"P:{DocId(s.DeclaringType!)}.{property}")).FirstOrDefault(d => d is not null);
    }

    // A record's compiler-made members (EqualityContract, Deconstruct, <Clone>$, PrintMembers) are not part of what a user writes.
    private static bool IsRecordNoise(Type t, string name) =>
        name is "EqualityContract" or "<Clone>$" or "PrintMembers" || (name == "Deconstruct" && t.GetMethod("<Clone>$") is not null)
        || (name == "Deconstruct" && t.IsValueType && t.GetMethods().Any(m => m.Name == "PrintMembers"));

    private static bool IsInit(PropertyInfo p) =>
        p.SetMethod?.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit") == true;

    /// <summary>Writes the pages into the wiki folder, removing reference pages of namespaces that are gone.</summary>
    public static void Write()
    {
        SortedDictionary<string, string> pages = Pages();
        foreach (string old in Directory.GetFiles(WikiDir, "API-*.md"))
            if (!pages.ContainsKey(Path.GetFileName(old))) File.Delete(old);
        foreach (var (name, text) in pages) File.WriteAllText(Path.Combine(WikiDir, name), text);
        Console.WriteLine($"Wrote {pages.Count} API reference pages to {WikiDir}.");
    }

    /// <summary>The test: the committed pages are what the code gives, and every member on them says something.</summary>
    public static void Run()
    {
        SortedDictionary<string, string> pages = Pages();
        foreach (var (name, text) in pages)
        {
            string path = Path.Combine(WikiDir, name);
            string? committed = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n") : null;
            Assert.Check($"API reference {name} is up to date (run the tests with --api-docs)", committed == text);
            Assert.Check($"API reference {name}: every type and member has a text", !text.Contains(DocText.Missing, StringComparison.Ordinal));
        }
        foreach (string page in Directory.GetFiles(WikiDir, "API-*.md"))
            Assert.Check($"API reference {Path.GetFileName(page)} belongs to a namespace", pages.ContainsKey(Path.GetFileName(page)));
    }
}
