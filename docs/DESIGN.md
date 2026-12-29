# Design notes

## Goals

1. Fast: a typical invoice in single-digit milliseconds, with no global state so documents can
   be rendered in parallel.
2. No engines underneath: no browser, no native libraries, no NuGet dependencies. Native AOT
   and trimming friendly.
3. Exact output for any document, including regulated forms. The library knows nothing about
   invoices or any other document type; the Finnish invoice with its credit transfer form and
   bank barcode is a sample that proves the precision.
4. No dependencies outside the .NET base class library.

## Layers

```
Arkki.Pdf.Invoicing  Invoice <-> UBL, CII, Finvoice, TEAPPSXML and e-arve XML; rules; Invoice -> PDF (layout) and hybrid PDF
(sample)         Arkki.Samples.Finvoice: reader -> model -> renderer, giro form, bank barcode, payment QR
(sample)         Arkki.Samples.FacturX:  the same invoice as a hybrid, with CII XML inside
Arkki.Pdf        Template: JSON + data -> Element tree, and back       (DocumentTemplate)
                 Layout:   Element tree -> Fragments -> pages          (FlowDocument)
                 Canvas:   immediate-mode drawing, top-left origin     (PdfCanvas)
                 Objects:  fonts, images, page graphics, barcodes      (PdfFont, PdfImage, PdfGraphic, barcodes)
                 Writer:   objects, streams, xref                      (PdfWriter, internal)
                 Reader:   xref, objects, page tree of existing files  (PdfReader)
                 Pictures: page content -> pixels, with a report        (PdfReader.RenderPage)
                 Merging:  copy pages and what they reference          (PageImporter, internal)
```

- **Writer.** Objects are serialized straight to the output stream; only offsets are kept. `PdfDocument` holds the
  model and `DocumentSaver` writes it, one instance for each save: object numbers are reserved first, then come the
  page contents, the shared resources, the pages, the catalog with the outline, attachments and form, and the
  information dictionary. The order of the reservations decides the bytes, so it is kept as it is.
  With `CompressObjects`, `PdfWriter` gathers what is not a stream into object streams of 200 objects, small enough
  that a reader after one object does not decode the whole document, and ends the file with a cross-reference
  stream. The catalog and the encryption dictionary stand by themselves: the first so that a damaged file can be
  repaired, the second because the standard says so. Strings in an object stream are not encrypted one by one, since
  the stream is encrypted whole.
- **E-invoices** (`Arkki.Pdf.Invoicing`). One `Invoice` stands between everything: each syntax has a writer and a reader
  to and from it, and the rules look at the invoice and never at XML, so a rule is written once for every format. A
  writer reports what its format has no place for as an issue, and cuts nothing. A reader goes through `XmlIn`, which
  remembers the elements that were asked for: the rest is `NotRead`, so nothing is left out without a word. The
  invoice always has a credit note's amounts positive; the pairs of Finvoice, TEAPPSXML and the Estonian e-invoice turn
  the signs, and read a file with either. The rules are those of the published validation artefacts (EN 16931, Peppol
  BIS Billing with its national rules, XRechnung, Factur-X), written as C# under the names the artefacts give them, and
  the code lists are data that `tools/make_code_lists.py` takes from the same artefacts: the checks of a receiver and
  Arkki's then say the same of an invoice, with nothing downloaded and nothing to run but .NET. While they were written
  they were held against the artefacts themselves, by running a few hundred invoices through both; where Arkki knowingly
  differs, the wiki's page says so. A profile of Factur-X is one writer with a level: an element says from which
  profile on it is written, and what a smaller profile leaves out is collected into one warning. The two national
  formats follow their own customs where a program that knows nothing of EN 16931 reads them (the signs of a credit
  invoice, a discount below zero in the Estonian element, ISO-8859-1 in TEAPPSXML), and carry what EN 16931 adds in
  the places their guides give for it.
- **Fonts.** `TrueTypeFont` is parsed once and is immutable. Each document tracks the glyphs it
  uses and embeds a subset as a CID font (Identity-H) with a ToUnicode map, so text stays
  searchable. Subsetting keeps glyph ids, so content streams need no re-mapping.
  A font with CFF outlines is subset when the document asks for it, and always in PDF/A (`Fonts/Cff/`): the
  subset is a CID-keyed CFF whose charset is the identity, so a CID is a glyph id. Glyphs and
  subroutines that are not used are emptied and keep their numbers, so no charstring is rewritten. What cannot be
  followed with certainty is embedded whole.
