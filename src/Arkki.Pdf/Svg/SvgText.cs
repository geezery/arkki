using System.IO.Compression;
using System.Text;

namespace Arkki.Pdf.Svg;

/// <summary>Turns the bytes of an SVG file into text.</summary>
internal static class SvgText
{
    private const int MaxLength = 100_000_000;

    public static TextReader Decode(byte[] data)
    {
        if (data is [0x1F, 0x8B, ..])
        {
            using var packed = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            using var plain = new MemoryStream();
            byte[] buffer = new byte[81920];
            for (int n; (n = packed.Read(buffer)) > 0;)
            {
                if (plain.Length + n > MaxLength) throw new InvalidDataException("The SVG file unpacks to more than any drawing holds.");
                plain.Write(buffer, 0, n);
            }
            data = plain.ToArray();
        }
        Encoding encoding = Encoding.UTF8;
        // <?xml version="1.0" encoding="iso-8859-1"?>
        string head = Encoding.Latin1.GetString(data.AsSpan(0, Math.Min(data.Length, 200)));
        int at = head.IndexOf("encoding=", StringComparison.Ordinal);
        if (head.StartsWith("<?xml", StringComparison.Ordinal) && at > 0 && at < head.IndexOf("?>", StringComparison.Ordinal))
        {
            string name = head[(at + 9)..].Split('"', '\'') is { Length: > 1 } parts ? parts[1] : "";
            encoding = name.ToLowerInvariant() switch
            {
                "utf-8" or "us-ascii" or "ascii" => Encoding.UTF8,
                "iso-8859-1" or "latin1" or "windows-1252" => Encoding.Latin1,
                "utf-16" => Encoding.Unicode,
                _ => throw new NotSupportedException($"The SVG file is in the coding '{SvgNode.Short(name)}', which Arkki does not read. Save it as UTF-8."),
            };
        }
        return new StreamReader(new MemoryStream(data), encoding, detectEncodingFromByteOrderMarks: true);
    }
}
