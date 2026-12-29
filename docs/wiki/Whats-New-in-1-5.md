# What's new in 1.5

Arkki 1.5 is about e-invoices: two more formats, every profile of Factur-X,
and checks that follow the published rules of EN 16931 and Peppol down to the
code lists and the rules of each country. The public API only grew, and
nothing outside the package `Arkki.Pdf.Invoicing` changed. The
[changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) lists
every change.

## TEAPPSXML and the Estonian e-invoice

`InvoiceFormat.TeappsXml` is TEAPPSXML 3.0, the other Finnish e-invoice beside
Finvoice. It is written in ISO-8859-1, as its guide wants, and names the
attachments that travel beside the message. `InvoiceFormat.EstonianEInvoice` is
the Estonian e-arve, version 1.2 with the extensions of EN 16931, written so
that a program that knows only the Estonian elements reads it too. Both are
read as well, files of other senders and of older versions included.

## Every profile of Factur-X

`FacturXMinimum`, `FacturXBasicWl`, `FacturXBasic` and `FacturXExtended` join
the profile EN 16931. A smaller profile says in one warning what it has no
place for; Extended carries the interest on late payment. `InvoicePdf.Embed`
puts any of them inside a PDF, and a file is read as the profile it says it
follows.

## Checks by the published rules

| New | What it checks |
|---|---|
| Code lists | Countries, currencies, units, ways to pay, reasons, schemes of identifiers and of electronic addresses |
| Peppol's national rules | A seller in Sweden, Norway, Denmark, the Netherlands, Italy, Greece, Iceland or Slovakia, beside Germany |
| Check digits | The identifiers Peppol checks: GLN, and Norwegian, Danish, Swedish, Belgian, Italian and other numbers |
| Factur-X 1.10 / ZUGFeRD 2.6 | The current checks of each profile |

The rules are those of the validation artefacts EN 16931 1.3.17, Peppol BIS
Billing 3.1.0, XRechnung 3.0.2 and Factur-X 1.10, written as code: nothing is
downloaded.

## Estonian and French

The printed invoice has two languages more, `InvoiceLanguage.Estonian` and
`InvoiceLanguage.French`.

See [[E-Invoices]] for all of it.

## Upgrading from 1.4

Update the packages. Code compiled against 1.4 keeps working. Four things
behave differently:

- **An invoice that passed may now have findings.** A code that is on no list
  is an error, and the checks of Factur-X warn about more than one described
  or embedded attachment.
- **A Factur-X file is read as its own profile.** `InvoiceMessage.Format` was
  `FacturX` for a file in Minimum, Basic WL, Basic or Extended.
- **The warning `ARKKI-NATIONAL` is gone**, for the rules it stood in for are
  checked.
- **A reference number is printed in groups of five only for a Finnish
  seller.**
