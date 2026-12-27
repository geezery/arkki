using System.Runtime.CompilerServices;

namespace Arkki.Pdf.Reading;

// Opening with options, and keeping to the limits they set.
public sealed partial class PdfReader
{
    private long _decodedBytes;

    // The bytes that may still be parsed. The objects of a real file do not overlap, so all of them together are no
    // longer than the file; in a hostile one each can reach over every object after it.
    private long _parseLeft;

    internal void CheckOverlap()
    {
        if (_parseLeft <= 0) throw new InvalidDataException("The objects of the file overlap: reading them takes many times its size.");
    }

    /// <summary>Counts bytes parsed outside the object store, such as cross-reference sections.</summary>
    internal void SpendParsing(long bytes) => _parseLeft -= bytes;

    /// <summary>What the file was opened with; the limits in it hold for everything read later.</summary>
    internal PdfReaderOptions Options { get; }

    /// <summary>
    /// Reads a PDF file with a password and limits of the application's own: see <see cref="PdfReaderOptions"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, is damaged beyond repair, or goes over a limit.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    // A literal null as the second argument keeps meaning "no password", as before this overload.
    [OverloadResolutionPriority(-1)]
    public static PdfReader Open(byte[] data, PdfReaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(options);
        return OpenCore(data, options);
    }

    /// <summary>
    /// Reads a PDF from a stream with a password and limits of the application's own: see <see cref="PdfReaderOptions"/>.
    /// The stream is read to its end and not kept; it stays open.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, is damaged beyond repair, or goes over a limit.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    [OverloadResolutionPriority(-1)]
    public static PdfReader Open(Stream stream, PdfReaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return OpenCore(ms.ToArray(), options);
    }

    private static PdfReader OpenCore(ReadOnlyMemory<byte> data, PdfReaderOptions options)
    {
        var reader = new PdfReader(data, options);
        try { reader.Load(); }
        catch (Exception e) when (IsDamage(e) && e is not InvalidDataException) { throw new InvalidDataException("The PDF file is damaged beyond repair: " + e.Message, e); }
        return reader;
    }

    /// <summary>
    /// A stream's decoded data, within the limits: what one stream may hold, and what all of them may together.
    /// <paramref name="ownLimit"/> is a lower limit of the caller's own; past it the result is plain
    /// <see cref="InvalidDataException"/>, as for damage. <paramref name="filters"/> is how many of the stream's filters are
    /// followed: all of them unless said.
    /// </summary>
    internal byte[] Decode(PdfStream stream, int ownLimit = int.MaxValue, int filters = int.MaxValue)
    {
        long left = Options.MaxTotalDecodedBytes - _decodedBytes;
        long most = Math.Min(Math.Min(Options.MaxDecodedStreamBytes, ownLimit), left);
        Exception Exceeded() =>
            most == left && Options.MaxTotalDecodedBytes < long.MaxValue
                ? ReaderLimit.Exceeded($"The file's streams decode to more than {Options.MaxTotalDecodedBytes} bytes together", nameof(PdfReaderOptions.MaxTotalDecodedBytes))
            : most == Options.MaxDecodedStreamBytes && most < ReaderLimits.DecodedStreamBytes
                ? ReaderLimit.Exceeded($"A stream decodes to more than {most} bytes", nameof(PdfReaderOptions.MaxDecodedStreamBytes))
            : new InvalidDataException(most < ReaderLimits.DecodedStreamBytes
                ? $"A stream decodes to more than {most} bytes."
                : $"A stream decodes to more than {most / (1024 * 1024)} MB; it is refused as a decompression bomb.");

        // A stream stored plain takes no more memory decoded than the file does already, so the built-in limit never
        // applied to it; one that was set does.
        if (stream.Data.Length > most && most < ReaderLimits.DecodedStreamBytes && !IsFiltered(stream)) throw Exceeded();
        byte[] data = StreamDecoder.Decode(stream, Resolve, most, Exceeded, filters);
        _decodedBytes += data.Length;
        return data;
    }

    private bool IsFiltered(PdfStream stream) => Resolve(stream.Get("Filter")) switch
    {
        null or PdfNull => false,
        PdfArray { Items.Count: 0 } => false,
        _ => true,
    };

    internal void CheckObjectCount()
    {
        if (_xref.Count > ReaderLimits.Objects) throw new InvalidDataException($"The file lists more than {ReaderLimits.Objects} objects; it is refused.");
        if (_xref.Count > Options.MaxObjects)
            throw ReaderLimit.Exceeded($"The file has more than {Options.MaxObjects} objects", nameof(PdfReaderOptions.MaxObjects));
    }
}
