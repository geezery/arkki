namespace Arkki.Pdf.Reading;

// The tags of a file, checked.
public sealed partial class PdfReader
{
    /// <summary>
    /// Looks at the tags of the file, the structure a screen reader reads it by, and lists what a program can find wrong with
    /// them: content that is not tagged, pictures without a description, headings that skip a level, tables, lists and
    /// annotations put together wrongly, tags that do not lead to their content, a missing title or language. These are
    /// among the things PDF/UA-1 asks for, but the report is not a proof of that standard: it does not look at fonts or
    /// colours, and it cannot tell whether the tags say the right things.
    /// </summary>
    /// <returns>The findings; for a file without tags, one that says so.</returns>
    /// <exception cref="InvalidDataException">The file goes over a limit of <see cref="PdfReaderOptions"/>, or its tags ask for more work than those of any real file.</exception>
    public PdfTagReport GetTagReport() => TagCheck.Run(this);
}
