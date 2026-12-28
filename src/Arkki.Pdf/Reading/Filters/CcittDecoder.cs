namespace Arkki.Pdf.Reading;

/// <summary>
/// The CCITTFax filter (ISO 32000-1, 7.4.6): black-and-white images as fax machines code them, by Group 3 in one or
/// two dimensions (ITU-T T.4) and by Group 4 (T.6). A row is kept as the places where its colour changes.
/// </summary>
internal sealed class CcittDecoder
{
    private readonly byte[] _data;
    private readonly int _columns;
    private long _bit;

    // Where the colour changes in the row above and in this one, from white at the left edge, ended by the row's width.
    private int[] _above, _row;
    private int _count;
    private bool _damaged; // the last row was not read to its end

    private readonly bool _marked; // a word for the end of a line stands before each row

    private CcittDecoder(byte[] data, int columns, bool marked)
    {
        (_data, _columns, _marked) = (data, columns, marked);
        _above = new int[columns + 4];
        _row = new int[columns + 4];
        _row.AsSpan().Fill(columns); // above the first row is a white one
    }

    /// <param name="data">The coded bytes.</param>
    /// <param name="k">The scheme: negative for Group 4, 0 for Group 3 in one dimension, positive for two.</param>
    /// <param name="columns">Pixels in a row.</param>
    /// <param name="rows">The number of rows; 0 when only the end of the data tells.</param>
    /// <param name="byteAlign">True when each row starts at a whole byte.</param>
    /// <param name="endOfLine">True when the file says that a word for the end of a line stands before each row.</param>
    /// <param name="blackIs1">True when a black pixel is a 1 bit in the result.</param>
    /// <param name="maxBytes">What the image may decode to.</param>
    /// <param name="exceeded">Makes the exception for an image that decodes to more.</param>
    /// <exception cref="InvalidDataException">No row can be read.</exception>
    public static byte[] Decode(byte[] data, int k, int columns, int rows, bool byteAlign, bool endOfLine, bool blackIs1, long maxBytes, Func<Exception> exceeded)
    {
        if (columns is < 1 or > 1 << 16) throw new InvalidDataException("A fax image has an invalid width.");
        // Where rows start at whole bytes, the zeros that fill a byte and a wide row that begins with seven more look like
        // the word for the end of a line. So the word is looked for only in a stream that has it: one that says so, or
        // begins with one, as every such stream does. Without whole bytes nothing can be taken for it.
        bool marked = endOfLine || !byteAlign || data.Length >= 2 && data[0] == 0 && (data[1] & 0xE0) == 0;
        var decoder = new CcittDecoder(data, columns, marked);
        int stride = (columns + 7) / 8;
        var output = new FilterOutput(Math.Max(rows, 64) * stride, maxBytes, exceeded);
        var line = new byte[stride];
        for (int row = 0; rows <= 0 || row < rows; row++)
        {
            // Damage ends the image: the rows before it are right, and whoever needs all of them counts. Where a word for
            // the end of a line stands before each row, the next word tells where to go on, as a fax machine does: the
            // damaged row is kept as far as it was read.
            if (!decoder.Next(k, byteAlign) && !(decoder._damaged && k >= 0 && marked && decoder.ToNextLine())) break;
            decoder.Paint(line, blackIs1);
            output.Add(line);
        }
        return output.Length > 0 ? output.ToArray() : throw new InvalidDataException("A fax image has no row that can be read.");
    }

    /// <summary>Reads a row; false at the end of the image, or at damage.</summary>
    private bool Next(int k, bool byteAlign)
    {
        bool twoDimensional = k < 0;
        _damaged = false;
        if (k < 0)
        {
            if (byteAlign) Align();
            if (Peek(12) == 1) return false; // the end of the block: two end-of-line words
        }
        else
        {
            bool marked = _marked && EndOfLine();
            if (!marked && byteAlign) Align();
            if (k > 0) twoDimensional = Take(1) == 0;
            if (marked && EndOfLine()) return false; // one word right after another ends the image
        }
        if (_bit >= _data.Length * 8L) return false;
        (_above, _row) = (_row, _above);
        _count = 0;
        bool ok = twoDimensional ? ReadTwoDimensional() : ReadOneDimensional();
        _row.AsSpan(_count).Fill(_columns);
        _damaged = !ok;
        return ok;
    }

    /// <summary>Goes to the next word for the end of a line, eleven zeros in a row; false when there is none.</summary>
    private bool ToNextLine()
    {
        long end = _data.Length * 8L;
        int zeros = 0;
        for (long at = _bit; at < end; at++)
        {
            zeros = (_data[at >> 3] >> (int)(7 - (at & 7)) & 1) == 0 ? zeros + 1 : 0;
            if (zeros < 11) continue;
            _bit = at - 10;
            return true;
        }
        return false;
    }

