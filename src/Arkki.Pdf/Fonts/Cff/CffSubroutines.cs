namespace Arkki.Pdf.Fonts;

/// <summary>
/// Follows the charstrings of the kept glyphs to find the subroutines they call. A charstring is a small program: the
/// number of a subroutine is whatever is on the stack when it is called, and a hint mask is as long as the hints before
/// it say, so the program is run as far as that goes, without drawing.
/// </summary>
internal sealed class CffSubroutines
{
    // A real font's charstrings are a few hundred bytes each. A damaged one can call a subroutine that calls another
    // many times over, ten deep, so the work is counted and not only the depth.
    private const int MaxDepth = 10, MaxStack = 48;
    private int _work = 50_000_000;

    private readonly CffTable _font;
    private readonly int[] _stack = new int[MaxStack];
    private int _count, _hints;

    /// <summary>The global subroutines that are called.</summary>
    public bool[] Global { get; }

    /// <summary>The local subroutines that are called, for each font dictionary.</summary>
    public bool[][] Local { get; }

    private CffSubroutines(CffTable font)
    {
        _font = font;
        Global = new bool[font.GlobalSubrs.Count];
        Local = [.. font.Fonts.Select(f => new bool[f.Subrs.Count])];
    }

    /// <summary>
    /// The subroutines <paramref name="glyphs"/> call; null when a glyph cannot be put in a subset with certainty. That
    /// is a charstring that is damaged or calculates its numbers, and an accented letter made of two other glyphs named
    /// by their place in the standard encoding, since a subset has no glyph names.
    /// </summary>
    public static CffSubroutines? Find(CffTable font, IEnumerable<int> glyphs)
    {
        var found = new CffSubroutines(font);
        foreach (int glyph in glyphs)
        {
            found._count = found._hints = 0;
            Outcome outcome = found.Run(font.CharStrings[glyph], font.FontOf(glyph), 0);
            if (outcome == Outcome.Unknown || (outcome == Outcome.Ended && found._count >= 4)) return null;
        }
        return found;
    }

    private enum Outcome { Returned, Ended, Unknown }

    private Outcome Run(ReadOnlySpan<byte> code, int font, int depth)
    {
        if (depth > MaxDepth) return Outcome.Unknown;
        for (int i = 0; i < code.Length;)
        {
            if (--_work < 0) return Outcome.Unknown;
            int b = code[i++];
            switch (b)
            {
                case 28 or >= 32:
                    int length = b switch { 28 => 2, 255 => 4, >= 247 => 1, _ => 0 };
                    if (i + length > code.Length || _count == MaxStack) return Outcome.Unknown;
                    _stack[_count++] = b switch
                    {
                        28 => (short)(code[i] << 8 | code[i + 1]),
                        255 => (short)(code[i] << 8 | code[i + 1]), // 16.16: a subroutine's number has no fraction
                        >= 251 => -(b - 251) * 256 - code[i] - 108,
                        >= 247 => (b - 247) * 256 + code[i] + 108,
                        _ => b - 139,
                    };
                    i += length;
                    break;
                case 1 or 3 or 18 or 23: // hstem, vstem, hstemhm, vstemhm
                    _hints += _count / 2;
                    _count = 0;
                    break;
                case 19 or 20: // hintmask, cntrmask: the numbers before the first one are vertical stems
                    _hints += _count / 2;
                    _count = 0;
                    i += (_hints + 7) / 8;
                    break;
                case 10 or 29: // callsubr, callgsubr
                    CffIndex subrs = b == 10 ? _font.Fonts[font].Subrs : _font.GlobalSubrs;
                    if (_count == 0) return Outcome.Unknown;
                    int number = _stack[--_count] + Bias(subrs.Count);
                    if ((uint)number >= (uint)subrs.Count) return Outcome.Unknown;
                    (b == 10 ? Local[font] : Global)[number] = true;
                    Outcome outcome = Run(subrs[number], font, depth + 1);
                    if (outcome != Outcome.Returned) return outcome;
                    break;
                case 11: return Outcome.Returned;
                case 14: return Outcome.Ended;
                case 12:
                    // The flex curves and the old dotsection draw; the rest calculate.
                    if (i == code.Length || code[i++] is not (0 or >= 34 and <= 37)) return Outcome.Unknown;
                    _count = 0;
                    break;
                case 4 or 5 or 6 or 7 or 8 or 21 or 22 or 24 or 25 or 26 or 27 or 30 or 31: // moves, lines and curves
                    _count = 0;
                    break;
                default: return Outcome.Unknown;
            }
        }
        return Outcome.Returned;
    }

    private static int Bias(int count) => count < 1240 ? 107 : count < 33900 ? 1131 : 32768;
}
