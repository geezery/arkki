using System.Text;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>One operation of a content stream: its operator, its operands and, for an inline image, the image.</summary>
internal sealed record ContentOp(string Name, List<PdfValue> Operands)
{
    /// <summary>An inline image's dictionary (abbreviated keys as written) and its data exactly as stored.</summary>
    public (PdfDict Dict, byte[] Data)? Inline { get; init; }
}

/// <summary>
/// Splits a content stream into operations, keeping every operand as a parsed value so that what is written back
/// means exactly what the redactor understood. Comments are not operations and are dropped. An inline image's data is
/// found by its length where the image says it, and is refused when its end cannot be found for certain.
/// </summary>
internal sealed class ContentTokenizer(byte[] content, int maxDepth, Func<string, int?> namedSpaceComponents)
{
    // More operands than any operator takes, by far: a stream that piles them up is refused rather than kept in memory.
    private const int MaxOperands = 4096;

    private readonly PdfParser _p = new(content) { MaxDepth = maxDepth };

    public bool Next(out ContentOp op)
    {
        var operands = new List<PdfValue>();
        while (true)
        {
            _p.SkipWhiteAndComments();
            if (_p.Position >= content.Length)
            {
                op = null!;
                return false;
            }
            byte b = content[_p.Position];
            if (b is (byte)'/' or (byte)'(' or (byte)'<' or (byte)'[' or (byte)'+' or (byte)'-' or (byte)'.' || (b >= '0' && b <= '9'))
            {
                if (operands.Count >= MaxOperands) throw new InvalidDataException("A content stream piles up more operands than any operator takes.");
                operands.Add(_p.ReadObject());
                // A stray delimiter or unknown keyword inside an operand is read as null here and otherwise elsewhere.
                if (_p.IsIrregular) throw new InvalidDataException("A content stream has an operand that is malformed.");
                continue;
            }
            int at = _p.Position;
            string token = _p.ReadToken();
            if (token.Length == 0)
            {
                // A stray delimiter: ")" or "]" or "}" with nothing open. A viewer may read it otherwise, so it is refused.
                throw new InvalidDataException($"A content stream has a stray '{(char)content[at]}' at byte {at}.");
            }
            switch (token)
            {
                case "true": operands.Add(PdfBool.True); continue;
                case "false": operands.Add(PdfBool.False); continue;
                case "null": operands.Add(PdfNull.Instance); continue;
            }
            if (token == "BI")
            {
                op = new ContentOp("BI", []) { Inline = InlineImage() };
                return true;
            }
            if (token is "ID" or "EI") throw new InvalidDataException($"A content stream has '{token}' outside an inline image.");
            op = new ContentOp(token, operands);
            return true;
        }
    }

    private (PdfDict, byte[]) InlineImage()
    {
        var entries = new List<KeyValuePair<string, PdfValue>>();
        while (true)
        {
            _p.SkipWhiteAndComments();
            if (_p.Position >= content.Length) throw new InvalidDataException("An inline image has no data.");
            if (content[_p.Position] != '/')
            {
                if (_p.ReadToken() != "ID") throw new InvalidDataException("An inline image's dictionary is malformed.");
                break;
            }
            if (_p.ReadObject() is not PdfName key) throw new InvalidDataException("An inline image's dictionary is malformed.");
            if (entries.Count >= 64) throw new InvalidDataException("An inline image's dictionary is too long.");
            entries.Add(new(key.Encoded, _p.ReadObject()));
        }
        var dict = new PdfDict(entries);
        // One white-space character ends "ID"; the data starts after it.
        int start = _p.Position + 1;
        if (start > content.Length) throw new InvalidDataException("An inline image has no data.");
        int end = Filters(dict).Count == 0 ? UnfilteredEnd(dict, start) : FilteredEnd(dict, start);
        byte[] data = content[start..end];
        int i = end;
        while (i < content.Length && PdfParser.IsWhite(content[i])) i++;
        _p.Position = i + 2;
        return (dict, data);
    }

    private static List<string> Filters(PdfDict d) =>
        (d.Get("F") ?? d.Get("Filter")) switch
        {
            PdfName n => [n.Encoded],
            PdfArray a => [.. a.Items.Select(x => x is PdfName n ? n.Encoded : "?")],
            _ => [],
        };

