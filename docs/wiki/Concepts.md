# Concepts

The ideas behind the API, in one place. Read this once and the rest of the
wiki reads faster.

- [Two ways to put things on a page](#two-ways-to-put-things-on-a-page)
- [Points, millimetres and where (0, 0) is](#points-millimetres-and-where-0-0-is)
- [How layout works](#how-layout-works)
- [Fonts: parsed once, embedded per document](#fonts-parsed-once-embedded-per-document)
- [Images and page graphics](#images-and-page-graphics)
- [New files, rewritten files and updated files](#new-files-rewritten-files-and-updated-files)
- [The same input gives the same bytes](#the-same-input-gives-the-same-bytes)
- [Threads](#threads)
- [Errors](#errors)
- [What a 1.x release promises](#what-a-1x-release-promises)

## Two ways to put things on a page

**The canvas** (`page.Canvas`) draws at coordinates you give: text, lines,
shapes, images, barcodes, links. Nothing moves; nothing wraps unless you
wrap it. It is the tool for regulated forms (a bank's credit transfer form,
an envelope window, a label sheet) where every mark has a place.

**The layout engine** (`FlowDocument` and the elements in
`Arkki.Pdf.Layout`) takes a tree of elements and flows it onto as many pages
as it needs: paragraphs wrap, tables break between rows, headers repeat, page
numbers count. It is the tool for documents whose length depends on the data.

They mix freely. A flow draws on pages that the canvas can also draw on
(`PageBackground`, `PageOverlay`, `LastPageOverlay`), and a canvas page can sit
before, after or between flows (see the window letter in the [[Cookbook]]).

Templates ([[Templates]]) are the layout engine's tree stored as JSON; binding
one gives the same elements code would build.

## Points, millimetres and where (0, 0) is

Everything is measured in **points**: 72 to the inch, about 2.835 to the
millimetre. `Unit.Mm(20)` converts millimetres, `PageSize.A4` is
(595.28, 841.89), `PageSize.Mm(100, 200)` makes any size.

The canvas and the layout put **(0, 0) at the top-left corner of the page,
with y growing down**, the way you read a page and the way forms are
specified. Canvas text is placed by its baseline unless you pass
`TextAnchor.Top`.

PDF itself puts (0, 0) at the bottom-left with y growing up. You meet that
space only where the file's own numbers are given back as they are, such as
the page boxes the reader reports; each such member says so in its
documentation. To turn a y in PDF space into the canvas's, subtract it from
the page height (`page.Height - y`). The
reader's text positions, annotation rectangles and search matches are given
in the canvas's coordinates, so what you find you can draw next to.

## How layout works

Every element answers one question: *given this width and this height, what
of you fits?* The answer (`LayoutResult`) is:

- **Full**: all of it, as a *fragment* ready to draw;
- **Partial**: a fragment of what fits, and a *remainder*: a new element for
  the rest, laid out on the next page;
- **None**: nothing fits here; try the next page.

`FlowDocument` asks the content with the room each page has between its header
and footer, draws the fragment, and goes on with the remainder. Because
drawing happens after the page count is known, "page 2 of 5" needs no second
pass. Layout is a pure function of the element and the space offered: no
element changes when it is laid out, so the same tree can be measured, laid
out again, or rendered twice.

Some elements are asked to stay whole (`KeepTogether`, a table row, a `Row`)
or to stay with what follows (`KeepWithNext`, a row's `KeepWithNext`, a
group's header). What is taller than an empty page can never stay whole, and
the flow tells every element how tall an empty page is, so these give up as a
last resort and break instead of waiting forever. Only something that cannot
break at all, such as an image or one line of text taller than the page,
fails, with `InvalidOperationException`.

`flow.Measure()` paginates without drawing; `flow.Diagnose()` also says why
each page ended ([[Diagnostics]]).

## Fonts: parsed once, embedded per document

Arkki never looks for system fonts: you pass a font file as bytes, and the
document embeds it. The same file gives the same document on every machine.

- A **`TrueTypeFont`** is the parsed file. It is immutable: load it once at
  start-up and share it between every document and thread.
- A **`PdfFont`** is that font in one document (`doc.AddFont(face)`). It
  records which glyphs the document draws, and saving embeds a subset of just
  those, with a map back to Unicode so text can be searched and copied.
  OpenType fonts with CFF outlines (.otf) are subset too, unless
  `SubsetCffFonts` is set to false and the document is not PDF/A.
- A **`FontFamily`** groups the regular, bold, italic and bold italic faces,
  and may name **fallback families** for characters its own font lacks.
- A **`TextStyle`** is a family, a size, a weight, a colour and the rest of
  what text looks like. It is a record: `body with { Bold = true }` makes a
  variant.

Text is set one character at a time, with optional kerning and standard
ligatures. Arabic and Hebrew run from right to left with their letters joined;
see [[Right-to-left text|Right-to-Left-Text]]. Indic scripts are not
supported. A character no font has is drawn as the font's
empty box; [[Diagnostics]] shows how to find such characters before a
customer does.

## Images and page graphics

A **`PdfImage`** (PNG or JPEG) is decoded and compressed once, then embedded
once in every document that uses it. A **`PdfGraphic`** is one page of another
PDF, or an SVG file, kept as vector drawing: a letterhead or a logo that stays sharp. Both are
immutable and shareable like fonts.

## New files, rewritten files and updated files

There are four ways a file comes out of Arkki:

| How | Gives | Signatures in the file |
|---|---|---|
| `new PdfDocument()`, then `Save` | A new file | None yet |
| `PdfDocument.Open(bytes)`, then `Save` | A new file with the old one's pages, form, bookmarks, attachments, labels and destinations | **End**: the bytes they covered are gone |
| `PdfForm.Fill`, `PdfSigner.SignAsync`, `AddValidationDataAsync`, `AddDocumentTimestampAsync` | The old file with an **incremental update** appended | **Stay valid**: every earlier byte is kept |
| `PdfRedactor.Redact` | A new file without what lay in the marked areas ([[Editing and Merging]]) | **End**: they are left out |

An incremental update is how PDF lets several parties work on one file: each
fill or signature appends its changes, and each signature covers everything
before it. The verifier then tells whether what came after a signature was
allowed (`LaterChanges`, [[Encryption and Signing]]).

## The same input gives the same bytes

Arkki writes no clock, no random number and no dictionary order into a file:
the same document built twice gives the same bytes, so outputs can be
compared, cached and tested by their hash. Two inputs you control:

- **The creation date.** An unset `doc.Info.CreationDate` takes the current
  time. Set it (to the invoice date, say) for files that must compare equal.
- **Encryption.** An encrypted file's key, salts and initialisation vectors
  are random, as they must be, so encrypted files differ from run to run by
  design. Everything else about them is deterministic.

## Threads

Fonts, images and page graphics are immutable and safe to share. A
`PdfDocument` or a `PdfReader` is used by one thread at a time; build as many
documents in parallel as you like. There is no global state.

## Errors

| Exception | Means |
|---|---|
| `ArgumentException` and kin | You passed something wrong; the message says what to pass. Thrown at once, before anything changes |
| `InvalidDataException` | A file, font, image or template is damaged or hostile; for templates the message has a JSON path |
| `PdfPasswordException` | The password is wrong or missing |
| `NotSupportedException` | The input is valid but uses something Arkki does not read or write |
| `InvalidOperationException` | The request does not fit the state: an unbreakable element taller than a page, a locked field, PDF/A rules |

Reading never hangs and never fails with anything else: every loop over a
file's data has a limit, and the test suite feeds the reader mutated files by
the thousand. See [[Security Model]] and [[Troubleshooting]].

## What a 1.x release promises

- **The public API only grows.** Packing compares the API with the last
  release on nuget.org and fails on a change that would break compiled code.
- **New behaviour is opt-in.** A document that uses no new feature is written
  byte for byte as by the release before. Features that move existing
  documents, such as kerning, are off by default.
- **The documentation is part of the release.** The [[API Reference]] is
  generated from the code, and the recipes in the wiki's cookbooks are
  compiled and run by the test suite of the version they describe.
