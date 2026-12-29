# Arkki.Pdf.Invoicing

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Invoicing;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [Invoice](#invoice-class) | class | An invoice or a credit note, apart from any message format: what EN 16931, the European standard, says an invoice holds. |
| [InvoiceAccount](#invoiceaccount-record) | record | An account the invoice can be paid to. |
| [InvoiceAddress](#invoiceaddress-class) | class | A postal address. |
| [InvoiceAllowance](#invoiceallowance-class) | class | A discount, or a charge such as freight, on a line or on the whole invoice. |
| [InvoiceAttachment](#invoiceattachment-record) | record | A document that goes with the invoice, such as a list of hours: inside the message, or behind a link. |
| [InvoiceContact](#invoicecontact-class) | class | A person or an office to ask about the invoice. |
| [InvoiceFormat](#invoiceformat-enum) | enum | The messages an invoice can be written as. |
| [InvoiceIdentifier](#invoiceidentifier-record) | record | A number or an address with the list it is from, such as 003712345671 of the list 0216. |
| [InvoiceIssue](#invoiceissue-record) | record | Something wrong with an invoice, or something to know, for one message format. |
| [InvoiceLanguage](#invoicelanguage-enum) | enum | The language of the words Arkki prints on an invoice, and with it how dates and amounts are written. |
| [InvoiceLine](#invoiceline-class) | class | One row of an invoice. |
| [InvoiceMessage](#invoicemessage-class) | class | An invoice that was read from a message. |
| [InvoiceParty](#invoiceparty-class) | class | The seller or the buyer. |
| [InvoicePdf](#invoicepdf-static-class) | static class | Makes a PDF of an invoice, for people to read, and puts the message for programs inside it (Factur-X, ZUGFeRD). |
| [InvoicePdfOptions](#invoicepdfoptions-class) | class | How [`InvoicePdf.Render`](#render) prints an invoice. |
| [InvoicePeriod](#invoiceperiod-record) | record | The time an invoice or a line is for. |
| [InvoiceReference](#invoicereference-record) | record | An earlier invoice, such as the one a credit note is for. |
| [InvoiceTotals](#invoicetotals-record) | record | The sums of an invoice. |
| [InvoiceType](#invoicetype-enum) | enum | What kind of invoice it is; each value is the code of UNTDID 1001 that the messages carry. |
| [InvoiceXml](#invoicexml-static-class) | static class | Writes, reads and checks e-invoices: Finvoice 3.0, TEAPPSXML 3.0, the Estonian e-invoice, Peppol BIS Billing 3.0, XRechnung 3.0 and the XML of Factur-X and ZUGFeRD in every profile. |
| [VatCategory](#vatcategory-enum) | enum | How value added tax applies to a line, by the codes of UNTDID 5305 that EN 16931 uses. |
| [VatExemption](#vatexemption-record) | record | Why no tax is charged in a category. |
| [VatSubtotal](#vatsubtotal-record) | record | The tax of one category and rate. |

## Invoice class

```csharp
public sealed class Invoice
```

An invoice or a credit note, apart from any message format: what EN 16931, the European standard, says an invoice holds. Fill it in, check it with [`InvoiceXml.Check`](#check), and write it with [`InvoiceXml.Write`](#write) or [`InvoicePdf.Render`](#render).

[All types](#types) · Members: [`AccountingReference`](#accountingreference), [`Accounts`](#accounts), [`Allowances`](#allowances), [`Attachments`](#attachments), [`Buyer`](#buyer), [`BuyerReference`](#buyerreference), [`ContractReference`](#contractreference), [`Currency`](#currency), [`DeliveryAddress`](#deliveryaddress), [`DeliveryDate`](#deliverydate), [`DeliveryName`](#deliveryname), [`DueDate`](#duedate), [`IssueDate`](#issuedate), [`LateInterestPercent`](#lateinterestpercent), [`Lines`](#lines), [`Notes`](#notes), [`Number`](#number), [`OrderReference`](#orderreference), [`PaymentMeans`](#paymentmeans), [`PaymentReference`](#paymentreference), [`PaymentTerms`](#paymentterms), [`Period`](#period), [`PrecedingInvoices`](#precedinginvoices), [`Prepaid`](#prepaid), [`ProjectReference`](#projectreference), [`Rounding`](#rounding), [`SalesOrderReference`](#salesorderreference), [`Seller`](#seller), [`TaxPointDate`](#taxpointdate), [`Totals`](#totals), [`Type`](#type), [`VatExemptions`](#vatexemptions), [`CalculateTotals`](#calculatetotals)

### Properties

#### `AccountingReference`

```csharp
string? AccountingReference { get; set; }
```

Where the buyer books it.

#### `Accounts`

```csharp
List<InvoiceAccount> Accounts { get; }
```

The accounts it can be paid to, the first one first.

#### `Allowances`

```csharp
List<InvoiceAllowance> Allowances { get; }
```

Discounts and charges on the whole invoice.

#### `Attachments`

```csharp
List<InvoiceAttachment> Attachments { get; }
```

Documents that go with the invoice.

#### `Buyer`

```csharp
InvoiceParty Buyer { get; set; }
```

Who buys.

**Throws** `ArgumentNullException`: The value is null.

#### `BuyerReference`

```csharp
string? BuyerReference { get; set; }
```

What the buyer asked to have on the invoice, so that it finds the right desk. For a German public buyer the Leitweg-ID.

#### `ContractReference`

```csharp
string? ContractReference { get; set; }
```

The number of the contract.

#### `Currency`

```csharp
string Currency { get; set; }
```

The currency, as three letters of ISO 4217.

#### `DeliveryAddress`

```csharp
InvoiceAddress? DeliveryAddress { get; set; }
```

Where it was delivered to, when not to the buyer's address.

#### `DeliveryDate`

```csharp
DateOnly? DeliveryDate { get; set; }
```

The day of delivery.

#### `DeliveryName`

```csharp
string? DeliveryName { get; set; }
```

Who it was delivered to, when not the buyer.

#### `DueDate`

```csharp
DateOnly? DueDate { get; set; }
```

The day it is to be paid by.

#### `IssueDate`

```csharp
DateOnly? IssueDate { get; set; }
```

The date of the invoice.

#### `LateInterestPercent`

```csharp
decimal? LateInterestPercent { get; set; }
```

The interest on late payment, as a percentage. Printed, and sent in Finvoice, in TEAPPSXML and in the profile Extended of Factur-X; the other messages have it only in [`Invoice.PaymentTerms`](#paymentterms).

#### `Lines`

```csharp
List<InvoiceLine> Lines { get; }
```

The rows.

#### `Notes`

```csharp
List<string> Notes { get; }
```

Remarks on the invoice. Peppol takes one.

#### `Number`

```csharp
string Number { get; set; }
```

The number of the invoice.

#### `OrderReference`

```csharp
string? OrderReference { get; set; }
```

The number of the buyer's order.

#### `PaymentMeans`

```csharp
string? PaymentMeans { get; set; }
```

How it is paid, as a code of UNTDID 4461: 58 SEPA credit transfer, 30 credit transfer. Null (the default) chooses between them by the account and the currency.

#### `PaymentReference`

```csharp
string? PaymentReference { get; set; }
```

What the payment is to say: a reference number, or an RF reference.

#### `PaymentTerms`

```csharp
string? PaymentTerms { get; set; }
```

The terms of payment in words.

#### `Period`

```csharp
InvoicePeriod? Period { get; set; }
```

The time the invoice is for.

#### `PrecedingInvoices`

```csharp
List<InvoiceReference> PrecedingInvoices { get; }
```

The invoices this one credits or corrects.

#### `Prepaid`

```csharp
decimal Prepaid { get; set; }
```

What has been paid already.

#### `ProjectReference`

```csharp
string? ProjectReference { get; set; }
```

The number of the project.

#### `Rounding`

```csharp
decimal Rounding { get; set; }
```

What rounds the sum to pay, such as -0.35 to whole kronor.

#### `SalesOrderReference`

```csharp
string? SalesOrderReference { get; set; }
```

The number of the seller's order.

#### `Seller`

```csharp
InvoiceParty Seller { get; set; }
```

Who sells. The same object may be on every invoice of a seller.

**Throws** `ArgumentNullException`: The value is null.

#### `TaxPointDate`

```csharp
DateOnly? TaxPointDate { get; set; }
```

The day the tax falls due, when it is not the date of the invoice.

#### `Totals`

```csharp
InvoiceTotals? Totals { get; set; }
```

The sums. Null (the default) calculates them; a message that was read has the ones it said, which [`InvoiceXml.Check`](#check) compares with the rows.

#### `Type`

```csharp
InvoiceType Type { get; set; }
```

What kind of invoice it is.

#### `VatExemptions`

```csharp
List<VatExemption> VatExemptions { get; }
```

Why no tax is charged, by category.

### Methods

#### `CalculateTotals`

```csharp
InvoiceTotals CalculateTotals()
```

Calculates the sums from the rows, as EN 16931 does: the tax is counted once for each category and rate, and rounded then.

**Throws** `InvalidOperationException`: The numbers are too large, or a price is for no units.

## InvoiceAccount record

```csharp
public sealed record InvoiceAccount
```

An account the invoice can be paid to.

[All types](#types)

### Constructors

```csharp
InvoiceAccount(string Number, string? Bic = null, string? Name = null)
```

- `Number`: The IBAN, or the number of an account that has none, such as a Swedish bankgiro. Spaces do not matter.
- `Bic`: The BIC of the bank; Finvoice lists the account of the seller only with it. For a bankgiro, `SE:BANKGIRO`.
- `Name`: The holder of the account, when it is not the seller.

### Properties

#### `Bic`

```csharp
string? Bic { get; init; }
```

The BIC of the bank; Finvoice lists the account of the seller only with it. For a bankgiro, `SE:BANKGIRO`.

#### `Name`

```csharp
string? Name { get; init; }
```

The holder of the account, when it is not the seller.

#### `Number`

```csharp
string Number { get; init; }
```

The IBAN, or the number of an account that has none, such as a Swedish bankgiro. Spaces do not matter.

## InvoiceAddress class

```csharp
public sealed class InvoiceAddress
```

A postal address.

[All types](#types) · Members: [`Country`](#country), [`PostCode`](#postcode), [`Region`](#region), [`Street`](#street), [`Street2`](#street2), [`Street3`](#street3), [`Town`](#town)

### Properties

#### `Country`

```csharp
string? Country { get; set; }
```

The country as two letters of ISO 3166-1, such as FI. Every message needs it.

#### `PostCode`

```csharp
string? PostCode { get; set; }
```

The postal code.

#### `Region`

```csharp
string? Region { get; set; }
```

A region or state, where the address needs one.

#### `Street`

```csharp
string? Street { get; set; }
```

The street and number, or a post office box.

#### `Street2`

```csharp
string? Street2 { get; set; }
```

A second line, such as a floor or a department.

#### `Street3`

```csharp
string? Street3 { get; set; }
```

A third line.

#### `Town`

```csharp
string? Town { get; set; }
```

The town or city.

## InvoiceAllowance class

```csharp
public sealed class InvoiceAllowance
```

A discount, or a charge such as freight, on a line or on the whole invoice.

[All types](#types) · Members: [`Amount`](#amount), [`BaseAmount`](#baseamount), [`IsCharge`](#ischarge), [`Percent`](#percent), [`Reason`](#reason), [`ReasonCode`](#reasoncode), [`VatCategory`](#vatcategory), [`VatRate`](#vatrate)

### Properties

#### `Amount`

```csharp
decimal Amount { get; set; }
```

The amount without tax, always positive.

#### `BaseAmount`

```csharp
decimal? BaseAmount { get; set; }
```

What [`InvoiceAllowance.Percent`](#percent) is taken of. Give both or neither.

#### `IsCharge`

```csharp
bool IsCharge { get; set; }
```

False for a discount, which is taken off; true for a charge, which is added.

#### `Percent`

```csharp
decimal? Percent { get; set; }
```

The amount as a percentage of [`InvoiceAllowance.BaseAmount`](#baseamount).

#### `Reason`

```csharp
string? Reason { get; set; }
```

What it is for. A reason or a code is needed.

#### `ReasonCode`

```csharp
string? ReasonCode { get; set; }
```

The code of the reason: UNTDID 5189 for a discount (95 discount), UNTDID 7161 for a charge (FC freight).

#### `VatCategory`

```csharp
VatCategory VatCategory { get; set; }
```

The kind of tax. On a line it is the line's own, and this does not count.

#### `VatRate`

```csharp
decimal VatRate { get; set; }
```

The rate of tax as a percentage. On a line it is the line's own, and this does not count.

## InvoiceAttachment record

```csharp
public sealed record InvoiceAttachment
```

A document that goes with the invoice, such as a list of hours: inside the message, or behind a link. Finvoice sends attachments in a message of their own, so it carries none. TEAPPSXML names a file and carries it beside the message; one read from there has its name and no content.

[All types](#types) · Members: [`Content`](#content), [`Description`](#description), [`FileName`](#filename), [`Id`](#id), [`Link`](#link), [`MediaType`](#mediatype)

### Constructors

```csharp
InvoiceAttachment(string Id, string? Description = null)
```

- `Id`: What the document is called or numbered.
- `Description`: What it is, in words.

### Properties

#### `Content`

```csharp
byte[]? Content { get; init; }
```

The file itself.

#### `Description`

```csharp
string? Description { get; init; }
```

What it is, in words.

#### `FileName`

```csharp
string? FileName { get; init; }
```

The name of the file, when it is inside the message.

#### `Id`

```csharp
string Id { get; init; }
```

What the document is called or numbered.

#### `Link`

```csharp
string? Link { get; init; }
```

The address where the document is, when it is not inside. Arkki never opens it.

#### `MediaType`

```csharp
string? MediaType { get; init; }
```

The kind of the file. Peppol takes application/pdf, image/png, image/jpeg, text/csv and the spreadsheets of Excel and OpenDocument.

## InvoiceContact class

```csharp
public sealed class InvoiceContact
```

A person or an office to ask about the invoice.

[All types](#types)

### Properties

#### `Email`

```csharp
string? Email { get; set; }
```

The email address.

#### `Name`

```csharp
string? Name { get; set; }
```

The name of the person or office.

#### `Phone`

```csharp
string? Phone { get; set; }
```

The telephone number.

## InvoiceFormat enum

```csharp
public enum InvoiceFormat
```

The messages an invoice can be written as.

| Value | Meaning |
|---|---|
| `Finvoice` | Finvoice 3.0, which Finnish banks and operators carry. |
| `PeppolBis` | Peppol BIS Billing 3.0 in UBL 2.1, sent in the Peppol network in most of Europe. |
| `XRechnungUbl` | XRechnung 3.0 in UBL 2.1, for public buyers in Germany. |
| `XRechnungCii` | XRechnung 3.0 in UN/CEFACT Cross Industry Invoice. |
| `FacturX` | The XML inside a Factur-X or ZUGFeRD PDF, in the profile EN 16931 (in Germany also called Comfort). |
| `FacturXMinimum` | Factur-X or ZUGFeRD in the profile Minimum: the parties, the number, the date and the sums, and nothing else. It helps a buyer book what the PDF shows; by German law it is not an invoice. |
| `FacturXBasicWl` | Factur-X or ZUGFeRD in the profile Basic WL: the whole invoice without its lines. Like Minimum, a help in booking and not an invoice by German law. |
| `FacturXBasic` | Factur-X or ZUGFeRD in the profile Basic: an invoice with its lines, without attachments, contacts and the numbers of items and orders. |
| `FacturXExtended` | Factur-X or ZUGFeRD in the profile Extended: all of EN 16931, and of what the profile has beyond it, the interest on late payment. |
| `EstonianEInvoice` | The Estonian e-invoice (e-arve, EVS 923), which Estonian operators and banks carry: version 1.2 with the extensions of EN 16931 (1.2.EN), so that a program that knows only the Estonian elements reads it too. |
| `TeappsXml` | TEAPPSXML 3.0, the message of Tietoevry's invoice centre and the other Finnish e-invoice beside Finvoice. It is written in ISO-8859-1, as its guide wants, and carries its attachments as files beside the message. |

[All types](#types)

## InvoiceIdentifier record

```csharp
public sealed record InvoiceIdentifier
```

A number or an address with the list it is from, such as 003712345671 of the list 0216.

[All types](#types)

### Constructors

```csharp
InvoiceIdentifier(string Value, string? Scheme = null)
```

- `Value`: The number or address itself.
- `Scheme`: The code of the list: of ISO 6523 for a company number (0212 Finnish business ID, 0007 Swedish, 0192 Norwegian, 0184 Danish, 0191 Estonian, 0088 GLN), and of the list of electronic addresses for an address (0216 Finnish OVT, 9930 German VAT number, EM email). Null when there is none.

### Properties

#### `Scheme`

```csharp
string? Scheme { get; init; }
```

The code of the list: of ISO 6523 for a company number (0212 Finnish business ID, 0007 Swedish, 0192 Norwegian, 0184 Danish, 0191 Estonian, 0088 GLN), and of the list of electronic addresses for an address (0216 Finnish OVT, 9930 German VAT number, EM email). Null when there is none.

#### `Value`

```csharp
string Value { get; init; }
```

The number or address itself.

## InvoiceIssue record

```csharp
public sealed record InvoiceIssue
```

Something wrong with an invoice, or something to know, for one message format.

[All types](#types) · Members: [`IsError`](#iserror), [`Message`](#message), [`Rule`](#rule), [`ToString`](#tostring)

### Constructors

```csharp
InvoiceIssue(string Rule, string Message, bool IsError = true)
```

- `Rule`: The rule by its name in the standard, such as BR-CO-10 of EN 16931, PEPPOL-EN16931-R003, BR-DE-15 of XRechnung, or one of Arkki's own that begins with ARKKI.
- `Message`: What is wrong and where.
- `IsError`: True when a receiver would refuse the message; false for a warning.

### Properties

#### `IsError`

```csharp
bool IsError { get; init; }
```

True when a receiver would refuse the message; false for a warning.

#### `Message`

```csharp
string Message { get; init; }
```

What is wrong and where.

#### `Rule`

```csharp
string Rule { get; init; }
```

The rule by its name in the standard, such as BR-CO-10 of EN 16931, PEPPOL-EN16931-R003, BR-DE-15 of XRechnung, or one of Arkki's own that begins with ARKKI.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The rule and the message on one line.

## InvoiceLanguage enum

```csharp
public enum InvoiceLanguage
```

The language of the words Arkki prints on an invoice, and with it how dates and amounts are written.

| Value | Meaning |
|---|---|
| `Finnish` | Finnish: 27.12.2026, 1 234,50. |
| `Swedish` | Swedish: 2026-12-27, 1 234,50. |
| `English` | English: 27 Dec 2026, 1,234.50. |
| `German` | German: 27.12.2026, 1.234,50. |
| `Estonian` | Estonian: 27.12.2026, 1 234,50. |
| `French` | French: 27/12/2026, 1 234,50. |

[All types](#types)

## InvoiceLine class

```csharp
public sealed class InvoiceLine
```

One row of an invoice.

[All types](#types) · Members: [`Allowances`](#allowances-1), [`BuyerItemId`](#buyeritemid), [`Description`](#description-1), [`Id`](#id-1), [`Name`](#name-2), [`NetAmount`](#netamount), [`Note`](#note), [`OrderLine`](#orderline), [`Period`](#period-1), [`PriceQuantity`](#pricequantity), [`Quantity`](#quantity), [`SellerItemId`](#selleritemid), [`StandardItemId`](#standarditemid), [`Unit`](#unit), [`UnitPrice`](#unitprice), [`UnitText`](#unittext), [`VatCategory`](#vatcategory-1), [`VatRate`](#vatrate-1), [`CalculateNet`](#calculatenet)

### Properties

#### `Allowances`

```csharp
List<InvoiceAllowance> Allowances { get; }
```

Discounts and charges of this row.

#### `BuyerItemId`

```csharp
string? BuyerItemId { get; set; }
```

The buyer's number for the item.

#### `Description`

```csharp
string? Description { get; set; }
```

More about what is sold.

#### `Id`

```csharp
string? Id { get; set; }
```

The number of the row; null (the default) numbers them from one.

#### `Name`

```csharp
string Name { get; set; }
```

What is sold.

#### `NetAmount`

```csharp
decimal? NetAmount { get; set; }
```

The amount of the row without tax. Null (the default) calculates it; a message that was read has the amount it said.

#### `Note`

```csharp
string? Note { get; set; }
```

A remark on the row.

#### `OrderLine`

```csharp
string? OrderLine { get; set; }
```

The row of the order this is for.

#### `Period`

```csharp
InvoicePeriod? Period { get; set; }
```

The time the row is for.

#### `PriceQuantity`

```csharp
decimal PriceQuantity { get; set; }
```

How many units the price is for, such as 1000 for screws.

#### `Quantity`

```csharp
decimal Quantity { get; set; }
```

How many or how much. Negative on a row that takes back something.

#### `SellerItemId`

```csharp
string? SellerItemId { get; set; }
```

The seller's number for the item.

#### `StandardItemId`

```csharp
InvoiceIdentifier? StandardItemId { get; set; }
```

The item's number in a common list; for a GTIN (EAN) the scheme is 0160.

#### `Unit`

```csharp
string? Unit { get; set; }
```

The unit as a code of UN/ECE Recommendation 20: C62 one (the default), HUR hour, DAY day, KGM kilogram, MTR metre, LTR litre.

#### `UnitPrice`

```csharp
decimal UnitPrice { get; set; }
```

The price without tax, for [`InvoiceLine.PriceQuantity`](#pricequantity) units, after any discount that is in the price. Not negative.

#### `UnitText`

```csharp
string? UnitText { get; set; }
```

The unit as people write it, such as "h" or "kpl"; null uses what is common for the code. Printed, and sent in Finvoice and TEAPPSXML.

#### `VatCategory`

```csharp
VatCategory VatCategory { get; set; }
```

The kind of tax.

#### `VatRate`

```csharp
decimal VatRate { get; set; }
```

The rate of tax as a percentage, such as 25.5; zero in every category but the standard one.

### Methods

#### `CalculateNet`

```csharp
decimal CalculateNet()
```

The quantity times the price, with the discounts and charges, to the cent.

**Throws** `InvalidOperationException`: The price is for no units at all, or the numbers are too large.

## InvoiceMessage class

```csharp
public sealed class InvoiceMessage
```

An invoice that was read from a message.

[All types](#types) · Members: [`Format`](#format), [`Invoice`](#invoice), [`NotRead`](#notread), [`Specification`](#specification), [`Xml`](#xml)

### Properties

#### `Format`

```csharp
InvoiceFormat? Format { get; }
```

The format of the message, or null for UBL or CII of some other specification.

#### `Invoice`

```csharp
Invoice Invoice { get; }
```

The invoice, with the sums the message said.

#### `NotRead`

```csharp
IReadOnlyList<string> NotRead { get; }
```

The elements of the message that have a value and no place in [`Invoice`](#invoice-class), as paths such as `Invoice/OriginatorDocumentReference/ID`. An invoice written again would be without them.

#### `Specification`

```csharp
string? Specification { get; }
```

What the message says it follows, such as urn:cen.eu:en16931:2017; for Finvoice, TEAPPSXML and the Estonian e-invoice the version.

#### `Xml`

```csharp
ReadOnlyMemory<byte> Xml { get; }
```

The XML the invoice was read from; for a hybrid PDF the file inside it.

## InvoiceParty class

```csharp
public sealed class InvoiceParty
```

The seller or the buyer.

[All types](#types) · Members: [`Address`](#address), [`CompanyId`](#companyid), [`Contact`](#contact), [`ElectronicAddress`](#electronicaddress), [`LegalInformation`](#legalinformation), [`Name`](#name-3), [`Operator`](#operator), [`TaxRegistration`](#taxregistration), [`TradingName`](#tradingname), [`VatNumber`](#vatnumber)

### Properties

#### `Address`

```csharp
InvoiceAddress Address { get; set; }
```

The postal address.

**Throws** `ArgumentNullException`: The value is null.

#### `CompanyId`

```csharp
InvoiceIdentifier? CompanyId { get; set; }
```

The number in the register of companies, such as a Finnish business ID.

#### `Contact`

```csharp
InvoiceContact Contact { get; set; }
```

Who to ask.

**Throws** `ArgumentNullException`: The value is null.

#### `ElectronicAddress`

```csharp
InvoiceIdentifier? ElectronicAddress { get; set; }
```

The electronic address invoices are sent to or from. Peppol and XRechnung need the seller's and the buyer's.

#### `LegalInformation`

```csharp
string? LegalInformation { get; set; }
```

More the law wants said of the seller, such as its home town or the register it is in. Of the seller only.

#### `Name`

```csharp
string Name { get; set; }
```

The registered name.

#### `Operator`

```csharp
string? Operator { get; set; }
```

The operator or bank that carries the party's messages in Finland, such as NDEAFIHH. Only Finvoice and TEAPPSXML have it.

#### `TaxRegistration`

```csharp
string? TaxRegistration { get; set; }
```

The number of a local tax registration, such as the German Steuernummer; in Sweden the words "Godkänd för F-skatt". Of the seller only.

#### `TradingName`

```csharp
string? TradingName { get; set; }
```

The name the business is known by, when it is another.

#### `VatNumber`

```csharp
string? VatNumber { get; set; }
```

The VAT number, with its country: FI12345671.

## InvoicePdf static class

```csharp
public static class InvoicePdf
```

Makes a PDF of an invoice, for people to read, and puts the message for programs inside it (Factur-X, ZUGFeRD).

[All types](#types)

### Methods

#### `Embed`

```csharp
static void Embed(
    PdfDocument document,
    Invoice invoice,
    InvoiceFormat format = InvoiceFormat.FacturX)
```

Makes a PDF of an invoice a hybrid one: attaches the same invoice as XML, marks it as another form of the document (for the two profiles without lines, as data beside it), says so in the metadata, and makes the file PDF/A-3. The document may be one from [`InvoicePdf.Render`](#render) or of your own layout, as long as it is new and holds nothing that PDF/A forbids.

- `document`: The document that shows the invoice.
- `invoice`: The same invoice.
- `format`: [`InvoiceFormat.FacturX`](#invoiceformat-enum) (the default, the profile EN 16931), another profile of Factur-X ([`InvoiceFormat.FacturXMinimum`](#invoiceformat-enum), [`InvoiceFormat.FacturXBasicWl`](#invoiceformat-enum), [`InvoiceFormat.FacturXBasic`](#invoiceformat-enum), [`InvoiceFormat.FacturXExtended`](#invoiceformat-enum)), or [`InvoiceFormat.XRechnungCii`](#invoiceformat-enum) for a ZUGFeRD file in the profile XRechnung.

**Throws** `ArgumentNullException`: An argument is null.

**Throws** `ArgumentOutOfRangeException`: `format` is not one that goes inside a PDF.

**Throws** `InvalidOperationException`: [`InvoiceXml.Check`](#check) finds errors in the invoice.

#### `Render`

```csharp
static PdfDocument Render(Invoice invoice, InvoicePdfOptions options)
```

Prints an invoice on as many A4 pages as it needs. The document is new and yours to add to: attach files, or call [`InvoicePdf.Embed`](#embed) to make it a hybrid invoice. Its creation time is the date of the invoice, so the same invoice gives the same file.

- `invoice`: The invoice.
- `options`: The fonts, the language and the looks.

**Returns:** The document, not yet saved. Its objects are packed ([`PdfDocument.CompressObjects`](API-Arkki-Pdf#compressobjects)), which makes a tagged invoice a third smaller; set it to false for a receiver that reads PDF 1.4 only.

**Throws** `ArgumentNullException`: An argument is null.

**Throws** `InvalidOperationException`: The sums of the invoice cannot be calculated.

## InvoicePdfOptions class

```csharp
public sealed class InvoicePdfOptions
```

How [`InvoicePdf.Render`](#render) prints an invoice.

[All types](#types) · Members: [`Accent`](#accent), [`Accessible`](#accessible), [`BoldFont`](#boldfont), [`Font`](#font), [`Language`](#language), [`Logo`](#logo), [`LogoGraphic`](#logographic), [`PaymentCodes`](#paymentcodes), [`PdfA`](#pdfa)

### Properties

#### `Accent`

```csharp
Color Accent { get; init; }
```

The colour of headings and of the sum to pay.

#### `Accessible`

```csharp
bool Accessible { get; init; }
```

Makes the document accessible, by PDF/UA-1. True by default.

#### `BoldFont`

```csharp
required TrueTypeFont BoldFont { get; init; }
```

The font of headings and of the sum to pay.

#### `Font`

```csharp
required TrueTypeFont Font { get; init; }
```

The font of the text. Parse it once and share it between invoices.

#### `Language`

```csharp
InvoiceLanguage Language { get; init; }
```

The language of the words Arkki prints; English by default. What the invoice says itself is not translated.

**Throws** `ArgumentOutOfRangeException`: The value is not one of the languages.

#### `Logo`

```csharp
PdfImage? Logo { get; init; }
```

The logo of the seller, in the place of its name.

#### `LogoGraphic`

```csharp
PdfGraphic? LogoGraphic { get; init; }
```

The logo as vector graphics, such as from [`PdfGraphic.FromSvg(string, SvgOptions)`](API-Arkki-Pdf#fromsvg). It goes before [`InvoicePdfOptions.Logo`](#logo).

#### `PaymentCodes`

```csharp
bool PaymentCodes { get; init; }
```

Prints the European QR code for payment when the invoice is in euros and has an IBAN, and the Finnish bank barcode when the account and the reference are Finnish. True by default.

#### `PdfA`

```csharp
PdfAProfile PdfA { get; init; }
```

The archival profile; none by default. [`InvoicePdf.Embed`](#embed) sets one by itself.

## InvoicePeriod record

```csharp
public sealed record InvoicePeriod
```

The time an invoice or a line is for. One of the ends may be open.

[All types](#types)

### Constructors

```csharp
InvoicePeriod(DateOnly? Start, DateOnly? End)
```

- `Start`: The first day.
- `End`: The last day.

### Properties

#### `End`

```csharp
DateOnly? End { get; init; }
```

The last day.

#### `Start`

```csharp
DateOnly? Start { get; init; }
```

The first day.

## InvoiceReference record

```csharp
public sealed record InvoiceReference
```

An earlier invoice, such as the one a credit note is for.

[All types](#types)

### Constructors

```csharp
InvoiceReference(string Number, DateOnly? IssueDate = null)
```

- `Number`: Its number.
- `IssueDate`: Its date.

### Properties

#### `IssueDate`

```csharp
DateOnly? IssueDate { get; init; }
```

Its date.

#### `Number`

```csharp
string Number { get; init; }
```

Its number.

## InvoiceTotals record

```csharp
public sealed record InvoiceTotals
```

The sums of an invoice.

[All types](#types) · Members: [`Allowances`](#allowances-2), [`Charges`](#charges), [`Gross`](#gross), [`Lines`](#lines-1), [`Net`](#net), [`Payable`](#payable), [`Vat`](#vat), [`VatBreakdown`](#vatbreakdown)

### Properties

#### `Allowances`

```csharp
decimal Allowances { get; init; }
```

The discounts on the whole invoice.

#### `Charges`

```csharp
decimal Charges { get; init; }
```

The charges on the whole invoice.

#### `Gross`

```csharp
decimal Gross { get; init; }
```

The invoice with tax.

#### `Lines`

```csharp
decimal Lines { get; init; }
```

The rows together, without tax.

#### `Net`

```csharp
decimal Net { get; init; }
```

The invoice without tax.

#### `Payable`

```csharp
decimal Payable { get; init; }
```

What is left to pay: the invoice with tax, less what is paid already, rounded as the invoice says.

#### `Vat`

```csharp
decimal Vat { get; init; }
```

The tax.

#### `VatBreakdown`

```csharp
IReadOnlyList<VatSubtotal> VatBreakdown { get; init; }
```

The tax by category and rate, the highest rate first.

## InvoiceType enum

```csharp
public enum InvoiceType
```

What kind of invoice it is; each value is the code of UNTDID 1001 that the messages carry.

| Value | Meaning |
|---|---|
| `Partial` | An invoice made in parts, such as for construction work (326). |
| `Invoice` | An ordinary invoice (380). |
| `CreditNote` | A credit note (381). Its amounts are positive, as EN 16931 has them; Finvoice, TEAPPSXML and the Estonian e-invoice write them negative, and Arkki turns the signs. |
| `Corrected` | An invoice that corrects an earlier one, which [`Invoice.PrecedingInvoices`](#precedinginvoices) names (384). |
| `Prepayment` | An invoice for a payment in advance (386). |
| `SelfBilled` | An invoice the buyer makes on behalf of the seller (389). |

[All types](#types)

## InvoiceXml static class

```csharp
public static class InvoiceXml
```

Writes, reads and checks e-invoices: Finvoice 3.0, TEAPPSXML 3.0, the Estonian e-invoice, Peppol BIS Billing 3.0, XRechnung 3.0 and the XML of Factur-X and ZUGFeRD in every profile.

[All types](#types)

### Methods

#### `Check`

```csharp
static IReadOnlyList<InvoiceIssue> Check(Invoice invoice, InvoiceFormat format)
```

Says what is wrong with an invoice for a format: the rules of EN 16931 on what must be there and how the sums go together, the format's own rules with the code lists and Peppol's rules for each country, and the check digits of account numbers. An empty list means that nothing was found. The rules are those of the published validation artefacts, written as code; it is still not the receiver's own check, which may ask for more.

- `invoice`: The invoice.
- `format`: The format it is meant for.

**Returns:** The errors and the warnings, in the order of the invoice.

**Throws** `ArgumentNullException`: `invoice` is null.

**Throws** `ArgumentOutOfRangeException`: `format` is not one of the formats.

#### `Read`

```csharp
static InvoiceMessage Read(byte[] file)
```

Reads an invoice from a message in any of the formats, or from a PDF that has one inside (Factur-X, ZUGFeRD 2). Reading does not judge: [`InvoiceXml.Check`](#check) says whether the sums are right, and [`InvoiceMessage.NotRead`](#notread) what was left out.

- `file`: The bytes of the XML or the PDF.

**Returns:** The invoice and what it was read from.

**Throws** `ArgumentNullException`: `file` is null.

**Throws** `InvalidDataException`: The file is broken, or is not an invoice at all.

**Throws** `NotSupportedException`: The message is of a kind that is not read, such as ZUGFeRD 1.0 or a reminder.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The PDF needs a password. Open it with [`PdfReader`](API-Arkki-Pdf-Reading#pdfreader-class) and give its attachment here.

#### `Write`

```csharp
static byte[] Write(Invoice invoice, InvoiceFormat format)
```

Writes an invoice as a message, in UTF-8; TEAPPSXML is in ISO-8859-1, as its guide wants.

- `invoice`: The invoice.
- `format`: The format to write.

**Returns:** The bytes of the message; the same invoice gives the same ones every time.

**Throws** `ArgumentNullException`: `invoice` is null.

**Throws** `ArgumentOutOfRangeException`: `format` is not one of the formats.

**Throws** `InvalidOperationException`: [`InvoiceXml.Check`](#check) finds errors; the message lists them.

## VatCategory enum

```csharp
public enum VatCategory
```

How value added tax applies to a line, by the codes of UNTDID 5305 that EN 16931 uses.

| Value | Meaning |
|---|---|
| `Standard` | S: a rate of tax above zero, whichever it is. |
| `ZeroRated` | Z: goods taxed at a rate of zero. |
| `Exempt` | E: exempt from tax. The invoice says why, in [`Invoice.VatExemptions`](#vatexemptions). |
| `ReverseCharge` | AE: reverse charge, the buyer pays the tax; for example construction work in Finland. |
| `IntraCommunity` | K: goods or services to a buyer in another country of the EU. |
| `Export` | G: export outside the EU. |
| `OutsideScope` | O: outside the scope of tax. Every line of the invoice is then outside it, and no VAT number is given. |
| `CanaryIslands` | L: the tax of the Canary Islands, IGIC. |
| `CeutaMelilla` | M: the tax of Ceuta and Melilla, IPSI. |

[All types](#types)

## VatExemption record

```csharp
public sealed record VatExemption
```

Why no tax is charged in a category. For every category but [`VatCategory.Exempt`](#vatcategory-enum) Arkki knows the code, so only that one has to be given.

[All types](#types)

### Constructors

```csharp
VatExemption(VatCategory Category, string? Reason, string? Code = null)
```

- `Category`: The category it is for.
- `Reason`: The reason in words, such as a section of the law.
- `Code`: The code of the reason in the VATEX list, such as VATEX-EU-132.

### Properties

#### `Category`

```csharp
VatCategory Category { get; init; }
```

The category it is for.

#### `Code`

```csharp
string? Code { get; init; }
```

The code of the reason in the VATEX list, such as VATEX-EU-132.

#### `Reason`

```csharp
string? Reason { get; init; }
```

The reason in words, such as a section of the law.

## VatSubtotal record

```csharp
public sealed record VatSubtotal
```

The tax of one category and rate.

[All types](#types) · Members: [`Base`](#base), [`Category`](#category-1), [`Rate`](#rate), [`Tax`](#tax)

### Constructors

```csharp
VatSubtotal(VatCategory Category, decimal Rate, decimal Base, decimal Tax)
```

- `Category`: The kind of tax.
- `Rate`: The rate as a percentage.
- `Base`: What the tax is counted on.
- `Tax`: The tax.

### Properties

#### `Base`

```csharp
decimal Base { get; init; }
```

What the tax is counted on.

#### `Category`

```csharp
VatCategory Category { get; init; }
```

The kind of tax.

#### `Rate`

```csharp
decimal Rate { get; init; }
```

The rate as a percentage.

#### `Tax`

```csharp
decimal Tax { get; init; }
```

The tax.
