using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Arkki.Pdf.Internal;

/// <summary>
/// Low-level PDF file writer: indirect objects, streams, cross-reference table and trailer.
/// Objects are written straight to the output stream; only byte offsets are kept in memory. With
/// <see cref="PackObjects"/> the objects that are not streams are gathered into compressed object streams, and a
/// cross-reference stream takes the place of the table and the trailer.
/// </summary>
internal sealed class PdfWriter : IObjectSink
{
    private readonly Stream _out;
    // Where each object is: its offset in the file, or the object stream that holds it and its index there.
    private readonly List<Place> _places = [new(0, None)];
    private readonly ByteBuf _head = new(64);
    private long _pos;

    private const int None = -1;
    private readonly record struct Place(long At, int Index);

    // A reader decodes a whole object stream to get at one object, so a stream does not grow with the document.
    private const int ObjectsInStream = 200;
    private readonly ByteBuf _packed = new(1024);
    private readonly ByteBuf _packedIndex = new(256);
    private int _packedCount, _packedId;

    public CompressionLevel Compression { get; init; } = CompressionLevel.Optimal;

    /// <summary>Gathers objects into compressed object streams (PDF 1.5) instead of writing each as plain text.</summary>
    public bool PackObjects { get; init; }

    /// <summary>Encrypts every string and stream written after it is set; null writes them as they are.</summary>
    public Security.Encryptor? Encryptor { get; set; }

