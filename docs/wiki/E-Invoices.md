# E-invoices

The package `Arkki.Pdf.Invoicing` turns one invoice into the message a customer's system reads and the PDF a
person reads. It also reads the messages others send, and checks both.

```
dotnet add package Arkki.Pdf.Invoicing
```

| `InvoiceFormat` | What it is | Where it is used |
|---|---|---|
| `Finvoice` | Finvoice 3.0 | Finnish banks and operators |
| `PeppolBis` | Peppol BIS Billing 3.0, in UBL | The Peppol network, most of Europe and beyond |
| `XRechnungUbl`, `XRechnungCii` | XRechnung 3.0, in either of its two syntaxes | German public buyers |
| `FacturX` | Factur-X 1.0 and ZUGFeRD 2, profile EN 16931 | France and Germany, inside a PDF |

## Write an invoice

<!-- snippet: invoices-write -->
```csharp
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
```

- **Sums are calculated** from the lines, discounts and charges, and rounded as EN 16931 says. If your system
  has its own, set `NetAmount` of the lines and `Totals`; then they are written as they are, and checked.
- **Units** are codes of UN/ECE Recommendation 20: `C62` piece, `HUR` hour, `DAY` day, `KGM` kilogram. `UnitText` is the
  word people read.
- **Identifiers have a scheme**: `0212` is a Finnish business ID, `0216` a Finnish e-invoicing address (OVT), `9930` a German VAT
  number. The buyer tells you their electronic address.
- **No VAT on a line** needs the reason: set `VatCategory`, for example `ReverseCharge`, and add a `VatExemption`
  to the invoice.
- **A credit note** is `Type = InvoiceType.CreditNote` with positive amounts and the credited invoice in
  `PrecedingInvoices`. Finvoice wants the amounts negative; Arkki turns the signs when it writes and reads.

## Read an invoice

<!-- snippet: invoices-read -->
```csharp
InvoiceMessage message = InvoiceXml.Read(received);   // XML of any of the formats, or a hybrid PDF
Invoice invoice = message.Invoice;
Console.WriteLine($"{message.Format}: {invoice.Number} from {invoice.Seller.Name}");
Console.WriteLine($"to pay {invoice.Totals?.Payable} {invoice.Currency}");

foreach (string element in message.NotRead)
    Console.WriteLine($"not in the model: {element}");
if (message.Format is { } format)
    foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, format))
        Console.WriteLine(issue);                     // sums that do not add up, what is missing
```

Reading does not judge: a message whose sums are wrong is read as it is, and `Check` tells about it. A broken
file ends in `InvalidDataException`, and a message of a kind that is not read, such as ZUGFeRD 1.0, in
`NotSupportedException`. `NotRead` lists the elements the model has no place for, and `Xml` has the message itself.

## Print it, and put the message inside

<!-- snippet: invoices-pdf -->
```csharp
var options = new InvoicePdfOptions
{
    Font = regular, BoldFont = bold,                  // two TrueTypeFonts
    Language = InvoiceLanguage.English,
    Accent = Color.FromHex("#0F5C5C"),
};
PdfDocument pdf = InvoicePdf.Render(invoice, options);
InvoicePdf.Embed(pdf, invoice);                       // Factur-X: the XML inside, and PDF/A-3
byte[] file = pdf.ToArray();
```

- The page has the invoice in Finnish, Swedish, English or German. A `Logo` is a picture and a `LogoGraphic` a vector
  graphic, such as an SVG file.
- **Payment codes** (`PaymentCodes`, on by default) are the QR code of a SEPA transfer and, for a Finnish account, the
  bank barcode. They are left out when the invoice is not paid in euros.
- `Accessible` makes a tagged PDF/UA-1 file for a screen reader.
- `Embed` works with your own layout too: draw the invoice as you like, with [[Layout]] or [[Templates]], and give
  the new document to it.

## What is checked

`InvoiceXml.Check` gives each finding the name of its rule, so you can look it up:

| Rules | What they are |
|---|---|
| `BR-…` | EN 16931: what must be there, and how the sums go together |
| `PEPPOL-EN16931-…` | Peppol's own rules |
| `BR-DE-…`, `DE-R-…` | XRechnung, and Peppol between German companies |
| `ARKKI-…` | Arkki's own: check digits of accounts, what a format has no place for |

It finds what most often stops an invoice, and it is not the receiver's validator. Codes are checked by their
form and not against the lists, and of the national rules in Peppol only Germany's are known; for the other
countries that have some you get the warning `ARKKI-NATIONAL`. Try a new kind of invoice in your operator's test
service before you rely on it.

## What it does not do

- It sends nothing. Give the message to your operator, your bank or your Peppol access point.
- Payees and tax representatives who are neither the seller nor the buyer, and VAT in a second currency, are not in
  the model. They are listed in `NotRead` when a message has them.
- Attachments are left out of a Finvoice message, which has them in a message of their own; links stay.
- Interest on late payment is written as a number only in Finvoice. In the others, say it in `PaymentTerms`.
- Finvoice messages that are not invoices or credit notes, such as reminders, are refused.

## See also

- [[Cookbook Existing Files]] for reading any attachment of a PDF.
- The [gallery](https://geezery.github.io/arkki/gallery.html#invoice-cross-border) for an invoice and a credit note made with this package.
- [[Arkki.Pdf.Invoicing|API-Arkki-Pdf-Invoicing]] in the API reference.
