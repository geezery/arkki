using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Blanks an image where areas cover it, in a copy for the page (decision 12). Samples stored unfiltered or with
/// Flate are set to zero; a sequential Huffman JPEG has the 8×8 blocks the areas touch set flat in its coefficients.
/// A soft mask or stencil mask is blanked in the same place, since a mask can hold the shape of letters. An area is
/// rounded outwards to whole samples or blocks. Any other image, or one that cannot be read exactly, is not blanked:
/// the caller removes it whole.
/// </summary>
internal sealed class ImageBlanker(RedactionOutput output)
{
    private PdfReader Reader => output.Reader;

    /// <summary>The copy's object number, or null when the image must be removed whole.</summary>
    public int? Blank(PdfStream image, Affine ctm, List<RedactionArea> hits)
    {
        if (!Geom.TryInvert(ctm, out Affine toImage)) return null;
        return BlankStream(image, toImage, hits, mask: false);
    }

    private int? BlankStream(PdfStream image, Affine toImage, List<RedactionArea> hits, bool mask)
    {
        int width = Int(image, "Width"), height = Int(image, "Height");
        if (width <= 0 || height <= 0 || width > 1 << 16 || height > 1 << 16) return null;
        var ranges = hits.Select(a => PixelRange(toImage, a.Rect, width, height)).Where(r => r is not null).Select(r => r!.Value).ToList();

        List<string> filters = Filters(image);
        var entries = new List<KeyValuePair<string, PdfValue>>();
        // A mask of the image is blanked in the same place; a mask that cannot be blanked takes the image with it.
        foreach (var e in image.Entries)
        {
            if (e.Key is "Metadata" or "Alternates" or "OPI" or "PieceInfo" or "StructParent" or "Measure" or "PtData") continue;
            if (!mask && e.Key is "SMask" or "Mask" && Reader.Resolve(e.Value) is PdfStream m)
            {
                if (BlankStream(m, toImage, hits, mask: true) is not { } maskId) return null;
                entries.Add(new(e.Key, new PdfOutputRef(maskId)));
                continue;
            }
            entries.Add(e);
        }

        if (filters.Count == 0 || filters is ["FlateDecode" or "Fl"])
        {
            byte[]? samples = Samples(image, width, height);
            if (samples is null) return null;
            int bits = ImageMask(image) ? 1 : Int(image, "BitsPerComponent");
            int components = ImageMask(image) ? 1 : Components(Reader.Resolve(image.Get("ColorSpace")));
            long rowBytes = ((long)width * bits * components + 7) / 8;
            foreach (var (c0, r0, c1, r1) in ranges)
                for (int row = r0; row <= r1; row++)
                    ClearBits(samples.AsSpan((int)(row * rowBytes), (int)rowBytes), (long)c0 * bits * components, (long)(c1 + 1) * bits * components);
            return output.WriteStream(new PdfDict([.. entries.Where(e => e.Key != "DecodeParms")]), samples, "FlateDecode");
        }
        if (filters is ["DCTDecode" or "DCT"])
        {
            byte[]? jpeg = JpegBlanker.Blank(image.Data.ToArray(), width, height, ranges);
            if (jpeg is null) return null;
            return output.WriteStream(new PdfDict(entries), jpeg, "DCTDecode");
        }
        return null;
    }

    /// <summary>The image's samples, exactly as many as its size needs; null when they cannot all be read.</summary>
    private byte[]? Samples(PdfStream image, int width, int height)
    {
        bool mask = ImageMask(image);
        int bits = mask ? 1 : Int(image, "BitsPerComponent");
        int components = mask ? 1 : Components(Reader.Resolve(image.Get("ColorSpace")));
        if (bits is not (1 or 2 or 4 or 8 or 16) || components is < 1 or > 32) return null;
        long rowBytes = ((long)width * bits * components + 7) / 8, length = rowBytes * height;
        if (length > ReaderLimits.DecodedStreamBytes) return null;
        byte[] data;
        try { data = Reader.Decode(image); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
        // Bytes past the last row could hold anything; a short image has rows a viewer fills its own way.
        return data.Length < length ? null : data[..(int)length];
    }

    /// <summary>The columns and rows an area covers, rounded outwards: the image's unit square, row 0 at its top.</summary>
    private static (int C0, int R0, int C1, int R1)? PixelRange(Affine toImage, Rect area, int width, int height)
    {
        Rect uv = Rect.Around([toImage.Apply(area.X0, area.Y0), toImage.Apply(area.X1, area.Y0), toImage.Apply(area.X1, area.Y1), toImage.Apply(area.X0, area.Y1)]);
        uv = uv.Intersect(new Rect(0, 0, 1, 1));
        if (uv.X0 > uv.X1 || uv.Y0 > uv.Y1) return null;
        int c0 = (int)Math.Floor(uv.X0 * width), c1 = (int)Math.Ceiling(uv.X1 * width) - 1;
        int r0 = (int)Math.Floor((1 - uv.Y1) * height), r1 = (int)Math.Ceiling((1 - uv.Y0) * height) - 1;
        c0 = Math.Clamp(c0, 0, width - 1); c1 = Math.Clamp(c1, c0, width - 1);
        r0 = Math.Clamp(r0, 0, height - 1); r1 = Math.Clamp(r1, r0, height - 1);
        return (c0, r0, c1, r1);
    }

    /// <summary>Sets the bits from <paramref name="from"/> up to <paramref name="to"/> of a row to zero.</summary>
    private static void ClearBits(Span<byte> row, long from, long to)
    {
        for (long bit = from; bit < to;)
        {
            int index = (int)(bit / 8), offset = (int)(bit % 8);
            if (offset == 0 && to - bit >= 8)
            {
                row[index] = 0;
                bit += 8;
                continue;
            }
            row[index] &= (byte)~(0x80 >> offset);
            bit++;
        }
    }

    private bool ImageMask(PdfStream image) => Reader.Resolve(image.Get("ImageMask")) is PdfBool { Value: true };

    private int Int(PdfDict d, string key) => Reader.Resolve(d.Get(key)) is PdfNumber n && double.IsFinite(n.Value) ? n.IntValue : -1;

    private List<string> Filters(PdfStream s) => Reader.Resolve(s.Get("Filter")) switch
    {
        PdfName n => [n.Encoded],
        PdfArray a => [.. a.Items.Select(x => Reader.Resolve(x) is PdfName n ? n.Encoded : "?")],
        _ => [],
    };

    private int Components(PdfValue? space)
    {
        if (space is PdfName n) return n.Encoded switch { "DeviceGray" or "CalGray" => 1, "DeviceRGB" or "CalRGB" => 3, "DeviceCMYK" => 4, _ => -1 };
        if (space is not PdfArray { Items.Count: > 0 } a || Reader.Resolve(a.Items[0]) is not PdfName kind) return -1;
        return kind.Encoded switch
        {
            "Indexed" or "Separation" or "CalGray" => 1,
            "CalRGB" or "Lab" => 3,
            "ICCBased" when a.Items.Count > 1 && Reader.Resolve(a.Items[1]) is PdfStream icc && Reader.Resolve(icc.Get("N")) is PdfNumber nn => nn.IntValue,
            "DeviceN" when a.Items.Count > 1 && Reader.Resolve(a.Items[1]) is PdfArray names => names.Items.Count,
            _ => -1,
        };
    }
}
