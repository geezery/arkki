using System.Globalization;
using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// The names the structure of one document shares: types that a role map explains, classes of attributes and the ids of
/// elements. Files that are put together may use one name for different things, and the later one then gets another.
/// </summary>
internal sealed class StructureNames
{
    private readonly SortedDictionary<string, string?> _roles = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, string> _classes = new(StringComparer.Ordinal);
    private readonly SortedDictionary<byte[], int> _ids = new(Comparer<byte[]>.Create((a, b) => a.AsSpan().SequenceCompareTo(b)));
    private readonly SortedSet<string> _namespaces = new(StringComparer.Ordinal);

    /// <summary>The name for a type: mapped to <paramref name="role"/>, or null for one that is no other.</summary>
    public string Type(string name, string? role) => Free(_roles, name, role);

    /// <summary>The name for a class of attributes with this body.</summary>
    public string Class(string name, string body) => Free(_classes, name, body);

    private static string Free<T>(SortedDictionary<string, T> known, string name, T meaning)
    {
        string free = name;
        for (int n = 2; known.TryGetValue(free, out T? other); n++)
        {
            if (Equals(other, meaning)) return free;
            free = name + "-" + n.ToString(CultureInfo.InvariantCulture);
        }
        known.Add(free, meaning);
        return free;
    }

    /// <summary>Notes an element's id, and returns it or, when it is taken or <paramref name="replace"/> is set, another.</summary>
    public byte[] Id(byte[] id, bool replace)
    {
        byte[] free = replace ? Numbered([], _ids.Count + 1) : id;
        for (int n = 2; !_ids.TryAdd(free, 0); n++) free = Numbered(replace ? free : [.. id, (byte)'-'], n);
        return free;

        static byte[] Numbered(byte[] name, int n) => [.. name, .. Encoding.ASCII.GetBytes(n.ToString(CultureInfo.InvariantCulture))];
    }

    /// <summary>Tells which element has an id.</summary>
    public void Owner(byte[] id, int element) => _ids[id] = element;

    public void Namespace(string reference) => _namespaces.Add(reference);

    /// <summary>The entries of the tree's root that explain the names.</summary>
    public void WriteEntries(ByteBuf b, PdfWriter writer)
    {
        if (_roles.Values.Any(r => r is not null))
        {
            b.Ascii(" /RoleMap <<");
            foreach (var (name, role) in _roles) if (role is not null) b.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(name)).Ascii(" /").Bytes(Encoding.Latin1.GetBytes(role));
            b.Ascii(" >>");
        }
        if (_classes.Count > 0)
        {
            b.Ascii(" /ClassMap <<");
            foreach (var (name, body) in _classes) b.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(name)).Sp().Bytes(Encoding.Latin1.GetBytes(body));
            b.Ascii(" >>");
        }
        if (_ids.Values.Any(e => e > 0))
        {
            int id = writer.Reserve();
            var tree = new ByteBuf(256);
            tree.Ascii("<< /Names [");
            foreach (var (name, element) in _ids)
            {
                if (element == 0) continue;
                PdfSerializer.WriteString(tree, name, hex: false);
                tree.Sp().Int(element).Ascii(" 0 R ");
            }
            tree.Ascii("] >>");
            writer.WriteObject(id, tree);
            b.Ascii(" /IDTree ").Int(id).Ascii(" 0 R");
        }
        if (_namespaces.Count > 0) b.Ascii(" /Namespaces [").Ascii(string.Join(' ', _namespaces)).Ascii("]");
    }
}