- **Shaping.** Text that runs from left to right is not shaped unless asked: a style may ask for pair kerning (GPOS `kern`, else the
  `kern` table) and standard ligatures (GSUB `liga`); both tables are read on first use, from each
  script's default language system, and applied left to right by `GlyphShaper`. Kerning is never
  applied against a space, so a word measures the same alone and in a line, and a justified line
  can be drawn word by word. A fallback family is chosen character by character. The canvas never
  kerns: forms are measured with `PdfFont.Width`.
- **Right to left.** `BidiText` is the Unicode Bidirectional Algorithm, `RightToLeftShaper` the forms of Arabic
  letters, ligatures (GSUB) and the places of marks (GPOS). `BidiText.Needed` is the gate: text without such letters
  never enters either, which keeps other documents as they were. Text is shaped a word at a time, and Hebrew apart from
  Arabic: a word then measures the same alone and in a line, which line breaking counts on, and each script gets its own lookups. `PdfFont.Show` writes whole operators, with
  `/ActualText` where a glyph does not tell its letters. In the layout, `TextFragment` draws a line in stretches of one
  direction (`LineLevels`), and `LayoutWalk` and the canvas carry the direction that `Directed` sets, by which each
  container mirrors its own places when it draws; what is measured does not depend on it. The reader does the
  reverse in `ReadingOrder`: runs are cut where the direction changes, and each line is put back in the order it is read.
- **Images.** `PdfImage` is decoded and compressed once, then reused by every document. A PNG
  is stored in the smallest lossless form found: grey for grey RGB, an indexed palette for up to
  256 colours, and Flate with per-row PNG prediction only when that beats plain Flate. A JPEG's
  data is never decoded; its EXIF orientation is read and applied in the matrix that places it.
- **Page graphics.** `PdfGraphic` copies one page of a PDF, with everything it references, into
  serialized objects whose references are left open, and forgets the reader: that makes it
  immutable and shareable like a `PdfImage`. A document that draws it numbers the objects and
  writes them once, the page as a form XObject whose box is the crop box; the canvas's matrix
  applies the page's rotation.
- **SVG.** `PdfGraphic.FromSvg` makes the same kind of object: pieces with open references, plus the fonts and images
  that write themselves when a document is saved. `SvgNode` reads the elements, `SvgCss` gives each its values once,
  and `SvgRenderer` walks them, keeping its own transformation so that the matrix of a gradient or pattern can be
  written for the form it is in. One shape clips and fades with plain operators; several, a mask or a fading gradient
  take a soft mask or a group. What is not drawn throws, because a logo with a part missing is worse than none. All
  that is drawn is counted against one limit, since `<use>` lets a few lines ask for any amount.
- **Reader.** `CrossReferenceLoader` reads the cross-reference once, when the file opens (tables, streams, `/Prev`
  chains, hybrid files), and falls back to scanning for `n g obj` when it is missing or wrong. The scan finds the
  trailer before it opens object streams, because an encrypted file's streams can be read only once decryption is set
  up from it. `PdfReader` keeps the objects and the public face. Objects are parsed
  on demand; stream data is never decoded except for cross-reference and object streams, a page's
  content when its text is asked for, and an attachment when its bytes are. What the reader follows
  through the file's own links (the page tree, name trees, outline chains, forms that paint forms) is
  visited once and limited in depth and count. What hangs off the pages has a reader class of its own beside it:
  form fields (`FormFieldReader`), annotations, page labels, destinations, outline, attachments, active content.
- **Filters.** `StreamDecoder` decodes a stream by its filters; those of any length are in `Reading/Filters`, and
  JPEG is `JpegFile` (the file's coefficients, which redaction also blanks) and `JpegDecoder` (samples, in whole
  numbers only, so every machine gets the same). Each filter writes through `FilterOutput`, which holds the limit.
  JBIG2 and JPEG 2000 are not decoded: `GetReadReport` names such pictures.
