using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

// The examples of docs/wiki/E-Invoices.md.
internal static partial class Recipes
{
    private static void RunInvoicingRecipes()
    {
        Invoice invoice = InvoicesWrite();
        InvoicesRead(InvoiceXml.Write(invoice, InvoiceFormat.PeppolBis));
        InvoicesPdf(invoice);
        InvoicesProfiles(invoice);
        InvoicesNational(invoice);
    }

    private static Invoice InvoicesWrite()
    {
        #region invoices-write
        var invoice = new Invoice
        {
            Number = "2026-318",
            IssueDate = new DateOnly(2026, 11, 27),
            DueDate = new DateOnly(2026, 12, 27),
            BuyerReference = "PO 4471",
            PaymentReference = "RF18 5390 0754 7034",
            Seller = new InvoiceParty
            {
                Name = "Esimerkki Konepaja Oy", VatNumber = "FI12345671",
                CompanyId = new InvoiceIdentifier("1234567-1", "0212"),
                ElectronicAddress = new InvoiceIdentifier("003712345671", "0216"),
                Address = new InvoiceAddress
                {
                    Street = "Teollisuuskatu 12", PostCode = "33100", Town = "Tampere", Country = "FI",
                },
            },
            Buyer = new InvoiceParty
            {
                Name = "Mallitilaaja Oy", VatNumber = "FI76543213",
                ElectronicAddress = new InvoiceIdentifier("003776543213", "0216"),
                Address = new InvoiceAddress
                {
                    Street = "Satamakatu 4", PostCode = "40100", Town = "Jyväskylä", Country = "FI",
                },
            },
        };
        invoice.Accounts.Add(new InvoiceAccount("FI21 1234 5600 0007 85", "NDEAFIHH"));
        invoice.Lines.Add(new InvoiceLine
        {
            Name = "Machining", Quantity = 3.5m, Unit = "HUR", UnitPrice = 86, VatRate = 25.5m,
        });
        invoice.Lines.Add(new InvoiceLine
        {
            Name = "Bolt M8", Quantity = 2500, UnitPrice = 12.40m, PriceQuantity = 1000, VatRate = 25.5m,
        });

        foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis))
            Console.WriteLine(issue);                                        // the rule, and what is wrong
        byte[] peppol = InvoiceXml.Write(invoice, InvoiceFormat.PeppolBis);  // throws while there are errors
        byte[] finvoice = InvoiceXml.Write(invoice, InvoiceFormat.Finvoice);
        #endregion
        Check("recipe invoices-write has nothing to complain about", InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis).Count == 0);
        Check("recipe invoices-write writes both", Encoding.UTF8.GetString(peppol).Contains("2026-318") && Encoding.UTF8.GetString(finvoice).Contains("<Finvoice"));
        return invoice;
    }

    private static void InvoicesRead(byte[] received)
    {
        #region invoices-read
        InvoiceMessage message = InvoiceXml.Read(received);   // XML of any of the formats, or a hybrid PDF
        Invoice invoice = message.Invoice;
        Console.WriteLine($"{message.Format}: {invoice.Number} from {invoice.Seller.Name}");
        Console.WriteLine($"to pay {invoice.Totals?.Payable} {invoice.Currency}");

        foreach (string element in message.NotRead)
            Console.WriteLine($"not in the model: {element}");
        if (message.Format is { } format)
            foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, format))
                Console.WriteLine(issue);                     // sums that do not add up, what is missing
        #endregion
        Equal("recipe invoices-read reads the number", "2026-318", invoice.Number);
        Equal("recipe invoices-read leaves nothing out", 0, message.NotRead.Count);
    }

    private static void InvoicesPdf(Invoice invoice)
    {
        var (regular, bold) = (TestData.Regular, TestData.Bold);
        #region invoices-pdf
        var options = new InvoicePdfOptions
        {
            Font = regular, BoldFont = bold,                  // two TrueTypeFonts
            Language = InvoiceLanguage.English,
            Accent = Color.FromHex("#0F5C5C"),
        };
        PdfDocument pdf = InvoicePdf.Render(invoice, options);
        InvoicePdf.Embed(pdf, invoice);                       // Factur-X: the XML inside, and PDF/A-3
        byte[] file = pdf.ToArray();
        #endregion
        Check("recipe invoices-pdf shows the invoice", PdfReader.Open(file).ExtractText(0).Contains("2026-318"));
        Equal("recipe invoices-pdf carries the invoice", "2026-318", InvoiceXml.Read(file).Invoice.Number);
    }

    private static void InvoicesProfiles(Invoice invoice)
    {
        var (regular, bold) = (TestData.Regular, TestData.Bold);
        #region invoices-profiles
        // A smaller profile says once what it has no place for; the invoice is still written.
        foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.FacturXBasic))
            Console.WriteLine(issue);                         // warning ARKKI-PROFILE: … no place for the BIC …

        invoice.LateInterestPercent = 8;                      // Extended has a place for it
        PdfDocument pdf = InvoicePdf.Render(invoice, new InvoicePdfOptions
        {
            Font = regular, BoldFont = bold, Language = InvoiceLanguage.French,
        });
        InvoicePdf.Embed(pdf, invoice, InvoiceFormat.FacturXExtended);
        InvoiceMessage inside = InvoiceXml.Read(pdf.ToArray());   // Format is FacturXExtended
        #endregion
        Equal("recipe invoices-profiles is read as the profile it was written in", (InvoiceFormat.FacturXExtended, 8m), (inside.Format!.Value, inside.Invoice.LateInterestPercent!.Value));
        Check("recipe invoices-profiles: a small invoice fits Basic", InvoiceXml.Check(invoice, InvoiceFormat.FacturXBasic).All(i => !i.IsError));
    }

    private static void InvoicesNational(Invoice invoice)
    {
        byte[] hours = "%PDF-1.7"u8.ToArray();
        #region invoices-national
        // The Estonian e-invoice is carried by the registry codes of the two parties.
        invoice.Buyer.CompanyId = new InvoiceIdentifier("7654321-3", "0212");
        byte[] earve = InvoiceXml.Write(invoice, InvoiceFormat.EstonianEInvoice);

        // TEAPPSXML names a file and carries it beside the message, in the same package.
        invoice.Attachments.Add(new InvoiceAttachment("Hours", "Hours of November")
        {
            FileName = "hours.pdf", MediaType = "application/pdf", Content = hours,
        });
        foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.TeappsXml))
            Console.WriteLine(issue);                         // warning ARKKI-TEAPPS-ATTACHMENT: … hours.pdf.
        byte[] teapps = InvoiceXml.Write(invoice, InvoiceFormat.TeappsXml);   // ISO-8859-1, as its guide wants
        #endregion
        Equal("recipe invoices-national writes both", (InvoiceFormat.EstonianEInvoice, InvoiceFormat.TeappsXml), (InvoiceXml.Read(earve).Format!.Value, InvoiceXml.Read(teapps).Format!.Value));
        Check("recipe invoices-national names the file", Encoding.Latin1.GetString(teapps).Contains("<IMAGE_FILE IMAGE_TYPE=\"pdf\">hours.pdf</IMAGE_FILE>"));
    }
}
