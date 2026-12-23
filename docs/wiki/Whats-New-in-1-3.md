# What's new in 1.3

Arkki 1.3 makes documents that a screen reader can read and an archive can
take, and removes what must not leave the house from files that already exist.
Every addition is opt-in: a document that uses none of it is written byte for
byte as by 1.2.2, apart from one repaired font ([Fixed](#fixed)), and the
public API only grew. The
[changelog](https://github.com/geezery/arkki/blob/main/CHANGELOG.md) lists
every change.

## Accessible documents

Set `PdfUA1` and the layout writes the tags an accessible PDF needs. The
structure comes from the elements you already use, and what the standard does
not allow is refused at save with a message that says what to set. The output
is checked with veraPDF.

| New | What it does |
|---|---|
| `PdfDocument.PdfUA1`, `Tagged` | A tagged document checked against PDF/UA-1, or tagged without the checks |
| `TextBlock.HeadingLevel`, `Language` | Headings to move by, and a paragraph in another language |
| `Alt`, `Decorative` on pictures and barcodes | What a picture says, or that it says nothing |
| `TableColumn.RowHeader` | A column whose cells are the headings of their rows |
| `TextSpan.LinkDescription`, `PdfFormField.Description` | What is read aloud for a link and a form field |
| `PdfCanvas.BeginTag`, `BeginArtifact` | Tags for what is drawn by hand |

Templates take the same as keys. In a clone of the repository,
`dotnet run --project samples/Arkki.Samples.Invoice -- --accessible` makes a
whole invoice that is PDF/UA-1 and PDF/A-3a at once. See [[Accessibility]].

## Secure redaction

`PdfRedactor.Redact` removes text, images and drawings from marked areas of an
existing file, not only from view. Areas are marked by place or by the text to
remove; glyphs leave their strings, scans are blanked block by block, and
lines are cut at the area's edge. What could repeat the removed words
elsewhere, such as metadata and bookmarks, goes too unless you keep it. The new
file is read back and checked before it is returned, and a page Arkki cannot
follow exactly ends the call with no file. See [[Editing and Merging]] for how
to use it and [[Security Model]] for what it claims and what it does not.

## More of PDF/A

| New | What it does |
|---|---|
| `PdfDocument.PdfA` with `PdfAProfile` | Part 2 or 3, at level B, U or A: `A2b`, `A2u`, `A2a`, `A3b`, `A3u`, `A3a` |
| Links | Allowed in PDF/A documents, in the text and on the page |
| Fonts with CFF outlines | Allowed in PDF/A, embedded as subsets |

`PdfA3b = true` still works and means `A3b`.

## Smaller files with OpenType fonts

`PdfDocument.SubsetCffFonts = true` embeds an OpenType font with CFF outlines
(.otf) with only the glyphs the document draws, as TrueType fonts always were:
one line of text in Source Sans 3 is 9 kB instead of 203 kB. See
[[Fonts Images Barcodes]].

## Layout

| New | What it does |
|---|---|
| `.Space(before, after)` | Space around any element, under the rules paragraphs have |
| `TextBlock.KeepSpaces` | Text laid out in columns with spaces, such as a card receipt, as it was written |
| `.MinHeight(points, align)`, `Box.VerticalAlign` | A box at least so tall, with its content at the top, middle or bottom |

See [[Layout]]. All three have template keys; [[Templates]] lists them.

## Fixed

A CID-keyed CFF font whose character ids are not its glyph numbers, as in many
Chinese, Japanese and Korean fonts cut down from a larger one, drew wrong
characters or none in some viewers. Such a font is now always embedded as a
subset that numbers its glyphs in order.

## Upgrading from 1.2

Update the packages. Code compiled against 1.2.2 keeps working, and documents
come out the same unless they use a font the fix above touches.
