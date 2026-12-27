namespace Arkki.Pdf.Invoicing;

/// <summary>A number or an address with the list it is from, such as 003712345671 of the list 0216.</summary>
/// <param name="Value">The number or address itself.</param>
/// <param name="Scheme">
/// The code of the list: of ISO 6523 for a company number (0212 Finnish business ID, 0007 Swedish, 0192 Norwegian, 0184 Danish,
/// 0191 Estonian, 0088 GLN), and of the list of electronic addresses for an address (0216 Finnish OVT, 9930 German VAT number, EM email).
/// Null when there is none.
/// </param>
public sealed record InvoiceIdentifier(string Value, string? Scheme = null);
