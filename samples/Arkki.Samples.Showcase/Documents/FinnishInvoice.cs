using Arkki.Pdf;
using Arkki.Samples.Finvoice;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A Finnish invoice made from a Finvoice message, with the credit transfer form at its foot and the message itself inside
/// the PDF: whoever gets the file by email can still read the invoice into their accounts by program.
/// </summary>
internal static class FinnishInvoice
{
    public const string MessageName = "finvoice.xml";

    public static byte[] Build()
    {
        byte[] message = Faces.Bytes("finvoice-sample.xml");
        using var input = new MemoryStream(message);
        PdfDocument doc = FinvoiceRenderer.Render(FinvoiceReader.Load(input), new InvoiceTheme
        {
            RegularFont = Faces.Sans, BoldFont = Faces.SansBold, Logo = PdfImage.Load(Faces.Bytes("logo.png")), Accessible = true, CreationDate = Typeset.Today,
        });
        // PDF/A-3 is the archival format that allows a file inside.
        doc.PdfA = PdfAProfile.A3b;
        doc.Attach(MessageName, message, "application/xml", "The invoice as a Finvoice message").Relationship = PdfAttachmentRelationship.Source;
        return doc.ToArray();
    }
}
