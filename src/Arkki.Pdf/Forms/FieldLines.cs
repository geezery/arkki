namespace Arkki.Pdf;

/// <summary>
/// The lines a multiline field shows its value in. A viewer wraps the text while it is typed, but shows and prints the
/// appearance as it was written, so the appearance must be wrapped too.
/// </summary>
internal static class FieldLines
{
    /// <summary>
    /// The value's own lines, each wrapped at its spaces to <paramref name="width"/>. A line that fits is left as it is,
    /// spaces and all, and a word wider than the field is divided.
    /// </summary>
    public static List<string> Wrap(string value, double width, Func<string, double> measure)
    {
        var lines = new List<string>();
        foreach (string line in value.Replace("\r\n", "\n").Split('\n'))
        {
            int start = 0;
            while (true)
            {
                int end = start + Fitting(line, start, width, measure);
                if (end == line.Length) break;
                // A space may hang over the edge, so the character after the last that fits counts as a place to break.
                int space = line.LastIndexOf(' ', end, end - start + 1);
                if (space > start && !line.AsSpan(start, space - start).IsWhiteSpace()) end = space;
                lines.Add(line[start..end]);
                start = end;
                while (start < line.Length && line[start] == ' ') start++;
            }
            lines.Add(line[start..]);
        }
        return lines;
    }

    /// <summary>
    /// How many characters from <paramref name="start"/> fit the width: at least one, and never half a surrogate pair.
    /// The search doubles its reach and then halves it, so what it costs depends on the width and not on the value.
    /// </summary>
    private static int Fitting(string text, int start, double width, Func<string, double> measure)
    {
        int left = text.Length - start;
        bool Fits(int n) => measure(text.Substring(start, n)) <= width;
        int high = Math.Min(32, left);
        while (Fits(high))
        {
            if (high == left) return left;
            high = Math.Min(high * 2, left);
        }
        int low = 0;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (Fits(middle)) low = middle;
            else high = middle;
        }
        low = Math.Max(low, 1);
        if (!char.IsHighSurrogate(text[start + low - 1])) return low;
        return low > 1 ? low - 1 : Math.Min(2, left);
    }
}
