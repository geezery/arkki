namespace Arkki.Pdf.Signing;

/// <summary>
/// What was done to a file after a signature, judged against what its signatures allow: see
/// <see cref="PdfSignatureInfo.LaterChanges"/>.
/// </summary>
public enum PdfLaterChanges
{
    /// <summary>
    /// It could not be judged, so treat it as you would <see cref="NotPermitted"/>: the signature is not intact, or what
    /// follows it is not a plain update of the file that every reader reads the same way.
    /// </summary>
    Unknown,

    /// <summary>Nothing was added after the signature.</summary>
    None,

    /// <summary>
    /// There are changes, and each is of a kind the document's signatures allow: validation data and timestamps, fields
    /// filled in, further signatures, and where allowed, comments.
    /// </summary>
    Permitted,

    /// <summary>Something was changed that may not be: a page, a locked field, an earlier signature or anything else.</summary>
    NotPermitted,
}
