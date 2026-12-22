# Diagnostics

Documents made by the thousand fail in ways nobody sees until a customer
calls: a name prints as empty boxes, a one-page invoice grows a second page,
a table jumps to the next page and leaves half a page white. Arkki answers
these questions in code, before the document leaves.

| Question | Ask |
|---|---|
| Does the font have every letter of this name? | `TrueTypeFont.MissingCharacters(text)` |
| Which letters does a fallback family draw, and which none? | `FontFamily.Coverage(text)` |
| What did each font of the document draw, and what did it lack? | `PdfDocument.FontUsage` |
| Fail at once on a missing letter instead | `PdfDocument.ThrowOnMissingGlyph = true` |
| How many pages, and how much room is left on the last? | `FlowDocument.Measure()` |
| Why did each page end where it did? | `FlowDocument.Diagnose()` |
| Is a template valid before it is saved? | `DocumentTemplate.Validate(resources)` |
| Is a received PDF safe to open? | `PdfReader`'s active content report, see [[Reading]] |

The examples take a document `doc`, a `FontFamily` named `fonts`, a
`TrueTypeFont` named `regular` and a `FlowDocument` named `flow` as given.
They are compiled and run by the test suite.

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
foreach (var (character, font) in coverage.FromFallbacks) Console.WriteLine($"{character} from {font.Face.PostScriptName}");

// After: what each font of the document drew, and what it lacked.
foreach (PdfFontUsage usage in doc.FontUsage) Console.WriteLine(usage);
```

- `MissingCharacters` and `Coverage` leave out line breaks, tabs and other
  control characters, which layout never draws. Each character is listed once,
  in the order it first appears.
- `FontUsage` lists the fonts that drew something, in the order they were
  added, with the characters they drew (`Characters`), how many glyphs will be
  embedded (`GlyphCount`; a TrueType font is subset to these, a CFF font is
  embedded whole) and the characters they lacked (`MissingCharacters`). Read it
  after layout, before or after saving.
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
Page 2: 755 of 755.4 pt used, 0.4 pt free
  element 1 of 3 in a column: table of 120 rows ("Item" …) split here (755.4 pt were left)
  in table of 120 rows ("Item" …): row 77 of 120 moved to the next page to stay with what follows it (12.6 pt were left)
Page 3: 301.5 of 755.4 pt used, 453.9 pt free
```

Each step is a `PageBreakStep`:

| Property | Means |
|---|---|
| `Kind` | `Split`, `MovedWhole`, `KeptWithNext`, `ForcedBreak`, `ReservedArea` or `WaitedForRoom` |
| `Element` | The element (by its kind and the start of its text), or the row or line where the break fell |
| `Detail` | Where it is: "element 3 of 5 in a column", "in table of 120 rows" |
| `RoomLeft` | The room left on the page where it stood, in points |
| `Needed` | For something that moved whole: the height it takes, in points |

The kinds:

| Kind | Means | What to do about it |
|---|---|---|
| `Split` | It began on this page and goes on | Usually nothing; `MinLinesAtBreak` controls widows and orphans |
| `MovedWhole` | It did not fit in the room left | Make it smaller, or let it split (drop a `KeepTogether`) |
| `KeptWithNext` | It moved to stay with what follows | A heading with `KeepWithNext`, a row with `KeepWithNext`, a group header |
| `ForcedBreak` | A `PageBreak` | |
| `ReservedArea` | Everything fitted, but not with `LastPageReserve` | Expected when the last page keeps room for a payment slip |
| `WaitedForRoom` | The page stayed empty because the next page has more room | A tall first-page header |

Diagnosing draws nothing and changes nothing: the document renders exactly as
it would have. Like `Measure`, it lays the document out once more, so use it
while developing a layout, in tests, or when a document is flagged, rather
than for every document of a batch.

## Templates

`DocumentTemplate.Validate(resources)` reads the whole template without data,
every part and every element a `"when"` would leave out included, and throws
`InvalidDataException` with the JSON path of the first mistake. Run it when a
tenant saves a template. See [[Templates]].

## In tests

The same tools make good regression tests for document layouts:

```csharp
FlowMeasure m = invoiceFlow.Measure();
Assert.Equal(1, m.PageCount);                     // a short invoice stays on one page
Assert.True(m.LastPageFree >= Unit.Mm(100));      // with room for the payment slip
Assert.Empty(doc.FontUsage.SelectMany(u => u.MissingCharacters));
```
