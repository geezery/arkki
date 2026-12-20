namespace Arkki.Pdf.Barcodes;

/// <summary>
/// PDF417 encoder (ISO/IEC 15438), the stacked barcode of shipping labels and identity documents.
/// The text may hold ISO 8859-1 (Latin-1) characters. Runs of 13 or more digits are packed as numbers,
/// printable ASCII as text and the rest as bytes, so the symbol is as small as the data allows.
/// </summary>
/// <remarks>
/// Each row of the symbol is three modules high in the matrix, the least a scanner should be given,
/// so a box with the matrix's proportions draws a symbol that reads. A taller box makes taller rows.
/// </remarks>
public sealed partial class Pdf417 : IBarcodeSymbology
{
    // The most codewords a symbol holds, the pad codeword, and the height of a row in modules.
    private const int MaxCodewords = 928, MaxRows = 90, MaxColumns = 30, Pad = 900, RowHeight = 3;
    // The start pattern is 17 modules and the stop pattern 18; a codeword is 17.
    private const int Start = 0x1FEA8, Stop = 0x3FA29;

    private readonly int? _errorCorrectionLevel, _columns;

    /// <summary>
    /// The error correction level, 0 to 8: level <c>n</c> adds 2ⁿ⁺¹ codewords and repairs about half
    /// as many damaged ones. Unset, the level the standard recommends for the amount of data is used:
    /// 2 for up to 40 codewords, 3 up to 160, 4 up to 320 and 5 above, or lower when the symbol would
    /// otherwise not hold the text.
    /// </summary>
    public int? ErrorCorrectionLevel
    {
        get => _errorCorrectionLevel;
        init
        {
            if (value is < 0 or > 8) throw new ArgumentOutOfRangeException(nameof(value), value, "A PDF417 error correction level is 0 to 8.");
            _errorCorrectionLevel = value;
        }
    }

    /// <summary>
    /// The number of data columns, 1 to 30, for a label of a given width: the symbol is
    /// 17 × columns + 69 modules wide and grows in rows. Unset, the columns are chosen so that the
    /// symbol is about three times as wide as it is high.
    /// </summary>
    public int? Columns
    {
        get => _columns;
        init
        {
            if (value is < 1 or > MaxColumns) throw new ArgumentOutOfRangeException(nameof(value), value, "A PDF417 symbol has 1 to 30 data columns.");
            _columns = value;
        }
    }

    /// <inheritdoc />
    public BarcodeMatrix Encode(string text)
    {
        int[] codewords = Codewords(text, out int rows, out int columns, out int level);
        return Build(codewords, rows, columns, level);
    }

    /// <summary>The symbol's codewords row by row: the length, data, padding and error correction, and the shape chosen for them.</summary>
    internal int[] Codewords(string text, out int rows, out int columns, out int level)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<int> data = Compact(text);
        int length = data.Count + 1; // the first codeword is the count of data codewords, itself included

        if (ErrorCorrectionLevel is { } given)
        {
            level = given;
            if (length + (2 << level) > MaxCodewords)
                throw new ArgumentException($"Text is too long for a PDF417 symbol at error correction level {level}: it needs {length} codewords and {MaxCodewords - (2 << level)} fit.", nameof(text));
        }
        else
        {
            level = length <= 40 ? 2 : length <= 160 ? 3 : length <= 320 ? 4 : 5;
            while (level > 0 && length + (2 << level) > MaxCodewords) level--;
            if (length + (2 << level) > MaxCodewords)
                throw new ArgumentException($"Text is too long for a PDF417 symbol: it needs {length} codewords and {MaxCodewords - 2} fit.", nameof(text));
        }
        int ec = 2 << level, needed = length + ec;

        if (Columns is { } wanted)
        {
            columns = wanted;
            rows = Math.Max(3, (needed + columns - 1) / columns);
            if (rows > MaxRows)
                throw new ArgumentException($"Text does not fit in {columns} PDF417 columns: it needs at least {(needed + MaxRows - 1) / MaxRows}.", nameof(text));
        }
        else
        {
            // The narrowest symbol that is at least three times as wide as it is high. Thirty columns
            // always are, so the search ends.
            columns = 0;
            do
            {
                columns++;
                rows = Math.Max(3, (needed + columns - 1) / columns);
            }
            while (rows > MaxRows || 17 * columns + 69 < 3 * RowHeight * rows);
        }

        var codewords = new int[rows * columns];
        int dataCount = codewords.Length - ec;
        codewords[0] = dataCount;
        data.CopyTo(codewords, 1);
        codewords.AsSpan(length, dataCount - length).Fill(Pad);
        AddErrorCorrection(codewords, dataCount);
        return codewords;
    }

    /// <summary>
    /// Fills the end of <paramref name="codewords"/> with Reed-Solomon codewords over GF(929), whose
    /// generator polynomial has the roots 3¹ … 3ᵏ.
    /// </summary>
    private static void AddErrorCorrection(int[] codewords, int dataCount)
    {
        int k = codewords.Length - dataCount;

        // The generator's coefficients from the constant term up, the leading 1 left out.
        var generator = new int[k + 1];
        generator[0] = 1;
        for (int i = 1, root = 3; i <= k; i++, root = root * 3 % 929)
        {
            for (int j = i; j >= 1; j--) generator[j] = (generator[j - 1] + 929 - generator[j] * root % 929) % 929;
            generator[0] = (929 - generator[0] * root % 929) % 929;
        }

        var remainder = new int[k];
        for (int i = 0; i < dataCount; i++)
        {
            int factor = (codewords[i] + remainder[k - 1]) % 929;
            for (int j = k - 1; j >= 1; j--) remainder[j] = (remainder[j - 1] + 929 - factor * generator[j] % 929) % 929;
            remainder[0] = (929 - factor * generator[0] % 929) % 929;
        }
        for (int j = 0; j < k; j++) codewords[dataCount + j] = (929 - remainder[k - 1 - j]) % 929;
    }

    private static BarcodeMatrix Build(int[] codewords, int rows, int columns, int level)
    {
        var m = new BarcodeMatrix(17 * columns + 69, rows * RowHeight, quietZone: 2);
        for (int row = 0; row < rows; row++)
        {
            // The row indicators carry the row number together with, in turn, the number of rows,
            // the error correction level and the number of columns, so a scanner that sees only some
            // rows still learns the symbol's shape.
            int cluster = row % 3, band = 30 * (row / 3);
            int a = band + (rows - 1) / 3, b = band + level * 3 + (rows - 1) % 3, c = band + columns - 1;
            int left = cluster switch { 0 => a, 1 => b, _ => c };
            int right = cluster switch { 0 => c, 1 => a, _ => b };

            int x = 0;
            void Bars(int pattern, int width)
            {
                for (int bit = width - 1; bit >= 0; bit--, x++)
                {
                    if ((pattern >> bit & 1) == 0) continue;
                    for (int y = 0; y < RowHeight; y++) m[x, row * RowHeight + y] = true;
                }
            }
            int Codeword(int value) => Patterns[cluster * 929 + value] << 1;

            Bars(Start, 17);
            Bars(Codeword(left), 17);
            for (int i = 0; i < columns; i++) Bars(Codeword(codewords[row * columns + i]), 17);
            Bars(Codeword(right), 17);
            Bars(Stop, 18);
        }
        return m;
    }
}
