namespace Arkki.Pdf.Reading;

/// <summary>The filters that write bytes as letters, or runs of one byte short: ASCIIHex, ASCII85 and RunLength (ISO 32000-1, 7.4).</summary>
internal static class ByteFilters
{
    public static byte[] AsciiHex(ReadOnlySpan<byte> data, long maxBytes, Func<Exception> exceeded)
    {
        var output = new FilterOutput(data.Length / 2 + 1, maxBytes, exceeded);
        int high = -1;
        foreach (byte b in data)
        {
            if (b == '>') break;
            if (PdfParser.IsWhite(b)) continue;
            if (!char.IsAsciiHexDigit((char)b)) throw new InvalidDataException("An ASCIIHex stream holds a character that is not a hexadecimal digit.");
            int digit = Convert.ToInt32(((char)b).ToString(), 16);
            if (high < 0) high = digit;
            else { output.Add((byte)(high << 4 | digit)); high = -1; }
        }
        if (high >= 0) output.Add((byte)(high << 4)); // an odd digit stands for one with a zero after it
        return output.ToArray();
    }

    public static byte[] Ascii85(ReadOnlySpan<byte> data, long maxBytes, Func<Exception> exceeded)
    {
        var output = new FilterOutput(data.Length / 5 * 4 + 4, maxBytes, exceeded);
        long group = 0;
        int count = 0;
        // Some programs write the "<~" of a file of its own in front.
        int start = 0;
        while (start < data.Length && PdfParser.IsWhite(data[start])) start++;
        if (data[start..].StartsWith("<~"u8)) start += 2;
        foreach (byte b in data[start..])
        {
            if (b == '~') break;
            if (PdfParser.IsWhite(b)) continue;
            if (b == 'z' && count == 0) { output.Add(0, 4); continue; }
            if (b is < (byte)'!' or > (byte)'u') throw new InvalidDataException("An ASCII85 stream holds a character that is not of the code.");
            group = group * 85 + (b - '!');
            if (++count < 5) continue;
            Write(4);
        }
        if (count == 1) throw new InvalidDataException("An ASCII85 stream ends in the middle of a byte.");
        if (count > 0)
        {
            int bytes = count - 1;
            for (; count < 5; count++) group = group * 85 + 84;
            Write(bytes);
        }
        return output.ToArray();

        void Write(int bytes)
        {
            if (group > uint.MaxValue) throw new InvalidDataException("An ASCII85 stream holds a group greater than four bytes.");
            for (int i = 0; i < bytes; i++) output.Add((byte)(group >> (24 - 8 * i)));
            group = count = 0;
        }
    }

    public static byte[] RunLength(ReadOnlySpan<byte> data, long maxBytes, Func<Exception> exceeded)
    {
        var output = new FilterOutput(data.Length * 2, maxBytes, exceeded);
        for (int i = 0; i < data.Length;)
        {
            int length = data[i++];
            if (length == 128) break;
            if (length < 128)
            {
                // A stream cut short keeps what it has.
                int take = Math.Min(length + 1, data.Length - i);
                output.Add(data.Slice(i, take));
                i += take;
            }
            else if (i < data.Length) output.Add(data[i++], 257 - length);
        }
        return output.ToArray();
    }
}