- **What a character is.** `TextFonts` asks a font's /ToUnicode map first and `CodeText` for what it leaves out: the
  encoding, the glyph names (`GlyphNames`, a 23 kB table of the Adobe Glyph List) and last the embedded font program
  (`FontProgram`), which is decoded only when a code needs it. `EmbeddedTrueType` is not `TrueTypeFont`: a font in a PDF
  may lack tables the public class rightly demands. A code nothing explains is U+FFFD and counted for
  `GetReadReport`; there is no guess, because wrong text looks like right text.
- **Text in reading order.** `TextLines` groups a page's runs by direction, then into lines by baseline. It does not
  guess at columns, because an invoice's label and amount look like two columns too. The search runs twice instead:
  over the lines, and over chains of line pieces standing under one another, where a wide gap cuts a line; what
  both find is reported once. Unicode compatibility folding uses a 13 kB table of Arkki's own (`UnicodeFolding`),
  since .NET's `Normalize` depends on the machine's ICU and does nothing in invariant mode.
- **Changes after a signature.** `LaterChanges` opens the file as it was at the end of each update (`OpenRevision`: the
  bytes up to there are that version). `RevisionChain` first requires the update to be plain: whole objects, a
  cross-reference that lists exactly them, nothing in between, nothing two programs could read differently
  (`PdfParser.IsIrregular`). `UpdateJudge` then compares the two versions and has each changed object explained by a
  rule; what is left is not permitted. An object is explained by its role only if nothing used it in another role
  before (`References`), so a file prepared before signing, with a page's picture that is also a field's, is caught.
- **Active content.** `ActiveContentReader` visits the places the standard gives actions, to tell where each is and what
  sets it off, then walks every object for actions and embedded files it has not seen. The second pass is what makes
  the report trustworthy: a new or odd place is still found. Keys and names are compared decoded, damage sets
  `IsComplete` to false, and steps and findings are limited.
- **Limits.** The reader's built-in limits are constants in `ReaderLimits`. The ones an application may tighten are
  `PdfReaderOptions`, which takes its defaults and maximums from there. Damage is worked around where it can be (an
  unreadable stream is passed over, a broken cross-reference rebuilt), but a file over a limit the application set is
  refused: `ReaderLimit` marks that exception so no recovery path swallows it. All decoding goes through
  `PdfReader.Decode`, which keeps the total.
- **Opening for changes.** `PdfDocument.Open` imports the pages and takes over the bookmarks and
  attachments. They stay objects of the source and are copied when the document is saved, like the
  pages: a bookmark with everything it had, pointing at the page's copy, an attachment with its stream
  as stored. Page labels are kept with the pages they belong to and written again as ranges; named
  destinations keep their names byte for byte, because the copied links use them.
- **PDF/A after the fact.** An update of a PDF/A file (`PdfForm.Fill`, `PdfSigner`) collects in `PdfAClaim` what it
  would do against the standard and refuses before it writes. Only what the update adds is looked at.
- **Hybrid documents.** A Factur-X invoice is a PDF/A-3 file with XML attached, a relationship on the
  attachment and four properties in the XMP. The core has the general hooks (an attachment's
  relationship, custom XMP properties with the PDF/A extension schema) and no invoice code; the
  sample puts them together.
- **Merging.** Imported pages are written by `PageImporter`, which copies each referenced object
  once per source and writes objects with identical bytes once in total, keyed by SHA-256. The
  logo and fonts shared by a batch of invoices are therefore stored once. References to pages
  that are not imported (links, outlines) become null so they do not pull the rest of the source
  in. Thumbnails and application private data (`/Thumb`, `/PieceInfo`) are dropped. Merged forms share one `/DR`:
  when two of them use one name for different fonts, `MergedFormFonts` gives the later font a new name and rewrites
  the `/DA` of the fields that type in it.
- **Pages as pictures.** `PagePicture` sets the size and the turn, and `PageRenderer` walks the content: `ContentReader`
  gives operators, `GraphicsState` keeps what they set, and everything becomes a path that `Raster/` fills in bands
  with exact area coverage, in 8 bits to a channel. Letters are paths too: `Fonts/` reads the outlines of TrueType, CFF
  and Type 1 programs without their hinting, and `CodeMap` finds the glyph of a code by the rules of the standard. A group,
  a soft mask or a pattern is drawn on a surface of its own and then laid on the page. Nothing asks the machine:
  no fonts, no graphics card, no culture, so the pixels are the same everywhere, and a test holds their SHA-256.
  What cannot be drawn goes to `RenderReport`, never silently past. `RenderBudget` counts the work, in pixels touched
  and pieces of path, because a small file can ask for the same big pattern a million times.
  `standard-fonts.bin` has parts of open fonts for text whose font the file only names, and the widths
  of the 14 standard fonts; `tools/make_standard_fonts.py` makes it.
