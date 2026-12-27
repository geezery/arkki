namespace Arkki.Pdf.Reading;

/// <summary>
/// The LZW filter (ISO 32000-1, 7.4.4): codes of 9 to 12 bits, each for a string seen before. Every string is a stretch
/// of the output already written, so the table holds places and lengths and no bytes.
/// </summary>
internal static class LzwDecoder
{
    private const int Clear = 256, End = 257;

    /// <param name="data">The coded bytes.</param>
    /// <param name="earlyChange">1 when codes grow one code sooner than they must, as is usual; 0 when they do not.</param>
    /// <param name="maxBytes">What the stream may decode to.</param>
    /// <param name="exceeded">Makes the exception for a stream that decodes to more.</param>
    /// <exception cref="InvalidDataException">The stream uses a code that has no meaning yet.</exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, int earlyChange, long maxBytes, Func<Exception> exceeded)
    {
        var output = new FilterOutput(data.Length * 3, maxBytes, exceeded);
        var start = new int[4096];
        var length = new int[4096];
        int next = 258, size = 9, previousStart = -1, previousLength = 0;
        int bits = 0, held = 0;
        foreach (byte b in data)
        {
            bits = (bits << 8 | b) & 0xFFFFFF;
            held += 8;
            if (held < size) continue;
            int code = bits >> (held - size) & ((1 << size) - 1);
            held -= size;
            if (code == End) break;
            if (code == Clear) { (next, size, previousStart) = (258, 9, -1); continue; }

            int at = output.Length, count;
            if (code < 256) { output.Add((byte)code); count = 1; }
            else if (code < next) { count = length[code]; output.Repeat(start[code], count); }
            // The code being defined just now: the string before, and its first byte again.
            else if (code == next && previousStart >= 0) { count = previousLength + 1; output.Repeat(previousStart, count); }
            else throw new InvalidDataException("An LZW stream uses a code it has not defined.");

            // The new string is the one before and the first byte of this one, which stands right after it.
            if (previousStart >= 0 && next < 4096) (start[next], length[next]) = (previousStart, previousLength + 1);
            if (previousStart >= 0 && next < 4096) next++;
            (previousStart, previousLength) = (at, count);
            if (size < 12 && next + earlyChange >= 1 << size) size++;
        }
        return output.ToArray();
    }
}
