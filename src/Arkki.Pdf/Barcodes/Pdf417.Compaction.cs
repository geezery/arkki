using System.Numerics;

namespace Arkki.Pdf.Barcodes;

public sealed partial class Pdf417
{
    // Codewords that change the compaction mode. A symbol starts in text compaction.
    private const int LatchText = 900, LatchBytes = 901, LatchNumeric = 902, ShiftByte = 913, LatchBytesBySix = 924;
    // The sub-modes of text compaction; a symbol starts in Alpha.
    private const int Alpha = 0, Lower = 1, Mixed = 2, Punctuation = 3;
    // A run of digits is worth numeric compaction from this length on.
    private const int NumericRun = 13;

    // The characters of the mixed and punctuation sub-modes by their value. Value 25 of the mixed
    // sub-mode is a latch, not a character.
    private const string MixedCharacters = "0123456789&\r\t,:#-.$/+%*=^\0 ";
    private const string PunctuationCharacters = ";<>@[\\]_`~!\r\t,:\n-.$/\"|*()?{}'";

    private enum Mode { Text, Bytes, Numeric }

    /// <summary>The data codewords for <paramref name="text"/>, without the length descriptor and padding.</summary>
    private static List<int> Compact(string text)
    {
        if (text.Length == 0) throw new ArgumentException("Nothing to encode.", nameof(text));
        foreach (char c in text)
            if (c > 255) throw new ArgumentException($"PDF417 holds ISO 8859-1 (Latin-1) characters; '{c}' is not one.", nameof(text));

        // Stretches that text compaction can hold, and the stretches of other bytes between them.
        var stretches = new List<(bool IsText, int Start, int Length)>();
        for (int i = 0; i < text.Length;)
        {
            bool isText = IsText(text[i]);
            int start = i;
            while (i < text.Length && IsText(text[i]) == isText) i++;
            stretches.Add((isText, start, i - start));
        }
        // A few text characters between bytes cost less as bytes than as two changes of mode.
        for (int i = 1; i + 1 < stretches.Count; i++)
        {
            if (!stretches[i].IsText || stretches[i].Length >= 5) continue;
            stretches[i - 1] = (false, stretches[i - 1].Start, stretches[i - 1].Length + stretches[i].Length + stretches[i + 1].Length);
            stretches.RemoveRange(i, 2);
            i--;
        }

        var codewords = new List<int>(text.Length);
        Mode mode = Mode.Text;
        int submode = Alpha;
        foreach ((bool isText, int start, int length) in stretches)
        {
            if (!isText)
            {
                // One byte in the middle of text is shifted in, and the text goes on in its sub-mode.
                if (length == 1 && mode == Mode.Text)
                {
                    codewords.Add(ShiftByte);
                    codewords.Add(text[start]);
                    continue;
                }
                codewords.Add(length % 6 == 0 ? LatchBytesBySix : LatchBytes);
                Bytes(text.AsSpan(start, length), codewords);
                mode = Mode.Bytes;
                continue;
            }

            int end = start + length;
            for (int i = start; i < end;)
            {
                int digits = DigitRun(text, i, end);
                if (digits >= NumericRun)
                {
                    codewords.Add(LatchNumeric);
                    Numeric(text.AsSpan(i, digits), codewords);
                    mode = Mode.Numeric;
                    i += digits;
                    continue;
                }
                // Text up to the next run of digits that is long enough for numeric compaction.
                int next = i + Math.Max(digits, 1);
                while (next < end)
                {
                    int run = DigitRun(text, next, end);
                    if (run >= NumericRun) break;
                    next += Math.Max(run, 1);
                }
                if (mode != Mode.Text)
                {
                    codewords.Add(LatchText);
                    mode = Mode.Text;
                    submode = Alpha;
                }
                submode = Text(text.AsSpan(i, next - i), submode, codewords);
                i = next;
            }
        }
        return codewords;
    }

    private static bool IsText(char c) => c is >= ' ' and <= '~' or '\t' or '\n' or '\r';

