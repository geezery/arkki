namespace Arkki.Pdf.Signing;

/// <summary>What revocation information says about the certificates a signature relies on.</summary>
public enum PdfRevocationStatus
{
    /// <summary>There was nothing to check with: the file carries no revocation information and none was fetched.</summary>
    NotChecked,
    /// <summary>Every certificate below the root was good when the signature was made.</summary>
    Good,
    /// <summary>A certificate had been revoked when the signature was made.</summary>
    Revoked,
    /// <summary>For some certificate no answer was found, or the chain does not reach a root.</summary>
    Unknown,
}
