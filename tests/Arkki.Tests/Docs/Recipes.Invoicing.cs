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
        byte[] hybrid = InvoicesPdf(invoice);
        InvoicesWhere(invoice);
        InvoicesHybrid(hybrid);
        InvoicesRelease(InvoiceXml.Write(invoice, InvoiceFormat.PeppolBis));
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

    private static byte[] InvoicesPdf(Invoice invoice)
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
        return file;
    }

    private static void InvoicesWhere(Invoice invoice)
    {
        var output = new StringWriter();
        TextWriter console = Console.Out;
        Console.SetOut(output);
        try
        {
            #region invoices-where
            invoice.Lines[1].Unit = "pcs";                               // not a code
            invoice.Totals = invoice.CalculateTotals() with { Gross = 500 };   // sums of another program
            foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis))
                Console.WriteLine($"{issue.Rule}, {issue.Term}, {issue.Path}: {issue.Message}");
            // BR-CL-23, BT-130, Lines[1].Unit: The unit of line 2 is 'pcs', not a code of UN/ECE such as C62 or HUR.
            // BR-CO-15, BT-112, Totals.Gross: The total with tax is told to be 500, and it is 416.66.
            // BR-CO-16, BT-115, Totals.Payable: The amount to pay is told to be 416.66, and it is 500.
            #endregion
        }
        finally { Console.SetOut(console); }
        Equal("recipe invoices-where prints what its comments say",
            "BR-CL-23, BT-130, Lines[1].Unit: The unit of line 2 is 'pcs', not a code of UN/ECE such as C62 or HUR.\nBR-CO-15, BT-112, Totals.Gross: The total with tax is told to be 500, and it is 416.66.\n"
            + "BR-CO-16, BT-115, Totals.Payable: The amount to pay is told to be 416.66, and it is 500.\n", output.ToString().Replace("\r\n", "\n"));
        (invoice.Lines[1].Unit, invoice.Totals) = ("C62", null);
    }

    private static void InvoicesHybrid(byte[] received)
    {
        var said = new List<string>();
        #region invoices-hybrid
        IReadOnlyList<InvoiceIssue> findings = InvoicePdf.Check(received);   // a Factur-X or ZUGFeRD file
        foreach (InvoiceIssue finding in findings)
            said.Add(finding.ToString());            // ARKKI-HYBRID-…; a warning where the pages differ
        bool takeIn = !findings.Any(f => f.IsError);
        #endregion
        Check("recipe invoices-hybrid finds nothing in what Arkki made", takeIn && said.Count == 0, string.Join("; ", said));
    }

    private static void InvoicesRelease(byte[] received)
    {
        #region invoices-release
        InvoiceMessage message = InvoiceXml.Read(received);
        bool sameRelease = message.Format is { } format
            && message.Specification == InvoiceXml.SpecificationOf(format);
        #endregion
        Check("recipe invoices-release knows its own message", sameRelease);
    }
}
