# Diagnostics

Documents made by the thousand fail in ways nobody sees until a customer
calls: a name prints as empty boxes, a one-page invoice grows a second page,
a table jumps to the next page and leaves half a page white. Arkki answers
these questions in code, before the document leaves.

<!-- contents -->
**On this page:** [Letters a font does not have](#letters-a-font-does-not-have) ·
[Will it fit? Measure](#will-it-fit-measure) ·
[Why did the page end here? Diagnose](#why-did-the-page-end-here-diagnose) ·
[Where is everything? Elements](#where-is-everything-elements) ·
[Is anything too wide? Overflows](#is-anything-too-wide-overflows) ·
[Templates](#templates) ·
[In tests](#in-tests)

| Question | Ask |
|---|---|
| Does the font have every letter of this name? | `TrueTypeFont.MissingCharacters(text)` |
| Which letters does a fallback family draw, and which none? | `FontFamily.Coverage(text)` |
| What did each font of the document draw, and what did it lack? | `PdfDocument.FontUsage` |
| Fail at once on a missing letter instead | `PdfDocument.ThrowOnMissingGlyph = true` |
| How many pages, and how much room is left on the last? | `FlowDocument.Measure()` |
| Why did each page end where it did? | `FlowDocument.Diagnose()` |
| Where did each element land, and how big is it? | `PageReport.Elements` of that report |
| Is a table, a row or a number wider than its room? | `PageReport.Overflows` of that report |
| Is a template valid before it is saved? | `DocumentTemplate.Validate(resources)` |
| Is a received PDF safe to open? | `PdfReader`'s active content report, see [[Reading]] |
| Could all the text of a received PDF be read? | `PdfReader.GetReadReport()`, see [[Reading]] |
| Is anything missing from the picture of a page? | `PdfPageImage.Issues`, see [[Pages as Pictures]] |
| Does a page look as it did last time? | `PdfPageImage.Compare(other)`, see [[Pages as Pictures]] |
| Are the tags of a file sound for a screen reader? | `PdfReader.GetTagReport()`, see [[Accessibility]] |
| Will a receiver take this e-invoice? | `InvoiceXml.Check(invoice, format)`, see [[E-Invoices]] |

Every report is built the same way: a list of findings, each with a `Kind` (or
the name of a rule), where it is, a `Count` when it stands for several, and a
`ToString` that is one line for a log. None of them throws for what it finds.

The examples take a document `doc`, a `FontFamily` named `fonts`, a
`TrueTypeFont` named `regular` and a `FlowDocument` named `flow` as given.
All but the last are compiled and run by the test suite.

## Letters a font does not have

Arkki never substitutes a font behind your back: a character the font has no
glyph for is drawn as the font's empty box (the ".notdef" glyph). Text from
outside the application, such as customer names, is where this bites. Ask
before, with fallbacks, and after:

<!-- snippet: fonts-coverage -->
```csharp
// Before: does the font have every letter of a name that came from outside?
IReadOnlyList<System.Text.Rune> missing = regular.MissingCharacters(customerName);
if (missing.Count > 0) Console.WriteLine($"Not in the font: {string.Join(" ", missing)}");

// With fallbacks: which letters another family draws, and which none does.
FontCoverage coverage = fonts.Coverage(customerName, bold: true);
foreach (var (character, font) in coverage.FromFallbacks)
    Console.WriteLine($"{character} from {font.Face.PostScriptName}");

// After: what each font of the document drew, and what it lacked.
foreach (PdfFontUsage usage in doc.FontUsage) Console.WriteLine(usage);
```

- `MissingCharacters` and `Coverage` leave out line breaks, tabs and other
  control characters, which layout never draws. Each character is listed once,
  in the order it first appears.
- `FontUsage` lists the fonts that drew something, in the order they were
  added, with the characters they drew (`Characters`), how many glyphs will be
  embedded (`GlyphCount`; a TrueType font is subset to these, and so is a CFF
  font unless `SubsetCffFonts` is false and the document is not PDF/A; then it is embedded whole),
  whether the font is such a subset (`IsSubset`) and the characters they lacked
  (`MissingCharacters`). Read it after layout, before or after saving.
- In the layout engine a character a fallback family drew counts against the
  fallback's font, not the style's.
- To make a missing letter an error instead, set `doc.ThrowOnMissingGlyph =
  true`: drawing it throws an `ArgumentException` that names the character and
  the font, before anything is written to the page.

See [[Fonts Images Barcodes]] for fallback families.

## Will it fit? Measure

`flow.Measure()` paginates without drawing and returns the page count, the
height used on the last page and the room left on it (after the footer and
`LastPageReserve`). Use it to choose between layouts: put the payment slip on
the last page if it fits, or add a page for it.

## Why did the page end here? Diagnose

`flow.Diagnose()` paginates the same way and reports every page: the height
it had for content, the height used, the room left, and **why it ended**, as
a chain from the outermost element to the one where the break fell.

<!-- snippet: layout-diagnose -->
```csharp
LayoutReport report = flow.Diagnose();
Console.WriteLine(report);   // every page: the room, what was used, and why it ended

foreach (PageReport page in report.Pages)
    if (page.Free > 200)
        Console.WriteLine($"Page {page.PageNumber} is less than full: {page.Break.FirstOrDefault()}");
```

A report reads like this:

```
Page 1: 742.1 of 755.4 pt used, 13.3 pt free
  element 3 of 5 in a column: table of 120 rows ("Item" …) split here (402.6 pt were left)
  in table of 120 rows ("Item" …): row 31 of 120 moved whole to the next page: needs 28.4 pt, 13.3 pt were left
Page 2: 726.3 of 755.4 pt used, 29.1 pt free
  element 1 of 3 in a column: table of 120 rows ("Item" …) split here (755.4 pt were left)
  in table of 120 rows ("Item" …): row 77 of 120 moved to the next page to stay with what follows it (12.6 pt were left)
Page 3: 301.5 of 755.4 pt used, 453.9 pt free
```

Each step is a `PageBreakStep`:

| Property | Means |
|---|---|
| `Kind` | What happened: see the next table |
| `Element` | The element (by its kind and the start of its text), or the row or line where the break fell |
| `Detail` | Where it is: "element 3 of 5 in a column", "cell 2 of 3 in the row", "in table of 120 rows" |
| `RoomLeft` | The room left on the page where it stood, in points |
| `Needed` | For something that moved whole, or was to stay whole and could not: the height it takes, in points |
| `LeavesOrphan`, `LeavesWidow` | True when a paragraph split and left its first line alone at the bottom of the page, or its last line alone at the top of the next |

The chain goes through every container: columns, rows, boxes, keeps, lists and
table cells. When a row splits, the step after it names the cell the break fell
in, the first one that split.

The kinds:

| Kind | Means | What to do about it |
|---|---|---|
| `Split` | It began on this page and goes on | Usually nothing; `MinLinesAtBreak` controls widows and orphans |
| `MovedWhole` | It did not fit in the room left | Make it smaller, or let it split (drop a `KeepTogether`) |
| `KeptWithNext` | It moved to stay with what follows | A heading with `KeepWithNext`, a row with `KeepWithNext`, a group header |
| `ForcedBreak` | A `PageBreak` | |
| `ReservedArea` | Everything fitted, but not with `LastPageReserve` | Expected when the last page keeps room for a payment slip |
| `KeptLines` | Lines of a paragraph that would have fitted moved on, to keep `MinLinesAtBreak` lines together | Expected; lower `MinLinesAtBreak` if the white space matters more |
| `KeepGivenUp` | Something that was to stay on one page could not, because a page is too short: a `KeepTogether`, a `Row` or a table row that split, or a heading, a row or a group's header that no longer stands with what follows it | Make the block shorter, or drop the keep |
| `WaitedForRoom` | The page stayed empty because the next page has more room | A tall first-page header |

Diagnosing draws nothing and changes nothing: the document renders exactly as
it would have. Like `Measure`, it lays the document out once more, so use it
while developing a layout, in tests, or when a document is flagged, rather
than for every document of a batch.

Something that cannot break and is taller than an empty page ends in an
`InvalidOperationException`, from `Diagnose` as from `RenderTo`. The message
names the element, the height it needs and the page: "image needs 900 pt and
has 755.4 pt on page 2".

A document of several sections, rendered with `RenderAll`, has one report too,
with page numbers that run over the whole document:

<!-- snippet: layout-diagnose-all -->
```csharp
// The sections FlowDocument.RenderAll(doc, flow, appendix) would render.
LayoutReport whole = FlowDocument.DiagnoseAll(flow, appendix);
```

## Where is everything? Elements

`PageReport.Elements` has a box for every element on the page: its name, its
place from the page's top-left corner, its width and its height, in points.
The header's elements come first, then the content's, then the footer's
(`Area`), each container before what it holds (`Depth`).

<!-- snippet: layout-places -->
```csharp
foreach (ElementBox box in report.Pages[0].Elements)
    if (box.Area == PageArea.Content && box.Element.StartsWith("text \"Total"))
        Console.WriteLine($"The total is {box.X:0} pt from the left, {box.Y:0} pt from the top");
```

- An element that goes on over a page break has a box on each page, with the
  height of its part there.
- The width is the one the element was given, and for an image or a barcode the
  frame it is drawn in.
- White space, page breaks, and `KeepTogether`, `KeepWithNext` and `.Space(…)`,
  which only wrap an element, have no box of their own. A table's rows have none either;
  its cells' contents do.
- An element written outside the library is one box, named by its type.

## Is anything too wide? Overflows

Layout never fails for a width. A table whose fixed and smallest widths add up
to more than the table has, or such a `Row`, reaches past its right edge, and
`PageReport.Overflows` says by how much:

<!-- snippet: layout-overflow -->
```csharp
foreach (PageReport page in report.Pages)
    foreach (LayoutOverflow overflow in page.Overflows)
        Console.WriteLine(
            $"Page {page.PageNumber}: {overflow.Element} is {overflow.Excess:0.#} pt too wide");
```

| What is reported | What to do about it |
|---|---|
| A table or a `Row` whose widths pass its own | Make a fixed width or a `Min` smaller, or a column `Len.Star()` |
| A text with a letter wider than its column | Widen the column |
| A number of a decimal column that had to wrap (`IsWrapped`): it stays inside, but off the column's separator | Make the column `Len.Auto()`, or wider |
| An element written outside the library that is wider than it was offered | Correct the element |

`Room` is the width there was and `Excess` what is missing. The text of the
report has a line for each overflow; the places of elements are left out of it.

## Templates

`DocumentTemplate.Validate(resources)` reads the whole template without data,
every part and every element a `"when"` would leave out included, and throws
`InvalidDataException` with the JSON path of the first mistake. Run it when a
tenant saves a template. See [[Templates]].

## In tests

The same tools make good regression tests for document layouts, here with xUnit
and with `invoiceFlow`, a `FlowDocument` that was rendered to `doc`:

```csharp
FlowMeasure m = invoiceFlow.Measure();
Assert.Equal(1, m.PageCount);                     // a short invoice stays on one page
Assert.True(m.LastPageFree >= Unit.Mm(100));      // with room for the payment slip
Assert.Empty(doc.FontUsage.SelectMany(u => u.MissingCharacters));
```

To hold what a document looks like, keep a file you have approved and compare
its pages with the ones made now: [[Pages as Pictures]] has `Compare`, which
says how many pixels differ and where.
