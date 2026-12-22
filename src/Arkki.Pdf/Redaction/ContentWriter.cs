using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Writes a content stream operation by operation from parsed values. Two kinds of operation wait until the stream
/// ends: a marked-content sequence's opening, because only then is it known whether the sequence lost content and its
/// text must go with it; and the choice of a pattern as colour, which goes when nothing was painted with the pattern,
/// so the pattern's cells leave the file with the paint that reached an area.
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

    private sealed record PatternChoice(string Op, IReadOnlyList<PdfValue> Operands, string Pattern);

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
        Aside(opening);
        return opening;
    }

    /// <summary>A colour operator that chooses a pattern; it is written only if something is painted with the pattern.</summary>
    public void ChoosePattern(string op, IReadOnlyList<PdfValue> operands, string pattern) => Aside(new PatternChoice(op, operands, pattern));

    private void Aside(object part)
    {
        _parts.Add(_current);
        _parts.Add(part);
        _current = new ByteBuf(1024);
    }

    /// <summary>
    /// The stream. <paramref name="properties"/> gives the properties each sequence opens with, and
    /// <paramref name="painted"/> tells whether a pattern was painted with.
    /// </summary>
    public byte[] ToArray(Func<Opening, PdfValue> properties, Func<string, bool> painted)
    {
        var all = new ByteBuf(4096);
        Func<PdfRef, string> noRefs = _ => throw new InvalidDataException("A content stream holds an object reference.");
        foreach (object part in _parts)
        {
            switch (part)
            {
                case ByteBuf b:
                    all.Bytes(b.Span);
                    break;
                case Opening o:
                    PdfSerializer.Write(all, o.Tag, noRefs);
                    all.Sp();
                    PdfSerializer.Write(all, properties(o), noRefs);
                    all.Ascii(" BDC\n");
                    break;
                case PatternChoice c when painted(c.Pattern):
                    foreach (PdfValue v in c.Operands) { PdfSerializer.Write(all, v, noRefs); all.Sp(); }
                    all.Ascii(c.Op).Nl();
                    break;
            }
        }
        all.Bytes(_current.Span);
        return all.Span.ToArray();
    }
}
