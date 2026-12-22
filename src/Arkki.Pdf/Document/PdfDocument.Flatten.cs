namespace Arkki.Pdf;

public sealed partial class PdfDocument
{
    /// <summary>
    /// A page's drawing followed by its flattened fields. The drawing is wrapped in q/Q so a graphics state it leaves
    /// behind (an opacity, a clip) does not reach the fields, which a viewer drew above everything else.
    /// </summary>
    internal static ReadOnlySpan<byte> WithFlattenedFields(ReadOnlySpan<byte> drawing, ReadOnlySpan<byte> fields)
    {
        var b = new Internal.ByteBuf(drawing.Length + fields.Length + 8);
        b.Ascii("q\n").Bytes(drawing).Ascii("\nQ\n").Bytes(fields);
        return b.Span;
    }
}
