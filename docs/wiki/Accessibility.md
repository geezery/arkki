# Accessibility

A PDF is a drawing: letters and lines at coordinates. A **tagged** PDF also
says what each mark is: a heading, a paragraph, a table cell, a picture with a
description, or decoration. A screen reader needs that to read a document
aloud in the right order, to move from heading to heading and to say which
column a number is in. PDF/UA-1 (ISO 14289-1) is the standard for such files.

<!-- contents -->
**On this page:** [Three switches](#three-switches) ·
[What Arkki claims, and what is yours](#what-arkki-claims-and-what-is-yours) ·
[What becomes what](#what-becomes-what) ·
[What PDF/UA-1 refuses](#what-pdfua-1-refuses) ·
[Files that are tagged already](#files-that-are-tagged-already) ·
[What you draw by hand](#what-you-draw-by-hand) ·
[Form fields](#form-fields) ·
[In templates](#in-templates) ·
[Check the result](#check-the-result) ·
[Not included](#not-included)

Arkki's layout already knows what most things are, so it writes the tags
itself. You add what it cannot know: which texts are headings, and what the
pictures show.

<!-- snippet: accessibility-basics -->
```csharp
var doc = new PdfDocument { PdfUA1 = true, Language = "en" };    // before drawing
doc.Info.Title = "Annual report 2026";
var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(boldFace));
var body = new TextStyle(fonts, 10);
var bold = body with { Bold = true };

new FlowDocument
{
    Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body), // not read aloud
    Content = new Column(
        new TextBlock("Annual report 2026", bold with { Size = 18 }) { HeadingLevel = 1 },
        new TextBlock("Sales grew in every region.", body),
        new ImageBox(chart, 300, 150) { Alt = "Sales by region: north 40 %, south 35 %, west 25 %" },
        new TextBlock("Regions", bold) { HeadingLevel = 2 },
        new Table([
                new TableColumn(Len.Star()) { RowHeader = true },
                new TableColumn(Len.Star(), HAlign.Right)])
            .SetHeader(bold, "Region", "Sales")
            .AddRow(body, "North", "400")
            .AddRow(body, "South", "350")),
}.RenderTo(doc);
```

## Three switches

| Switch | What it does |
|---|---|
| `PdfDocument.Tagged` | Writes the tags. Nothing is checked and no standard is claimed. |
| `PdfDocument.PdfUA1` | Writes the tags, checks at save what PDF/UA-1 requires and Arkki can verify, and names the standard in the metadata. |
| `PdfDocument.PdfA = PdfAProfile.A2a` or `A3a` | An archival document that is tagged as well: level A of PDF/A. Can be combined with `PdfUA1`. |

Set them **before drawing**, since the tags are written with the drawing;
later they throw `InvalidOperationException`. A document with none of them set
is written exactly as before.

Tags make a file bigger: a long table can grow to many times its size. Set
`doc.CompressObjects = true` with any of the three and most of that goes away;
see [[Performance]].

## What Arkki claims, and what is yours

**The form of the file is Arkki's. Its meaning is the author's.** Arkki writes
the structure PDF/UA-1 requires and refuses what it can check. It cannot know
whether a description says what the picture shows, whether the headings match
the document, or whether colour alone carries a meaning. A validator such as
veraPDF cannot know that either, so read an important layout once with a
screen reader.

## What becomes what

| Element | Tag | What you may add |
|---|---|---|
| `TextBlock` | A paragraph, or a heading | `HeadingLevel` (1 to 6), `Language` for a paragraph in another language |
| `TextSpan` with a `Link` | A link, which says its text | `LinkDescription`, when the text says little by itself ("here") |
| `TextSpan` | Nothing of its own, unless it says something | `Language` for words of another language, `ActualText` for what is read in place of a sign ("yes" for a tick), `Expansion` for what an abbreviation is short for |
| `ListBlock` | A list of items with their labels, nested as drawn | |
| `Table` | A table; its header cells head their columns, spans are told | `TableColumn.RowHeader` for a column whose cells head their rows, `Caption` for a caption above it, `Summary` for what it is about |
| `TextField` and the other form fields | One paragraph with its label | `Label` or `Description`; a group of radio buttons always a `Description` |
| `ImageBox`, `BarcodeBox` | A figure | `Alt`, a description, or `Decorative` when it tells nothing |
| `Column`, `Row`, `Box`, the keep-together wrappers | Nothing of their own; their children follow in order | |
| Rules, borders, backgrounds, stripes, tab leaders | Decoration | |
| `Custom` | Decoration, unless the callback tags what it draws | See [below](#what-you-draw-by-hand) |

A paragraph, list or table that goes on over several pages is still one. What a
table repeats is read once: the header on its first page and the footer on its
last are rows, and repeated headers, "(continued)" rows and totals carried
forward are decoration. Running heads, feet, page backgrounds and repeated rows
say of which kind of decoration they are, for a program that turns the pages
into flowing text.

In a table with groups (`AddGroup`) a cell's headers cannot be told by its row
and its column alone: "Customer A" heads the rows down to the next group and no
further. There each cell names its headers: those of its columns, the one of its
row, and its group's header, which is a header cell too.

Struck-out words say that they are struck out. Few readers tell it, so a price
that no longer holds is better said in words as well ("was 100"), or given an
`ActualText`.

`FlowDocument.BookmarkHeadings = 2` makes bookmarks of the headings of levels 1
and 2, each under the heading above it. The pane of bookmarks is how someone who
reads by keyboard or with a magnifier finds their way in a long document.

A document that is tagged and has a title shows the title in the window, where a
reader hears it when the file opens.

**Headers, footers, page backgrounds and overlays are decoration too**, because
they would be read in the middle of a sentence on every page. What a reader
must hear, such as the title and the addresses of a letter, belongs in the
content. `LastPageOverlay` is read, when it is tagged.

The order of reading is the order of the element tree. In a `Row` the first
cell is read, then the second. When both go over a page break, what the first
page has of each is read before what the next page has: a paragraph cut by the
break is whole where it began, but two long columns side by side are read page
by page.

The buttons of a radio group share the group's `Description`, the question they
answer, so each needs a name of its own as well. A `RadioButtonField` takes it
from its `Label`; a button placed by hand is given it:
`page.AddRadioButton("plan", "basic", x, y, 12, label: "Basic")`. The words are
not drawn there, so give the ones that stand beside the button.

A field that must be filled is marked with `Required` (see [[Forms]]): a reader
says so with its name. A check box or radio button that was flattened is no
field any more, only a tick or nothing: its element has the character for a
ticked or an empty box as its text, so that what was chosen is still read.

## What PDF/UA-1 refuses

Saving throws `InvalidOperationException` before anything is written. The
message names the page and the element, and says what to set:

- no `Info.Title` or no `Language`
- a picture or barcode with neither `Alt` nor `Decorative`
- words, a picture or a bar code drawn on the canvas with no tag open and
  outside every artifact scope: they would be written as decoration, which no
  reader says and no validator can find. Draw them inside `canvas.Tag(...)`, or
  inside `canvas.Artifact(...)` when they are decoration. Lines and fills need
  neither. A `Custom` element draws with no tag open, so its words need one too
- headings that skip a level, such as 1 followed by 3, or that do not begin at 1
- a character its font does not have
- a form field without a `Description`, or field text without `Form.FieldFont`
- encryption without `PdfPermissions.ExtractForAccessibility`
- a page or a `PdfGraphic` from another PDF, which Arkki cannot vouch for (one
  made of an SVG file is fine)

The new form fields of a tagged document cannot be flattened, checked or not.

## Files that are tagged already

The tags of a file you open come along, whatever is done to it: `Open` and save,
`Merge`, `ExtractPages`, `Split`, stamps, flattened fields, `PdfForm.Fill`,
signatures and redaction. No setting is needed.

- **Pages.** Only what belongs to the pages that are kept stays. Elements follow
  their pages into a new order.
- **Merging.** Each file becomes a part of one document, with its language. When a
  file without tags is among them, the result says that its tags may not cover
  everything (`/Suspects`).
- **Stamps** are decoration, so a reader is not told "COPY" on every page. To add
  something that is read, set `Tagged` before drawing and give it a tag. It is
  read with the page it stands on, after what the file has on that page:

<!-- snippet: accessibility-opened -->
```csharp
PdfDocument doc = PdfDocument.Open(contract);
doc.Tagged = true;                                   // what is drawn from here on is tagged too
PdfFont font = doc.AddFont(regular);

PdfCanvas canvas = doc.Pages[0].Canvas;
canvas.Text(font, 10, 50, 700, "Approved on 27 December 2026", PdfTag.P);
canvas.Text(font, 8, 50, 820, "COPY");               // decoration
```

- **Flattened fields** stay readable: the field's element holds the text it became.
- **Redaction** removes the elements whose content went, and every alternative
  text, replacement text and title of an element that lost something. The pages
  that were not touched keep theirs.

`Tagged` needs tags on every page: saving refuses a page from a file without them,
since Arkki does not guess what its content is. `PdfUA1` takes new pages only.

## What you draw by hand

What is drawn on a page's canvas is decoration until a tag says otherwise.
A text takes its tag as the last argument, and `Tag` puts one around everything a
piece of code draws; `Artifact` marks decoration inside a tag:

<!-- snippet: accessibility-canvas -->
```csharp
PdfCanvas canvas = doc.AddPage().Canvas;
canvas.Line(50, 60, 300, 60);                        // decoration

canvas.Text(font, 16, 50, 50, "Invoice 1187", PdfTag.H1);
canvas.Tag(PdfTag.P, () =>                           // the label and the value are one paragraph
{
    canvas.Text(font, 7, 50, 70, "Amount ");
    canvas.Text(font, 10, 50, 82, "126,00 €");
});
canvas.Tag(PdfTag.Figure, "Share paid: three quarters", () =>
{
    canvas.FillRect(50, 100, 150, 10);
    canvas.StrokeRect(50, 100, 200, 10);
});
```

Tags nest as in the finished document: a `Table` holds `TR`, and a `TR` holds
`TH` and `TD`; an `L` holds `LI`, and an `LI` holds `Lbl` (the bullet or the
number) and `LBody`. `Table`, `TR`, `L`, `LI`, `Sect` and `Div` only group: text
drawn straight into one is refused, because no reader would say it. All tags are
listed under `PdfTag` in [[Arkki.Pdf|API-Arkki-Pdf]].

A tag that does not fit where it is begun, and one that is never ended, throws `InvalidOperationException`. End a line of text with a space when the
next line goes on with the same paragraph, or the two words will be read as one.

`BeginTag` with `EndTag`, and `BeginArtifact` with `EndArtifact`, do the same as
calls of their own, for a tag that begins in one place and ends in another. `Tag`
and `Artifact` always end what they began, also when the drawing throws.

In a document that is not tagged the tags do nothing, so one drawing routine
serves both.

A tag can say more than its kind, with `PdfTagOptions`: a language, a text to
read in its place, what an abbreviation stands for, what a header cell heads and
how many rows and columns a cell takes, and what a table is about. The kinds of
tag include `Note`, `Reference`, `BlockQuote`, `Quote`, `Code`, `Formula` (which
needs an `Alt`, as a figure does), `TOC` with `TOCI`, `Part` and `Art`.

```csharp
var rowHeader = new PdfTagOptions { Scope = PdfHeaderScope.Row };
canvas.Tag(PdfTag.TH, rowHeader, () => canvas.Text(font, 10, 50, 90, "Q1"));
canvas.Tag(PdfTag.P, new PdfTagOptions { Language = "sv", Expansion = "mervärdesskatt" },
    () => canvas.Text(font, 10, 50, 110, "moms"));
```

## Form fields

The [fields of the layout](Forms#fields-in-the-layout) are tagged with their labels,
and the label is what a screen reader says. For a field placed by hand:

A field made while a tag is open belongs to that tag, so a label and its field
can be one paragraph. Any other field is read after the page's content, in the
order the fields were made. `Description` is what a screen reader says for it:

<!-- snippet: accessibility-form -->
```csharp
doc.Form.FieldFont = regular;                        // PDF/UA needs every font embedded
PdfPage page = doc.AddPage();

page.Canvas.Tag(PdfTag.P, () =>
{
    page.Canvas.Text(font, 10, 50, 96, "Email");
    page.AddTextField("email", 50, 100, 200, 18).Description = "Your email address";
});
```

An empty signature field is described and tagged like the others, and stays so
when it is signed. Give the signature's text an embedded font
(`PdfSignatureAppearance.Font`): its default is Helvetica, which is not
embedded, and the signed file would no longer be PDF/UA-1.

A document with fields can be PDF/UA-1 and PDF/A at once: set `Form.FieldFont`,
which both ask for.

## In templates

The same things are keys: `"heading"` and `"language"` on a text,
`"linkDescription"` on a text or a span, `"alt"` and `"decorative"` on an image
or a barcode, `"rowHeader"` on a column. See [[Templates]].

```json
[
  { "type": "text", "text": "Invoice {{number}}", "style": "title", "heading": 1 },
  { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "12mm",
    "alt": "Logo of {{company}}" }
]
```

The switches stay in code, on the `PdfDocument` the template is rendered to.

## Check the result

`PdfReader.GetTagReport` looks at the tags of any file, one of your own or one
that someone sent, and lists what a program can find wrong with them:

<!-- snippet: accessibility-report -->
```csharp
PdfTagReport report = PdfReader.Open(received).GetTagReport();
if (!report.IsTagged)
    Console.WriteLine("No tags: a screen reader gets the text in the order it was drawn.");
// "page index 1: content that is neither tagged nor decoration: 1 of text"
foreach (PdfTagIssue issue in report.Issues)
    Console.WriteLine(issue);
if (report.IsClean)
    Console.WriteLine("Nothing found. Now have a person listen to it.");
```

Each finding has a `Kind`, the page, the way to the element from the top of the
tree (`Document > Table[2] > TR[1] > TH[3]`) and a `Count` when it stands for
several.

| Kinds | What was found |
|---|---|
| `NotTagged`, `NotMarkedAsTagged`, `Suspect` | No tags, tags the file does not vouch for, or tags it says may be wrong (as after a merge with an untagged file) |
| `NoTitle`, `TitleNotShown`, `NoLanguage` | The document does not say its title or language |
| `ContentNotTagged`, `ArtifactNesting` | Text, pictures or shapes that are neither tagged nor marked as decoration |
| `FigureWithoutDescription` | A picture or a formula with no words in its place |
| `HeadingLevelSkipped` | Level 3 after level 1, or a first heading that is not level 1 |
| `TableStructure`, `HeaderCellWithoutScope`, `ListStructure` | Rows, cells and list items in the wrong place, and header cells that do not say what they head |
| `UnknownTag` | A tag of the file's own that its role map does not explain |
| `AnnotationNotTagged`, `AnnotationInWrongTag`, `AnnotationWithoutDescription`, `TabOrderNotByStructure` | Links, form fields and notes outside the tags, without a description, or not gone through in the order of the tags |
| `ContentWithoutElement`, `ElementWithoutContent`, `ParentTreeMismatch` | Tags that do not lead to their content, or content that does not lead back: a broken file |
| `ContentNotRead` | A page could not be decoded; `IsComplete` is then false |

These are among the things PDF/UA-1 asks for, and what Arkki writes with
`PdfUA1` comes out clean. The report is not a proof of the standard, though:

- It does not look at fonts (whether each is embedded and maps to Unicode) or
  at colours and contrast.
- It cannot tell whether the tags say the right things: whether a description
  describes its picture, whether a heading is a heading, and whether the order
  of the tags is the order a person would read in. That takes a person.
- `PdfUAPart` is what the file claims in its metadata, not what was proven.

For the rest:

- [veraPDF](https://verapdf.org) checks every clause of the standard that a
  machine can. Arkki's own tests run it on an invoice, a report and a form.
- PAC, the PDF Accessibility Checker, shows the document as a screen reader
  meets it.

In a clone of the repository,
`dotnet run --project samples/Arkki.Samples.Invoice -- --accessible` makes a
whole invoice, PDF/UA-1 and PDF/A-3a at once, with a credit transfer form tagged by hand.

## Not included

- tagging the pages of an untagged file, changing the order of a file's tags,
  and an API that hands out the tags of a file (`GetTagReport` says what is
  wrong with them)
- a tag for a signature field that is first made when signing a file that is
  signed already (make it with `AddSignatureField`)
- header cells named by id for irregular tables, other than those with groups
- PDF/UA-2
