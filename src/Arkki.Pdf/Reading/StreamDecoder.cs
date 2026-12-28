using System.IO.Compression;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Decodes stream data for the reader's own use: cross-reference and object streams, page content, fonts, and the
/// images redaction blanks. An image's samples come out as the PDF describes them, so a decoded fax or JPEG image is
/// read like one stored plain. Imported streams are never decoded: they are copied in their stored form.
/// </summary>
internal static class StreamDecoder
{
    /// <summary>True for a filter that is decoded here.</summary>
    public static bool Reads(string filter) => filter is "FlateDecode" or "Fl" or "LZWDecode" or "LZW" or "ASCII85Decode" or "A85" or "ASCIIHexDecode" or "AHx"
        or "RunLengthDecode" or "RL" or "CCITTFaxDecode" or "CCF" or "DCTDecode" or "DCT";

    /// <summary>Decodes with the built-in limit, outside any reader's budget.</summary>
    public static byte[] Decode(PdfStream stream, Func<PdfValue?, PdfValue?> resolve) =>
        Decode(stream, resolve, ReaderLimits.DecodedStreamBytes, () => new InvalidDataException("A stream decodes to more than 256 MB; it is refused as a decompression bomb."));

    /// <summary>Decodes a stream's data by its filters, up to a limit.</summary>
    /// <param name="stream">The stream; its data is not changed.</param>
    /// <param name="resolve">Follows references of the file the stream belongs to.</param>
    /// <param name="maxBytes">What the stream may decode to: <see cref="ReaderLimits.DecodedStreamBytes"/>, or less.</param>
    /// <param name="exceeded">Makes the exception for a stream that decodes to more.</param>
    /// <param name="first">How many of the filters are followed: all of them unless said.</param>
    public static byte[] Decode(PdfStream stream, Func<PdfValue?, PdfValue?> resolve, long maxBytes, Func<Exception> exceeded, int first = int.MaxValue)
    {
        PdfValue? filter = resolve(stream.Get("Filter"));
        PdfValue? parms = resolve(stream.Get("DecodeParms"));
        List<PdfValue> filters = filter switch
        {
            null or PdfNull => [],
            PdfArray a => a.Items,
            _ => [filter],
        };
        byte[] data = stream.Data.ToArray();
        for (int i = 0; i < filters.Count && i < first; i++)
        {
            string name = resolve(filters[i]) is PdfName n ? n.Decoded : "";
            PdfDict? p = (parms is PdfArray pa ? (i < pa.Items.Count ? resolve(pa.Items[i]) : null) : parms) as PdfDict;
            data = name switch
            {
                "FlateDecode" or "Fl" => Predict(Inflate(data, maxBytes, exceeded), p, resolve),
                "LZWDecode" or "LZW" => Predict(LzwDecoder.Decode(data, Int(p, "EarlyChange", 1, resolve) == 0 ? 0 : 1, maxBytes, exceeded), p, resolve),
                "ASCII85Decode" or "A85" => ByteFilters.Ascii85(data, maxBytes, exceeded),
                "ASCIIHexDecode" or "AHx" => ByteFilters.AsciiHex(data, maxBytes, exceeded),
                "RunLengthDecode" or "RL" => ByteFilters.RunLength(data, maxBytes, exceeded),
                "CCITTFaxDecode" or "CCF" => CcittDecoder.Decode(data, Int(p, "K", 0, resolve), Int(p, "Columns", 1728, resolve), Int(p, "Rows", 0, resolve),
                    Bool(p, "EncodedByteAlign", resolve), Bool(p, "EndOfLine", resolve), Bool(p, "BlackIs1", resolve), maxBytes, exceeded),
                "DCTDecode" or "DCT" => Jpeg(data, p?.Get("ColorTransform") is null ? null : Int(p, "ColorTransform", 1, resolve), maxBytes, exceeded),
                _ => throw new NotSupportedException($"Stream filter /{name} is not supported here."),
            };
        }
        return data;
    }

    private static byte[] Jpeg(byte[] data, int? colorTransform, long maxBytes, Func<Exception> exceeded)
    {
        if (!JpegDecoder.CanDecode(data)) throw new NotSupportedException("A JPEG image is progressive or of another coding that is not supported here.");
        try { return JpegDecoder.Decode(data, colorTransform, maxBytes, exceeded); }
        catch (JpegException e) { throw new InvalidDataException("A JPEG image is damaged.", e); }
    }

    private static bool Bool(PdfDict? d, string key, Func<PdfValue?, PdfValue?> resolve) => resolve(d?.Get(key)) is PdfBool { Value: true };

