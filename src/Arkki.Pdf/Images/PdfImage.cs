using System.Buffers.Binary;
using System.IO.Compression;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>
/// A raster image. JPEG data is passed through untouched (DCTDecode) and drawn the way its EXIF orientation says;
/// PNG data is decoded once and stored losslessly, with the alpha channel as a soft mask. Instances are immutable: load a
/// logo once at start-up and reuse it in every document, from any thread. The decoded and
/// compressed form is kept, so reuse costs nothing per document.
/// </summary>
public sealed partial class PdfImage
{
    private readonly string _entries;   // dictionary entries after /Height: colour space, bits, filter
    private readonly byte[] _data;      // encoded samples (JPEG file bytes for DCTDecode)
    private readonly ImageEncoder.Encoded? _mask;

    private readonly int _storedWidth, _storedHeight;   // the sample grid as stored, before the orientation turns it

    private PdfImage(int width, int height, string entries, byte[] data, ImageEncoder.Encoded? mask, int orientation = 1)
    {
        _storedWidth = width; _storedHeight = height;
        Orientation = orientation;
        _entries = entries; _data = data; _mask = mask;
    }

    /// <summary>Width in pixels, as the image is shown: a JPEG that its EXIF orientation turns on its side reports its sides swapped.</summary>
    public int Width => Orientation >= 5 ? _storedHeight : _storedWidth;
    /// <summary>Height in pixels, as the image is shown.</summary>
    public int Height => Orientation >= 5 ? _storedWidth : _storedHeight;

    /// <summary>The EXIF orientation, 1 to 8: how the stored rows and columns map to the picture as shown. 1 is upright.</summary>
    internal int Orientation { get; }

    /// <summary>Size of the encoded image data in bytes, soft mask included: what embedding it adds to a file.</summary>
    public int EncodedLength => _data.Length + (_mask?.Data.Length ?? 0);

    internal bool IsCmyk => _entries.StartsWith("/ColorSpace /DeviceCMYK", StringComparison.Ordinal);
    internal bool IsGray => _entries.StartsWith("/ColorSpace /DeviceGray", StringComparison.Ordinal);
    internal bool HasSoftMask => _mask is not null;

    /// <summary>Loads a PNG or JPEG image.</summary>
    /// <exception cref="InvalidDataException">The image file is damaged.</exception>
    /// <exception cref="NotSupportedException">The file is not a PNG or JPEG image, or is of a kind that is not read.</exception>
    public static PdfImage Load(byte[] data) => Load(data, 0, 0);

    /// <summary>
    /// Loads a PNG or JPEG image, shrinking a PNG that is larger than
    /// <paramref name="maxPixelWidth"/> × <paramref name="maxPixelHeight"/> (0 means no limit).
    /// Pick the limits from the printed size: a 60 mm wide logo needs about 710 pixels at 300 dpi.
    /// JPEG data is never re-encoded, so a JPEG keeps its size.
    /// </summary>
    /// <exception cref="InvalidDataException">The image file is damaged.</exception>
    /// <exception cref="NotSupportedException">The file is not a PNG or JPEG image, or is of a kind that is not read.</exception>
    public static PdfImage Load(byte[] data, int maxPixelWidth, int maxPixelHeight)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPixelHeight);
        try
        {
            if (data.Length > 8 && data[0] == 0x89 && data[1] == 'P' && data[2] == 'N' && data[3] == 'G') return LoadPng(data, maxPixelWidth, maxPixelHeight);
            if (data.Length > 4 && data[0] == 0xFF && data[1] == 0xD8) return LoadJpeg(data);
        }
        catch (Exception e) when (e is ArgumentException || e is IndexOutOfRangeException || e is OverflowException || (e is IOException && e is not InvalidDataException))
        {
            throw new InvalidDataException("The image file is truncated or damaged.", e);
        }
        throw new NotSupportedException("Unsupported image format. Supported formats: PNG, JPEG.");
    }

    internal void Write(PdfWriter w, int id)
    {
        string dict = $"/Type /XObject /Subtype /Image /Width {_storedWidth} /Height {_storedHeight} {_entries}";
        if (_mask is { } mask)
        {
            int maskId = w.Reserve();
            w.WriteEncodedStream(maskId, $"/Type /XObject /Subtype /Image /Width {_storedWidth} /Height {_storedHeight} {mask.Entries}", mask.Data);
            dict += $" /SMask {maskId} 0 R";
        }
        w.WriteEncodedStream(id, dict, _data);
    }
}