- **Updates.** `IncrementalUpdate` appends new and replaced objects, with a cross-reference section of
  their own, after the bytes a file already has. Signing (`Arkki.Pdf.Signing`) and `PdfForm.Fill` both go
  through it, because both must leave what earlier signatures cover exactly as it is.
- **Forms.** Field appearances are form XObjects written by `FieldAppearance`, into a new file or into
  an update. Flattening paints those same forms into the page content after everything else and drops
  the widgets and the fields, so a flattened page looks as the form did.
- **Layout.** Every element answers one question: "given this width and height, what fits?"
  The answer is `Full`, `Partial` (with a remainder for the next page) or `None`. Layout
  produces fragments; drawing happens after pagination, so "page 2 (5)" needs no second pass.
  `FlowDocument` also tells each element how much height an empty page would give it (an internal
  overload of `Layout`; the public one is unchanged). What is taller than that can never be kept
  whole, so `KeepTogether`, `Row`, `Table` and `Column` give up a keep exactly there, as a last
  resort, instead of waiting for a page that never comes. Elements written outside the library
  do not see the page height and behave as they always did.
- **Column widths.** `Len.Resolve` keeps the 1.0 arithmetic for plain fixed and star columns, so old tables
  lay out to the same bytes; automatic and limited widths take a second path. An automatic column asks its cells
  for their `NaturalWidth` (an internal virtual on `Element`: the widest unwrapped line of a paragraph, an image
  at its largest, containers adding or taking the widest of their children) once over the whole table, and the
  result is cached on an object the table's later parts share, so every page agrees.
- **Decimal alignment and groups.** A cell of a column with a decimal separator is wrapped, when the row is
  added, in an internal `DecimalCell` that sets the text right-aligned short of the edge by the difference
  between the widest fraction and its own; the table's row list gives the original back for templates. A group
  is a header row and a closing row among the body rows, marked on them: keeping a header with the next row
  and a closing row with the one before is the table's existing keep-with-next loop, and a part that starts
  inside a group lays the group's "continued" row out with the fixed rows at its top.
- **Why a page ended.** An element that breaks puts a `BreakNote` on the `LayoutResult` it returns: which child,
  row or line, what happened to it and the room there was, with the note of what broke inside it as the next
  one in. Trial layouts write notes too, but on results nobody keeps; the one `FlowDocument` makes a page from is
  the one that counted, so `Diagnose` reads the chain from it with no state outside the layout. Every layout
  writes notes, so a note is only the elements and numbers at hand: the words, and the heights that take another
  layout to know, are made in `BreakNote.ToStep`, which only `Diagnose` calls.
- **Where everything landed.** A `Fragment` remembers the element it is a piece of, and `Fragment.Walk` tells a
  `LayoutWalk` its box and visits what it holds at the places `Draw` would draw it. `Diagnose` runs the walk after
  pagination; rendering never does. The base class answers with one box, which is all there is to know of a fragment
  written outside the library. A container checks there whether its widths pass its own, since layout never throws
  for that. A test draws marks through every container and compares their places with the report's.
- **Images.** `ImageBox` works in one order: crop, fit, anchor, clip. The whole picture is always drawn, at a scale
  and a place that put the wanted part on the frame, and a clip hides the rest; nothing is re-encoded. A picture that
  is contained and not cropped needs no clip, and one with neither a shape nor a crop keeps the 1.0 operators.
- **What fits on no page.** Only when pagination fails does it ask each container for its children and the room
  they would have on an empty page (`Element.Inside`), to name the innermost one in the way.
- **Field fonts.** `PdfForm.FieldFont` is one `PdfFont` outside the document's own fonts, so that the glyphs of
  every appearance land in one subset that is written after the last appearance (new files) or as objects of
  the update (fills). Fonts write themselves through `IObjectSink`, which both the writer and an incremental
  update implement.
