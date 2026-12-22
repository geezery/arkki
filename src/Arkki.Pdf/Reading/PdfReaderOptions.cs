using System.Runtime.CompilerServices;

namespace Arkki.Pdf.Reading;

/// <summary>
/// How a file is opened: its password, and limits stricter than the reader's own, for a service that takes files from
/// anywhere. Every limit starts at its built-in value, so options that set nothing open the same files as opening
/// without options does. A limit can only be tightened: a value above the built-in one, or below 1, is refused with
/// <see cref="ArgumentOutOfRangeException"/>.
/// <para>A file that goes over a limit set here is refused with <see cref="InvalidDataException"/>, whose message
/// names the limit: when the file is opened, or later by the method that reads the part concerned.</para>
/// </summary>
public sealed class PdfReaderOptions
{
    internal static readonly PdfReaderOptions Default = new();

    /// <summary>The user or owner password of an encrypted file; null for none.</summary>
    public string? Password { get; init; }

    /// <summary>
    /// The most bytes one compressed or plain stream (a page's content, a font's character map, an attachment) may hold
    /// once decoded. The built-in value, which is also the maximum, is 256 MB (268 435 456).
    /// </summary>
    public int MaxDecodedStreamBytes
    {
        get;
        init => field = Checked(value, ReaderLimits.DecodedStreamBytes);
    } = ReaderLimits.DecodedStreamBytes;

    /// <summary>
    /// The most bytes all the streams one reader decodes may hold together, from opening the file on. Every decoding
    /// counts, so reading the text of the same page twice counts its content twice. Unlimited unless set.
    /// </summary>
    public long MaxTotalDecodedBytes
    {
        get;
        init => field = Checked(value, long.MaxValue);
    } = long.MaxValue;

    /// <summary>
    /// The most objects the file may list in its cross-reference, unused ones included. Unless it is set, only a file that
    /// lists more than 10 000 000 is refused.
    /// </summary>
    public int MaxObjects
    {
        get;
        init => field = Checked(value, int.MaxValue);
    } = int.MaxValue;

    /// <summary>The most pages the file may have. Unlimited unless set.</summary>
    public int MaxPages
    {
        get;
        init => field = Checked(value, int.MaxValue);
    } = int.MaxValue;

    /// <summary>
    /// How deep arrays and dictionaries may nest inside one another in one object. The built-in value, which is also
    /// the maximum, is 256; ordinary files stay below ten.
    /// </summary>
    public int MaxNestingDepth
    {
        get;
        init => field = Checked(value, ReaderLimits.NestingDepth);
    } = ReaderLimits.NestingDepth;

    /// <summary>
    /// The most characters of text read from one page. The built-in value, which is also the maximum, is 4 000 000; a
    /// dense page of text has some thousands.
    /// </summary>
    public int MaxCharactersPerPage
    {
        get;
        init => field = Checked(value, ReaderLimits.CharactersPerPage);
    } = ReaderLimits.CharactersPerPage;

    private static int Checked(int value, int maximum, [CallerMemberName] string name = "") => (int)Checked((long)value, maximum, name);

    private static long Checked(long value, long maximum, [CallerMemberName] string name = "") =>
        value >= 1 && value <= maximum ? value : throw new ArgumentOutOfRangeException(name, value,
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name} must be from 1 to {maximum}: a limit can be tightened, not raised."));
}
