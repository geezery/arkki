using System.IO.Compression;
using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// Attachments: what an opened file brings along, and how they are written.
public sealed partial class PdfDocument
{
    /// <summary>
    /// Takes over what an opened file has besides its pages, information and form: its attachments, bookmarks, page labels and named destinations.
    /// A list too damaged to read is left behind, as it was before Arkki carried these over; the pages still open.
    /// </summary>
    private void CarryOver(PdfReader reader)
    {
        try { _attachments.AddRange(reader.GetAttachments()); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
        try { Outline.Import(reader, _pages); }
        catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
        CarryNavigation(reader);
    }

    /// <summary>
    /// Writes the embedded files and the document's name dictionary, with their name tree and that of the named
    /// destinations (<paramref name="destinations"/>, written by <see cref="NamedDestinations"/>), and returns the
    /// dictionary's object number (0 when there is nothing in it).
    /// <paramref name="associated"/> gets the files the catalog lists in /AF: all of them in PDF/A, where every
    /// attachment must be associated with the document, otherwise the ones given a relationship.
    /// </summary>
    internal int WriteAttachments(PdfWriter w, DateTimeOffset date, Func<PageImporter> importer, string destinations, out List<int> associated)
    {
        associated = [];
        if (_attachments.Count == 0 && destinations.Length == 0) return 0;
        var specs = new List<(string Name, int Id)>();
        foreach (PdfAttachment a in _attachments)
        {
            if (a.Source is not null)
            {
                int copied = WriteCopiedAttachment(w, a, importer());
                if (copied == 0) continue;
                if (a.SourceAssociated) associated.Add(copied);
                specs.Add((a.Name, copied));
                continue;
            }
            int fileId = w.Reserve(), specId = w.Reserve();
            string subtype = a.MimeType is null ? "" : " /Subtype /" + EncodeName(a.MimeType);
            w.WriteStream(fileId, $"/Type /EmbeddedFile{subtype} /Params << /Size {a.Data.Length} /ModDate ({FormatDate(date)}) >>", a.Data,
                compress: Compression != CompressionLevel.NoCompression);
            var b = new ByteBuf(128);
            b.Ascii("<< /Type /Filespec /F ");
            PdfSerializer.WriteString(b, Encoding.ASCII.GetBytes(AsciiFileName(a.Name)), hex: false);
            b.Ascii(" /UF ");
            PdfSerializer.WriteString(b, PdfSerializer.TextBytes(a.Name), hex: true);
            if (a.Description is not null)
            {
                b.Ascii(" /Desc ");
                PdfSerializer.WriteString(b, PdfSerializer.TextBytes(a.Description), hex: true);
            }
            var relationship = a.Relationship ?? (PdfA != PdfAProfile.None ? PdfAttachmentRelationship.Data : PdfAttachmentRelationship.Unspecified);
            b.Ascii(" /EF << /F ").Int(fileId).Ascii(" 0 R /UF ").Int(fileId).Ascii(" 0 R >> /AFRelationship /")
                .Ascii(PdfAttachment.RelationshipName(relationship)).Ascii(" >>");
            w.WriteObject(specId, b);
            if (PdfA != PdfAProfile.None || a.Relationship is not null) associated.Add(specId);
            specs.Add((a.Name, specId));
        }
        if (specs.Count == 0) return destinations.Length == 0 ? 0 : WriteNames(w, new ByteBuf(64).Ascii("<<").Bytes(Encoding.Latin1.GetBytes(destinations)).Ascii(" >>"));
        // A repeated name gets a numbered key so none is lost.
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var keys = new List<(byte[] Bytes, int Id)>(specs.Count);
        foreach (var (name, id) in specs)
        {
            string key = name;
            for (int number = keys.Count + 1; !taken.Add(key); number++) key = $"{name} ({number})";
            keys.Add((PdfSerializer.TextBytes(key), id));
        }
        // The name tree's keys must be in order. The specification orders them by their bytes; readers such as
        // qpdf order them as text. An ASCII key and a UTF-16 key sort one way as bytes and another as text, so
        // when any key needs UTF-16 they are all written in it, and the two orders agree.
        if (keys.Exists(k => IsUtf16(k.Bytes)))
            keys = keys.ConvertAll(k => (IsUtf16(k.Bytes) ? k.Bytes : [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(Encoding.ASCII.GetString(k.Bytes))], k.Id));
        var keyed = keys.OrderBy(k => k.Bytes, ByteOrder.Instance).ToList();
        var n = new ByteBuf(128);
        n.Ascii("<< /EmbeddedFiles << /Names [");
        foreach (var (key, id) in keyed)
        {
            PdfSerializer.WriteString(n, key, hex: true);
            n.Sp().Int(id).Ascii(" 0 R ");
        }
        n.Ascii("] >>").Bytes(Encoding.Latin1.GetBytes(destinations)).Ascii(" >>");
        return WriteNames(w, n);
    }

    private static int WriteNames(PdfWriter w, ByteBuf names)
    {
        int id = w.Reserve();
        w.WriteObject(id, names);
        return id;
    }

    private static bool IsUtf16(byte[] text) => text is [0xFE, 0xFF, ..];

    /// <summary>
    /// Writes an attachment of an opened file: its file specification as the file has it, with the embedded stream
    /// copied in its stored form, so nothing about it is lost or decoded. Only the relationship is written anew, since
    /// it can be changed here.
    /// </summary>
    private static int WriteCopiedAttachment(PdfWriter w, PdfAttachment a, PageImporter importer)
    {
        if (a.Source!.Resolve(a.SourceSpecification) is not PdfDict spec) return 0;
        var b = new ByteBuf(128);
        b.Ascii("<<");
        foreach (var e in spec.Entries)
        {
            if (e.Key == "AFRelationship") continue;
            b.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(e.Key)).Sp().Ascii(importer.MapValue(a.Source, e.Value));
        }
        if (a.Relationship is { } relationship) b.Ascii(" /AFRelationship /").Ascii(PdfAttachment.RelationshipName(relationship));
        b.Ascii(" >>");
        int id = w.Reserve();
        w.WriteObject(id, b);
        return id;
    }

    private sealed class ByteOrder : IComparer<byte[]>
    {
        public static readonly ByteOrder Instance = new();
        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y);
    }

    private static string AsciiFileName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name) sb.Append(c is >= ' ' and <= '~' ? c : '_');
        return sb.ToString();
    }
}
