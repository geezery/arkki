using System.IO.Compression;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Writes the objects a redaction makes: rewritten content, copies of forms and states, and blanked images. Their
/// dictionaries may still refer to the source file's objects, which the importer copies as it copies the pages.
/// </summary>
internal sealed class RedactionOutput
{
    public RedactionOutput(PdfWriter writer, PageImporter importer, PdfReader reader, CopyFilter filter)
    {
        Writer = writer;
        Importer = importer;
        Reader = reader;
        Filter = filter;
        importer.Filter = filter.Clean;
        Images = new ImageBlanker(this);
    }

    public PdfWriter Writer { get; }
    public PageImporter Importer { get; }
    public PdfReader Reader { get; }

    /// <summary>What every object of the source goes through on its way.</summary>
    public CopyFilter Filter { get; }

    /// <summary>What becomes of the tagged content; null for a file without tags.</summary>
    public RedactedTags? Tags { get; set; }

    /// <summary>Blanks images where areas cover them.</summary>
    public ImageBlanker Images { get; }

    /// <summary>Serializes a value that may hold references of the source file and of the new file.</summary>
    public string Map(PdfValue value) => Importer.MapValue(Reader, Filter.Clean(value));

    /// <summary>
    /// Writes a stream with the entries of <paramref name="dict"/> and new data, coded with <paramref name="filter"/>
    /// (FlateDecode compresses it here; another names data already coded). The old /Length and /Filter never come
    /// along; the caller leaves out what else does not fit the new data. <paramref name="structureKey"/> is its key in the parent tree.
    /// </summary>
    public int WriteStream(PdfDict dict, byte[] data, string? filter, int? structureKey = null)
    {
        var b = new ByteBuf(128);
        b.Ascii("<<");
        foreach (var e in ((PdfDict)Filter.Clean(new PdfDict(dict.Entries))).Entries)
        {
            if (e.Key is "Length" or "Filter" or "F" or "FFilter" or "FDecodeParms" or "DL") continue;
            b.Ascii(" /").Ascii(e.Key).Sp().Ascii(Map(e.Value));
        }
        if (structureKey is { } key) b.Ascii(" /StructParents ").Int(key);
        byte[] stored = data;
        if (filter == "FlateDecode")
        {
            using var ms = new MemoryStream(Math.Max(64, data.Length / 2));
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
            stored = ms.ToArray();
        }
        if (filter is not null) b.Ascii(" /Filter /").Ascii(filter);
        int id = Writer.Reserve();
        Writer.WriteRawStream(id, b.Span, stored);
        return id;
    }

    /// <summary>Writes a dictionary or other value as a new object.</summary>
    public int WriteObject(PdfValue value)
    {
        int id = Writer.Reserve();
        Writer.WriteObject(id, System.Text.Encoding.Latin1.GetBytes(Map(value)));
        return id;
    }
}
