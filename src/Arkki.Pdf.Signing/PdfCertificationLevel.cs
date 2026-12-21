namespace Arkki.Pdf.Signing;

/// <summary>What a certification signature lets others do to the document afterwards without breaking it (DocMDP).</summary>
public enum PdfCertificationLevel
{
    /// <summary>Not a certification: an ordinary approval signature.</summary>
    None = 0,
    /// <summary>No changes at all.</summary>
    NoChanges = 1,
    /// <summary>Filling in form fields and signing.</summary>
    FormFilling = 2,
    /// <summary>Filling in form fields, signing, and adding, changing and removing annotations (comments).</summary>
    FormFillingAndAnnotations = 3,
}
