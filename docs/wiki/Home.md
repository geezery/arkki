<p align="center"><img src="https://github.com/geezery/arkki/raw/main/docs/assets/hero.png" alt="Arkki: PDF for .NET, in pure managed C#" width="100%"></p>

# Welcome to the Arkki wiki

Arkki is a PDF library for .NET, written in C#. It creates documents with a
paginating layout engine, opens and edits existing files, fills and creates
forms, draws pages as pictures, encrypts, and signs.

- **Pure managed code.** No System.Drawing, no native binaries, no browser
  engine. It runs the same on Windows, Linux and macOS.
- **No dependencies** in the core package. Signing adds only Microsoft's
  `System.Security.Cryptography.Pkcs`.
- **Deterministic.** The same input gives the same bytes.
- **Open source** under the Mozilla Public License 2.0.
- **Free for everyone.** No paid edition, no revenue or seat limit, no license
  key, and free to use in closed-source and commercial products.

Arkki exists because we know of no other PDF library for .NET that does the
whole job and is free without conditions: the complete ones are commercial, or
free only under the AGPL or below a revenue limit, and what remains covers only
a part of the job. Arkki is one library for all of it.

Arkki is Finnish for a sheet of paper.

## New in 1.4

Pages as pictures, Arabic and Hebrew, SVG files as vector graphics, and
e-invoices in a package of their own. Files from other producers are read
further, and keep their tags and PDF/A conformance when they are changed. See
[[What's New in 1.4|Whats-New-in-1-4]], and [[1.3|Whats-New-in-1-3]] and
[[1.2|Whats-New-in-1-2]] before it.

## Start here

| Page | What it covers |
|---|---|
| [[Getting Started]] | Install the package and write your first PDF |
| [[Concepts]] | The ideas behind the API: canvas and layout, coordinates, fonts, files, determinism, errors |
| [[Cookbook]] | Whole documents to copy: an invoice, a letter, labels, a certificate, a form, a batch |
| [[Migrating from PDFsharp]] | PDFsharp and MigraDoc classes, and what they are called here |

## Creating documents

| Page | What it covers |
|---|---|
| [[Layout]] | Text, lists, rows, columns and boxes that flow over pages; the canvas for exact positions |
| [[Tables]] | Columns sized to content, numbers on the decimal comma, groups of rows, totals carried forward |
| [[Templates]] | A layout stored as JSON and filled with data, with themes and shared parts for many tenants |
| [[Fonts Images Barcodes]] | Fonts and fallbacks, pictures fitted and cropped, vector graphics, six barcodes |
| [[Right to Left Text]] | Arabic, Persian, Urdu and Hebrew |
| [[Forms]] | Create, fill and flatten forms, in any language; fill a signed file |
| [[Accessibility]] | Tagged PDF and PDF/UA-1: documents a screen reader can read |

## Existing files

| Page | What it covers |
|---|---|
| [[Reading]] | Text, search, annotations, page labels, destinations, boxes, attachments, bookmarks, active content |
| [[Pages as Pictures]] | A page as PNG or JPEG: previews, thumbnails, and what a picture lacks |
| [[Editing and Merging]] | Open a file, stamp it, move its pages, merge, bookmark, attach, redact |
| [[Encryption and Signing]] | AES-256, and PAdES signatures from B-B to B-LTA: visible, locking fields, verified with later changes judged |
| [[E-Invoices]] | Finvoice, TEAPPSXML, the Estonian e-invoice, Peppol, XRechnung and Factur-X: write, read, check and print one invoice |
| [[Cookbook Existing Files]] | Recipes for received invoices, contracts to fill and sign, files to check |

## Help and reference

| Page | What it covers |
|---|---|
| [[Security Model]] | What Arkki treats as untrusted, its limits, and how to take files from the internet |
| [[Diagnostics]] | Missing letters, page breaks explained, templates validated |
| [[Troubleshooting]] | Exceptions and what they mean, threads, missing letters |
| [[Performance]] | Numbers and habits for documents by the thousand |
| [[FAQ]] | Licence, platforms, what is not included |
| [[Glossary]] | PDF words explained |
| [[API Reference]] | Every public type and member, generated from the code |

The recipes in both cookbooks, and many of the examples elsewhere, are the text
of tests that run on every change, so they work with the version they describe.

## The packages

| Package | Contents |
|---|---|
| `Arkki.Pdf` | Writer, layout engine, TrueType/OpenType fonts, PNG/JPEG images, barcodes, tagged PDF, PDF/A, reader, pages as pictures, merging, page operations, stamping, redaction, forms, links, bookmarks, attachments, encryption |
| `Arkki.Pdf.Signing` | PAdES digital signatures from B-B to B-LTA, visible or invisible, with a local or an external key, and their verification with revocation checking |
| `Arkki.Pdf.Invoicing` | E-invoices from one invoice: Finvoice 3.0, TEAPPSXML 3.0, the Estonian e-invoice, Peppol BIS Billing 3.0, XRechnung and every profile of Factur-X / ZUGFeRD, written, read and checked against the rules and code lists of EN 16931 and Peppol, and printed as a PDF |

All require .NET 10.

## Elsewhere

- [Homepage](https://geezery.github.io/arkki/)
- [Gallery](https://geezery.github.io/arkki/gallery.html): finished documents with their pictures and code
- [Source and README](https://github.com/geezery/arkki)
- [Arkki.Pdf on NuGet](https://www.nuget.org/packages/Arkki.Pdf)
- [Changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md)