    private static byte[] Inflate(byte[] data, long maxBytes, Func<Exception> exceeded)
    {
        using var input = new MemoryStream(data);
        using var output = new MemoryStream(Math.Min(data.Length * 4 + 64, 1 << 20));
        bool over = false;
        // Borrowed: a page has a handful of streams and a file thousands, and a buffer of this size for each was most of
        // what reading a file allocated.
        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            using var z = new ZLibStream(input, CompressionMode.Decompress);
            int read;
            while ((read = z.Read(buffer)) > 0)
            {
                if (output.Length + read > maxBytes) { over = true; throw exceeded(); }
                output.Write(buffer, 0, read);
            }
        }
        catch (IOException e) when (!over)
        {
            // Truncated or slightly corrupt data: keep what was decoded (readers commonly do).
            if (output.Length == 0) throw new InvalidDataException("A compressed stream is damaged.", e);
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
        return output.ToArray();
    }

    private static int Int(PdfDict? d, string key, int fallback, Func<PdfValue?, PdfValue?> resolve) =>
        d is not null && resolve(d.Get(key)) is PdfNumber n ? n.IntValue : fallback;

    private static byte[] Predict(byte[] data, PdfDict? parms, Func<PdfValue?, PdfValue?> resolve)
    {
        int predictor = Int(parms, "Predictor", 1, resolve);
        if (predictor < 2) return data;
        int colors = Int(parms, "Colors", 1, resolve);
        int bits = Int(parms, "BitsPerComponent", 8, resolve);
        int columns = Int(parms, "Columns", 1, resolve);
        // Numbers no image has would give rows of no or negative length, which the loops below never get past.
        if (colors is < 1 or > 1024 || bits is not (1 or 2 or 4 or 8 or 16) || columns < 1)
            throw new InvalidDataException("A compressed stream has invalid /DecodeParms.");
        int bpp = Math.Max(1, (colors * bits + 7) / 8);
        long rowBytes = ((long)colors * bits * columns + 7) / 8;
        // Not one whole row: there is nothing to undo, and nothing to allocate for.
        if (rowBytes > data.Length || data.Length == 0) return predictor == 2 ? data : [];
        int rowLength = (int)rowBytes;

        if (predictor == 2)
        {
            var outTiff = (byte[])data.Clone();
            if (bits != 8)
            {
                for (int row = 0; row + rowLength <= outTiff.Length; row += rowLength) UndoTiff(outTiff.AsSpan(row, rowLength), colors, bits, columns);
                return outTiff;
            }
            for (int row = 0; row + rowLength <= outTiff.Length; row += rowLength)
                for (int i = bpp; i < rowLength; i++) outTiff[row + i] += outTiff[row + i - bpp];
            return outTiff;
        }

        // PNG predictors: every row starts with its filter type byte.
        int rows = data.Length / (rowLength + 1);
        var result = new byte[rows * rowLength];
        var prev = new byte[rowLength];
        for (int r = 0; r < rows; r++)
        {
            int src = r * (rowLength + 1);
            byte type = data[src];
            Span<byte> cur = result.AsSpan(r * rowLength, rowLength);
            data.AsSpan(src + 1, rowLength).CopyTo(cur);
            for (int i = 0; i < rowLength; i++)
            {
                int left = i >= bpp ? cur[i - bpp] : 0, up = prev[i], upLeft = i >= bpp ? prev[i - bpp] : 0;
                cur[i] += type switch
                {
                    1 => (byte)left,
                    2 => (byte)up,
                    3 => (byte)((left + up) / 2),
                    4 => (byte)Paeth(left, up, upLeft),
                    _ => 0,
                };
            }
            cur.CopyTo(prev);
        }
        return result;
    }

    /// <summary>Adds each component of a row to the one of the pixel before, for components that are not whole bytes or are two.</summary>
    private static void UndoTiff(Span<byte> row, int colors, int bits, int columns)
    {
        var left = new int[colors];
        for (int i = 0; i < columns * colors; i++)
        {
            int at = i * bits / 8, shift = 8 - bits - i * bits % 8;
            ref int sum = ref left[i % colors];
            if (bits == 16)
            {
                sum = (sum + (row[at] << 8 | row[at + 1])) & 0xFFFF;
                (row[at], row[at + 1]) = ((byte)(sum >> 8), (byte)sum);
                continue;
            }
            int mask = (1 << bits) - 1;
            sum = (sum + (row[at] >> shift)) & mask;
            row[at] = (byte)(row[at] & ~(mask << shift) | sum << shift);
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
