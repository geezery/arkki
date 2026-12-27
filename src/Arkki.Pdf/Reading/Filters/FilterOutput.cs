namespace Arkki.Pdf.Reading;

/// <summary>The bytes a filter gives, up to a limit: a few bytes of a hostile file can stand for any number.</summary>
internal sealed class FilterOutput(int expected, long maxBytes, Func<Exception> exceeded)
{
    private byte[] _data = new byte[Math.Clamp(expected, 16, 1 << 20)];

    public int Length { get; private set; }

    public void Add(byte value)
    {
        Reserve(1);
        _data[Length++] = value;
    }

    public void Add(byte value, int count)
    {
        Reserve(count);
        _data.AsSpan(Length, count).Fill(value);
        Length += count;
    }

    public void Add(ReadOnlySpan<byte> bytes)
    {
        Reserve(bytes.Length);
        bytes.CopyTo(_data.AsSpan(Length));
        Length += bytes.Length;
    }

    /// <summary>Repeats <paramref name="count"/> bytes from <paramref name="start"/>, which may run into the bytes being written.</summary>
    public void Repeat(int start, int count)
    {
        Reserve(count);
        for (int i = 0; i < count; i++) _data[Length + i] = _data[start + i];
        Length += count;
    }

    public byte[] ToArray() => _data[..Length];

    private void Reserve(int count)
    {
        if ((long)Length + count > maxBytes) throw exceeded();
        if (Length + count > _data.Length) Array.Resize(ref _data, (int)Math.Min(Math.Max(_data.Length * 2L, Length + count), Array.MaxLength));
    }
}
