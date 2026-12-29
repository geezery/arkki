# E-invoices

The package `Arkki.Pdf.Invoicing` turns one invoice into the message a customer's system reads and the PDF a
person reads. It also reads the messages others send, and checks both.

```
dotnet add package Arkki.Pdf.Invoicing
```

<!-- contents -->
**On this page:** [Write an invoice](#write-an-invoice) ·
[Read an invoice](#read-an-invoice) ·
[Print it, and put the message inside](#print-it-and-put-the-message-inside) ·
[The profiles of Factur-X](#the-profiles-of-factur-x) ·
[The Estonian e-invoice and TEAPPSXML](#the-estonian-e-invoice-and-teappsxml) ·
[What is checked](#what-is-checked) ·
[What it does not do](#what-it-does-not-do) ·
[See also](#see-also)

| `InvoiceFormat` | What it is | Where it is used |
|---|---|---|
| `Finvoice` | Finvoice 3.0 | Finnish banks and operators |
| `PeppolBis` | Peppol BIS Billing 3.0, in UBL | The Peppol network, most of Europe and beyond |
| `XRechnungUbl`, `XRechnungCii` | XRechnung 3.0, in either of its two syntaxes | German public buyers |
| `FacturX` | Factur-X 1.0 and ZUGFeRD 2, profile EN 16931 | France and Germany, inside a PDF |
| `FacturXMinimum`, `FacturXBasicWl`, `FacturXBasic`, `FacturXExtended` | The other four profiles of Factur-X and ZUGFeRD | The same, when the receiver asks for less or for more |
| `EstonianEInvoice` | The Estonian e-invoice (e-arve, EVS 923), version 1.2 with the extensions of EN 16931 | Estonian operators and banks |
| `TeappsXml` | TEAPPSXML 3.0 | Tietoevry's invoice centre and the operators that exchange with it, in Finland |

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
  `PrecedingInvoices`. Finvoice, the Estonian e-invoice and TEAPPSXML want the amounts negative; Arkki turns the signs
  when it writes and reads.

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

- The page has the invoice in Finnish, Swedish, English, German, Estonian or French. A `Logo` is a picture and a
  `LogoGraphic` a vector graphic, such as an SVG file.
- **Payment codes** (`PaymentCodes`, on by default) are the QR code of a SEPA transfer and, for a Finnish account, the
  bank barcode. They are left out when the invoice is not paid in euros.
- `Accessible` makes a tagged PDF/UA-1 file for a screen reader.
- `Embed` works with your own layout too: draw the invoice as you like, with [[Layout]] or [[Templates]], and give
  the new document to it.

## The profiles of Factur-X

Factur-X and ZUGFeRD have five profiles, from the least to the most: `FacturXMinimum` and `FacturXBasicWl` have no
lines, `FacturXBasic` has them, `FacturX` is the whole of EN 16931, and `FacturXExtended` has more than it.

<!-- snippet: invoices-profiles -->
```csharp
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
```

- **A smaller profile leaves out** what it has no place for, and says so once, in the warning `ARKKI-PROFILE`: Basic
  for example is without the contacts, the attachments and the item numbers. The two without lines are not a whole
  invoice, so their message is inside the PDF as data beside the page and not as its alternative.
- **Basic and Basic WL have no place for a rounding** of the amount to pay, and their published checks then refuse
  the sums. Arkki says it as an error and names the profile to use.
- **Extended** adds, of what the model has, the interest on late payment as a number, and says the reason for no
  tax on every line and discount it concerns.
- **A file is read as the profile it says it follows**, so `InvoiceMessage.Format` tells them apart. An invoice read
  from a profile without lines has no lines, and `Check` holds its sums against each other as far as they go.

## The Estonian e-invoice and TEAPPSXML

<!-- snippet: invoices-national -->
```csharp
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
```

- **The Estonian e-invoice** is written as Estonian programs write it, with what EN 16931 adds in the extensions
  the standard has for that, so a program that knows only the Estonian elements reads it too. A credit invoice is
  negative and asks for nothing to be paid, and a discount is below zero in the Estonian element. It needs the
  registry code of the seller (`CompanyId`), an account, and the due date of an invoice that is to be paid; without
  the buyer's code an operator may refuse it, which is a warning. The schema gives every text a length, the buyer's
  reference twenty characters: what does not fit is an error named `ARKKI-ESTONIAN-LENGTH`, never cut.
- **TEAPPSXML** is written in ISO-8859-1, as its guide wants. A character that has no byte there, such as €, is a
  character reference, which is right XML but which not every receiver shows, so you get the warning
  `ARKKI-TEAPPS-CHARACTERS`. It needs the electronic address of the seller, by which the invoice centre knows the
  sender; with the buyer's address the message has the frame that sends it on, and without it the invoice centre
  prints the invoice. A file attachment is named in the message and travels beside it in the same package:
  `ARKKI-TEAPPS-ATTACHMENT` lists what to send along.
- **Files of other senders** are read with the extensions or without, also TEAPPSXML of the versions 2: sums told
  with tax only, rows under headings and sub-totals, and a credit note with either sign.

## What is checked

`InvoiceXml.Check` gives each finding the name of its rule, so you can look it up:

| Rules | What they are |
|---|---|
| `BR-…` | EN 16931: what must be there, and how the sums go together |
| `PEPPOL-EN16931-…` | Peppol's own rules |
| `BR-CL-…`, `PEPPOL-EN16931-CL…`, `PEPPOL-EN16931-P01…` | The code lists: countries, currencies, units, ways to pay, reasons of discounts and of no tax, schemes of identifiers and of electronic addresses |
| `PEPPOL-COMMON-R0…` | The check digits of identifiers in Peppol: GLN, Norwegian, Danish, Swedish, Belgian, Italian and other numbers |
| `BR-DE-…`, `DE-R-…` | XRechnung, and Peppol between German companies |
| `SE-R-…`, `NO-R-…`, `DK-R-…`, `NL-R-…`, `IT-R-…`, `GR-R-…`, `GR-S-…`, `IS-R-…`, `SK-R-…` | Peppol's rules for an invoice from a seller of that country |
| `CII-SR-…` | What the published checks of Factur-X say beyond EN 16931 |
| `ARKKI-…` | Arkki's own: check digits of accounts, what a format or a profile has no place for |

The rules and the code lists are those of the published validation artefacts: EN 16931 1.3.17, Peppol BIS Billing
3.1.0, XRechnung 3.0.2, and Factur-X 1.10 with ZUGFeRD 2.6. Arkki has them as code, so nothing is downloaded and
nothing runs but .NET. A problem is told once, under the name of the rule of EN 16931 when both it and Peppol have
one. It is still not the receiver's validator: try a new kind of invoice in your operator's test service before you
rely on it.

Where Arkki knowingly differs from the published checks:

- A Greek VAT number may begin with `EL`, as the text of EN 16931 says; the published list of prefixes for `BR-CO-09`
  is without it.
- Two attachments of an XRechnung may not have the same file name whatever the case of its letters (`BR-DE-22`),
  as the rule says; the published check compares the letters as they are.
- `BR-CO-25` is a warning: an invoice with something to pay and neither a due date nor terms is written.
- Direct debit and payment by card are not in the model, so the rules that ask for a mandate or a card number refuse
  those ways to pay.

## What it does not do

- It sends nothing. Give the message to your operator, your bank or your Peppol access point.
- Payees and tax representatives who are neither the seller nor the buyer, and VAT in a second currency, are not in
  the model. They are listed in `NotRead` when a message has them.
- Attachments are left out of a Finvoice message, which has them in a message of their own; links stay. TEAPPSXML
  names a file and you send it beside the message.
- Interest on late payment is written as a number in Finvoice, in TEAPPSXML and in the profile Extended of
  Factur-X. In the others, say it in `PaymentTerms`. The Estonian e-invoice has a fine by the day, which is another
  number; a file that has one tells it in `NotRead`.
- Of what the profile Extended of Factur-X has beyond EN 16931, only the interest on late payment is in the model.
- Finvoice and TEAPPSXML messages that are not invoices or credit notes, such as reminders, are refused.
- The Estonian e-invoice and TEAPPSXML may hold many invoices in one file. The first is read, and the others are
  listed in `NotRead`.

## See also

- [[Cookbook Existing Files]] for reading any attachment of a PDF.
- The [gallery](https://geezery.github.io/arkki/gallery.html#invoice-cross-border) for invoices and a credit note made with this package: a
  Factur-X hybrid, an XRechnung, a French invoice in the profile Extended and an Estonian one with its e-arve inside.
- [[Arkki.Pdf.Invoicing|API-Arkki-Pdf-Invoicing]] in the API reference.
