namespace Arkki.Pdf.Fonts;

/// <summary>
/// A DICT of a CFF table: its operators in order, each with the bytes of its operands as the font has them. What the
/// subset does not change is copied in that form, so a real number is never read and rounded.
/// </summary>
internal sealed class CffDict
{
    // Operators, with 12 xx written as 0x0C00 + xx.
    public const int FontBBox = 5, Charset = 15, CharStrings = 17, Private = 18, Subrs = 19;
    public const int CharstringType = 0x0C06, FontMatrix = 0x0C07, Ros = 0x0C1E, CidCount = 0x0C22, FdArray = 0x0C24, FdSelect = 0x0C25, FontName = 0x0C26;

    private readonly List<(int Operator, ReadOnlyMemory<byte> Operands)> _entries = [];

    public IReadOnlyList<(int Operator, ReadOnlyMemory<byte> Operands)> Entries => _entries;

    public CffDict(ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> d = data.Span;
        int operands = 0;
        for (int i = 0; i < d.Length;)
        {
            int b = d[i];
            if (b > 21)
            {
                i += OperandLength(d, i);
                continue;
            }
            _entries.Add((b == 12 ? 0x0C00 | d[i + 1] : b, data[operands..i]));
            i += b == 12 ? 2 : 1;
            operands = i;
        }
    }

    public bool Has(int op) => _entries.Exists(e => e.Operator == op);

    public ReadOnlyMemory<byte> Operands(int op) => _entries.Find(e => e.Operator == op).Operands;

    /// <summary>The operator's integers; null when the dictionary does not have it.</summary>
    public int[]? Integers(int op)
    {
        if (!Has(op)) return null;
        ReadOnlySpan<byte> d = Operands(op).Span;
        var numbers = new List<int>();
        for (int i = 0; i < d.Length; i += OperandLength(d, i))
        {
            int b = d[i];
            numbers.Add(b switch
            {
                28 => (short)CffTable.Number(d, i + 1, 2),
                29 => d[i + 1] << 24 | d[i + 2] << 16 | d[i + 3] << 8 | d[i + 4],
                >= 32 and <= 246 => b - 139,
                >= 247 and <= 250 => (b - 247) * 256 + d[i + 1] + 108,
                >= 251 and <= 254 => -(b - 251) * 256 - d[i + 1] - 108,
                _ => throw CffTable.Damaged(), // a real number, where the operator takes whole ones
            });
        }
        return [.. numbers];
    }

    private static int OperandLength(ReadOnlySpan<byte> d, int i)
    {
        switch (d[i])
        {
            case 28: return 3;
            case 29: return 5;
            case 30: // a real number: two digits to a byte until a nibble says it ends
                int end = i + 1;
                while ((d[end] & 0x0F) != 0x0F && d[end] >> 4 != 0x0F) end++;
                return end + 1 - i;
            case >= 32 and <= 246: return 1;
            case >= 247 and <= 254: return 2;
            default: throw CffTable.Damaged();
        }
    }
}
