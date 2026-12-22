using System.IO.Compression;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Unicode compatibility decomposition (NFKD, Unicode 16) with a table of its own. .NET's <c>string.Normalize</c>
/// asks the system's ICU, whose version differs between machines, and returns its input unchanged where globalization
/// is invariant, as in many containers; a search must find the same text everywhere.
/// <para>Two texts are equal after NFKC exactly when they are equal after NFKD, so for comparing them the
/// decomposition alone is enough and no composition is needed.</para>
/// </summary>
/// <remarks>
/// The table, unicode-nfkd.bin, is zlib-compressed and made of unsigned LEB128 numbers. First a count, and for each
/// character that decomposes: its distance from the one before, the number of characters it becomes, and those.
/// Then a count, and for each stretch of combining marks of one class: its distance from the start of the one before,
/// its length and the canonical combining class. It was generated from Python's <c>unicodedata</c>; the tests compare
/// the two where Python is installed. Hangul syllables are not in it: they decompose by arithmetic.
/// </remarks>
internal static class UnicodeFolding
{
    private static readonly Lazy<(Dictionary<int, int[]> Decompositions, Dictionary<int, byte> Classes)> Table = new(Load);

    /// <summary>The canonical combining class of a character; 0 for one that stands by itself.</summary>
    public static int CombiningClass(int codePoint) => codePoint < 0x300 ? 0 : Table.Value.Classes.GetValueOrDefault(codePoint);

    /// <summary>What a character decomposes to, or null when it stays as it is. Marks are not put in order here.</summary>
    public static int[]? Decompose(int codePoint)
    {
        if (codePoint < 0xA0) return null;
        // A Hangul syllable: a leading consonant, a vowel and maybe a trailing consonant (Unicode, section 3.12).
        if (codePoint is >= 0xAC00 and <= 0xD7A3)
        {
            int s = codePoint - 0xAC00, trail = s % 28;
            int lead = 0x1100 + s / 588, vowel = 0x1161 + s % 588 / 28;
            return trail == 0 ? [lead, vowel] : [lead, vowel, 0x11A7 + trail];
        }
        return Table.Value.Decompositions.GetValueOrDefault(codePoint);
    }

    /// <summary>
    /// Decomposes a text. <paramref name="origins"/> gets, for each char of the result, the index of the char of
    /// <paramref name="text"/> it came from.
    /// </summary>
    public static string Decompose(string text, List<int> origins)
    {
        var output = new System.Text.StringBuilder(text.Length);
        var marks = new List<(int Class, int CodePoint, int Origin)>();
        void Flush()
        {
            // Marks on one letter go in the order of their classes; those of one class keep theirs (a stable sort).
            IEnumerable<(int Class, int CodePoint, int Origin)> ordered = marks.Count > 1 ? marks.OrderBy(m => m.Class) : marks;
            foreach (var m in ordered) Append(m.CodePoint, m.Origin);
            marks.Clear();
        }
        void Append(int codePoint, int origin)
        {
            int before = output.Length;
            if (codePoint < 0x10000) output.Append((char)codePoint);
            else output.Append(char.ConvertFromUtf32(codePoint));
            for (int k = before; k < output.Length; k++) origins.Add(origin);
        }
        void Take(int codePoint, int origin)
        {
            int c = CombiningClass(codePoint);
            if (c != 0) { marks.Add((c, codePoint, origin)); return; }
            if (marks.Count > 0) Flush();
            Append(codePoint, origin);
        }
        for (int i = 0; i < text.Length; i++)
        {
            int at = i, codePoint = text[i];
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) codePoint = char.ConvertToUtf32(text[i], text[++i]);
            if (Decompose(codePoint) is { } parts) foreach (int part in parts) Take(part, at);
            else Take(codePoint, at);
        }
        Flush();
        return output.ToString();
    }

    private static (Dictionary<int, int[]>, Dictionary<int, byte>) Load()
    {
        using Stream resource = typeof(UnicodeFolding).Assembly.GetManifestResourceStream("Arkki.Pdf.unicode-nfkd.bin")!;
        using var z = new ZLibStream(resource, CompressionMode.Decompress);
        using var data = new BufferedStream(z);
        int Next()
        {
            int value = 0;
            for (int shift = 0; ; shift += 7)
            {
                int b = data.ReadByte();
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
            }
        }
        int count = Next();
        var decompositions = new Dictionary<int, int[]>(count);
        for (int i = 0, codePoint = 0; i < count; i++)
        {
            codePoint += Next();
            var parts = new int[Next()];
            for (int k = 0; k < parts.Length; k++) parts[k] = Next();
            decompositions[codePoint] = parts;
        }
        var classes = new Dictionary<int, byte>();
        count = Next();
        for (int i = 0, start = 0; i < count; i++)
        {
            start += Next();
            int length = Next(), value = Next();
            for (int k = 0; k < length; k++) classes[start + k] = (byte)value;
        }
        return (decompositions, classes);
    }
}
