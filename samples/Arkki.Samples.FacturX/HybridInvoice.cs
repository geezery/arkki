using Arkki.Pdf;

namespace Arkki.Samples.FacturX;

/// <summary>
/// Turns a PDF invoice into a Factur-X (ZUGFeRD 2) hybrid: a PDF/A-3 file a person reads, with the same invoice
/// inside as XML a program reads. Three things make it one, and each is a general hook of the library: the XML is
/// attached under a fixed name, the attachment is marked as an alternative form of the document, and four
/// properties in the metadata say what the XML is.
/// </summary>
public static class HybridInvoice
{
    /// <summary>The name the standard gives the embedded XML.</summary>
    public const string FileName = "factur-x.xml";

    /// <summary>The namespace of the Factur-X properties in the PDF's XMP metadata.</summary>
    public const string XmpNamespace = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    /// <summary>The version of the Factur-X standard the XML follows.</summary>
    public const string Version = "1.0";

    /// <summary>
    /// Embeds the invoice XML in a newly rendered invoice. <paramref name="profile"/> must be the profile
    /// <paramref name="xml"/> was written to. The document is saved as PDF/A-3b, so what PDF/A-3b mode cannot hold
    /// (imported pages, encryption, form fields) fails when the document is saved.
    /// </summary>
    public static void Embed(PdfDocument document, byte[] xml, FacturXProfile profile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(xml);
        document.PdfA3b = true;

        PdfAttachment attachment = document.Attach(FileName, xml, "text/xml", "Factur-X invoice");
        // The two smallest profiles do not hold the whole invoice, so the XML is data that goes with the pages;
        // from Basic up it is the invoice itself in another form.
        attachment.Relationship = profile is FacturXProfile.Minimum or FacturXProfile.BasicWl
            ? PdfAttachmentRelationship.Data
            : PdfAttachmentRelationship.Alternative;

        document.AddXmpSchema(XmpNamespace, "fx", "Factur-X PDFA Extension Schema")
            .Set("DocumentType", "INVOICE", "The type of the hybrid document in capital letters, e.g. INVOICE or ORDER")
            .Set("DocumentFileName", FileName, "The name of the embedded XML document")
            .Set("Version", Version, "The actual version of the standard applying to the embedded XML document")
            .Set("ConformanceLevel", ConformanceLevel(profile), "The conformance level of the embedded XML document");
    }

    /// <summary>The profile's name as the PDF metadata spells it.</summary>
    public static string ConformanceLevel(FacturXProfile profile) => profile switch
    {
        FacturXProfile.Minimum => "MINIMUM",
        FacturXProfile.BasicWl => "BASIC WL",
        FacturXProfile.Basic => "BASIC",
        FacturXProfile.En16931 => "EN 16931",
        FacturXProfile.Extended => "EXTENDED",
        _ => throw new ArgumentOutOfRangeException(nameof(profile)),
    };

    /// <summary>The profile's identifier as the XML states it (its guideline ID).</summary>
    public static string GuidelineId(FacturXProfile profile) => profile switch
    {
        FacturXProfile.Minimum => "urn:factur-x.eu:1p0:minimum",
        FacturXProfile.BasicWl => "urn:factur-x.eu:1p0:basicwl",
        FacturXProfile.Basic => "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic",
        FacturXProfile.En16931 => "urn:cen.eu:en16931:2017",
        FacturXProfile.Extended => "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended",
        _ => throw new ArgumentOutOfRangeException(nameof(profile)),
    };
}
