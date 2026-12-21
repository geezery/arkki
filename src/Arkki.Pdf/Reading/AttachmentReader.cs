using System.Text;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

/// <summary>Lists the files embedded in a read document: the entries of the catalog's /Names /EmbeddedFiles tree.</summary>
internal static class AttachmentReader
{
    public static List<PdfAttachment> Read(PdfReader reader)
    {
        var list = new List<PdfAttachment>();
        if (reader.Resolve(reader.Catalog?.Get("Names")) is not PdfDict names) return list;

        // The catalog's /AF array names the attachments that are associated with the document as a whole.
        var associated = new HashSet<int>();
        if (reader.Resolve(reader.Catalog?.Get("AF")) is PdfArray af)
            foreach (PdfValue item in af.Items.Take(ReaderLimits.TreeEntries)) if (item is PdfRef r) associated.Add(r.Number);

        foreach (var (key, value) in NameTree.Read(reader, names.Get("EmbeddedFiles")))
        {
            if (reader.Resolve(value) is not PdfDict spec || reader.Resolve(spec.Get("EF")) is not PdfDict ef) continue;
            // A file specification without an embedded stream points to a file somewhere else: not an attachment.
            if (reader.Resolve(ef.Get("UF") ?? ef.Get("F")) is not PdfStream stream) continue;

            string? Text(string k) => reader.Resolve(spec.Get(k)) is PdfString s && s.Bytes.Length > 0 ? PdfSerializer.DecodeText(s.Bytes) : null;
            string name = Text("UF") ?? Text("F") ?? (key.Length > 0 ? PdfSerializer.DecodeText(key) : "unnamed");
            string? mimeType = reader.Resolve(stream.Get("Subtype")) is PdfName subtype ? DecodeName(subtype.Encoded) : null;
            var relationship = PdfAttachment.ParseRelationship((reader.Resolve(spec.Get("AFRelationship")) as PdfName)?.Encoded);
            list.Add(new PdfAttachment(name, mimeType, Text("Desc"), relationship, reader, value, stream,
                value is PdfRef vr && associated.Contains(vr.Number)));
        }
        return list;
    }

    /// <summary>A name as text: its #xx escapes become bytes, and the bytes are read as UTF-8.</summary>
    internal static string DecodeName(string encoded)
    {
        if (!encoded.Contains('#')) return encoded;
        var bytes = new List<byte>(encoded.Length);
        for (int i = 0; i < encoded.Length; i++)
        {
            if (encoded[i] == '#' && i + 2 < encoded.Length && Uri.IsHexDigit(encoded[i + 1]) && Uri.IsHexDigit(encoded[i + 2]))
            {
                bytes.Add((byte)(Convert.ToInt32(encoded.Substring(i + 1, 2), 16)));
                i += 2;
            }
            else bytes.Add((byte)encoded[i]);
        }
        return Encoding.UTF8.GetString([.. bytes]);
    }
}
