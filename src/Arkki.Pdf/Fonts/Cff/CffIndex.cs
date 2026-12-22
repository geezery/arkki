namespace Arkki.Pdf.Fonts;

/// <summary>
/// An INDEX of a CFF table: a count, the offsets of its entries and their bytes. Every offset is checked when the
/// index is read, so an entry can be sliced without a check of its own.
/// </summary>
internal sealed class CffIndex
{
    public static readonly CffIndex Empty = new(default, [0], 0);

    private readonly ReadOnlyMemory<byte> _data;
    private readonly int[] _offsets;

    private CffIndex(ReadOnlyMemory<byte> data, int[] offsets, int end)
    {
        _data = data;
        _offsets = offsets;
        End = end;
    }

    public int Count => _offsets.Length - 1;

    /// <summary>Where the index ends in the table.</summary>
    public int End { get; }

    public ReadOnlySpan<byte> this[int i] => _data.Span[_offsets[i].._offsets[i + 1]];

    public static CffIndex Read(ReadOnlyMemory<byte> table, int at)
    {
        ReadOnlySpan<byte> t = table.Span;
        int count = CffTable.Number(t, at, 2);
        if (count == 0) return new(default, [0], at + 2);
        int size = t[at + 2];
        if (size is < 1 or > 4) throw CffTable.Damaged();
        // Offsets count from the byte before the data, so the first one is 1.
        int start = checked(at + 3 + (count + 1) * size - 1);
        var offsets = new int[count + 1];
        for (int i = 0; i <= count; i++)
        {
            int offset = CffTable.Number(t, at + 3 + i * size, size);
            if (offset < (i == 0 ? 1 : offsets[i - 1]) || offset > t.Length - start) throw CffTable.Damaged();
            offsets[i] = offset;
        }
        return new(table[start..], offsets, start + offsets[count]);
    }
}
