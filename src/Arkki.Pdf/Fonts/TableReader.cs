using System.Buffers.Binary;

namespace Arkki.Pdf.Fonts;

/// <summary>
/// Reads big-endian numbers from one table of a font file. Offsets are relative to the table and every read is
/// checked against its length, so a damaged table ends in <see cref="InvalidDataException"/>. A budget bounds the
/// total work: offsets in a hostile table can point at the same data over and over.
/// </summary>
internal sealed class TableReader(byte[] data, int start, int length, string tag)
{
    private int _budget = 4_000_000;

    public int Length => length;

    public int U16(int offset)
    {
        if (offset < 0 || offset > length - 2) throw Damaged();
        return BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(start + offset));
    }

    public int I16(int offset) => (short)U16(offset);

    public uint U32(int offset)
    {
        if (offset < 0 || offset > length - 4) throw Damaged();
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(start + offset));
    }

    /// <summary>Counts <paramref name="entries"/> units of work and fails when the table asks for more than any real font needs.</summary>
    public void Charge(int entries = 1)
    {
        if (entries < 0 || (_budget -= entries) < 0)
            throw new InvalidDataException($"The font's '{tag}' table is damaged or too large.");
    }

    public InvalidDataException Damaged() => new($"The font's '{tag}' table is damaged.");
}
