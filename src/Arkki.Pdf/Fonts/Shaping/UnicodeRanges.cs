namespace Arkki.Pdf.Fonts;

/// <summary>
/// What right-to-left text needs to know of characters, from the Unicode Character Database, version 16: the classes of
/// the bidirectional algorithm, mirrored characters, paired brackets, how letters join, and the combining classes of
/// Hebrew and Arabic marks. .NET has the first of these but keeps it to itself. Written as runs: how far the next run
/// starts from the last, in hex, and what it is.
/// </summary>
internal static class UnicodeRanges
{
    /// <summary>One letter for each class, in the order of <see cref="BidiClass"/>.</summary>
    private const string Classes = "LRAESTNCMBPGWOefgh<lrs>";

    private static readonly (int[] Starts, byte[] Values) Bidi = Runs(BidiRuns, v => (byte)Classes.IndexOf(v[0]));
    private static readonly (int[] Starts, byte[] Values) Joins = Runs(JoiningRuns, v => (byte)v[0]);
    private static readonly (int[] Starts, byte[] Values) Combining = Runs(CombiningRuns, v => Convert.ToByte(v, 16));
    private static readonly Dictionary<int, int> Mirrors = Pairs(MirrorPairs, both: true), Brackets = Pairs(BracketPairs, both: false);
    private static readonly HashSet<int> Closing = [.. Brackets.Values];

    public static BidiClass BidiClassOf(int codePoint) => (BidiClass)Find(Bidi, codePoint);

    /// <summary>How a character joins its neighbours: D on both sides, R only on the right, L only on the left, C as if a line went on, T not seen, U not at all.</summary>
    public static char JoiningOf(int codePoint) =>
        Find(Joins, codePoint) is var type && type != 'U' ? (char)type
        : System.Globalization.CharUnicodeInfo.GetUnicodeCategory(codePoint) is System.Globalization.UnicodeCategory.NonSpacingMark
            or System.Globalization.UnicodeCategory.EnclosingMark or System.Globalization.UnicodeCategory.Format && codePoint is not (0x200C or 0x2066 or 0x2067 or 0x2068 or 0x2069 or 0x202F
                // Signs that stand in the line among Arabic letters, such as the end of an ayah: the letters do not join across them.
                or >= 0x600 and <= 0x605 or 0x6DD or 0x8E2 or 0x890 or 0x891) ? 'T' : 'U';

    /// <summary>
    /// The canonical combining class of a mark of the Hebrew, Arabic and neighbouring blocks (U+0591 to U+08FF, U+FB1E):
    /// the number by which Unicode orders the marks on one letter. 0 for a letter, and for the marks of other scripts.
    /// </summary>
    public static int CombiningClassOf(int codePoint) => Find(Combining, codePoint);

    /// <summary>The character that looks as this one does in a mirror, such as ')' for '('; the character itself when it has none.</summary>
    public static int MirrorOf(int codePoint) => Mirrors.GetValueOrDefault(codePoint, codePoint);

    /// <summary>For an opening bracket the one that closes it; 0 for any other character.</summary>
    public static int ClosingOf(int codePoint) => Brackets.GetValueOrDefault(codePoint);

    public static bool IsClosing(int codePoint) => Closing.Contains(codePoint);

    private static byte Find((int[] Starts, byte[] Values) runs, int codePoint)
    {
        int at = Array.BinarySearch(runs.Starts, codePoint);
        return runs.Values[at >= 0 ? at : ~at - 1];
    }

