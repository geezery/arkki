# API reference

Every public type and member of `Arkki.Pdf`, `Arkki.Pdf.Signing` and `Arkki.Pdf.Invoicing`, with the documentation that ships in the packages. The pages are generated from the code (`dotnet run --project tests/Arkki.Tests -- --api-docs`) and a test keeps them in step with it, so no member is missing and every signature is current. For explanations and examples, start from the guides in the sidebar.

| Namespace | Package | Types | What it holds |
|---|---|---|---|
| [Arkki.Pdf](API-Arkki-Pdf) | `Arkki.Pdf` | 36 | Documents and pages, the canvas, colours, images, page graphics, forms, tagged PDF, PDF/A, redaction, encryption |
| [Arkki.Pdf.Barcodes](API-Arkki-Pdf-Barcodes) | `Arkki.Pdf` | 9 | Code 128, EAN-13, ITF-14, QR Code, Data Matrix and PDF417 |
| [Arkki.Pdf.Fonts](API-Arkki-Pdf-Fonts) | `Arkki.Pdf` | 1 | TrueType and OpenType fonts |
| [Arkki.Pdf.Invoicing](API-Arkki-Pdf-Invoicing) | `Arkki.Pdf.Invoicing` | 23 | E-invoices: Finvoice, Peppol BIS, XRechnung and Factur-X, written, read, checked and printed |
| [Arkki.Pdf.Layout](API-Arkki-Pdf-Layout) | `Arkki.Pdf` | 66 | The layout engine: text, tables, containers, pagination, templates |
| [Arkki.Pdf.Reading](API-Arkki-Pdf-Reading) | `Arkki.Pdf` | 25 | Reading existing files: text, fields, bookmarks, attachments and more |
| [Arkki.Pdf.Signing](API-Arkki-Pdf-Signing) | `Arkki.Pdf.Signing` | 16 | PAdES signatures and their verification |
