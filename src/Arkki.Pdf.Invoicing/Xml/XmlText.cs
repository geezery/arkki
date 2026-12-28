using System.Text;
using System.Text.RegularExpressions;

namespace Arkki.Pdf.Invoicing;

/// <summary>The bytes of a message as text.</summary>
internal static partial class XmlText
{
    [GeneratedRegex("""^\s*<\?xml[^>]*?\sencoding\s*=\s*["']([A-Za-z0-9._\-]+)["']""")]
    private static partial Regex Declared();

    /// <summary>
    /// Decodes by the byte order mark or the declaration. Finvoice is often in ISO-8859-15, which .NET knows only through the code
    /// page provider, and registering that would change the whole program, so the encoding is asked from it here.
    /// </summary>
    public static string Decode(ReadOnlySpan<byte> xml)
    {
        if (xml.StartsWith("\uFEFF"u8)) return Strict(new UTF8Encoding(false, true), xml[3..]);
        if (xml.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE])) return Strict(new UnicodeEncoding(false, false, true), xml[2..]);
        if (xml.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])) return Strict(new UnicodeEncoding(true, false, true), xml[2..]);
        xml = FinvoiceOnly(xml);
        string name = Declared().Match(Encoding.Latin1.GetString(xml[..Math.Min(xml.Length, 256)])) is { Success: true } match ? match.Groups[1].Value : "utf-8";
        if (name.Equals("utf-8", StringComparison.OrdinalIgnoreCase)) return Strict(new UTF8Encoding(false, true), xml);
        Encoding? encoding = CodePagesEncodingProvider.Instance.GetEncoding(name);
        try { encoding ??= Encoding.GetEncoding(name); }
        catch (ArgumentException e) { throw new NotSupportedException($"The invoice is in the encoding '{name}', which is not known here.", e); }
        // A declaration that was read as single bytes cannot be true about UTF-16.
        return encoding.GetByteCount("a") == 1 ? encoding.GetString(xml) : throw new InvalidDataException($"The invoice says it is in '{name}', and it is not.");
    }

    /// <summary>Banks deliver a Finvoice after the SOAP envelope it was sent in, two documents in one file. The invoice begins at the second declaration.</summary>
    private static ReadOnlySpan<byte> FinvoiceOnly(ReadOnlySpan<byte> xml)
    {
        int envelope = xml[..Math.Min(xml.Length, 1024)].IndexOf(":Envelope"u8), end = xml.IndexOf(":Envelope>"u8);
        if (envelope < 0 || end < 0) return xml;
        ReadOnlySpan<byte> rest = xml[(end + ":Envelope>"u8.Length)..];
        int start = rest.IndexOf((byte)'<');
        return start < 0 ? xml : rest[start..];
    }

    private static string Strict(Encoding encoding, ReadOnlySpan<byte> xml)
    {
        try { return encoding.GetString(xml); }
        catch (DecoderFallbackException e) { throw new InvalidDataException("The invoice has bytes that its encoding does not have.", e); }
    }
}
