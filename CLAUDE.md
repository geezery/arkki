# Arkki

A PDF library for .NET 10 in pure managed C# (MPL-2.0): a paginating layout engine, a reader, editing
and merging, forms, AES-256 encryption, and PAdES signatures and e-invoices in packages of their own. No native code, and no
dependencies in the core package.

Read before changing behaviour: `CONTRIBUTING.md` (house rules), `docs/DESIGN.md` (how the parts fit),
`SECURITY.md` (claims the code must keep), `README.md` (its samples are compiled by a test).

## Layout

| Path | What |
|---|---|
| `Arkki.slnx`, `Directory.Build.props` | Solution; shared build settings, the version and NuGet package metadata. |
| `src/Arkki.Pdf/` | The core package, by feature: `Document/`, `Drawing/`, `Fonts/`, `Images/`, `Barcodes/`, `Layout/`, `Forms/`, `Reading/`, `Rendering/` (pages as pictures), `Merging/`, `Security/`, `Internal/` (writer, serializer). |
| `src/Arkki.Pdf.Signing/` | PAdES signing and verification; depends on `System.Security.Cryptography.Pkcs` only. |
| `src/Arkki.Pdf.Invoicing/` | E-invoices: `Model/` (one `Invoice`), `Xml/` (a writer and a reader for UBL, CII, Finvoice, TEAPPSXML and the Estonian e-invoice), `Rules/` (EN 16931, Peppol with its national rules, and the formats' own), `Model/CodeLists.cs` (the code lists, written by `tools/make_code_lists.py`), `Pdf/` (the printed invoice); depends on `Arkki.Pdf` only. |
| `tests/Arkki.Tests/` | A console test program (no test framework): `Program.cs` calls each suite's `Run()`; `Assert.cs` has `Check`, `Equal`, `Throws`; `External.cs` asks qpdf, poppler, pypdf, pyHanko and zxing-cpp (which reads the barcodes back) when they are installed; `Schemas.cs` asks xmllint about the national e-invoices in `--pdfa`, with the schemas CI fetches (`ARKKI_SCHEMAS`). Suites mirror the source folders. |
| `tests/Arkki.Tests/Data/Pdf/` | Files from other producers, described in that folder's README. |
| `samples/` | A Finnish Finvoice invoice with a credit transfer form, bank barcode and payment QR code, and the same invoice as a Factur-X hybrid (`Arkki.Samples.FacturX`); `Arkki.Samples.Showcase`, some forty documents that between them use every public member (a test compares). Examples, not part of the library. |
| `docs/showcase/`, `site/gallery.html` | The documents of the showcase with their pictures, and the gallery. Written by `dotnet run --project tests/Arkki.Tests -- --update-showcase`, never by hand; a test compares them with the code. |
| `site/`, `docs/assets/` | Homepage and gallery (static HTML, self-hosted fonts) and the logo, icon and banner; deployed by `.github/workflows/pages.yml`. |
| `docs/wiki/` | GitHub wiki pages, synced by `.github/workflows/wiki.yml`. |
| `.github/workflows/` | `ci.yml` (build, test and pack on Linux, Windows and macOS), `release.yml` (on a `v*` tag), `pages.yml`, `wiki.yml`. |

## Commands

| Command | What it does |
|---|---|
| `dotnet build Arkki.slnx -c Release -warnaserror` | Build everything; warnings fail, including missing XML documentation on public members. |
| `dotnet run -c Release --project tests/Arkki.Tests` | Run every test; exits non-zero when one fails and prints `N passed, 0 failed, M external checks skipped`. |
| `Arkki.Tests.exe --part 1/6` … `--part 6/6` | Run the tests in parts, side by side, from `tests/Arkki.Tests/bin/Release/net10.0` after a build. `ARKKI_TEST_TIMES=1` prints the suites that take over a second. |
| `dotnet pack src/Arkki.Pdf -c Release -o artifacts` | Pack a package (also `src/Arkki.Pdf.Signing` and `src/Arkki.Pdf.Invoicing`). |
| `ARKKI_FUZZ_ITERATIONS`, `ARKKI_FUZZ_SEED` | Environment variables that widen the fuzz run. |

On Windows the external validators are usually missing, so their checks are skipped and only CI's Linux
job runs them: push and read that job before calling a change to written PDF bytes done. Git for
Windows ships Xpdf's `pdftotext`; `External.cs` ignores tools that are not poppler's.

## Conventions

- **House rules** (`CONTRIBUTING.md`): no dependencies in `Arkki.Pdf`; managed code only; identical on
  Windows, Linux and macOS; deterministic output; a bad file ends in `InvalidDataException`,
  `PdfPasswordException` or `NotSupportedException` and never hangs; bad arguments fail at once.
- One public type per file (a closed family of internal types may share one), files grouped by feature. No library
  file is longer than 500 lines (a test checks it): divide by job, never by size. A partial class divides one job
  by topic and never holds a second job. Namespaces are coarser than folders (`Arkki.Pdf`, `.Fonts`, `.Barcodes`,
  `.Layout`, `.Reading`).
- Canvas coordinates have the origin at the top-left with y down, in points; `PdfPage.ToPdfRect`
  converts to PDF space.
- Objects are written through `ByteBuf` and `PdfWriter`; strings go through `PdfSerializer.WriteString`
  so encryption sees them. Imported objects are copied by `PageImporter`, with `Overrides` for edits.
- Every public member has `///` documentation; comments explain why, in plain English.
- New behaviour has a test in the matching suite, and a new suite is added to `Program.cs`.
- Docs stay true: a feature or limit that changes updates `README.md`, `CHANGELOG.md`, `docs/wiki/` and,
  when it shows there, `site/index.html` and `site/llms.txt`.
- A release is a `v*` tag (`RELEASING.md`); the package version comes from the tag.
- Commit in logical pieces, each with a clear message in English.
