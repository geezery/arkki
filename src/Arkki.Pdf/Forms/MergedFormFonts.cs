using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// The names the fonts of merged forms get in the one /DR the merged document has. Two forms may use one name for
/// different fonts; the font of the later form then gets a new name, and its fields' /DA, which name the font typed text
/// is drawn in, are rewritten to the new name. A name used again for the same font is kept: the font is written once.
/// </summary>
internal sealed class MergedFormFonts
{
    // The names the document's own form uses whatever the files hold.
    private static readonly string[] Reserved = ["Helv", "ZaDb", AppearanceFont.ResourceName];

    private readonly Dictionary<PdfReader, Dictionary<string, string>> _renames = [];

    /// <summary>The name a font of <paramref name="reader"/>'s /DR is written under.</summary>
    public string NameIn(PdfReader reader, string key) =>
        _renames.TryGetValue(reader, out var names) && names.TryGetValue(key, out string? name) ? name : key;

    /// <summary>
    /// Finds the clashes among the forms of <paramref name="readers"/>, in the order their fonts are written, and puts the
    /// rewritten fields into <paramref name="overrides"/>.
    /// </summary>
    public static MergedFormFonts Build(IEnumerable<PdfReader> readers, Dictionary<(PdfReader, int), PdfValue> overrides)
    {
        var result = new MergedFormFonts();
        var owners = new Dictionary<string, (PdfReader Reader, PdfValue Font)>(StringComparer.Ordinal);
        var taken = new HashSet<string>(Reserved, StringComparer.Ordinal);
        foreach (PdfReader r in readers)
        {
            if (r.Resolve(r.AcroForm?.Get("DR")) is not PdfDict dr || r.Resolve(dr.Get("Font")) is not PdfDict fonts) continue;
            Dictionary<string, string>? renames = null;
            foreach (var (key, font) in fonts.Entries)
            {
                if (owners.TryGetValue(key, out var owner) && !Same(owner.Reader, owner.Font, r, font))
                {
                    string name = key;
                    for (int n = 2; taken.Contains(name); n++) name = key + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    taken.Add(name);
                    (renames ??= new(StringComparer.Ordinal))[key] = name;
                    owners[name] = (r, font);
                }
                else if (taken.Add(key))
                {
                    owners[key] = (r, font);
                }
            }
            if (renames is null) continue;
            result._renames[r] = renames;
            if (r.Resolve(r.AcroForm!.Get("Fields")) is PdfArray top) Rename(r, top, renames, overrides);
        }
        return result;
    }

    /// <summary>Rewrites the /DA of every field and widget under <paramref name="top"/> that names a renamed font.</summary>
    private static void Rename(PdfReader r, PdfArray top, Dictionary<string, string> renames, Dictionary<(PdfReader, int), PdfValue> overrides)
    {
        // The tree was walked whole when the pages were imported, so it holds no more nodes than its fields and widgets.
        var visited = new HashSet<int>();
        var work = new Stack<PdfValue>(top.Items);
        while (work.Count > 0)
        {
            if (work.Pop() is not PdfRef node || !visited.Add(node.Number)) continue;
            PdfDict? dict = overrides.TryGetValue((r, node.Number), out PdfValue? o) ? o as PdfDict : r.GetObject(node.Number) as PdfDict;
            if (dict is null) continue;
            if (r.Resolve(dict.Get("DA")) is PdfString da && Renamed(da.Bytes, renames) is { } bytes)
                overrides[(r, node.Number)] = PdfForm.With(dict, ("DA", new PdfString(bytes, hex: false)));
            if (r.Resolve(dict.Get("Kids")) is PdfArray kids)
                foreach (PdfValue kid in kids.Items) work.Push(kid);
        }
    }

    /// <summary>The /DA with the font operand of its Tf renamed; null when it names none of the renamed fonts.</summary>
    private static byte[]? Renamed(byte[] da, Dictionary<string, string> renames)
    {
        string text = Encoding.Latin1.GetString(da);
        string changed = Regex.Replace(text, @"/([^\s/\[\]()<>{}%]+)(\s+[-+0-9.]+\s+Tf)", m =>
            renames.TryGetValue(m.Groups[1].Value, out string? name) ? "/" + name + m.Groups[2].Value : m.Value);
        return changed == text ? null : Encoding.Latin1.GetBytes(changed);
    }

    /// <summary>
    /// True when two fonts are the same: equal dictionaries and equal stream bytes, compared down to a limit. Past the
    /// limit they count as different, which costs only a renamed copy.
    /// </summary>
    private static bool Same(PdfReader ra, PdfValue a, PdfReader rb, PdfValue b)
    {
        int budget = 10_000;
        return Same(ra, a, rb, b, 0, ref budget);
    }

    private static bool Same(PdfReader ra, PdfValue? a, PdfReader rb, PdfValue? b, int depth, ref int budget)
    {
        if (--budget < 0 || depth > 16) return false;
        if (ra == rb && a is PdfRef x && b is PdfRef y && x.Number == y.Number) return true;
        a = ra.Resolve(a);
        b = rb.Resolve(b);
        switch (a, b)
        {
            case (null, null): return true;
            case (PdfStream sa, PdfStream sb):
                return sa.Data.Span.SequenceEqual(sb.Data.Span) && SameEntries(ra, sa, rb, sb, depth, ref budget);
            case (PdfStream, _) or (_, PdfStream): return false;
            case (PdfDict da, PdfDict db): return SameEntries(ra, da, rb, db, depth, ref budget);
            case (PdfArray aa, PdfArray ab):
                if (aa.Items.Count != ab.Items.Count) return false;
                for (int i = 0; i < aa.Items.Count; i++)
                    if (!Same(ra, aa.Items[i], rb, ab.Items[i], depth + 1, ref budget)) return false;
                return true;
            case (PdfName na, PdfName nb): return na.Encoded == nb.Encoded;
            case (PdfNumber ma, PdfNumber mb): return ma.Text == mb.Text;
            case (PdfString ta, PdfString tb): return ta.Bytes.AsSpan().SequenceEqual(tb.Bytes);
            case (PdfBool ba, PdfBool bb): return ba.Value == bb.Value;
            case (PdfNull, PdfNull): return true;
            default: return false;
        }
    }

    private static bool SameEntries(PdfReader ra, PdfDict a, PdfReader rb, PdfDict b, int depth, ref int budget)
    {
        if (a.Entries.Count != b.Entries.Count) return false;
        foreach (var (key, value) in a.Entries)
            if (b.Get(key) is not { } other || !Same(ra, value, rb, other, depth + 1, ref budget)) return false;
        return true;
    }
}