- **Tags.** In a tagged document a fragment opens its element on the canvas before it draws and closes it after
  (`PdfCanvas.Tags.cs`). The canvas begins a marked-content sequence only at the next painting operator (`Mark`), so
  elements that draw nothing leave no trace, and what is painted with no element open, or straight into one that only
  groups others (a table, a row, a list), is an artifact: borders and stripes need no code of their own. An element
  that breaks over pages hands its remainder a token (an `object` made only at the break), and `StructureTree` gives
  equal tokens the same `StructureElement`; the token is never the layout element itself, because one may be used
  twice. A table's rows and cells are known by the table's token with their row and column, and each laid-out row
  says whether it is repeated. At save `StructureView` drops what is empty or on removed pages and follows the order
  of the pages, `TaggingRules` refuses what cannot be written, and `StructureWriter` writes the elements and the
  parent tree that leads back from each page. In a document that is not tagged `Mark` is one test of a null.
- **Tags of opened files.** `SourceStructure` reads a file's tree with limits, and `StructureCopy` plans what stays once
  the pages are written: an element is kept when something it holds is. Pages, annotations and forms get new keys in one
  parent tree (`PageImporter.StructureKeys`) before they are copied. `TagPolicy` is where flattening and redaction say
  what became of the content; redaction copies only entries it knows. A file without tags is written as before.
- **Redaction.** `PdfRedactor` never edits a file: `RedactionWriter` writes a new one that holds only what the pages need.
  `ContentRewriter` interprets a page that has areas as a viewer would, with its forms, and writes the operations back
  from what it understood; what it does not understand ends the call. Three things are written late in
  `ContentWriter`, because what follows decides whether they may stay: the opening of marked content, whose properties
  can repeat its text, the choice of a font, and the choice of a pattern. `ResourceBuilder` keeps the resources the
  new content uses. Every object copied from the source goes through `CopyFilter` (`PageImporter.Filter`), also
  for pages with no area: it drops metadata, attached files and resources the object's own content does not name,
  since pages often share one resource dictionary and a picture taken from one page would come along with another.
  `RedactionCheck` then opens the finished bytes and looks again with the same interpreter in a mode that only
  looks, with text extraction, and in the annotations, fields, bookmarks and information that were kept. It shares the interpreter with the writer, so the
  tests also ask other libraries.
