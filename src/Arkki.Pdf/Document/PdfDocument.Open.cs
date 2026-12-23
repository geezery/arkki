using System.Runtime.CompilerServices;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// Opening an existing file for changes.
public sealed partial class PdfDocument
{
    /// <summary>
    /// Opens an existing PDF for changes: every page is imported (and can be drawn on), along with the document
    /// information, the language, the form fields, the bookmarks, the attachments, the page labels and the named places.
    /// Save writes a new file; the input is not changed.
    /// </summary>
    /// <param name="pdf">The file's bytes.</param>
    /// <param name="password">The user or owner password of an encrypted file.</param>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is damaged beyond repair.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    public static PdfDocument Open(byte[] pdf, string? password = null) => From(PdfReader.Open(pdf, password));

    /// <summary>
    /// Opens an existing PDF for changes, as <see cref="Open(byte[], string?)"/> does, with a password and limits of
    /// the application's own: see <see cref="PdfReaderOptions"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, is damaged beyond repair, or goes over a limit.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    [OverloadResolutionPriority(-1)]
    public static PdfDocument Open(byte[] pdf, PdfReaderOptions options) => From(PdfReader.Open(pdf, options));

    /// <summary>
    /// Opens an existing PDF from a stream for changes, as <see cref="Open(byte[], string?)"/> does. The stream is read
    /// to its end and not kept; it stays open. A password goes into <see cref="Open(Stream, PdfReaderOptions)"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is damaged beyond repair.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and needs a password.</exception>
    [OverloadResolutionPriority(-1)]
    public static PdfDocument Open(Stream stream) => From(PdfReader.Open(stream));

    /// <summary>
    /// Opens an existing PDF from a stream for changes, with a password and limits of the application's own. The stream
    /// is read to its end and not kept; it stays open.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, is damaged beyond repair, or goes over a limit.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    [OverloadResolutionPriority(-1)]
    public static PdfDocument Open(Stream stream, PdfReaderOptions options) => From(PdfReader.Open(stream, options));

    private static PdfDocument From(PdfReader reader)
    {
        var doc = new PdfDocument { PrintAtActualSize = false, Language = reader.Language };
        PdfInfo info = reader.Info;
        doc.Info.Title = info.Title; doc.Info.Author = info.Author; doc.Info.Subject = info.Subject;
        doc.Info.Keywords = info.Keywords; doc.Info.Creator = info.Creator; doc.Info.CreationDate = info.CreationDate;
        doc.ImportPages(reader);
        doc.CarryOver(reader);
        return doc;
    }
}
