namespace Arkki.Pdf;

public sealed partial class PdfDocument
{
    /// <summary>A drawing as one stretch of decoration, for a page whose other content has tags.</summary>
    internal static ReadOnlySpan<byte> AsArtifact(ReadOnlySpan<byte> drawing)
    {
        var b = new Internal.ByteBuf(drawing.Length + 24);
        b.Ascii("/Artifact BMC\n").Bytes(drawing).Ascii("\nEMC\n");
        return b.Span;
    }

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
