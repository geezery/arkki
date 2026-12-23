namespace Arkki.Pdf.Barcodes;

/// <summary>
/// A barcode as a grid of dark and light modules. Linear symbologies have one row; their bars run
/// the full height of the symbol. <see cref="PdfCanvas.Barcode"/> draws it as vector rectangles.
/// </summary>
public sealed class BarcodeMatrix
{
    private readonly bool[] _dark;

    /// <summary>A grid of light modules, for a symbology of your own to darken.</summary>
    /// <param name="columns">Width in modules.</param>
    /// <param name="rows">Height in modules.</param>
    /// <param name="quietZone">Light modules the symbology needs around the symbol for scanners.</param>
    public BarcodeMatrix(int columns, int rows, int quietZone)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(quietZone);
        Columns = columns; Rows = rows; QuietZone = quietZone;
        _dark = new bool[columns * rows];
    }

    /// <summary>Width in modules, without the quiet zone.</summary>
    public int Columns { get; }
    /// <summary>Height in modules (1 for a linear barcode).</summary>
    public int Rows { get; }
    /// <summary>The light margin, in modules, that scanners need on each side.</summary>
    public int QuietZone { get; }

    /// <summary>True when the module at column <paramref name="x"/>, row <paramref name="y"/> is dark.</summary>
    /// <param name="x">The column, from 0 at the left to <see cref="Columns"/> − 1.</param>
    /// <param name="y">The row, from 0 at the top to <see cref="Rows"/> − 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The column or the row lies outside the symbol.</exception>
    public bool this[int x, int y]
    {
        get => _dark[Index(x, y)];
        set => _dark[Index(x, y)] = value;
    }

    // Both numbers are checked: a column past the right edge would otherwise read the next row.
    private int Index(int x, int y)
    {
        if ((uint)x >= (uint)Columns) throw new ArgumentOutOfRangeException(nameof(x), x, $"The column must be from 0 to {Columns - 1}.");
        if ((uint)y >= (uint)Rows) throw new ArgumentOutOfRangeException(nameof(y), y, $"The row must be from 0 to {Rows - 1}.");
        return y * Columns + x;
    }
}
