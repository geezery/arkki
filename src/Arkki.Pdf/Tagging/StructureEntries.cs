using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// Writes what an element of an opened file says of itself: its texts, language and attributes. In a redacted file only
/// entries that are known go along, and the texts only when nothing they may speak of was taken away.
/// </summary>
internal sealed class StructureEntries(PdfReader reader, SourceStructure structure, PageImporter importer, StructureNames names, TagPolicy policy, Dictionary<string, byte[]> ids)
{
    // Written by the copy itself, from what the new file has.
    private static readonly HashSet<string> Own = ["Type", "S", "P", "K", "Pg", "ID", "Ref", "C", "A", "NS"];
    private static readonly string[] Texts = ["Alt", "ActualText", "E", "T"];
    private static readonly HashSet<string> Owners = ["Layout", "List", "Table", "PrintField"];
    private static readonly HashSet<string> KnownNamespaces = ["http://iso.org/pdf/ssn", "http://iso.org/pdf2/ssn", "http://www.w3.org/1998/Math/MathML"];

    public void Write(ByteBuf b, PdfDict element, bool touched, string? added, string? language, string? actualText = null)
    {
        // What the element is read as, when it had no such text of its own.
        if (actualText is not null && reader.Resolve(element.Get("ActualText")) is null) PdfSerializer.WriteString(b.Ascii(" /ActualText "), PdfSerializer.TextBytes(actualText), hex: true);
        if (reader.Resolve(element.Get("Lang")) is null && language is not null) PdfSerializer.WriteString(b.Ascii(" /Lang "), PdfSerializer.TextBytes(language), hex: false);
        if (policy.Redacts) Known(b, element, touched);
        else
        {
            foreach (var e in element.Entries)
                if (!Own.Contains(e.Key)) b.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(e.Key)).Sp().Bytes(Encoding.Latin1.GetBytes(importer.MapValue(reader, e.Value)));
            if (element.Get("NS") is { } space && reader.Resolve(space) is PdfDict)
            {
                string mapped = importer.MapValue(reader, space);
                b.Ascii(" /NS ").Ascii(mapped);
                if (space is PdfRef) names.Namespace(mapped);
            }
            Classes(b, element);
        }

        var attributes = new List<string>();
        if (element.Get("A") is { } own)
        {
            if (policy.Redacts) attributes.AddRange(Safe(own, touched));
            else if (reader.Resolve(own) is PdfArray list) attributes.AddRange(list.Items.Select(i => importer.MapValue(reader, Renamed(i))));
            else attributes.Add(importer.MapValue(reader, Renamed(own)));
        }
        if (policy.Redacts) attributes.AddRange(ClassNames(element).SelectMany(c => Safe(Class(c), touched)));
        if (added is not null) attributes.Add(added);
        if (attributes.Count == 0) return;
        b.Ascii(" /A ").Bytes(Encoding.Latin1.GetBytes(attributes.Count == 1 ? attributes[0] : "[" + string.Join(' ', attributes) + "]"));
    }

    private void Known(ByteBuf b, PdfDict element, bool touched)
    {
        if (reader.Resolve(element.Get("Lang")) is PdfString lang && LanguageTag.IsWellFormed(PdfSerializer.DecodeText(lang.Bytes)))
            PdfSerializer.WriteString(b.Ascii(" /Lang "), lang.Bytes, hex: false);
        foreach (string key in Texts)
            if (!touched && reader.Resolve(element.Get(key)) is PdfString s && policy.Text(s) is { } kept) PdfSerializer.WriteString(b.Ascii(" /").Ascii(key).Sp(), kept.Bytes, hex: true);
        if (reader.Resolve(element.Get("NS")) is PdfDict space && reader.Resolve(space.Get("NS")) is PdfString uri && Encoding.Latin1.GetString(uri.Bytes) is var name && KnownNamespaces.Contains(name))
            b.Ascii(" /NS << /Type /Namespace /NS (").Ascii(name).Ascii(") >>");
    }

    private IEnumerable<string> ClassNames(PdfDict element) => reader.Resolve(element.Get("C")) switch
    {
        PdfName one => [one.Encoded],
        PdfArray many => many.Items.Select(reader.Resolve).OfType<PdfName>().Select(n => n.Encoded),
        _ => [],
    };

    private PdfValue? Class(string name) => (reader.Resolve(structure.Root.Get("ClassMap")) as PdfDict)?.Get(name);

    private void Classes(ByteBuf b, PdfDict element)
    {
        string[] used = [.. ClassNames(element).Where(c => Class(c) is not null).Select(c => names.Class(c, importer.MapValue(reader, Class(c)!)))];
        if (used.Length > 0) b.Ascii(" /C [").Bytes(Encoding.Latin1.GetBytes(string.Join(' ', used.Select(c => "/" + c)))).Ascii("]");
    }

    /// <summary>The attributes with the ids of header cells as the new file has them.</summary>
    private PdfValue Renamed(PdfValue attributes)
    {
        if (reader.Resolve(attributes) is not PdfDict d || d is PdfStream || reader.Resolve(d.Get("Headers")) is not PdfArray headers) return attributes;
        return PdfForm.With(d, ("Headers", Headers(headers)));
    }

    private PdfArray Headers(PdfArray headers) => new([.. headers.Items.Select(reader.Resolve).OfType<PdfString>()
        .Where(h => ids.ContainsKey(Encoding.Latin1.GetString(h.Bytes))).Select(h => new PdfString(ids[Encoding.Latin1.GetString(h.Bytes)], hex: false))]);

    /// <summary>The attributes a redacted file may have: those of the standard's own kinds, with numbers and names and few texts.</summary>
    private IEnumerable<string> Safe(PdfValue? attributes, bool touched)
    {
        foreach (PdfValue item in reader.Resolve(attributes) is PdfArray list ? list.Items : attributes is null ? [] : [attributes])
        {
            if (reader.Resolve(item) is not PdfDict d || reader.Resolve(d.Get("O")) is not PdfName owner || !Owners.Contains(owner.Decoded)) continue;
            var kept = new List<KeyValuePair<string, PdfValue>>();
            foreach (var e in d.Entries)
            {
                PdfValue? value = reader.Resolve(e.Value);
                if (e.Key == "Headers") value = value is PdfArray headers ? Headers(headers) : null;
                else if (value is PdfString text) value = !touched && e.Key is "Summary" or "Short" or "Desc" ? policy.Text(text) : null;
                else if (value is PdfArray several) value = new PdfArray([.. several.Items.Select(reader.Resolve).Where(v => v is PdfNumber or PdfName).Select(v => v!)]);
                else if (value is not (PdfNumber or PdfName or PdfBool)) value = null;
                if (value is not null) kept.Add(new(e.Key, value));
            }
            yield return importer.MapValue(reader, new PdfDict(kept));
        }
    }
}
