namespace Arkki.Pdf.Barcodes;

/// <summary>
/// A barcode symbology. Implement it to add one that Arkki does not ship; the result draws and lays
/// out like the built-in ones.
/// </summary>
public interface IBarcodeSymbology
{
    /// <summary>Encodes <paramref name="text"/>; throws <see cref="ArgumentException"/> for text the symbology cannot hold.</summary>
    BarcodeMatrix Encode(string text);
}
