namespace Arkki.Pdf.Invoicing;

/// <summary>What the messages say they follow.</summary>
internal static class Specifications
{
    public const string En16931 = "urn:cen.eu:en16931:2017";
    public const string Peppol = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    public const string XRechnung = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0";
    public const string PeppolProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";

    public static string Of(InvoiceFormat format) => format switch
    {
        InvoiceFormat.PeppolBis => Peppol,
        InvoiceFormat.XRechnungUbl or InvoiceFormat.XRechnungCii => XRechnung,
        _ => En16931,
    };

    /// <summary>The format of a message by what it says it follows; an older or newer XRechnung is one too.</summary>
    public static InvoiceFormat? Format(string? specification, bool ubl) => specification switch
    {
        not null when specification.StartsWith(Peppol, StringComparison.Ordinal) => ubl ? InvoiceFormat.PeppolBis : null,
        not null when specification.Contains(":xrechnung_", StringComparison.Ordinal) => ubl ? InvoiceFormat.XRechnungUbl : InvoiceFormat.XRechnungCii,
        not null when !ubl && (specification.StartsWith(En16931, StringComparison.Ordinal) || specification.StartsWith("urn:factur-x.eu:", StringComparison.Ordinal)) => InvoiceFormat.FacturX,
        _ => null,
    };
}