    public PdfWriter(Stream output)
    {
        _out = output;
        // Header plus a binary comment so transports treat the file as binary.
        ReadOnlySpan<byte> header = [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', (byte)'1', (byte)'.', (byte)'7', 10,
            (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, 10];
        Raw(header);
    }

    public int Reserve()
    {
        _places.Add(new(None, None));
        return _places.Count - 1;
    }

    private void Raw(ReadOnlySpan<byte> data)
    {
        _out.Write(data);
        _pos += data.Length;
    }

    private void Begin(int id)
    {
        _places[id] = new(_pos, None);
        _head.Reset();
        _head.Int(id).Ascii(" 0 obj\n");
        Raw(_head.Span);
    }

    /// <summary>Writes a non-stream object whose body is already serialized.</summary>
    public void WriteObject(int id, ByteBuf body) => WriteObject(id, body.Span);

    /// <summary>
    /// Writes a non-stream object whose body is already serialized; with encryption on, its strings are encrypted.
    /// <paramref name="pack"/> is false for an object that must stand by itself in the file, also when others are packed.
    /// </summary>
    public void WriteObject(int id, ReadOnlySpan<byte> body, bool encrypt = true, bool pack = true)
    {
        if (PackObjects && pack)
        {
            Pack(id, body);
            return;
        }
        Begin(id);
        Raw(encrypt && Encryptor is not null ? Encryptor.EncryptStrings(body, id) : body);
        Raw("\nendobj\n"u8);
    }

    /// <summary>
    /// Adds an object to the object stream being gathered. Its strings are left as they are: with encryption on, the
    /// stream is encrypted whole.
    /// </summary>
    private void Pack(int id, ReadOnlySpan<byte> body)
    {
        if (_packedCount == 0) _packedId = Reserve();
        _places[id] = new(_packedId, _packedCount++);
        _packedIndex.Int(id).Sp().Int(_packed.Length).Sp();
        _packed.Bytes(body).Nl();
        if (_packedCount == ObjectsInStream) WritePacked();
    }

    private void WritePacked()
    {
        if (_packedCount == 0) return;
        string entries = string.Create(CultureInfo.InvariantCulture, $"/Type /ObjStm /N {_packedCount} /First {_packedIndex.Length}");
        WriteStream(_packedId, entries, _packedIndex.Bytes(_packed.Span).Span, compress: true);
        _packed.Reset();
        _packedIndex.Reset();
        _packedCount = 0;
    }

    /// <summary>Writes a stream from its dictionary (opening "&lt;&lt;" and entries, no /Length and no closing) and its stored data.</summary>
    public void WriteRawStream(int id, ReadOnlySpan<byte> dictHead, ReadOnlySpan<byte> data)
    {
        byte[]? encrypted = Encryptor is null || Encryptor.LeavesOpen(dictHead) ? null : Encryptor.EncryptData(data);
        ReadOnlySpan<byte> payload = encrypted ?? data;
        Begin(id);
        _head.Reset();
        _head.Bytes(Encryptor is not null ? Encryptor.EncryptStrings(dictHead, id, open: true) : dictHead);
        _head.Ascii(" /Length ").Int(payload.Length).Ascii(" >>\nstream\n");
        Raw(_head.Span);
        Raw(payload);
        Raw("\nendstream\nendobj\n"u8);
    }

    /// <summary>
    /// Writes a stream object. <paramref name="dictEntries"/> holds extra dictionary entries
    /// (without the enclosing brackets); /Length and /Filter are added here.
    /// </summary>
    public void WriteStream(int id, string dictEntries, ReadOnlySpan<byte> data, bool compress)
    {
        byte[]? packed = null;
        int packedLength = 0;
        if (compress)
        {
            using var ms = new MemoryStream(Math.Max(64, data.Length / 2));
            using (var z = new ZLibStream(ms, Compression, leaveOpen: true)) z.Write(data);
            packed = ms.GetBuffer();
            packedLength = (int)ms.Length;
        }

        var head = new ByteBuf(64);
        head.Ascii("<< ").Ascii(dictEntries);
        if (compress) head.Ascii(" /Filter /FlateDecode");
        WriteRawStream(id, head.Span, compress ? packed.AsSpan(0, packedLength) : data);
    }

    /// <summary>Writes a stream whose data is already encoded; the dictionary must name the filter.</summary>
    public void WriteEncodedStream(int id, string dictEntries, ReadOnlySpan<byte> encoded)
    {
        var head = new ByteBuf(64);
        head.Ascii("<< ").Ascii(dictEntries);
        WriteRawStream(id, head.Span, encoded);
    }

    void IObjectSink.Object(int id, ReadOnlySpan<byte> body) => WriteObject(id, body);

    void IObjectSink.Stream(int id, string dictEntries, ReadOnlySpan<byte> data, bool compress) => WriteStream(id, dictEntries, data, compress);

    public void Finish(int rootId, int infoId, ReadOnlySpan<byte> documentId, int encryptId = 0)
    {
        WritePacked();
        // Asked for before the table is written, since a cross-reference stream is an object too and lists itself.
        int xrefId = PackObjects ? Reserve() : 0;
        long xref = _pos;
        for (int i = 1; i < _places.Count; i++)
            if (_places[i].At < 0 && i != xrefId) throw new InvalidOperationException($"PDF object {i} was reserved but never written.");

        var trailer = new ByteBuf(256);
        trailer.Ascii("/Size ").Int(_places.Count).Ascii(" /Root ").Int(rootId).Ascii(" 0 R /Info ").Int(infoId).Ascii(" 0 R");
        if (encryptId > 0) trailer.Ascii(" /Encrypt ").Int(encryptId).Ascii(" 0 R");
        trailer.Ascii(" /ID [<");
        foreach (byte x in documentId) trailer.Hex8(x);
        trailer.Ascii("> <");
        foreach (byte x in documentId) trailer.Hex8(x);
        trailer.Ascii(">]");

        if (PackObjects) WriteXrefStream(xrefId, trailer);
        else WriteXrefTable(trailer);
        var end = new ByteBuf(64);
        end.Ascii("startxref\n").Int(xref).Ascii("\n%%EOF\n");
        Raw(end.Span);
    }

    private void WriteXrefTable(ByteBuf trailer)
    {
        var b = new ByteBuf(_places.Count * 20 + trailer.Length + 64);
        b.Ascii("xref\n0 ").Int(_places.Count).Nl();
        b.Ascii("0000000000 65535 f \n");
        Span<char> digits = stackalloc char[10];
        for (int i = 1; i < _places.Count; i++)
        {
            _places[i].At.TryFormat(digits, out _, "D10");
            foreach (char c in digits) b.Byte((byte)c);
            b.Ascii(" 00000 n \n");
        }
        b.Ascii("trailer\n<< ").Bytes(trailer.Span).Ascii(" >>\n");
        Raw(b.Span);
    }

    /// <summary>
    /// The cross-reference stream: for each object a type, its offset or the number of its object stream, and its
    /// generation or index there. Each row is stored as its difference from the one above (PNG's Up filter), which
    /// makes the long runs of objects that follow one another compress to almost nothing.
    /// </summary>
    private void WriteXrefStream(int id, ByteBuf trailer)
    {
        _places[id] = new(_pos, None);
        int wide = 1;
        while (_pos >> (8 * wide) != 0) wide++;
        int columns = 1 + wide + 2;
        var rows = new ByteBuf(_places.Count * (columns + 1));
        Span<byte> above = stackalloc byte[columns], row = stackalloc byte[columns];
        above.Clear();
        for (int i = 0; i < _places.Count; i++)
        {
            Place place = _places[i];
            row[0] = (byte)(i == 0 ? 0 : place.Index < 0 ? 1 : 2);
            for (int k = 0; k < wide; k++) row[1 + k] = (byte)(place.At >> (8 * (wide - 1 - k)));
            int last = i == 0 ? 65535 : Math.Max(0, place.Index);
            row[^2] = (byte)(last >> 8);
            row[^1] = (byte)last;
            rows.Byte(2);
            for (int k = 0; k < columns; k++) rows.Byte((byte)(row[k] - above[k]));
            row.CopyTo(above);
        }
        // Never encrypted: a reader needs it to find the encryption dictionary.
        Encryptor = null;
        string entries = string.Create(CultureInfo.InvariantCulture,
            $"/Type /XRef /W [1 {wide} 2] /DecodeParms << /Predictor 12 /Columns {columns} >> {Encoding.ASCII.GetString(trailer.Span)}");
        WriteStream(id, entries, rows.Span, compress: true);
    }
}