    /// <summary>Unfiltered data is exactly as long as the image's rows; "EI" must follow it.</summary>
    private int UnfilteredEnd(PdfDict d, int start)
    {
        long width = Number(d, "W", "Width"), height = Number(d, "H", "Height");
        bool mask = (d.Get("IM") ?? d.Get("ImageMask")) is PdfBool { Value: true };
        long bits = mask ? 1 : Number(d, "BPC", "BitsPerComponent");
        int components = mask ? 1 : Components(d.Get("CS") ?? d.Get("ColorSpace"));
        if (width <= 0 || height <= 0 || bits is not (1 or 2 or 4 or 8 or 16) || components <= 0 || width > 1 << 20 || height > 1 << 20)
            throw new InvalidDataException("An inline image does not say its size, so where its data ends is not known.");
        long length = (width * bits * components + 7) / 8 * height;
        if (start + length > content.Length || !EndsAt(start + (int)length))
            throw new InvalidDataException("An inline image's data does not end where its size says.");
        return start + (int)length;
    }

    /// <summary>
    /// Filtered data has no stated length: its end is the first "EI" between white space after which the first filter's
    /// end of data stands where it can be checked, and from which the stream goes on with an operator or ends.
    /// </summary>
    private int FilteredEnd(PdfDict d, int start)
    {
        string first = Filters(d)[0];
        for (int i = start; i + 1 < content.Length; i++)
        {
            if (content[i] != 'E' || content[i + 1] != 'I' || i == 0 || !PdfParser.IsWhite(content[i - 1])) continue;
            int after = i + 2;
            if (after < content.Length && !PdfParser.IsWhite(content[after]) && !PdfParser.IsDelimiter(content[after])) continue;
            int end = i - 1;
            if (!FilterEndsHere(first, content.AsSpan(start, Math.Max(0, end - start)))) continue;
            if (!FollowedByContent(after)) continue;
            return end;
        }
        throw new InvalidDataException("Where an inline image's data ends cannot be found for certain.");
    }

    private bool EndsAt(int position)
    {
        int i = position;
        while (i < content.Length && PdfParser.IsWhite(content[i])) i++;
        if (i + 1 >= content.Length || content[i] != 'E' || content[i + 1] != 'I') return false;
        return i + 2 == content.Length || PdfParser.IsWhite(content[i + 2]) || PdfParser.IsDelimiter(content[i + 2]);
    }

    private static bool FilterEndsHere(string filter, ReadOnlySpan<byte> data)
    {
        while (data.Length > 0 && PdfParser.IsWhite(data[^1])) data = data[..^1];
        return filter switch
        {
            "AHx" or "ASCIIHexDecode" => data.Length > 0 && data[^1] == '>',
            "A85" or "ASCII85Decode" => data.EndsWith("~>"u8),
            "RL" or "RunLengthDecode" => data.Length > 0 && data[^1] == 128,
            "DCT" or "DCTDecode" => data.EndsWith(new byte[] { 0xFF, 0xD9 }),
            "Fl" or "FlateDecode" => Inflates(data),
            // LZW and fax data carry no end that can be checked here; such an image's end is not certain.
            _ => false,
        };
    }

    private static bool Inflates(ReadOnlySpan<byte> data)
    {
        try
        {
            using var input = new MemoryStream(data.ToArray());
            using var z = new System.IO.Compression.ZLibStream(input, System.IO.Compression.CompressionMode.Decompress);
            var buffer = new byte[8192];
            long total = 0;
            int read;
            while ((read = z.Read(buffer)) > 0)
                if ((total += read) > ReaderLimits.DecodedStreamBytes) return false;
            return input.Position == input.Length;
        }
        catch (InvalidDataException) { return false; }
        catch (IOException) { return false; }
    }

    private bool FollowedByContent(int after)
    {
        var p = new PdfParser(content) { Position = after, MaxDepth = maxDepth };
        p.SkipWhiteAndComments();
        if (p.Position >= content.Length) return true;
        byte b = content[p.Position];
        if (b is (byte)'/' or (byte)'(' or (byte)'<' or (byte)'[' or (byte)'+' or (byte)'-' or (byte)'.' || (b >= '0' && b <= '9')) return true;
        return ContentOperators.Known.Contains(p.ReadToken());
    }

