namespace Arkki.Pdf.Barcodes;

/// <summary>How much of a QR code may be damaged and still read; higher levels make a larger symbol.</summary>
public enum QrErrorCorrection
{
    /// <summary>About 7 % may be damaged.</summary>
    L,
    /// <summary>About 15 % may be damaged.</summary>
    M,
    /// <summary>About 25 % may be damaged.</summary>
    Q,
    /// <summary>About 30 % may be damaged.</summary>
    H,
}
