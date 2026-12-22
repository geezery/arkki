# Performance

Arkki is built to make documents by the thousand on ordinary servers. This
page gives the numbers measured on the project's own test machine and the
habits that keep your documents fast and small.

## What to expect

Measured in Release builds; the first two on a two-core cloud virtual machine,
the third on a desktop:

| Work | Time | Size |
|---|---|---|
| The three-page sample invoice (logo, two subset fonts, bank barcode, QR code) | about 5 ms | about 100 kB |
| A table of 50 000 rows | about 1.2 s for 1 021 pages | 1.5 MB |
| 100 000 page breaks in one column, measured without drawing | about 0.1 s | |

Layout cost grows linearly with the content: twice the rows take twice the
time. The test suite lays out long columns and reads large files against time
limits, so a change that makes layout or reading grow faster than the content
fails the tests.

## Habits

**Load fonts and images once.** `TrueTypeFont.Load`, `PdfImage.Load` and
`PdfGraphic.Load` parse, decode and compress. Their results are immutable:
keep them in a static field or a singleton and add them to each document.

```csharp
static readonly TrueTypeFont Regular = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
static readonly PdfImage Logo = PdfImage.Load(File.ReadAllBytes("logo.png"), maxPixelWidth: 710, maxPixelHeight: 710);
```

**Build documents in parallel.** There is no global state and no lock: one
`PdfDocument` per thread, as many threads as you have cores. See "Many
documents at once" in the [[Cookbook]].

**Parse a template once.** `DocumentTemplate.Parse` reads the JSON; keep the
result and `Bind` it for each document. Binding is cheap.

**Shrink images to the size they print.** A 4000-pixel photo printed 60 mm
wide wastes megabytes: `PdfImage.Load(data, maxPixelWidth, maxPixelHeight)`
shrinks a PNG as it loads (about 710 pixels for 60 mm at 300 dpi). JPEGs are
embedded as they are, never re-encoded: resize them before.

**Prefer TrueType (.ttf) fonts.** They are embedded as subsets of the glyphs
used, usually tens of kilobytes. OpenType fonts with CFF outlines (.otf) are
embedded whole, often several hundred kilobytes.

**Merge what shares resources.** `PdfDocument.Merge` stores objects with
identical bytes once: a batch of invoices with the same logo stores it once in
the merged file, and so does every other object that came out the same.

**Keep repeated rows light.** A table's header, opening, footer and group
headers are laid out again on every page they appear on; a nested table in a
header costs that much on each page.

**Measure once, not twice.** `FlowDocument.Measure` and `Diagnose` lay the
document out; `RenderTo` lays it out again. Measure when you must choose
between layouts, not for every document of a batch.

**Choose the compression.** `PdfDocument.Compression` takes a
`CompressionLevel`: `Optimal` (the default) for the smallest file,
`Fastest` when time matters more than size, `NoCompression` to read the
file's content in a text editor while debugging.

## Reading

The reader parses objects on demand and decodes a stream only when asked: a
page's content when its text is asked for, an attachment when its bytes are.
Opening a file and reading its form fields does not decode its pages. For
files from outside, `PdfReaderOptions` caps what one file may cost; see
[[Security Model]].

## Memory

A document keeps its pages' content until it is saved, and fonts record the
glyphs used, so memory grows with the document while it is built and is freed
with it. `Save(stream)` writes objects straight to the stream; `ToArray()` holds
the whole file once more in memory.