    private static int DigitRun(string text, int start, int end)
    {
        int i = start;
        while (i < end && char.IsAsciiDigit(text[i])) i++;
        return i - start;
    }

    /// <summary>
    /// Text compaction: two values of 0 to 29 in a codeword. Each sub-mode holds some characters and
    /// the latches and shifts to the others. Returns the sub-mode the text ends in.
    /// </summary>
    private static int Text(ReadOnlySpan<char> text, int submode, List<int> codewords)
    {
        var values = new List<int>(text.Length + 8);
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            bool upper = c is >= 'A' and <= 'Z' or ' ', lower = c is >= 'a' and <= 'z' or ' ';
            int mixed = MixedCharacters.IndexOf(c), punctuation = PunctuationCharacters.IndexOf(c);
            switch (submode)
            {
                case Alpha:
                    if (upper) values.Add(c == ' ' ? 26 : c - 'A');
                    else if (lower) { submode = Lower; values.Add(27); continue; }
                    else if (mixed >= 0) { submode = Mixed; values.Add(28); continue; }
                    else { values.Add(29); values.Add(punctuation); }
                    break;
                case Lower:
                    if (lower) values.Add(c == ' ' ? 26 : c - 'a');
                    else if (upper) { values.Add(27); values.Add(c - 'A'); }
                    else if (mixed >= 0) { submode = Mixed; values.Add(28); continue; }
                    else { values.Add(29); values.Add(punctuation); }
                    break;
                case Mixed:
                    if (mixed >= 0) values.Add(mixed);
                    else if (upper) { submode = Alpha; values.Add(28); continue; }
                    else if (lower) { submode = Lower; values.Add(27); continue; }
                    // Two punctuation characters in a row are worth a latch; one is shifted in.
                    else if (i + 1 < text.Length && PunctuationCharacters.Contains(text[i + 1])) { submode = Punctuation; values.Add(25); continue; }
                    else { values.Add(29); values.Add(punctuation); }
                    break;
                default:
                    if (punctuation >= 0) values.Add(punctuation);
                    else { submode = Alpha; values.Add(29); continue; }
                    break;
            }
            i++;
        }

        // An odd value out is paired with 29: a shift that nothing follows in most sub-modes, but
        // the latch to Alpha in the punctuation sub-mode.
        if (values.Count % 2 == 1)
        {
            values.Add(29);
            if (submode == Punctuation) submode = Alpha;
        }
        for (int i = 0; i < values.Count; i += 2) codewords.Add(values[i] * 30 + values[i + 1]);
        return submode;
    }

    /// <summary>Byte compaction: six bytes in five codewords, and what is left over one byte to a codeword.</summary>
    internal static void Bytes(ReadOnlySpan<char> bytes, List<int> codewords)
    {
        int i = 0;
        Span<int> group = stackalloc int[5];
        for (; bytes.Length - i >= 6; i += 6)
        {
            long value = 0;
            for (int k = 0; k < 6; k++) value = value << 8 | bytes[i + k];
            for (int k = 4; k >= 0; k--, value /= 900) group[k] = (int)(value % 900);
            foreach (int codeword in group) codewords.Add(codeword);
        }
        for (; i < bytes.Length; i++) codewords.Add(bytes[i]);
    }

    /// <summary>Numeric compaction: up to 44 digits at a time, written after a leading 1 as one number in base 900.</summary>
    private static void Numeric(ReadOnlySpan<char> digits, List<int> codewords)
    {
        var group = new List<int>(15);
        for (int i = 0; i < digits.Length; i += 44)
        {
            BigInteger value = BigInteger.One;
            foreach (char d in digits.Slice(i, Math.Min(44, digits.Length - i))) value = value * 10 + (d - '0');
            group.Clear();
            for (; !value.IsZero; value /= 900) group.Add((int)(value % 900));
            for (int k = group.Count - 1; k >= 0; k--) codewords.Add(group[k]);
        }
    }
}