- **Templates.** `DocumentTemplate` is the element tree as JSON, for layouts kept as data. It sits on
  top of the layout and adds nothing to it: binding builds the elements code would build, and from then
  on there is no template. Data enters as placeholders, repeated entries and elements present "when" a
  value is. There are no expressions. A placeholder may say that a number is money or a percentage, and how that
  looks comes from one `NumberStyle`, named by the template or given by the application and never guessed. A
  form refuses some names and values only when a field is drawn, so binding keeps its own list of the names and
  refuses them with a path. Fonts and images are named in the template and supplied by the application, so a template can
  never reach the file system or the network. The JSON is read with `JsonDocument` and written with
  `Utf8JsonWriter` by hand: no serializer, no reflection. A tenant writes the template, so it is
  untrusted input: every value is checked as it is read, a complaint carries a JSON path, and the
  size, the nesting and the number of elements a repeat can produce are bounded. Each element's reader
  and writer stand side by side in `TemplateCodec`, so a new property is a line in each.
  The format's `"version"` stays 1 while keys are only added: a library that meets a key it does not know refuses
  the template naming the key, so nothing is misread, and the number would rise only if a key changed meaning.
  `Templates` in the wiki lists the release that first reads each key.
  A theme is read before anything else and travels down the tree on every `TemplateNode`, where a value
  `"@name"` is looked up as it is read. A part is a JSON element kept apart (the template's `"parts"` or the
  application's `AddPart`) and read where it is used, with its `"with"` values pushed as a data frame and its
  name on a stack that refuses a part using itself; it counts against the same element and depth limits.

## Source layout

Files are grouped by feature, one public type per file. Namespaces are coarser than folders:
each package has its root namespace, and `Arkki.Pdf` adds `Fonts`, `Barcodes`, `Layout` and
`Reading`. Folders below those never add a namespace, so one `using` covers a feature area.

```
src/Arkki.Pdf/
  Document/      PdfDocument, PdfPage, PdfInfo                      (Arkki.Pdf)
  Drawing/       PdfCanvas (text, shapes, paths), Color, Unit, PageSize, NumberStyle   (Arkki.Pdf)
  Fonts/         TrueTypeFont (Arkki.Pdf.Fonts), PdfFont (Arkki.Pdf); Shaping/ for Arabic and Hebrew
  Images/        PdfImage, lossless image encoder                   (Arkki.Pdf)
  Barcodes/      BarcodeMatrix, IBarcodeSymbology, Code128, Ean13, Itf14, QrCode, DataMatrix, Pdf417 (Arkki.Pdf.Barcodes)
  Layout/        element tree and pagination                        (Arkki.Pdf.Layout)
    Core/        Element, Fragment, LayoutResult, Len, modifiers
    Text/        TextBlock, TextStyle, FontFamily, line breaking
    Containers/  Column, Row, Box, KeepTogether
    Content/     Spacer, Rule, ImageBox, BarcodeBox, PageBreak, Custom
    Fields/      FieldElement, and the form fields made from it: TextField, CheckBoxField, ...
    Tables/      Table (and its groups), TableColumn, RowStyle, ColumnSpan, RowSpan, TablePart, DecimalCell
    Pagination/  FlowDocument, Margins, PageContext, FlowMeasure, LayoutReport and its parts, the break notes and the walk
    Templates/   DocumentTemplate, TemplateResources, TemplateData, TemplateTheme, the JSON reader and writer
  Reading/       PdfReader, parser, object model                    (Arkki.Pdf.Reading)
  Merging/       PageImporter (Arkki.Pdf.Merging, internal), PdfGraphic and its pieces (Arkki.Pdf)
  Svg/           SvgOptions (Arkki.Pdf); the parser, style sheets, paths and renderer of SVG files (Arkki.Pdf.Svg, internal)
  Rendering/     PdfRenderOptions, PdfPageImage, PdfRenderIssue (Arkki.Pdf.Reading); the rest internal (Arkki.Pdf.Rendering)
    Raster/      paths, strokes, coverage, surfaces and blending
    Fonts/       glyph outlines, codes to glyphs, the letters for fonts a file only names
    Colors/      colour spaces, functions, shadings
    Images/      pictures on the page; the PNG and JPEG writers
  Redaction/     PdfRedactor, its plan and result, the content rewriter, the check   (Arkki.Pdf)
  Tagging/       PdfTag, the structure tree and the PDF/UA rules    (Arkki.Pdf)
  Internal/      PDF object writer, byte buffer
src/Arkki.Pdf.Invoicing/                                             (Arkki.Pdf.Invoicing)
  Model/         Invoice and its parts, totals, issues, the codes and check digits
  Xml/           a writer and a reader for UBL, CII, Finvoice, TEAPPSXML and the Estonian e-invoice
  Rules/         EN 16931, its sums, the code lists, Peppol's national rules and check digits, the rules of the formats
  Pdf/           the printed invoice: layout, words in six languages, payment codes
samples/Arkki.Samples.Finvoice/   not part of the library          (Arkki.Samples.Finvoice)
  Payments/      Iban, PaymentReference, BankBarcode, PaymentQr
  Formatting/    FiFormat, JSON text loader
  Messages/      Finvoice model and FinvoiceReader
  Giro/          credit transfer form, GiroTexts + giro-texts.json
  Invoices/      FinvoiceRenderer, InvoiceTheme, InvoiceTexts + invoice-texts-fi.json
samples/Arkki.Samples.FacturX/    not part of the library          (Arkki.Samples.FacturX)
                 HybridInvoice (the PDF side), CrossIndustryInvoiceWriter (the XML)
samples/Arkki.Samples.Showcase/   not part of the library          (Arkki.Samples.Showcase)
                 ShowcaseCatalog: every document with its features; Documents/ in code, Templates/ in JSON,
                 Examples/ whose result is text; built into docs/showcase and site/gallery.html
tests/Arkki.Tests/  one file per feature; sample tests under Samples/
  Docs/          the API reference generator, the wiki's compiled recipes and the checks that keep the wiki true
```

Printed texts are data, not code. In the sample, the invoice labels and the form's pre-printed wording are
embedded JSON files loaded into `InvoiceTexts` and `GiroTexts`; a language is one more JSON file
passed to `InvoiceTexts.Load`, and single labels can be changed with a `with` expression. Unknown
or missing keys fail at load time.

## API model: a data tree with chainable modifiers, not nested lambdas

Three styles were considered.

| Style | Pros | Cons |
|---|---|---|
| Imperative canvas only | Fastest, total control | No pagination; every document is hand-positioned |
| Nested-lambda fluent DSL (`page.Content().Column(c => c.Item().Row(r => ...))`) | Reads top-down, discoverable | Closures allocate; the tree only exists while the lambdas run, so it cannot be stored, inspected or produced from a template; awkward to debug |
| Declarative element tree with chainable modifiers | The tree is plain data: testable, cacheable, buildable from JSON/DB templates; modifiers still chain (`table.Padding(4).KeepTogether()`) | Slightly more `new` in user code |

Arkki uses the third style, with the canvas available underneath (`Custom` element, page
overlays) for fixed forms such as the giro. The deciding reason is the ERP use case: tenant
specific invoice templates must be storable as data, which a lambda DSL cannot express.
`DocumentTemplate` is that storage. A lambda-style builder can be added later as a thin layer that
produces the same tree.

## Sample: credit transfer form, specification and measured result

Sources: Finance Finland, *Tilisiirto-opas* section 2.16 (form model and dimensions),
*Pankkiviivakoodi-opas / Bank Bar Code Guide* 5.3 and *Guidelines for the QR code in the Credit
Transfer Forms* (July 2015), which applies the European Payments Council's EPC069-12.

| Item | Specification | Rendered (600 dpi measurement) |
|---|---|---|
| Form size | 210 mm × 101.6 mm (4") | bottom 101.6 mm of A4 |
| Label column | 8/10" = 20.32 mm | 20.320 |
| Centre line | + 36/10" = 111.76 mm | 111.760 |
| Right edge | + 36/10" = 203.20 mm | 203.20 |
| Row lines | 8/12", 15/12", 31/12", 35/12" = 16.933, 31.750, 65.617, 74.083 mm | 16.933, 31.750, 65.617, 74.083 |
| Signature guide line | 29/12" = 61.383 mm | 61.362 |
| Line weights | thin 0.13 mm, thick 0.50 mm | 0.127, 0.508 |
| Guide texts | 7 pt; title 8 pt; legal text 6 pt | as specified |
| Printed data | at least 9 pt | 10 pt |
| Barcode | Code 128 set C, 54 digits, length 70–105 mm, height 10.0–12.7 mm, quiet zones 20 mm | 104.0 mm × 12.0 mm, quiet zones 20.3 / 22.3 mm |
| Payment QR | EPC contents of at most 331 bytes, error correction M, modules of 0.5 mm or more, in the form's top right corner, 2 mm clear of other marks | 0.5 mm modules, 2 mm from the top rule and the right edge; the sample invoice's code is 22.5 mm wide, and the message wraps beside it |

Open points, to be checked against a printed original:

- The model drawing does not dimension the dividers after "Viitenumero / Eräpäivä" and before
  "Euro". They are placed at 6/10" and 19/10" from the centre line, which matches the
  drawing's proportions.
- Positions of the guide texts inside their cells follow the drawing by eye.
- `PrintScaling /None` is set so viewers print at actual size; printing with "fit to page"
  would shrink the form and the barcode.
- The sample Finvoice file has not been validated against the Finvoice 3.0 XSD.
- In CI, Mustang checks the XML of the Factur-X samples and the Peppol messages of the showcase against the schemas and
  the business rules of EN 16931, and veraPDF checks PDF/A and PDF/UA. Of invoices from the model it checks every kind
  of tax and of invoice in each European format and in every profile of Factur-X, a Finvoice of another sender
  converted to them, deliveries said in part, an invoice of many rows, and the hybrid PDFs of every profile and of
  XRechnung.
- Finvoice, TEAPPSXML and the Estonian e-invoice, which Mustang does not know, are held against their publishers' own
  schemas by xmllint in the same job. The schemas are not in the repository: the job fetches them at a fixed commit and
  checks their hashes. They have no published business rules to run, so beyond the schema these three are checked by
  the tests alone.

## Roadmap

Library:

1. Hyphenation.
2. A lambda-style builder on top of the element tree.


Finvoice sample: Swedish and English texts.
