# Performance

Arkki is built to make documents by the thousand on ordinary servers. This
page gives the numbers measured on the project's own test machine and the
habits that keep your documents fast and small.

## What to expect

Measured in Release builds; the first two on a two-core cloud virtual machine,
the others on a desktop:

| Work | Time | Size |
|---|---|---|
| The three-page sample invoice (logo, two subset fonts, bank barcode, QR code) | about 5 ms | about 100 kB |
| A table of 50 000 rows | about 1.2 s for 1 021 pages | 1.5 MB |
| A page of the sample invoice as a picture, at 96 pixels to the inch | about 45 ms | |
| 100 000 page breaks in one column, measured without drawing | about 0.1 s | |

Layout cost grows linearly with the content: twice the rows take twice the
time. The test suite lays out long columns and reads large files against time
limits, so a change that makes layout or reading grow faster than the content
fails the tests.

### The performance suite

Six large layouts run with the tests on every change. Each is held to its page
count, to a budget of allocated memory, which is the same on every machine,
and to a time ceiling that only a hang would reach. Measured on a desktop,
building the content included and without writing a file:

| Case | Time | Allocated |
|---|---|---|
| 50 000 rows, fixed and share columns | 0.4 s for 1 021 pages | 143 MB |
| 50 000 rows, three automatic columns, one aligned on the decimal separator | 0.5 s for 1 021 pages | 257 MB |
| 5 000 striped groups of ten rows, each with a header and a subtotal | 0.25 s for 1 250 pages | 112 MB |
| A template with 200 uses of a 20-element part, bound 1 000 times | 3.7 s, under 4 ms for each document | 4.2 MB for each document |
| One paragraph of 1 000 000 characters | 0.04 s for 98 pages | 111 MB |
| `Diagnose` on the first table | 0.4 s for 1 021 pages | 221 MB |

The memory is what passed through, not what was held at once. Each page break
notes why it fell, for `Diagnose`, also when nobody asks: a break of the first
table takes about 3 kB in all, the repeated header included, and one of the
long paragraph 0.5 kB. To run the suite alone at its full size:

```sh
dotnet run -c Release --project tests/Arkki.Tests -- --perf
```

## Habits

**Load fonts and images once.** `TrueTypeFont.Load`, `PdfImage.Load` and
`PdfGraphic.Load` parse, decode and compress. Their results are immutable:
keep them in a static field or a singleton and add them to each document.

```csharp
static readonly TrueTypeFont Regular = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
static readonly PdfImage Logo = PdfImage.Load(File.ReadAllBytes("logo.png"),
    maxPixelWidth: 710, maxPixelHeight: 710);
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

**Subset your fonts.** TrueType fonts (.ttf) are embedded as subsets of the glyphs
used, usually tens of kilobytes. OpenType fonts with CFF outlines (.otf) are
embedded whole, often several hundred kilobytes, unless you set
`PdfDocument.SubsetCffFonts` or make a PDF/A document.

**Compress the objects of a tagged document.** The tags of a tagged document
are thousands of small objects, and by default objects are written as plain
text. `PdfDocument.CompressObjects = true` packs them into compressed object
streams (PDF 1.5). Measured on a three-column table:

| Table | Default | With `CompressObjects` |
|---|---|---|
| 40 rows | 16 kB | 15 kB |
| 40 rows, tagged | 46 kB | 19 kB |
| 5 000 rows | 143 kB | 123 kB |
| 5 000 rows, tagged | 3.9 MB | 0.6 MB |

It works with PDF/A, PDF/UA, encryption, forms and signatures. Leave it off for
a program that reads PDF 1.4 only.

A file with packed objects is taken as one that was asked to be small, in three
more ways. The boxes of its form that look alike share one picture: a form of
fifty radio buttons and check boxes has four pictures and not a hundred, which
made the inspection form of the gallery 32 kB where it was 84. A fill of such a
file does the same, and a redaction of it writes a packed file again. The
documents of `Arkki.Pdf.Invoicing` are packed unless you set
`CompressObjects = false` on what `InvoicePdf.Render` returns.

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
