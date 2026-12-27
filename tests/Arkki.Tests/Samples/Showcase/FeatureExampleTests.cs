using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Signing;
using Arkki.Samples.Showcase;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Every public member of the library is used by a sample: a feature nobody can see in use is hard to find, and its
/// first real use is where the faults come out. The compiled samples say what they call, so nothing is listed by hand.
/// </summary>
internal static class FeatureExampleTests
{
    /// <summary>Members that need no example, each with the reason. An entry that a sample has begun to use is removed.</summary>
    private static readonly Dictionary<string, string> Exempt = new()
    {
        ["FieldElement.Name"] = "tells what the maker knows",
        ["FlowMeasure.ctor"] = "made by the library",
        ["ImageCrop.IsNone"] = "tells what the maker knows",
        ["Len.IsAuto"] = "tells what the maker knows",
        ["Len.ctor"] = "made by Len.Pt, Len.Star and Len.Auto",
        ["InvoiceIssue.ctor"] = "made by the library",
        ["InvoiceTotals.ctor"] = "made by the library",
        ["PdfForm.ctor"] = "a document makes its form",
        ["PdfInfo.ctor"] = "a document makes its information",
        ["PdfOutline.ctor"] = "a document makes its outline",
        ["PdfPasswordException.ctor"] = "thrown by the reader",
        ["PdfRectangle.ctor"] = "made by the library",
        ["TablePart.ctor"] = "made by the library",
        ["VatSubtotal.ctor"] = "made by the library",
    };

    public static void Run()
    {
        HashSet<string> used = [];
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "Arkki.Samples.*.dll")) used.UnionWith(References(file));
        Check("the samples were found and call the library", used.Contains("PdfDocument.AddPage") && used.Contains("PdfSigner.Sign"), $"{used.Count} members");

        string[] all = [.. Members(typeof(PdfDocument).Assembly).Concat(Members(typeof(PdfSigner).Assembly)).Concat(Members(typeof(InvoiceXml).Assembly)).Distinct().Order(StringComparer.Ordinal)];
        string[] without = [.. all.Where(m => !used.Contains(m) && !Exempt.ContainsKey(m))];
        Check($"each of the {all.Length} public members has an example in samples/", without.Length == 0, string.Join(", ", without));
        string[] stale = [.. Exempt.Keys.Where(m => used.Contains(m) || !all.Contains(m))];
        Check("every exemption is still needed", stale.Length == 0, string.Join(", ", stale));
    }

    /// <summary>Methods, constructors and properties a person can call, by type and name; overloads count as one.</summary>
    private static IEnumerable<string> Members(Assembly library)
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (Type type in library.GetExportedTypes())
        {
            // The values of an enumeration are compiled into numbers and cannot be found; an interface is implemented, not called.
            if (type.IsEnum || type.IsInterface) continue;
            bool record = type.GetMethod("<Clone>$") is not null || type.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;
            // A property that a constructor sets has its example where the object is made.
            HashSet<string> given = [.. type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.Name!), .. MadeBy(type)];
            HashSet<MethodInfo> implemented = type.IsAbstract ? [] : [.. type.GetInterfaces().Where(i => i.Assembly == library).SelectMany(i => type.GetInterfaceMap(i).TargetMethods)];
            foreach (MemberInfo m in type.GetMembers(Declared))
            {
                if (m.GetCustomAttribute<ObsoleteAttribute>() is not null) continue;
                if (m is PropertyInfo p && p.Name != "EqualityContract" && !given.Contains(p.Name, StringComparer.OrdinalIgnoreCase)) yield return $"{type.Name}.{p.Name}";
                if (m is ConstructorInfo { IsStatic: false } && !MadeBy(type).Any()) yield return $"{type.Name}.ctor";
                // An override is used through the method it overrides, and an implementation through its interface.
                if (m is MethodInfo { IsSpecialName: false } method && method.GetBaseDefinition() == method && !implemented.Contains(method) && method.Name is not ("ToString" or "Equals" or "GetHashCode" or "<Clone>$")
                    && !(record && method.Name == "Deconstruct")) yield return $"{type.Name}.{method.Name}";
            }
        }
    }

    /// <summary>What the extension methods that make an element take: <c>e.Padding(4)</c> is how a box is made.</summary>
    private static IEnumerable<string> MadeBy(Type type) => typeof(Pdf.Layout.ElementExtensions).GetMethods()
        .Where(m => m.ReturnType == type).SelectMany(m => m.GetParameters()).Select(p => p.Name == "e" ? "Child" : p.Name!);

    /// <summary>What a compiled assembly calls in others.</summary>
    private static IEnumerable<string> References(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        MetadataReader md = pe.GetMetadataReader();
        foreach (MemberReferenceHandle handle in md.MemberReferences)
        {
            MemberReference member = md.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference) continue;
            string type = md.GetString(md.GetTypeReference((TypeReferenceHandle)member.Parent).Name), name = md.GetString(member.Name);
            yield return $"{type}.{(name is ".ctor" ? "ctor" : name.StartsWith("get_", StringComparison.Ordinal) || name.StartsWith("set_", StringComparison.Ordinal) ? name[4..] : name)}";
        }
    }
}