    private static long Number(PdfDict d, string shortKey, string longKey) =>
        (d.Get(shortKey) ?? d.Get(longKey)) is PdfNumber n && double.IsFinite(n.Value) ? (long)n.Value : -1;

    private int Components(PdfValue? space) => space switch
    {
        PdfName { Encoded: "G" or "DeviceGray" or "CalGray" } => 1,
        PdfName { Encoded: "RGB" or "DeviceRGB" or "CalRGB" } => 3,
        PdfName { Encoded: "CMYK" or "DeviceCMYK" } => 4,
        PdfName n => namedSpaceComponents(n.Encoded) ?? -1,
        PdfArray { Items.Count: > 0 } a when a.Items[0] is PdfName { Encoded: "I" or "Indexed" } => 1,
        _ => -1,
    };

    /// <summary>Text for messages.</summary>
    public static string Describe(byte[] bytes) => Encoding.Latin1.GetString(bytes);
}

/// <summary>The operators of ISO 32000-2, and how many operands of which kind each takes.</summary>
internal static class ContentOperators
{
    public static readonly HashSet<string> Known =
    [
        "b", "B", "b*", "B*", "BDC", "BI", "BMC", "BT", "BX", "c", "cm", "CS", "cs", "d", "d0", "d1", "Do", "DP", "EI", "EMC",
        "ET", "EX", "f", "F", "f*", "G", "g", "gs", "h", "i", "ID", "j", "J", "K", "k", "l", "m", "M", "MP", "n", "q", "Q",
        "re", "RG", "rg", "ri", "s", "S", "SC", "sc", "SCN", "scn", "sh", "T*", "Tc", "Td", "TD", "Tf", "TJ", "Tj", "TL",
        "Tm", "Tr", "Ts", "Tw", "Tz", "v", "w", "W", "W*", "y", "'", "\"",
    ];

    /// <summary>
    /// True when the operands are what the operator takes. Colour operators take any number of numbers (and a pattern's
    /// name last); every other operator takes an exact list.
    /// </summary>
    public static bool Fits(string op, List<PdfValue> o)
    {
        bool Nums(int count) => o.Count == count && o.All(v => v is PdfNumber);
        return op switch
        {
            "b" or "B" or "b*" or "B*" or "BT" or "ET" or "EMC" or "EX" or "BX" or "f" or "F" or "f*" or "h" or "n" or "q" or "Q"
                or "s" or "S" or "W" or "W*" or "T*" => o.Count == 0,
            "w" or "J" or "j" or "M" or "i" or "Tc" or "Tw" or "Tz" or "TL" or "Ts" or "Tr" or "G" or "g" => Nums(1),
            "gs" or "Do" or "CS" or "cs" or "sh" or "MP" or "BMC" or "ri" => o.Count == 1 && o[0] is PdfName,
            "d" => o.Count == 2 && o[0] is PdfArray && o[1] is PdfNumber,
            "m" or "l" or "Td" or "TD" or "d0" => Nums(2),
            "RG" or "rg" => Nums(3),
            "K" or "k" or "re" or "v" or "y" => Nums(4),
            "c" or "cm" or "Tm" or "d1" => Nums(6),
            "Tf" => o.Count == 2 && o[0] is PdfName && o[1] is PdfNumber,
            "Tj" or "'" => o.Count == 1 && o[0] is PdfString,
            "\"" => o.Count == 3 && o[0] is PdfNumber && o[1] is PdfNumber && o[2] is PdfString,
            "TJ" => o.Count == 1 && o[0] is PdfArray,
            "BDC" or "DP" => o.Count == 2 && o[0] is PdfName && o[1] is PdfName or PdfDict,
            "SC" or "sc" => o.Count is > 0 and <= 32 && o.All(v => v is PdfNumber),
            "SCN" or "scn" => o.Count is > 0 and <= 33 && o.Take(o.Count - 1).All(v => v is PdfNumber) && o[^1] is PdfNumber or PdfName,
            _ => false,
        };
    }
}
