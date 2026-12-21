namespace Arkki.Pdf;

/// <summary>The password given does not open the encrypted document.</summary>
public sealed class PdfPasswordException(string message) : Exception(message);
