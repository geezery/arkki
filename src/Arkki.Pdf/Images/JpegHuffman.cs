namespace Arkki.Pdf;

/// <summary>A JPEG that cannot be read exactly. Whoever reads one catches this: it never leaves the library.</summary>
internal sealed class JpegException(string message) : Exception(message);

/// <summary>A Huffman table of a JPEG file (ITU-T T.81, Annex C): code lengths and the symbols in code order.</summary>
internal sealed class JpegHuffmanTable
{
    private readonly int[] _maxCode = new int[18], _valPtr = new int[17], _minCode = new int[17];

    public JpegHuffmanTable(byte[] counts, byte[] symbols)
    {
        Counts = counts;
        Symbols = symbols;
        int code = 0, k = 0;
        for (int length = 1; length <= 16; length++)
        {
            _valPtr[length] = k;
            _minCode[length] = code;
            code += counts[length - 1];
            k += counts[length - 1];
            _maxCode[length] = counts[length - 1] == 0 ? -1 : code - 1;
            // A code that runs past its length's room is a table no encoder makes.
            if (code > 1 << length) throw new JpegException("A Huffman table has more codes than its lengths hold.");
            code <<= 1;
        }
        _maxCode[17] = int.MaxValue;
        if (k != symbols.Length) throw new JpegException("A Huffman table's symbols do not match its counts.");
    }

    /// <summary>How many codes there are of each length from 1 to 16.</summary>
    public byte[] Counts { get; }

    /// <summary>The symbols, shortest codes first.</summary>
    public byte[] Symbols { get; }

    public int Decode(JpegBitReader bits)
    {
        int code = bits.Bit();
        for (int length = 1; length <= 16; length++)
        {
            if (_maxCode[length] >= 0 && code <= _maxCode[length]) return Symbols[_valPtr[length] + code - _minCode[length]];
            code = code << 1 | bits.Bit();
        }
        throw new JpegException("The entropy data holds a code no Huffman table has.");
    }

    /// <summary>Codes and lengths by symbol, for writing.</summary>
    public (int[] Code, int[] Length) Encoder()
    {
        int[] codes = new int[256], lengths = new int[256];
        int code = 0, k = 0;
        for (int length = 1; length <= 16; length++)
        {
            for (int i = 0; i < Counts[length - 1]; i++, k++)
            {
                codes[Symbols[k]] = code++;
                lengths[Symbols[k]] = length;
            }
            code <<= 1;
        }
        return (codes, lengths);
    }

    /// <summary>
    /// An optimal table for the symbol counts, with no code longer than 16 bits and none of all ones (Annex K.2):
    /// the blanked blocks need symbols the file's own tables may not have.
    /// </summary>
    public static JpegHuffmanTable Optimal(long[] frequencies)
    {
        var freq = new long[257];
        Array.Copy(frequencies, freq, 256);
        freq[256] = 1; // a symbol no one uses, so that no real code is all ones
        var codeSize = new int[257];
        var others = new int[257];
        Array.Fill(others, -1);
        while (true)
        {
            int v1 = -1, v2 = -1;
            for (int i = 0; i <= 256; i++)
                if (freq[i] > 0 && (v1 < 0 || freq[i] <= freq[v1])) v1 = i;
            for (int i = 0; i <= 256; i++)
                if (freq[i] > 0 && i != v1 && (v2 < 0 || freq[i] <= freq[v2])) v2 = i;
            if (v2 < 0) break;
            freq[v1] += freq[v2];
            freq[v2] = 0;
            codeSize[v1]++;
            while (others[v1] >= 0) { v1 = others[v1]; codeSize[v1]++; }
            others[v1] = v2;
            codeSize[v2]++;
            while (others[v2] >= 0) { v2 = others[v2]; codeSize[v2]++; }
        }
        var bits = new int[33];
        for (int i = 0; i <= 256; i++) if (codeSize[i] > 0) bits[Math.Min(codeSize[i], 32)]++;
        for (int i = 32; i > 16; i--)
        {
            while (bits[i] > 0)
            {
                int j = i - 2;
                while (bits[j] == 0) j--;
                bits[i] -= 2;
                bits[i - 1]++;
                bits[j + 1] += 2;
                bits[j]--;
            }
        }
        int last = 16;
        while (last > 0 && bits[last] == 0) last--;
        if (last > 0) bits[last]--; // the reserved symbol's code goes
        var symbols = new List<byte>();
        for (int size = 1; size <= 32; size++)
            for (int i = 0; i < 256; i++)
                if (codeSize[i] == size) symbols.Add((byte)i);
        var counts = new byte[16];
        for (int i = 1; i <= 16; i++) counts[i - 1] = (byte)bits[i];
        return new JpegHuffmanTable(counts, [.. symbols]);
    }
}

/// <summary>Reads the entropy-coded bits of a scan: stuffed zero bytes are skipped, and a marker ends the data.</summary>
internal sealed class JpegBitReader(byte[] data, int start)
{
    private int _bits, _count;

    public int Position { get; private set; } = start;

    /// <summary>True once the data reached a marker; no more bits come before it is dealt with.</summary>
    public bool AtMarker { get; private set; }

    public int Bit()
    {
        if (_count == 0)
        {
            if (AtMarker || Position >= data.Length) throw new JpegException("A scan ends before its last block.");
            int b = data[Position];
            if (b == 0xFF)
            {
                if (Position + 1 >= data.Length) throw new JpegException("A scan ends before its last block.");
                int next = data[Position + 1];
                if (next != 0)
                {
                    AtMarker = true;
                    throw new JpegException("A scan ends before its last block.");
                }
                Position += 2;
            }
            else Position++;
            _bits = b;
            _count = 8;
        }
        _count--;
        return _bits >> _count & 1;
    }

    public int Bits(int n)
    {
        int v = 0;
        for (int i = 0; i < n; i++) v = v << 1 | Bit();
        return v;
    }

    /// <summary>Drops what is left of the byte, as before a restart marker.</summary>
    public void Align() => _count = 0;

    /// <summary>Reads the restart marker that must stand here.</summary>
    public void Restart(int expected)
    {
        Align();
        if (Position + 1 >= data.Length || data[Position] != 0xFF || data[Position + 1] != 0xD0 + expected)
            throw new JpegException("A restart marker is missing or out of order.");
        Position += 2;
        AtMarker = false;
    }

    /// <summary>Where the scan's data ends: at the marker after it, past any fill bytes.</summary>
    public int End()
    {
        Align();
        int p = Position;
        while (p + 1 < data.Length && !(data[p] == 0xFF && data[p + 1] != 0 && data[p + 1] != 0xFF)) p++;
        return p;
    }
}

/// <summary>Writes entropy-coded bits: a 0xFF byte is followed by a stuffed zero, and the last byte is padded with ones.</summary>
internal sealed class JpegBitWriter(MemoryStream output)
{
    private int _bits, _count;

    public void Write(int value, int length)
    {
        for (int i = length - 1; i >= 0; i--)
        {
            _bits = _bits << 1 | (value >> i & 1);
            if (++_count == 8) Flush();
        }
    }

    private void Flush()
    {
        output.WriteByte((byte)_bits);
        if (_bits == 0xFF) output.WriteByte(0);
        _bits = _count = 0;
    }

    public void Pad()
    {
        while (_count != 0) Write(1, 1);
    }

    public void Marker(int marker)
    {
        Pad();
        output.WriteByte(0xFF);
        output.WriteByte((byte)marker);
    }
}