    /// <summary>Takes an end-of-line word, eleven zeros or more and a one; false when none is here.</summary>
    private bool EndOfLine()
    {
        if (Peek(11) != 0) return false;
        long at = _bit + 11, end = _data.Length * 8L;
        while (at < end && (_data[at >> 3] >> (int)(7 - (at & 7)) & 1) == 0) at++;
        _bit = at + 1;
        return true;
    }

    private bool ReadOneDimensional()
    {
        int at = 0;
        for (bool black = false; at < _columns; black = !black)
        {
            int run = Run(black);
            if (run < 0 || at + run > _columns) return false;
            at += run;
            Change(at);
        }
        return true;
    }

    private bool ReadTwoDimensional()
    {
        int a0 = -1; // an imaginary white pixel before the row
        bool black = false;
        int above = 0;
        while (a0 < _columns)
        {
            // b1: the first change above, right of a0, to the colour opposite to the current one. Even places turn black.
            while (above > 0 && _above[above - 1] > a0) above--;
            while (_above[above] <= a0 && _above[above] < _columns || (above & 1) != (black ? 1 : 0)) above++;
            int b1 = _above[above], b2 = _above[above + 1];

            int code = Peek(7);
            int vertical;
            if (code >> 6 == 1) { _bit += 1; vertical = 0; }
            else if (code >> 4 == 0b011) { _bit += 3; vertical = 1; }
            else if (code >> 4 == 0b010) { _bit += 3; vertical = -1; }
            else if (code >> 4 == 0b001) // horizontal: two runs written out
            {
                _bit += 3;
                int first = Run(black), second = first < 0 ? -1 : Run(!black);
                int from = Math.Max(a0, 0);
                if (second < 0 || (long)from + first + second > _columns) return false;
                Change(from + first);
                Change(from + first + second);
                a0 = from + first + second;
                continue;
            }
            else if (code >> 3 == 0b0001) { _bit += 4; a0 = b2; continue; } // pass: the run goes on below b2
            else if (code >> 1 == 0b000011) { _bit += 6; vertical = 2; }
            else if (code >> 1 == 0b000010) { _bit += 6; vertical = -2; }
            else if (code == 0b0000011) { _bit += 7; vertical = 3; }
            else if (code == 0b0000010) { _bit += 7; vertical = -3; }
            else return false;

            int a1 = b1 + vertical;
            if (a1 > _columns || a1 < Math.Max(a0, 0)) return false;
            Change(a1);
            a0 = a1;
            black = !black;
        }
        return true;
    }

    /// <summary>Notes where the colour changes. Two changes at one place are a run of nothing, and undo each other.</summary>
    private void Change(int at)
    {
        if (_count > 0 && _row[_count - 1] == at) _count--;
        else _row[_count++] = at;
    }

    /// <summary>A run's length: words for whole 64s, and one for the rest; -1 when no word is there.</summary>
    private int Run(bool black)
    {
        int total = 0;
        while (true)
        {
            var (run, length) = (black ? CcittCodes.Black : CcittCodes.White)[Peek(13)];
            if (length == 0 || _bit + length > _data.Length * 8L) return -1;
            _bit += length;
            total += run;
            if (run < 64) return total;
            if (total > _columns) return -1;
        }
    }

    private void Paint(byte[] line, bool blackIs1)
    {
        Array.Clear(line);
        for (int i = 0; i < _count; i += 2)
        {
            int to = i + 1 < _count ? _row[i + 1] : _columns;
            for (int x = _row[i]; x < to;)
            {
                if ((x & 7) == 0 && to - x >= 8) { line[x >> 3] = 0xFF; x += 8; continue; }
                line[x >> 3] |= (byte)(0x80 >> (x & 7));
                x++;
            }
        }
        if (!blackIs1) for (int i = 0; i < line.Length; i++) line[i] = (byte)~line[i];
    }

    private void Align() => _bit = (_bit + 7) & ~7L;

    /// <summary>The next bits, without taking them; zeros after the end of the data.</summary>
    private int Peek(int count)
    {
        int at = (int)(_bit >> 3), value = 0;
        for (int i = 0; i < 3; i++) value = value << 8 | (at + i < _data.Length ? _data[at + i] : 0);
        return value >> (24 - count - (int)(_bit & 7)) & ((1 << count) - 1);
    }

    private int Take(int count)
    {
        int value = Peek(count);
        _bit += count;
        return value;
    }
}
