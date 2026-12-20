using System.Buffers.Binary;

namespace Arkki.Pdf;

// JPEG: the frame header and the EXIF orientation. The image data itself is never decoded.
public sealed partial class PdfImage
{
    private static PdfImage LoadJpeg(byte[] d)
    {
        int pos = 2;
        bool adobe = false;
        int orientation = 0;
        while (pos + 9 < d.Length)
        {
            if (d[pos] != 0xFF) { pos++; continue; }
            int marker = d[pos + 1];
            if (marker == 0xFF) { pos++; continue; }
            if (marker is 0x01 or (>= 0xD0 and <= 0xD9)) { pos += 2; continue; }
            int len = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 2));
            if (marker == 0xEE) adobe = true;
            // The first EXIF block counts, as in viewers; a segment cut short by the end of the file is read as far as it goes.
            if (marker == 0xE1 && orientation == 0 && len > 2)
                orientation = ExifOrientation(d.AsSpan(pos + 4, Math.Min(len - 2, d.Length - pos - 4)));
            if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
            {
                int height = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 5));
                int width = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 7));
                int components = d[pos + 9];
                string cs = components switch { 1 => "DeviceGray", 3 => "DeviceRGB", 4 => "DeviceCMYK", _ => throw new NotSupportedException("Unsupported JPEG component count.") };
                string decode = components == 4 && adobe ? " /Decode [1 0 1 0 1 0 1 0]" : "";
                return new PdfImage(width, height, $"/ColorSpace /{cs} /BitsPerComponent 8{decode} /Filter /DCTDecode", d, null, Math.Max(1, orientation));
            }
            pos += 2 + len;
        }
        throw new InvalidDataException("JPEG has no frame header.");
    }

    /// <summary>
    /// The orientation (1 to 8) an EXIF block gives, or 0 when it is not EXIF or does not say. A camera writes the
    /// pixels as its sensor lies and notes here how to turn them. A damaged block is read as saying nothing: viewers
    /// show such a photo unturned and so does Arkki.
    /// </summary>
    private static int ExifOrientation(ReadOnlySpan<byte> app1)
    {
        if (app1.Length < 14 || !app1[..6].SequenceEqual("Exif\0\0"u8)) return 0;
        ReadOnlySpan<byte> tiff = app1[6..];
        bool little;
        if (tiff[0] == 'I' && tiff[1] == 'I') little = true;
        else if (tiff[0] == 'M' && tiff[1] == 'M') little = false;
        else return 0;
        if (U16(tiff, 2, little) != 42) return 0;
        uint ifd = little ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]) : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (ifd > tiff.Length - 2) return 0;
        int at = (int)ifd;
        // An entry is 12 bytes; the count cannot ask for more entries than the block holds.
        int count = Math.Min(U16(tiff, at, little), (tiff.Length - at - 2) / 12);
        for (int i = 0; i < count; i++)
        {
            int entry = at + 2 + i * 12;
            if (U16(tiff, entry, little) != 0x0112) continue;
            int value = U16(tiff, entry + 8, little);
            // Type 3 is a 16-bit number, which the orientation always is.
            return U16(tiff, entry + 2, little) == 3 && value is >= 1 and <= 8 ? value : 0;
        }
        return 0;
    }

    private static int U16(ReadOnlySpan<byte> d, int at, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(d[at..]) : BinaryPrimitives.ReadUInt16BigEndian(d[at..]);
}
