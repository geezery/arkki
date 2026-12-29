using System.Xml.Linq;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Writes, reads and checks e-invoices: Finvoice 3.0, TEAPPSXML 3.0, the Estonian e-invoice, Peppol BIS Billing 3.0, XRechnung 3.0
/// and the XML of Factur-X and ZUGFeRD in every profile.
/// </summary>
public static class InvoiceXml
{
    /// <summary>The names under which a hybrid invoice carries its XML.</summary>
    private static readonly string[] Embedded = ["factur-x.xml", "xrechnung.xml", "zugferd-invoice.xml"];

    /// <summary>
    /// Says what is wrong with an invoice for a format: the rules of EN 16931 on what must be there and how the sums go together, the
    /// format's own rules with the code lists and Peppol's rules for each country, and the check digits of account numbers. An
    /// empty list means that nothing was found. The rules are those of the published validation artefacts, written as code; it is
    /// still not the receiver's own check, which may ask for more.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="format">The format it is meant for.</param>
    /// <returns>The errors and the warnings, in the order of the invoice.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="invoice"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is not one of the formats.</exception>
    public static IReadOnlyList<InvoiceIssue> Check(Invoice invoice, InvoiceFormat format) => Build(invoice, format).Issues;

    /// <summary>Writes an invoice as a message, in UTF-8; TEAPPSXML is in ISO-8859-1, as its guide wants.</summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="format">The format to write.</param>
    /// <returns>The bytes of the message; the same invoice gives the same ones every time.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="invoice"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> is not one of the formats.</exception>
    /// <exception cref="InvalidOperationException"><see cref="Check"/> finds errors; the message lists them.</exception>
    public static byte[] Write(Invoice invoice, InvoiceFormat format)
    {
        (XElement? xml, List<InvoiceIssue> issues) = Build(invoice, format);
        if (issues.Where(i => i.IsError).ToList() is { Count: > 0 } errors || xml is null)
            throw new InvalidOperationException($"The invoice cannot be sent as {format}:\n" + string.Join('\n', issues.Where(i => i.IsError)));
        return XmlOut.Bytes(xml, latin1: format == InvoiceFormat.TeappsXml);
    }

    /// <summary>
    /// Reads an invoice from a message in any of the formats, or from a PDF that has one inside (Factur-X, ZUGFeRD 2). Reading does
    /// not judge: <see cref="Check"/> says whether the sums are right, and <see cref="InvoiceMessage.NotRead"/> what was left out.
    /// </summary>
    /// <param name="file">The bytes of the XML or the PDF.</param>
    /// <returns>The invoice and what it was read from.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="InvalidDataException">The file is broken, or is not an invoice at all.</exception>
    /// <exception cref="NotSupportedException">The message is of a kind that is not read, such as ZUGFeRD 1.0 or a reminder.</exception>
    /// <exception cref="PdfPasswordException">The PDF needs a password. Open it with <see cref="PdfReader"/> and give its attachment here.</exception>
    public static InvoiceMessage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        byte[] xml = file.AsSpan(0, Math.Min(file.Length, 1024)).IndexOf("%PDF-"u8) >= 0 ? Inside(file) : file;
        XmlIn root = XmlIn.Parse(xml);
        try
        {
            (Invoice invoice, string? specification, InvoiceFormat? format) = root.Name switch
            {
                "Finvoice" => (FinvoiceReader.Read(root.WithDecimalCommas()), InvoiceFormat.Finvoice),
                "E_Invoice" => (EstonianReader.Read(root), InvoiceFormat.EstonianEInvoice),
                "INVOICE_CENTER" => (TeappsReader.Read(root), InvoiceFormat.TeappsXml),
                "Invoice" when root.Namespace == UblWriter.InvoiceNamespace => Ubl(root),
                "CreditNote" when root.Namespace == UblWriter.CreditNoteNamespace => Ubl(root),
                "CrossIndustryInvoice" when root.Namespace == CiiWriter.RootNamespace => Cii(root),
                "CrossIndustryDocument" => throw new NotSupportedException("The invoice is ZUGFeRD 1.0, which was replaced in 2019. Arkki reads version 2 and Factur-X."),
                _ => throw new InvalidDataException($"The XML begins with '{root.Name}', which is none of the invoices Arkki reads (Finvoice, UBL, Cross Industry Invoice, the Estonian e-invoice, TEAPPSXML)."),
            } switch { var ((i, s), f) => (i, s, f) };
            return new InvoiceMessage(invoice, format, specification, root.Unread(), xml);
        }
        catch (OverflowException e) { throw new InvalidDataException("The invoice has numbers that are too large.", e); }
    }

    private static ((Invoice, string?), InvoiceFormat?) Ubl(XmlIn root) => UblReader.Read(root) is var read ? (read, Specifications.Format(read.Specification, ubl: true)) : default;

    private static ((Invoice, string?), InvoiceFormat?) Cii(XmlIn root) => CiiReader.Read(root) is var read ? (read, Specifications.Format(read.Specification, ubl: false)) : default;

    private static byte[] Inside(byte[] pdf)
    {
        IReadOnlyList<PdfAttachment> attachments = PdfReader.Open(pdf).GetAttachments();
        return Embedded.Select(name => attachments.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(a => a is not null)?.Data
            ?? throw new InvalidDataException("The PDF has no e-invoice inside; it is a picture of an invoice for people to read.");
    }

    internal static (XElement? Xml, List<InvoiceIssue> Issues) Build(Invoice invoice, InvoiceFormat format)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format), format, "Not an invoice format.");
        List<InvoiceIssue> issues = [];
        try
        {
            issues.AddRange(InvoiceRules.Check(invoice, format));
            XElement xml = format switch
            {
                InvoiceFormat.Finvoice => FinvoiceWriter.Write(invoice, issues),
                InvoiceFormat.EstonianEInvoice => EstonianWriter.Write(invoice, issues),
                InvoiceFormat.TeappsXml => TeappsWriter.Write(invoice, issues),
                InvoiceFormat.PeppolBis or InvoiceFormat.XRechnungUbl => UblWriter.Write(invoice, format),
                _ => CiiWriter.Write(invoice, format, issues),
            };
            if (XmlOut.Unwritable(xml) is { } name) issues.Add(new("ARKKI-CHARACTERS", $"The text of {name} has a character that XML cannot carry, such as a control character."));
            return (xml, issues);
        }
        // Numbers that cannot be counted with, or a value that is not of its enumeration: the message says which.
        catch (Exception e) when (e is InvalidOperationException or OverflowException or ArgumentOutOfRangeException)
        {
            issues.Add(new("ARKKI-NUMBERS", e.Message));
            return (null, issues);
        }
    }
}