    private static (int[], byte[]) Runs(string text, Func<string, byte> value)
    {
        string[] parts = text.Split(' ');
        var starts = new int[parts.Length];
        var values = new byte[parts.Length];
        int at = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            int point = parts[i].IndexOf('.');
            starts[i] = at += Convert.ToInt32(parts[i][..point], 16);
            values[i] = value(parts[i][(point + 1)..]);
        }
        return (starts, values);
    }

    private static Dictionary<int, int> Pairs(string text, bool both)
    {
        var pairs = new Dictionary<int, int>();
        int at = 0;
        foreach (string part in text.Split(' '))
        {
            int sign = part.IndexOfAny(['+', '-']);
            at += Convert.ToInt32(part[..sign], 16);
            int other = at + (part[sign] == '+' ? 1 : -1) * Convert.ToInt32(part[(sign + 1)..], 16);
            pairs[at] = other;
            if (both) pairs[other] = at;
        }
        return pairs;
    }

    private const string BidiRuns =
        "0.B 9.G 1.P 1.G 1.W 1.P 1.B E.P 3.G 1.W 1.O 2.T 3.O 5.S 1.C 1.S 1.C 2.E A.C 1.O 6.L 1A.O 6.L 1A.O 4.B 6.P 1.B 1A.C 1.O 1.T 4.O 4.L 1.O 2.B " +
        "1.O 2.T 2.E 2.O 1.L 1.O 3.E 1.L 1.O 5.L 17.O 1.L 1F.O 1.L 1C1.O 2.L 7.O E.L 2.O E.L 5.O 9.L 1.O 11.M 70.L 4.O 2.L 8.O 1.L 5.O 2.L 1.O 1.L " +
        "6E.O 1.L 8C.M 7.L 100.O 1.L 2.O 2.T 1.R 1.M 2D.R 1.M 1.R 1.M 2.R 1.M 2.R 1.M 1.R 38.N 6.O 2.A 1.T 2.A 1.C 1.A 1.O 2.M B.A 30.M 15.N A.T 1.N " +
        "2.A 3.M 1.A 65.M 7.N 1.O 1.M 6.A 2.M 2.O 1.M 4.A 2.E A.A 17.M 1.A 1E.M 1B.A 5B.M B.A F.R 2B.M 9.R 2.O 4.R 3.M 1.R 18.M 4.R 1.M 9.R 1.M 3.R " +
        "1.M 5.R 2B.M 3.R 4.A 30.N 2.A 5.M 9.A 2A.M 18.N 1.M 20.L 37.M 1.L 1.M 1.L 4.M 8.L 4.M 1.L 3.M 7.L A.M 2.L 1D.M 1.L 3A.M 1.L 4.M 4.L 8.M 1.L " +
        "14.M 2.L E.T 2.L 7.T 1.L 2.M 1.L 2.M 2.L 39.M 1.L 4.M 2.L 4.M 2.L 2.M 3.L 3.M 1.L 1E.M 2.L 3.M 1.L B.M 2.L 39.M 1.L 4.M 5.L 1.M 2.L 4.M 1.L " +
        "14.M 2.L D.T 1.L 8.M 6.L 1.M 1.L 3A.M 1.L 2.M 1.L 1.M 4.L 8.M 1.L 7.M 2.L B.M 2.L 1E.M 1.L 3D.M 1.L C.M 1.L 25.O 6.T 1.O 1.L 5.M 1.L 3.M 1.L " +
        "37.M 1.L 1.M 3.L 5.M 3.L 1.M 4.L 7.M 2.L B.M 2.L 14.O 7.L 2.M 1.L 3A.M 1.L F.M 2.L 14.M 2.L 1C.M 2.L 39.M 2.L 4.M 4.L 8.M 1.L 14.M 2.L 1D.M " +
        "1.L 48.M 1.L 7.M 3.L 1.M 1.L 5A.M 1.L 2.M 7.L 4.T 1.L 7.M 8.L 62.M 1.L 2.M 9.L B.M 7.L 49.M 2.L 1B.M 1.L 1.M 1.L 1.M 1.O 4.L 33.M E.L 1.M " +
        "5.L 1.M 2.L 5.M B.L 1.M 24.L 9.M 1.L 66.M 4.L 1.M 6.L 1.M 2.L 2.M 2.L 19.M 2.L 4.M 3.L 10.M 4.L D.M 1.L 2.M 2.L 6.M 1.L F.M 1.L 2BF.M 3.L " +
        "30.O A.L 66.O 1.L 27F.W 1.L 1A.O 2.L 75.M 3.L 1D.M 2.L 1E.M 2.L 1E.M 2.L 40.M 2.L 1.M 7.L 8.M 1.L 2.M B.L 7.T 1.L 1.M 1.L 12.O A.L 6.O B.M " +
        "3.B 1.M 1.L 75.M 2.L 22.M 1.L 76.M 3.L 4.M 2.L 9.M 1.L 6.M 3.L 4.O 1.L 3.O 2.L 98.O 22.L 17.M 2.L 2.M 1.L 3A.M 1.L 1.M 7.L 1.M 1.L 1.M 1.L " +
        "2.M 8.L 6.M A.L 2.M 1.L 30.M 1F.L 31.M 4.L 30.M 1.L 1.M 5.L 1.M 1.L 5.M 1.L 28.M 9.L C.M 2.L 20.M 4.L 2.M 2.L 1.M 3.L 38.M 1.L 1.M 2.L 3.M " +
        "1.L 1.M 3.L 3A.M 8.L 2.M 2.L 98.M 3.L 1.M D.L 1.M 7.L 4.M 1.L 6.M 1.L 3.M 2.L C6.M 40.L 1BD.O 1.L 1.O 3.L B.O 3.L D.O 3.L D.O 3.L D.O 2.L " +
        "1.W B.B 3.L 1.R 1.O 18.W 1.P 1.e 1.g 1.< 1.f 1.h 1.C 1.T 5.O F.C 1.O 1A.W 1.B 5.L 1.l 1.r 1.s 1.> 1.B 6.E 1.L 3.E 6.S 2.O 3.L 1.E A.S 2.O " +
        "3.L 11.T 30.M 21.L F.O 2.L 1.O 4.L 1.O 2.L A.O 1.L 1.O 3.L 5.O 6.L 1.O 1.L 1.O 1.L 1.O 1.L 4.T 1.L B.O 2.L 4.O 5.L 5.O 4.L 2.O 10.L 29.O 3.L " +
        "4.O 82.S 1.T 1.O 122.L 45.O 1A.L 1.O 94.L 16.O B.L 15.O 28.E 14.L 4E.O 1C2.L 1.O 153.L 100.O 274.L 2.O 20.L 1.O 69.L E5.O 6.L 4.M 3.L 7.O " +
        "7.L 7F.M 1.L 60.M 20.O 5E.L 22.O 1A.L 1.O 59.L C.O D6.L 1A.O 10.W 1.O 4.L 3.O 19.L 9.M 4.L 2.O 1.L 5.O 2.L 5.O 3.L 59.M 2.O 2.L 3.O 1.L 5A.O " +
        "1.L C4.O 26.L 9.O 1.L 2D.O 2.L 31.O 10.L 1C.O 3.L 32.O F.L C.O 4.L A7.O 4.L 63.O 2.L 1F.O 1.L 19C0.O 40.L 5690.O 37.L 146.O 3.L 5F.M 4.O 1.M " +
        "A.O 2.L 1E.M 2.L 50.M 2.L E.O 22.L 66.O 1.L 79.M 1.L 3.M 1.L 4.M 1.L 19.M 2.L 1.O 4.M 1.L B.T 2.L 3A.O 4.L 4C.M 2.L 1A.M 12.L D.M 1.L 26.M " +
        "8.L 19.M B.L 2E.M 3.L 30.M 1.L 2.M 4.L 2.M 2.L 27.M 1.L 43.M 6.L 2.M 2.L 2.M 2.L C.M 1.L 8.M 1.L 2F.M 1.L 33.M 1.L 1.M 3.L 2.M 2.L 5.M 2.L " +
        "1.M 1.L 2A.M 2.L 8.M 1.L 73.O 2.L 79.M 1.L 2.M 1.L 4.M 1.L 4F2F.R 1.M 1.R A.S 1.R 26.A 1EE.O 12.A 7F.O 1.B 20.A D.O 3.M 10.O A.L 6.M 10.O " +
        "20.C 1.O 1.C 1.L 1.O 1.C 1.O 9.T 1.O 2.S 2.O 3.L 1.O 1.T 2.O 1.L 4.A 8F.B 1.L 1.O 2.T 3.O 5.S 1.C 1.S 1.C 2.E A.C 1.O 6.L 1A.O 6.L 1A.O B.L " +
        "7A.T 2.O 3.T 2.L 1.O 7.L A.O 5.B 2.L 101.O 1.L 3E.O 4D.L 3.O D.L 3.O 1.L 5C.M 1.L E2.M 1.E 1B.L 7A.M 5.L 485.R 11F.O 1.R E1.M 3.R 1.M 2.R " +
        "5.M 4.R 28.M 3.R 4.M 1.R A5.M 2.R 52.O 7.R 1C0.A 24.M 4.A 8.N A.A 6.N A.R 1F.M 5.O 1.R F1.N 1F.R 2C.M 2.R 13.A 3C.M 4.R 30.A 16.M B.A 1F.R " +
        "12.M 4.R 7A.L 1.M 1.L 36.M F.L B.O 14.L A.M 1.L 2.M 2.L A.M 3.L 31.M 4.L 2.M 2.L 7.M 1.L 3D.M 3.L 24.M 5.L 1.M 8.L 3E.M 1.L C.M 2.L 34.M 9.L " +
        "A.M 4.L 2.M 1.L 5F.M 3.L 2.M 1.L 1.M 2.L 6.M 1.L 2.M 1.L 9D.M 1.L 3.M 8.L 15.M 2.L 39.M 2.L 3.M 1.L 25.M 7.L 3.M 5.L 46.M 6.L D.M 1.L 1.M " +
        "1.L 1.M 1.L E.M 2.L 55.M 8.L 2.M 3.L 1.M 1.L 17.M 1.L 54.M 6.L 1.M 1.L 4.M 2.L 1.M 2.L EE.M 4.L 6.M 2.L 1.M 2.L 1B.M 2.L 55.M 8.L 2.M 1.L " +
        "1.M 2.L 1F.O D.L 3E.M 1.L 1.M 1.L 2.M 6.L 1.M 1.L 65.M 1.L 1.M 1.L 2.M 4.L 1.M 5.L 103.M 9.L 1.M 2.L 100.M 2.L 1.M 1.L 4.M 1.L 90.M 4.L 2.M " +
        "2.L 4.M 1.L 20.M 6.L 2.M 2.L 28.M 6.L 2.M 4.L 8.M 1.L 9.M 6.L 2.M 3.L 2E.M D.L 1.M 2.L 196.M 7.L 1.M 6.L 54.M 16.L 2.M 7.L 1.M 2.L 1.M 2.L " +
        "7A.M 6.L 3.M 1.L 1.M 2.L 1.M 7.L 1.M 1.L 48.M 2.L 3.M 1.L 1.M 1.L 15B.M 2.L B.M 2.L 34.M 5.L 5.M 1.L 1.M 1.L 17.M 1.L 7A.O 8.T 4.O 11.L " +
        "144E.M 1.L 6.M F.L 2CC8.M C.L 3.M 3.L 9C0.M 5.L 3B.M 7.L 418.M 1.L 3F.M 4.L 4F.O 1.L 1.M 1.L 4CB8.M 2.L 1.B 4.L F5C.O D6.L 1A.E A.L 6.O " +
        "1B4.L 4C.M 2E.L 2.M 17.L 220.M 3.L 9.B 8.M 8.L 2.M 7.L 1E.M 4.L 3B.O 2.L 15.O 42.M 3.O 1.L BA.O 57.L 36A.O 1.L 19.O 1.L 1F.O 1.L 19.O 1.L " +
        "1F.O 1.L 19.O 1.L 1F.O 1.L 19.O 1.L 1F.O 1.L 19.O 1.L A.E 32.L 200.M 37.L 4.M 32.L 8.M 1.L E.M 1.L 16.M 5.L 1.M F.L 550.M 7.L 1.M 11.L 2.M " +
        "7.L 1.M 2.L 1.M 5.L 64.M 1.L A0.M 7.L 177.M 1.L 3D.M 4.L F.T 1.L 1EC.M 4.L FE.M 2.L 210.R D0.M 7.R 6D.M 7.R 325.A 50.R 40.A 50.R B0.A F0.O " +
        "2.A E.R 100.O 2C.L 4.O 64.L C.O F.L 2.O F.L 1.O F.L 1.O 25.L A.E B.O 5.L 1F.O 1.L 3A.O 6.L 3D.O 1.L B2.O 6.L 9A.O 3D8.L 4.O 11.L 3.O D.L 3.O " +
        "77.L 4.O 5F.L 6.O C.L 4.O 1.L F.O C.L 4.O 38.L 8.O A.L 6.O 28.L 8.O 1E.L 2.O C.L 4.O 2.L 3E.O 154.L C.O E.L 2.O D.L 3.O A.L 5.O 38.L 7.O F.L " +
        "2.O B.L 6.O 9.L 7.O 93.L 1.O 5C.E A.L 404.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L " +
        "FFFE.B 2.L FFFE.B 2.L FFFE.B 2.L FFFE.B 102.M F0.B E10.L EFFE.B 2.L FFFE.B 2.L FFFE.B";

    private const string JoiningRuns =
        "0.U 620.D 1.U 1.R 4.D 1.R 1.D 1.R 1.D 5.R 4.D D.C 1.D 7.R 1.D 2.U 23.D 2.U 1.R 3.U 1.R 3.D 10.R 12.D 26.R 1.D 2.R 9.D 1.R 1.D 1.R 1.D 2.R " +
        "2.U 1.R 1.U 18.R 2.U A.D 3.U 2.D 1.U F.T 1.R 1.U 1.D 3.R 5.D 4.R 1.D 9.R 1.D 1.R 1.D 1.R 1.D 2.R 1.U 1D.R 1.D B.R 3.D F.R 2.D 4.R 1.D 1.R " +
        "2.D 3.R 2.D 6.U 4A.D 21.U F.C 1.U 45.R 1.D 5.R 2.D 1.R 1.D A.R 1.D 1.R 3.U 7.D 1.U 1.D 4.U 1.R 1.D 1.R 2.U 5.R 13.C 3.D 1.U 2.D 5.R 1.U 11.D " +
        "A.R 3.U 1.R 1.D 2.R 2.D 6.R 1.D F.U F3E.D 1.U 2.C 1.U 15.D 59.U C.T 2.D 22.U 1.D 1.U 762.C 1.U 8832.D 32.L 1.U 624D.D 5.R 1.U 1.R 1.U 1.R " +
        "2.U 2.L 1.R 5.D 4.L 1.D 5.R 1.D 3.R 1.U 2.R 1.U 6.D 4.R 1.U 90.D 1.R 1.D 1.R 3.D 3.R 1.D 2.R 1.D 1.R 2.D 1.R 1.U 17.R 4.D 2.U 151.L 1.D 21.R " +
        "1.D 1.U 19E.R 1.D 2.U 6B.D 3.R 1.D 11.U C.D 3.R 1.U 1B.D 4.R 2.D C.U 2E.D 1.U 1.D 2.R 3.U 1.D 1.R 2.D 2.R 1.D 2.U 1.D 1.R 2.D 1.U 4.R 1.D " +
        "1.L 1.U D934.D 44.U 7.T 1.U";

    private const string CombiningRuns =
        "0.0 591.DC 1.E6 4.DC 1.E6 3.DE 1.DC 1.E6 6.DC 6.E6 2.DC 1.E6 2.DE 1.E4 1.E6 1.A 1.B 1.C 1.D 1.E 1.F 1.10 1.11 1.12 1.13 2.14 1.15 1.16 " +
        "1.0 1.17 1.0 1.18 1.19 1.0 1.E6 1.DC 1.0 1.12 1.0 48.E6 8.1E 1.1F 1.20 1.0 30.1B 1.1C 1.1D 1.1E 1.1F 1.20 1.21 1.22 1.E6 2.DC 2.E6 5.DC " +
        "1.E6 2.DC 1.0 10.23 1.0 65.E6 7.0 2.E6 4.DC 1.E6 1.0 2.E6 2.0 1.DC 1.E6 2.DC 1.0 23.24 1.0 1E.E6 1.DC 1.E6 2.DC 1.E6 2.DC 3.E6 1.DC 2.E6 " +
        "1.DC 1.E6 3.DC 1.E6 1.DC 1.E6 1.DC 1.E6 1.DC 1.E6 2.0 A0.E6 7.DC 1.E6 1.0 9.DC 1.0 18.E6 4.0 1.E6 9.0 1.E6 3.0 1.E6 5.0 2B.DC 3.0 3B.E6 " +
        "2.DC 3.E6 4.0 2A.E6 5.DC 5.E6 E.0 1.DC 1.E6 2.DC 1.E6 2.DC 1.E6 3.DC 3.1B 1.1C 1.1D 1.E6 3.DC 1.E6 2.DC 2.E6 F223.1A 1.0";

    private const string MirrorPairs =
        "28+1 14+2 1F+2 20+2 30+10 E8F+1 2+1 75F+1 99E+1 C+1 38+1 10+1 17B+3 1+3 1+3 B+7E0 A+9DF 1+783 1+77A 1+77E 2+8CA 18+1 7+8A 2+7 D+1 2+1 10+1 " +
        "2+1 2+1 2+1 4+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 5+1 2+1 7+720 A+1 4+838 2+83C 1+83A 2+83A 5+1 2+1 2+1 2+1 2+524 11+1 " +
        "2+1 5+1 6+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 4+1 2+8 1+8 1+8 2+7 1+7 11+1 2+1 1F+1 43F+1 2+1 2+1 2+1 2+1 2+1 2+1 4F+1 2+1 3+1 3+2 " +
        "A+1 8+1 5+1 2+1 2+1 2+1 2+1 2+1 2+1 195+1 2+1 2+1 2+1 2+1 2+3 1+1 3+1 2+1 2+1 2+1 D+1 4+1 2+1 2+1 2+1 12+1 4+1 B+1 2+1 3+1 4+1 2+1 E+1 10+1 " +
        "4+1 2F+1 2+1 7+1 8+1 28+1 15+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 5+1 2+1 2+1 2+1 3+1 2+1 2+1 " +
        "2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 2+1 17+1 B+1 2+1 309+1 2+1 5+1 3+1 10+1 4+1 2+1 2+1 2+1 2+1 2D+1 2+1 2+1 2+1 " +
        "1AD+1 2+1 2+1 2+1 2+1 4+1 2+1 2+1 2+1 CE3F+1 2+1 2+1 7+1 A4+1 14+2 1F+2 20+2 4+1 3+1";

    private const string BracketPairs =
        "28+1 33+2 20+2 EBF+1 2+1 75F+1 9AA+1 38+1 10+1 27B+1 2+1 1F+1 43F+1 2+1 2+1 2+1 2+1 2+1 2+1 51+1 21+1 2+1 2+1 2+1 2+1 195+1 2+1 2+1 2+1 2+1 " +
        "2+3 2-1 2+1 2+1 2+1 2+1 41+1 2+1 22+1 426+1 2+1 2+1 2+1 2D+1 2+1 2+1 2+1 1AD+1 2+1 2+1 2+1 2+1 4+1 2+1 2+1 2+1 CE3F+1 2+1 2+1 AB+1 33+2 20+2 " +
        "4+1 3+1";
}
