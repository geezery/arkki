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

<!-- contents -->
**On this page:** [Write an invoice](#write-an-invoice) ·
[Read an invoice](#read-an-invoice) ·
[Print it, and put the message inside](#print-it-and-put-the-message-inside) ·
[What is checked](#what-is-checked) ·
[A hybrid invoice whose halves disagree](#a-hybrid-invoice-whose-halves-disagree) ·
[Releases of the rules](#releases-of-the-rules) ·
[What it does not do](#what-it-does-not-do) ·
[See also](#see-also)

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

### Where a finding is

From 1.4.1 a finding also says where to look. `Term` is the business term or group of EN 16931 that the rule is
about, such as `BT-112` for the total with tax: the name by which the standard, the guides of the formats and a
receiver's validator know the same place. `Path` is the member of the `Invoice`, written as in C# with indexes
from zero. Either is null where there is no single one.

<!-- snippet: invoices-where -->
```csharp
invoice.Lines[1].Unit = "pcs";                               // not a code
invoice.Totals = invoice.CalculateTotals() with { Gross = 500 };   // sums of another program
foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis))
    Console.WriteLine($"{issue.Rule}, {issue.Term}, {issue.Path}: {issue.Message}");
// BR-CL-23, BT-130, Lines[1].Unit: The unit of line 2 is 'pcs', not a code of UN/ECE such as C62 or HUR.
// BR-CO-15, BT-112, Totals.Gross: The total with tax is told to be 500, and it is 416.66.
// BR-CO-16, BT-115, Totals.Payable: The amount to pay is told to be 416.66, and it is 500.
```

Show `Path` beside the field in your own program, and give `Rule` and `Term` to whoever must look the rule up.
The path is where a finding shows, and the cause may be in what that value is compared with: a total that does
not agree with the lines is told at the total.

### What a format has no place for

An invoice that goes from one format to another through the model keeps everything the second format can carry,
and what it cannot is told by a warning, never just left out:

| Warning | What is left out |
|---|---|
| `ARKKI-FINVOICE-ADDRESS` | The electronic addresses, which Finvoice has only with the operators of both parties |
| `ARKKI-FINVOICE-ATTACHMENT` | Attached files, which Finvoice sends in a message of their own, and the identifier of a link that also has a description |
| `ARKKI-FINVOICE-ACCOUNT-BIC` | An account after the first that has no BIC, in Finvoice |
| `ARKKI-LATE-INTEREST` | The interest on late payment outside Finvoice, until `PaymentTerms` has the number |
| `ARKKI-EXEMPTION` | A reason for no tax that no message carries: for a kind of tax with a rate, for one that is not on the invoice, or a second reason for one kind |

Four members go without a warning, because each belongs to one use and says so in its documentation: `Operator`
(the network of Finvoice), `UnitText` (printed, and sent in Finvoice; the others have the code), the
`TaxRegistration` and `LegalInformation` of a buyer (they are the seller's), and the kind of tax of a discount on
a line (it is the line's own).

## A hybrid invoice whose halves disagree

A Factur-X or ZUGFeRD file is the same invoice three times: the XML that a program reads, what the PDF says the
XML is, and the pages that a person reads. When they differ, one receiver books by the first and another pays by
the last. `InvoicePdf.Check` (from 1.4.1) looks at all three:

<!-- snippet: invoices-hybrid -->
```csharp
IReadOnlyList<InvoiceIssue> findings = InvoicePdf.Check(received);   // a Factur-X or ZUGFeRD file
foreach (InvoiceIssue finding in findings)
    said.Add(finding.ToString());            // ARKKI-HYBRID-…; a warning where the pages differ
bool takeIn = !findings.Any(f => f.IsError);
```

| Rule | What it found | |
|---|---|---|
| `ARKKI-HYBRID-XML` | No invoice inside, or one that cannot be read | error |
| `ARKKI-HYBRID-NAME` | The invoice is attached under another name than `factur-x.xml`, `xrechnung.xml` or `zugferd-invoice.xml` | error |
| `ARKKI-HYBRID-RELATIONSHIP` | The attachment does not say what it is to the document; a warning when it says something else than Alternative, Source or Data | error |
| `ARKKI-HYBRID-PDFA` | The file does not claim to be PDF/A-3 | error |
| `ARKKI-HYBRID-XMP` | The metadata lacks one of the four properties of a hybrid invoice, or is for another type of document | error |
| `ARKKI-HYBRID-FILENAME` | The metadata names another file than the one attached | error |
| `ARKKI-HYBRID-PROFILE` | The metadata names another profile than the XML says it follows | error |
| `ARKKI-HYBRID-NUMBER` | The pages do not show the invoice number of the XML | warning |
| `ARKKI-HYBRID-AMOUNT` | The pages do not show the amount to pay of the XML, however its thousands and decimals are written | warning |
| `ARKKI-HYBRID-ACCOUNT` | Money is asked for, and the pages show none of the accounts of the XML | warning |
| `ARKKI-HYBRID-TEXT` | The pages have no text at all; they may be scanned pictures | warning |

The last four are warnings because a page may say things in its own way, and because a person should look: an
account on the page that is not the one in the XML is how a forged invoice looks. The check reads the claims of
the file and does not test them: whether the file really is PDF/A-3 is for veraPDF, and whether the invoice inside
is right is for `InvoiceXml.Check`, with what `InvoiceXml.Read(file)` finds in it.

## Releases of the rules

| Format | What a message says it follows | |
|---|---|---|
| `Finvoice` | `3.0` | the version of the message |
| `PeppolBis` | `urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0` | with the process `urn:fdc:peppol.eu:2017:poacc:billing:01:1.0` |
| `XRechnungUbl`, `XRechnungCii` | `urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0` | |
| `FacturX` | `urn:cen.eu:en16931:2017` | version `1.0` in the metadata of the PDF |

`InvoiceXml.SpecificationOf` (from 1.4.1) gives the identifier of a format, and a message that was read tells its
own in `Specification`. An XRechnung of an earlier or later release is still read as XRechnung, so compare the
two before you trust the findings of `Check`, whose rules are those of the release above:

<!-- snippet: invoices-release -->
```csharp
InvoiceMessage message = InvoiceXml.Read(received);
bool sameRelease = message.Format is { } format
    && message.Specification == InvoiceXml.SpecificationOf(format);
```

Peppol and KoSIT also publish corrections to their rules without changing these identifiers. Arkki's rules are
written out in its code, each under its own name, and are no copy of one such publication: when a rule is added
or changed, the changelog of that version of Arkki says so. Arkki's own tests give the messages it writes to
[Mustang](https://www.mustangproject.org) 2.27.0, an open validator, for the schemas and the rules it carries. For
the rules of the day, the test service of your operator is the judge.

## What it does not do

- It sends nothing. Give the message to your operator, your bank or your Peppol access point.
- Payees and tax representatives who are neither the seller nor the buyer, and VAT in a second currency, are not in
  the model. They are listed in `NotRead` when a message has them.
- Attachments are left out of a Finvoice message, which has them in a message of their own; links stay.
- Interest on late payment is written as a number only in Finvoice. In the others, say it in `PaymentTerms`;
  `Check` reminds of it until the terms have the number.
- A direct debit in Peppol needs a mandate, which the model has no place for; `Check` refuses it
  (`PEPPOL-EN16931-R061`).
- Finvoice messages that are not invoices or credit notes, such as reminders, are refused.

## See also

- [[Cookbook Existing Files]] for reading any attachment of a PDF.
- The [gallery](https://geezery.github.io/arkki/gallery.html#invoice-cross-border) for an invoice and a credit note made with this package.
- [[Arkki.Pdf.Invoicing|API-Arkki-Pdf-Invoicing]] in the API reference.
