using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Writes a content stream operation by operation from parsed values. A marked-content sequence's opening is kept
/// aside until the stream ends, because only then is it known whether the sequence lost content and its
/// /ActualText, /Alt and /E must go with it.
/// </summary>
internal sealed class ContentWriter
{
    private readonly List<object> _parts = [];
    private ByteBuf _current = new(1024);

    /// <summary>A marked-content sequence's opening: its tag, its properties, and whether the sequence lost content.</summary>
    internal sealed class Opening(PdfName tag, PdfValue properties)
    {
        public PdfName Tag { get; } = tag;
        public PdfValue Properties { get; set; } = properties;
        public bool Lost { get; set; }
    }

    public void Op(string op, IReadOnlyList<PdfValue> operands)
    {
        foreach (PdfValue v in operands)
        {
            Value(v);
            _current.Sp();
        }
        _current.Ascii(op).Nl();
    }

    public void Raw(string text) => _current.Ascii(text);

    public void Value(PdfValue v) => PdfSerializer.Write(_current, v, _ => throw new InvalidDataException("A content stream holds an object reference."));

    public void InlineImage(PdfDict dict, byte[] data)
    {
        _current.Ascii("BI");
        foreach (var e in dict.Entries)
        {
            _current.Ascii(" /").Ascii(e.Key).Sp();
            Value(e.Value);
        }
        _current.Ascii(" ID ").Bytes(data).Ascii("\nEI\n");
    }

    public Opening Open(PdfName tag, PdfValue properties)
    {
        var opening = new Opening(tag, properties);
        _parts.Add(_current);
        _parts.Add(opening);
        _current = new ByteBuf(1024);
        return opening;
    }

    /// <summary>The stream; <paramref name="properties"/> gives the properties a sequence that lost content opens with.</summary>
    public byte[] ToArray(Func<Opening, PdfValue> properties)
    {
        var all = new ByteBuf(4096);
        foreach (object part in _parts)
        {
            if (part is ByteBuf b) { all.Bytes(b.Span); continue; }
            var o = (Opening)part;
            PdfSerializer.Write(all, o.Tag, _ => "null");
            all.Sp();
            PdfSerializer.Write(all, o.Lost ? properties(o) : o.Properties, _ => throw new InvalidDataException("A content stream holds an object reference."));
            all.Ascii(" BDC\n");
        }
        all.Bytes(_current.Span);
        return all.Span.ToArray();
    }
}
