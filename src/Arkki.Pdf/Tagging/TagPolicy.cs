using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// What becomes of the content the tags of an opened file speak of. Everything stays by default; flattening turns an
/// annotation into content of its page, and redaction takes content away.
/// </summary>
internal class TagPolicy
{
    /// <summary>True for an annotation that is not in the new file.</summary>
    public virtual bool IsDropped(PdfReader reader, int number) => false;

    /// <summary>The marked content an annotation became, with the attributes that describe it; null for one that stayed.</summary>
    public virtual (int Mark, string Attributes, string? ActualText)? Flattened(PdfReader reader, int number, int page) => null;

    /// <summary>True when marked content of a page, or of a form XObject on it (<paramref name="stream"/>, else 0), has nothing left.</summary>
    public virtual bool IsGone(int page, int stream, int mark) => false;

    /// <summary>True when something of it was taken away, so that a text which stands for it may say what that was.</summary>
    public virtual bool IsTouched(int page, int stream, int mark) => false;

    /// <summary>The object a form XObject was written as when it was not copied as it is; null for one that was.</summary>
    public virtual int? StreamCopy(PdfReader reader, int number) => null;

    /// <summary>
    /// True when the file must not tell more than its pages show: only entries known to be harmless are copied, texts that
    /// stand for content only where nothing was taken away, and names of the file's own are replaced.
    /// </summary>
    public virtual bool Redacts => false;

    /// <summary>A text of an element as it may stand in the new file; null leaves it out.</summary>
    public virtual PdfString? Text(PdfString text) => text;
}
