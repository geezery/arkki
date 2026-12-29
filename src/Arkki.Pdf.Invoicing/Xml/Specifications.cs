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
        InvoiceFormat.FacturXMinimum => "urn:factur-x.eu:1p0:minimum",
        InvoiceFormat.FacturXBasicWl => "urn:factur-x.eu:1p0:basicwl",
        InvoiceFormat.FacturXBasic => En16931 + "#compliant#urn:factur-x.eu:1p0:basic",
        InvoiceFormat.FacturXExtended => En16931 + "#conformant#urn:factur-x.eu:1p0:extended",
        _ => En16931,
    };

    /// <summary>How much of an invoice a Cross Industry Invoice of the format carries.</summary>
    public static CiiProfile Profile(InvoiceFormat format) => format switch
    {
        InvoiceFormat.FacturXMinimum => CiiProfile.Minimum, InvoiceFormat.FacturXBasicWl => CiiProfile.BasicWl, InvoiceFormat.FacturXBasic => CiiProfile.Basic,
        InvoiceFormat.FacturXExtended => CiiProfile.Extended, _ => CiiProfile.En16931,
    };

    /// <summary>The name of the profile as Factur-X writes it, which is also what the metadata of a hybrid PDF says; null for a format that is not a Cross Industry Invoice.</summary>
    public static string? ProfileName(InvoiceFormat format) => format switch
    {
        InvoiceFormat.FacturXMinimum => "MINIMUM", InvoiceFormat.FacturXBasicWl => "BASIC WL", InvoiceFormat.FacturXBasic => "BASIC", InvoiceFormat.FacturX => "EN 16931",
        InvoiceFormat.FacturXExtended => "EXTENDED", InvoiceFormat.XRechnungCii => "XRECHNUNG", _ => null,
    };

    /// <summary>The format of a message by what it says it follows; an older or newer XRechnung is one too.</summary>
    public static InvoiceFormat? Format(string? specification, bool ubl) => specification switch
    {
        not null when specification.StartsWith(Peppol, StringComparison.Ordinal) => ubl ? InvoiceFormat.PeppolBis : null,
        not null when specification.Contains(":xrechnung_", StringComparison.Ordinal) => ubl ? InvoiceFormat.XRechnungUbl : InvoiceFormat.XRechnungCii,
        not null when ubl => null,
        not null when specification.EndsWith(":minimum", StringComparison.Ordinal) => InvoiceFormat.FacturXMinimum,
        not null when specification.EndsWith(":basicwl", StringComparison.Ordinal) => InvoiceFormat.FacturXBasicWl,
        not null when specification.EndsWith(":basic", StringComparison.Ordinal) => InvoiceFormat.FacturXBasic,
        not null when specification.EndsWith(":extended", StringComparison.Ordinal) => InvoiceFormat.FacturXExtended,
        not null when specification.StartsWith(En16931, StringComparison.Ordinal) || specification.StartsWith("urn:factur-x.eu:", StringComparison.Ordinal) => InvoiceFormat.FacturX,
        _ => null,
    };
}

/// <summary>The profiles of Factur-X and ZUGFeRD, from the one that carries least to the one that carries most.</summary>
internal enum CiiProfile { Minimum, BasicWl, Basic, En16931, Extended }
