<p align="center"><img src="https://github.com/geezery/arkki/raw/main/docs/assets/hero.png" alt="Arkki: PDF for .NET, in pure managed C#" width="100%"></p>

# Welcome to the Arkki wiki

Arkki is a PDF library for .NET, written in C#. It creates documents with a
paginating layout engine, opens and edits existing files, fills and creates
forms, encrypts, and signs.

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

## Start here

| | |
|---|---|
| [[Getting Started]] | Install the package and write your first PDF |
| [[Layout]] | Text, lists, tables, rows and columns that flow over pages |
| [[Templates]] | A layout stored as JSON and filled with data: invoices that each tenant adjusts |
| [[Forms]] | Read, fill and create text fields, check boxes, radio buttons, combo and list boxes; flatten a form; fill a signed file |
| [[Reading]] | Text with its place, fields, bookmarks, attachments, and limits for files from strangers |
| [[Editing and Merging]] | Open a file, stamp it, move its pages, merge, bookmark, attach |
| [[Encryption and Signing]] | AES-256 passwords and PAdES digital signatures: visible, timestamped, long-term |
| [[Fonts Images Barcodes]] | What goes on the page besides text |
| [[Troubleshooting]] | Exceptions and what they mean, threads, missing letters |
| [[FAQ]] | Licence, platforms, what is not included |

## The two packages

| Package | Contents |
|---|---|
| `Arkki.Pdf` | Writer, layout engine, TrueType/OpenType fonts, PNG/JPEG images, barcodes, reader, merging, page operations, stamping, forms, links, bookmarks, attachments, encryption |
| `Arkki.Pdf.Signing` | PAdES digital signatures from B-B to B-LTA, visible or invisible, with a local or an external key, and their verification with revocation checking |

Both require .NET 10.

## Elsewhere

- [Homepage](https://geezery.github.io/arkki/)
- [Source and README](https://github.com/geezery/arkki)
- [Arkki.Pdf on NuGet](https://www.nuget.org/packages/Arkki.Pdf)
- [Changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md)
