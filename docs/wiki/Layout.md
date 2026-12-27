# Layout

You describe a document as a tree of elements, and `FlowDocument` lays the tree
out over as many pages as it needs. Sizes are in points (1/72 inch);
`Unit.Mm(20)` and `Len.Mm(20)` convert from millimetres.

<!-- contents -->
**On this page:** [The page: FlowDocument](#the-page-flowdocument) ·
[Paper sizes](#paper-sizes) ·
[Text](#text) ·
[Numbers and money](#numbers-and-money) ·
[Lists](#lists) ·
[Tables](#tables) ·
[Rows, columns and boxes](#rows-columns-and-boxes) ·
[Keeping things together, and breaking pages](#keeping-things-together-and-breaking-pages) ·
[Images and barcodes in the flow](#images-and-barcodes-in-the-flow) ·
[Form fields in the flow](#form-fields-in-the-flow) ·
[When you need exact positions: the canvas](#when-you-need-exact-positions-the-canvas) ·
[How fast is it](#how-fast-is-it)

The snippets on this page use a `doc` and a `body` style made as in
[[Getting Started]]; `bold` is `body with { Bold = true }`, and `page` is a page
of the document.

## The page: FlowDocument

```csharp
var doc = new PdfDocument();
new FlowDocument
{
    PageWidth = PageSize.A4.Width, PageHeight = PageSize.A4.Height,   // A4 is the default
    Margins = Margins.Mm(20, 15, 15, 15),                             // left, top, right, bottom
    Header = page => new TextBlock("Order 1187", body),
    Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body, HAlign.Right),
    Content = new TextBlock("Hello", body),
}.RenderTo(doc);
```

The header and footer are functions of the page, so they can show the page
number and the page count, or differ on the first page (`page.IsFirst`). Return
`null` for a page that has none. Their text may depend on the page count or on
`page.IsLast`, but their height may not: room is set aside before the number of
pages is known, so a footer returned only on the last page would be drawn over
the content. For something on the last page only, end `Content` with it, or use
`LastPageReserve` and `LastPageOverlay`:

```csharp
var invoice = new FlowDocument
{
    Content = new TextBlock("Hello", body),
    LastPageReserve = Unit.Mm(95),       // kept free at the bottom of the last page
    LastPageOverlay = (canvas, page) =>  // draws there, such as a payment slip
        canvas.Text(body.Font, 10, Unit.Mm(20), PageSize.A4.Height - Unit.Mm(80), "Payment slip"),
};
```

`HeaderGap` (4 mm by default) is the space below the header. `FooterGap` is the
space above the footer; leave it unset and it is the same as `HeaderGap`:

```csharp
var flow = new FlowDocument
{
    Header = page => page.IsFirst ? null : new TextBlock("Order 1187, continued", body),
    Footer = page => new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body, HAlign.Right),
    HeaderGap = Unit.Mm(5),
    FooterGap = Unit.Mm(2),
    Content = new TextBlock("Hello", body),
};
```

`PageOverlay` draws on every page with the canvas after the content, for
example a watermark:

```csharp
var flow = new FlowDocument
{
    Content = new TextBlock("Hello", body),
    PageOverlay = (canvas, page) =>
    {
        canvas.Save();
        canvas.SetOpacity(0.2);
        canvas.TextRotated(body.Font, 60, 150, 500, 45, "DRAFT");
        canvas.Restore();
    },
};
```

`PageBackground` is its mirror: it draws before the header, content and
footer, so they lie on top. A letterhead kept as a PDF goes under every page
this way (`PdfGraphic` is described in [[Fonts Images Barcodes]]):

```csharp
PdfGraphic letterhead = PdfGraphic.Load(File.ReadAllBytes("letterhead.pdf"));
var onLetterhead = new FlowDocument
{
    Margins = Margins.Mm(45, 20, 25, 20),
    PageBackground = (canvas, page) =>
        canvas.Graphic(letterhead, 0, 0, PageSize.A4.Width, PageSize.A4.Height),
    Content = new TextBlock("Dear customer", body),
};
```

### Sections: several flows as one document

A report in portrait with a landscape appendix is two flows. `RenderAll`
renders them into one document: each keeps its own page size, margins, header
and footer, and the page number and the page count run over all of them.

```csharp
Element Numbered(PageContext page) =>
    new TextBlock($"Page {page.PageNumber} ({page.PageCount})", body, HAlign.Right);
var report = new FlowDocument { Footer = Numbered, Content = new TextBlock("Report", body) };
var appendix = new FlowDocument
{
    PageWidth = PageSize.A4.Height, PageHeight = PageSize.A4.Width,   // landscape
    Footer = Numbered,
    Content = new TextBlock("Appendix", body),
};
FlowDocument.RenderAll(doc, report, appendix);
```

Each section starts on a new page. `LastPageReserve` and `LastPageOverlay`
belong to a section's own last page; `page.IsFirst` and `page.IsLast` are the
first and last page of the whole document.

### Measuring: does it fit, and how much room is left?

`Measure` paginates a flow without drawing it and without adding pages
anywhere:

```csharp
var letter = new FlowDocument { Content = new TextBlock("Dear customer", body) };
FlowMeasure size = letter.Measure();
bool onePage = size.PageCount == 1;
double roomLeft = size.LastPageFree;    // points left for content on the last page
double used = size.LastPageUsed;        // height of the content on the last page
```

`LastPageFree` is what is left between the content and the footer, after
`LastPageReserve`. Use it to choose a layout before rendering, or in a test.
`flow.Diagnose()` also says why each page ended and what is too wide; see
[[Diagnostics]].

## Paper sizes

`PageSize.A0` to `A7`, `B4`, `B5`, `C4` to `C6`, `DL`, `Letter`, `Legal`,
`Tabloid` and `Executive` are ready. Turn one on its side or make your own:

```csharp
var landscape = PageSize.Landscape(PageSize.A4);
var label = PageSize.Mm(100, 150);

var flow = new FlowDocument
{
    PageWidth = landscape.Width, PageHeight = landscape.Height,
    Content = new TextBlock("Wide", body),
};
```

## Text

A `TextBlock` is one or more paragraphs in one style, or in several:

```csharp
var plain = new TextBlock("Delivered within two weeks of the order.", body);
var centred = new TextBlock("Order confirmation", body with { Size = 18, Bold = true }, HAlign.Center);
var justified = new TextBlock(
    "Long terms of delivery that wrap and are justified …", body, HAlign.Justify);
var mixed = new TextBlock([new("Due ", body), new("7.12.2026", body with { Bold = true })]);
var red = new TextBlock("Overdue", body with { Ink = Color.FromHex("#c0392b") });
```

- Text is set left, right, centred or justified (`HAlign`).
- A `TextStyle` is 9 points unless you give a size, and its lines are 1.25 times
  the size apart; `body with { LineHeight = 1.4 }` opens them up.
- A soft hyphen (U+00AD) in the text and a compound word's own hyphen are break
  points.
- Arkki ships no hyphenation dictionaries. Plug in your language's rules with
  `IHyphenator`:

```csharp
sealed class MyHyphenator : IHyphenator
{
    // The positions before which a hyphen may break the word: "kirjasto" → 3 and 5 for "kir-jas-to".
    public IEnumerable<int> BreakPoints(string word) => word == "kirjasto" ? [3, 5] : [];
}
```

```csharp
var text = new TextBlock("kirjasto", body, HAlign.Justify) { Hyphenator = new MyHyphenator() };
```

- Italic needs its own font file:
  `new FontFamily(regular, bold, Italic: italic, BoldItalic: boldItalic)`.
- `SpaceBefore` and `SpaceAfter` put space between paragraphs in a `Column`.
  Two neighbours' spaces do not add up: the larger one is used, and so is the
  column's `Spacing` when it is larger still. There is no space at the top or
  bottom of a column or a page.

```csharp
var heading = new TextBlock("Terms", body with { Bold = true }) { SpaceBefore = 12, SpaceAfter = 4 };
var para = new TextBlock("Delivered within two weeks.", body) { SpaceBefore = 6, SpaceAfter = 6 };
var content = new Column(para, heading, para);   // 12 pt above the heading, 6 pt below it
```

### Underline, strikethrough, superscript and subscript

They are part of the style, so they apply to a whole paragraph or to one span:

```csharp
var clause = new TextBlock([
    new("The buyer pays ", body),
    new("within 14 days", body with { Underline = true }),
    new(" within 30 days", body with { Strikethrough = true }),
    new(" for 12 m", body),
    new("2", body with { Position = TextPosition.Superscript }),
    new(".", body)]);
```

The lines take their place and weight from the font. A superscript or subscript
is smaller and moved off the baseline; the line keeps its height.

### Links

A span with a `Link` opens the address when clicked. The link covers exactly the
span's text, on every line it wraps to:

```csharp
var link = body with { Underline = true, Ink = Color.FromHex("#0044cc") };
var footer = new TextBlock([
    new("Questions? See ", body),
    new TextSpan("example.com/help", link) { Link = new Uri("https://example.com/help") },
    new(" or write to ", body),
    new TextSpan("info@example.com", link) { Link = new Uri("mailto:info@example.com") }]);
```

Links are allowed in PDF/A documents too. In a tagged document a link says its
text, or its `LinkDescription`. `HeadingLevel` and `Language` on a `TextBlock`
tell a screen reader what the text is; see [[Accessibility]].

### Tab stops and leaders

Give a paragraph `TabStops`, and a tab character (`\t`) in its text moves to the
next stop to the right. With a left-aligned stop the text after the tab starts
at the stop; with a right-aligned one it ends there. A leader is text repeated
across the gap. A table of contents line:

```csharp
// A stop past the right edge sits at the edge.
TabStop[] stops = [new TabStop(double.MaxValue, TabAlign.Right, ".")];
var contents = new Column(
    new TextBlock("1 Terms of delivery\t3", body) { TabStops = stops },
    new TextBlock("2 Prices and payment\t12", body) { TabStops = stops });

var signature = new TextBlock([new("Signature: ", body), new("\t", body with { Underline = true })])
    { TabStops = [new TabStop(Unit.Mm(80))] };
```

- Positions are in points from the paragraph's left edge. A stop past the right
  edge sits at the edge.
- The dots of leaders on different lines stand under each other.
- A tab with no stop to its right is a space. A line with a tab is set from the
  left edge, whatever the paragraph's alignment.
- A paragraph with no tab stops does not handle tabs: the tab is drawn like any
  character the font has no glyph for, as an empty box.

### Lines kept together at a page break

`MinLinesAtBreak` is the fewest lines of a paragraph that may stand at the bottom
of a page or at the top of the next. With 2, no page ends with a paragraph's
first line alone or starts with its last line alone, and a paragraph of two or
three lines moves whole:

```csharp
var para = new TextBlock("Long terms of delivery …", body, HAlign.Justify) { MinLinesAtBreak = 2 };
```

The default is 1: a paragraph splits after any line.

### Arabic and Hebrew

`Direction = TextDirection.RightToLeft` on the `FlowDocument` sets paragraphs,
tables, rows and lists from right to left; see
[[Right-to-left text|Right-to-Left-Text]].

### Kerning and ligatures

A style can ask for the font's pair kerning ("AV", "To") and its standard
ligatures ("fi", "fl"):

```csharp
var fine = body with { Kerning = true, Ligatures = true };
var heading = new TextBlock("AVATAR Tooling", fine with { Size = 24 });
```

- Both are off by default, because they change the width of text and with it
  where lines break.
- Kerning comes from the font's GPOS table (`kern` feature) or, in a font
  without one, its `kern` table. Ligatures come from the GSUB table (`liga`
  feature). A font with neither draws as before.
- A ligature still searches and copies as its letters.
- Kerning is not applied between a letter and a space.
- The canvas (`PdfCanvas.Text`, `PdfFont.Width`) never kerns.

### Spaces kept as written

A paragraph makes one space of a run of spaces. A card terminal's receipt, or
any text laid out in columns with spaces, needs them all:

```csharp
// mono: a style in a fixed-pitch font
var slip = new TextBlock("OSTO          125,50 EUR", mono) { KeepSpaces = true };
```

- Every space takes its width, also at the start of a line. Use a fixed-pitch
  font for columns that line up.
- A run of spaces stays with the word before it, and a line may wrap after the
  run. Spaces that would reach past the right edge there are left out, and
  the spaces at the end of a wrapped line do not count when the line is
  centred, set right or justified.
- They are ordinary spaces in the file, so extracted text has them.

## Numbers and money

`NumberStyle` writes a number the way its readers expect, and the same on every
machine: it does not read the system's cultures, which differ between computers
and can be missing in a container.

<!-- snippet: layout-numbers -->
```csharp
NumberStyle fi = NumberStyle.Finnish;
string total = fi.Money(1234.5m);             // 1 234,50 €
string quantity = fi.Number(2.500m, 0, 3);    // 2,5: from none to three decimals
string vat = fi.Percent(25.5m);               // 25,5 %

string inPounds = NumberStyle.English.Money(1234.5m, "£");              // £1,234.50
NumberStyle swiss = NumberStyle.English with { GroupSeparator = "’", Currency = "CHF" };

var prices = new Table([new TableColumn(Len.Star()),
    new TableColumn(Len.Auto(), HAlign.Right) { DecimalSeparator = fi.DecimalSeparator }]);
prices.AddRow(body, "Machining", fi.Number(258));
```

- Ready styles: `Finnish`, `Swedish`, `Norwegian`, `Danish`, `Estonian`,
  `German` and `English`. Change one with `with`, or make your own.
- The program chooses the style. `PdfDocument.Language` changes no numbers.
- An amount is never split at the end of a line, and halves round away from zero
  (`Rounding`).
- A negative number has a real minus sign (U+2212). For a font that lacks it, or
  a program that reads the text, use `with { NegativeSign = "-" }`.
- `Percent(25.5m)` is 25,5 %: the number is not multiplied by a hundred.

## Lists

Bulleted, numbered and lettered lists with hanging indents. An item that is
itself a list is a nested list:

```csharp
var steps = new ListBlock(body, ListMarker.Number)
    .Add("Check the parts")
    .Add("Book the time");

var nested = new ListBlock(body, ListMarker.Bullet)
    .Add("Tools")
    .Add(new ListBlock(body, ListMarker.LowerLetter).Add("Wrench").Add("Gauge"));
```

The markers are `Bullet`, `Dash`, `Number`, `LowerLetter` and `None`.
`new ListBlock(body, ListMarker.Number, indent: 20) { Start = 4, Spacing = 3 }`
numbers from 4 with 3 points between the items; the indent is 14 points unless
you give one. `Align` aligns the items added as text.

## Tables

[[Tables]] has everything about tables: automatic column widths, numbers
lined up on the decimal separator, groups of rows with headers that follow
them over pages, totals carried forward, and finding out why a row moved. In
short:

A table's header repeats on every page the table reaches. Columns are a fixed
width, a share of what is left (`Len.Star()`) or the width of their content
(`Len.Auto()`):

```csharp
var bold = body with { Bold = true };
var table = new Table([
        new TableColumn(Len.Star()),
        new TableColumn(Len.Mm(20), HAlign.Right),
        new TableColumn(Len.Mm(30), HAlign.Right)])
    .SetHeader(bold, "Item", "Qty", "Amount");
table.HeaderRule = Color.Black;
table.RowRule = Color.Gray(0.85);

table.AddRow(body, "Machining", "2", "258,00");

// A cell can be any element: span columns, or give one cell its own fill.
table.AddRow(
    new TextBlock("Delivered to the Tampere site", body).SpanColumns(2),
    new TextBlock("0,00", body).CellFill(Color.Gray(0.95)));

// A row style: a background, rules, padding, and rows kept on the same page.
table.AddRow(new RowStyle(Background: Color.Gray(0.9), RuleAbove: Color.Black),
    new TextBlock("Total", bold), new TextBlock("", body), new TextBlock("258,00", bold));
```

The header row takes a `RowStyle` too. A background or a rule below that the
style leaves unset comes from the table's `HeaderBackground` and `HeaderRule`:

```csharp
var roomy = new Table([new TableColumn(Len.Star())]) { HeaderBackground = Color.Gray(0.95) };
roomy.SetHeader(new RowStyle(PaddingTop: 4, PaddingBottom: 4), new TextBlock("Item", bold));
```

### Rows that span, and where short cells sit

`SpanRows` makes a cell cover its own row and the ones below it; those rows
leave the cell's columns out. Rows joined this way stay on one page, and a
rule between them stops at the cell:

```csharp
var grid = new Table([
    new TableColumn(Len.Mm(30)), new TableColumn(Len.Star()), new TableColumn(Len.Mm(30))])
{
    RowRule = Color.Gray(0.7),
    VerticalAlign = VAlign.Middle,       // Top is the default; Bottom is the third
};
grid.AddRow(new TextBlock("Payee", body).SpanRows(2),
    new TextBlock("Konepaja Oy", body), new TextBlock("1187", body));
// Two cells: the first column is covered.
grid.AddRow(new TextBlock("Teollisuustie 1", body), new TextBlock("", body));
grid.AddRow(new RowStyle { VerticalAlign = VAlign.Bottom },
    new TextBlock("Note", body), new TextBlock("One\nTwo", body).SpanColumns(2));
```

`VerticalAlign` on the table places every cell that is shorter than its row;
a `RowStyle` overrides it for one row. `SpanRows` and `SpanColumns` combine on
one cell, in either order.

### Rows taller than a page

A row that does not fit in what is left of a page moves to the next page
whole. A row taller than an empty page, such as a work order line with a
long description, splits between the lines of its cells where it stands and
continues on the next page under the repeated header. Each cell goes on where
it stopped, and a cell that is done stays empty.

### A footer row, and a total carried forward

`Footer` builds a row for the bottom of each page's part of the table, and
`Opening` one for the top, under the header. Both get a `TablePart` and
return the cells, or `null` for no row:

```csharp
decimal[] amounts = [120.00m, 80.50m, 57.50m];
var statement = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
    .SetHeader(bold, "Entry", "Amount");
foreach (decimal amount in amounts)
    statement.AddRow(body, "Payment", amount.ToString("0.00", CultureInfo.InvariantCulture));

string Sum(int rows) => amounts.Take(rows).Sum().ToString("0.00", CultureInfo.InvariantCulture);
statement.Footer = part => part.IsLast
    ? [new TextBlock("Total", bold), new TextBlock(Sum(part.RowsThrough), bold, HAlign.Right)]
    : [new TextBlock("Carried forward", body), new TextBlock(Sum(part.RowsThrough), body, HAlign.Right)];
statement.Opening = part => part.IsFirst
    ? null
    : [new TextBlock("Brought forward", body), new TextBlock(Sum(part.RowsBefore), body, HAlign.Right)];
statement.FooterStyle = new RowStyle(RuleAbove: Color.Black);
```

`RowsThrough` is the number of rows that have started by the end of the part
and `RowsBefore` the number that started on earlier parts, so the total
carried forward on one page is the total brought forward on the next. The
functions are called more than once for a part, the first time before its
rows are known: a footer's height may depend on `IsLast` but not on
`RowsThrough`, and an opening row's height may depend on `RowsBefore` only.

## Rows, columns and boxes

`Column` stacks elements, `Row` puts them side by side, and the extension
methods wrap an element in padding, a background or a border:

```csharp
var address = new Column(
    new TextBlock("Konepaja Oy", body with { Bold = true }),
    new TextBlock("Teollisuustie 1", body)) { Spacing = 2 };

var top = new Row { Spacing = 12 }
    .Add(Len.Star(), address)
    .Add(Len.Mm(60), new TextBlock("Invoice 1187", body, HAlign.Right));

var note = new TextBlock("Payment within 14 days.", body)
    .Padding(6)
    .Background(Color.Gray(0.95));

var content = new Column(top, new Spacer(12), new Rule(Color.Black), note) { Spacing = 6 };
```

A row does not split across pages: when it does not fit, it moves to the next
page whole, and only one taller than an empty page breaks. A column splits between and inside its children. Cells shorter
than the row sit at its top; `new Row { VerticalAlign = VAlign.Middle }` or
`VAlign.Bottom` moves them.

A box's background and border can have rounded corners: give the modifiers a
radius in points, or set `CornerRadius` on a `Box` that has both:

```csharp
var rounded = new TextBlock("Total 258,00", body)
    .Padding(6).Background(Color.Gray(0.95), cornerRadius: 4);

var framed = new Box(new TextBlock("Total 258,00", body))
{
    Left = 6, Top = 6, Right = 6, Bottom = 6,
    Background = Color.Gray(0.95), BorderColor = Color.Gray(0.6), CornerRadius = 4,
};
```

### A box with a least height

`MinHeight` makes a box at least so tall, with the content at the top, in the
middle or at the bottom:

```csharp
var header = new TextBlock("Annual report", body).MinHeight(Unit.Mm(18));
var stamp = new Box(new TextBlock("Received", body))
{
    MinHeight = 60, VerticalAlign = VAlign.Bottom, Left = 6, Bottom = 6, BorderColor = Color.Black,
};
```

- The height includes the padding. Content that needs more makes the box
  taller; nothing is clipped.
- A box whose least height does not fit on what is left of the page moves to
  the next page whole. The parts of a box whose content splits are as tall as
  their content.

### Space around any element

`SpaceBefore` and `SpaceAfter` belong to a paragraph. `Space(before, after)`
gives the same to anything else a `Column` or a list stacks:

```csharp
var content = new Column(
    new TextBlock("Terms", body with { Bold = true }).KeepWithNext().Space(12, 4),
    new ListBlock(body).Add("Delivered within two weeks").Add("Paid within 14 days").Space(0, 8),
    new Rule(Color.Black).Space(6, 6),
    new TextBlock("Signed", body));
```

Two neighbours' spaces do not add up: the largest of the two and the column's
`Spacing` is used. None is left at the top or the bottom of a column or a page,
where a `Spacer` would leave its own. Around a paragraph, `Space` takes the
place of the paragraph's own two spaces.

## Keeping things together, and breaking pages

```csharp
// Not left alone at a page's end:
var heading = new TextBlock("Terms", body with { Bold = true }).KeepWithNext();
// Moves whole to the next page:
var block = new Column(new TextBlock("Signed", body), new Spacer(30)).KeepTogether();
var content = new Column(heading, block, new PageBreak(), new TextBlock("Appendix", body));
```

`KeepWithNext` looks past white space such as a `Spacer` to the next element
with content, and the space moves to the next page with the heading. A kept
element that can split, such as a paragraph of several lines, stays on the page
except for its last line, which goes on with the next element.

Keeping is a wish, and a page is a fact. When what you asked to keep cannot
fit on an empty page, `FlowDocument` gives the keep up instead of failing, as
little as it has to:

- A heading kept with a block that cannot share a page with it stays where it
  is, and the block starts the next page.
- A `KeepTogether`, a `Row` or a table row taller than a page breaks where it
  can, starting where it stands. Keeps inside it still hold.
- A paragraph whose `MinLinesAtBreak` no page can satisfy breaks anyway.

Only what cannot break at all still throws `InvalidOperationException`: an
image, a `Custom` element or one line of text taller than the page. No empty
page is left behind either way, and white space alone never takes a page.

## Images and barcodes in the flow

```csharp
PdfImage logo = PdfImage.Load(File.ReadAllBytes("logo.png"));
var content = new Column(
    new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20)),
    new BarcodeBox(new Code128(), "A-1187", width: 150, height: 36));
```

An `ImageBox` shows the whole picture by default; `Fit = ImageFit.Cover`
fills its box and cuts off the overflow, and `Crop` cuts the sides away
first. More in [[Fonts Images Barcodes]].

## Form fields in the flow

`TextField`, `CheckBoxField`, `RadioButtonField`, `ComboBoxField`, `ListBoxField`
and `SignatureField` are elements too, each with its `Label`:

```csharp
var contact = new Row { Spacing = 12 }
    .Add(Len.Star(), new TextField("name") { Label = new TextBlock("Name", body) })
    .Add(Len.Star(), new TextField("phone") { Label = new TextBlock("Phone", body) });
```

More in [[Forms]].

## When you need exact positions: the canvas

Every page has a canvas with its origin at the top-left corner, y down, in
points. Use it for forms where every mark has its place:

```csharp
var doc = new PdfDocument();
PdfFont font = doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf"));
PdfPage page = doc.AddPage(PageSize.A4);

page.Canvas.Text(font, 12, Unit.Mm(20), Unit.Mm(30), "Exactly here");
page.Canvas.TextRight(font, 12, Unit.Mm(190), Unit.Mm(30), "258,00");
page.Canvas.TextCentered(font, 12, Unit.Mm(105), Unit.Mm(30), "In the middle");
page.Canvas.SetStrokeColor(Color.Gray(0.5));
page.Canvas.Line(Unit.Mm(20), Unit.Mm(34), Unit.Mm(190), Unit.Mm(34));
page.Canvas.Barcode(new Code128().Encode("A-1187"), Unit.Mm(20), Unit.Mm(40), 150, 36);
page.AddLink(Unit.Mm(20), Unit.Mm(60), 100, 14, new Uri("https://example.com"));
```

Canvas text is placed by its baseline. To place it by its top edge, pass
`TextAnchor.Top` to `Text`, `TextRight` or `TextCentered`:
`canvas.Text(font, 10, x, y, "Payee", TextAnchor.Top)`.

`ClipRect` limits what is drawn until `Restore`, `SetOpacity` makes it
translucent, and `page.AddLink(x, y, width, height, otherPage)` links to a page
of the same document.

### Shapes, paths and dashed lines

Rectangles, rounded rectangles, ellipses and polygons are filled in the fill
colour or outlined in the stroke colour:

```csharp
PdfCanvas c = page.Canvas;
c.SetFillColor(Color.Gray(0.95));
c.FillRoundedRect(Unit.Mm(120), Unit.Mm(50), Unit.Mm(70), Unit.Mm(14), radius: 4);   // behind a total
c.StrokeEllipse(100, 300, 40, 40);                         // a circle: an ellipse in a square
c.FillPolygon((200, 300), (240, 300), (220, 270));         // a triangle
```

Anything else is a path: start with `MoveTo`, add `LineTo` and `CurveTo` (a
cubic Bezier curve), close a shape with `ClosePath`, then paint it with `Fill`,
`Stroke` or `FillAndStroke`. The path is used up when it is painted. A line
chart is one path:

```csharp
double[] sales = [12, 18, 15, 24, 30];
c.SetStrokeColor(Color.FromHex("#1f5eff"));
c.SetLineWidth(1.5);
c.SetLineJoin(LineJoin.Round);
c.MoveTo(100, 500 - sales[0] * 3);
for (int i = 1; i < sales.Length; i++) c.LineTo(100 + i * 40, 500 - sales[i] * 3);
c.Stroke();
```

`SetDash` makes lines dashed: the lengths of a dash and of the gap after it,
in points. `SetLineCap` shapes the ends of lines and dashes, `SetLineJoin` the
corners. Call `SetDash()` with no lengths for a solid line again, or keep the
change between `Save` and `Restore`:

```csharp
c.Save();
c.SetDash(3, 2);                                           // "cut here"
c.Line(0, Unit.Mm(195), PageSize.A4.Width, Unit.Mm(195));
c.Restore();
```

Inside a flow, `Custom` reserves a fixed height and hands you the canvas and the
area's position and width:

```csharp
var signatureLine = new Custom(40, (canvas, x, y, width) =>
    canvas.Line(x, y + 30, x + width / 2, y + 30));
```

The other way round, `DrawOn` draws one element at a place on a page you draw by
hand: a table in the corner of a drawing, a paragraph on a label. It returns the
height the element took, so the next one can go below it. An element that does
not fit in the width and height given throws `InvalidOperationException` and
nothing is drawn:

```csharp
double used = partsList.DrawOn(page.Canvas, x: 40, y: 500, width: 300);
var note = new TextBlock("Weights without packing.", small);
note.DrawOn(page.Canvas, 40, 506 + used, 300, height: 40);
```

## How fast is it

A 50 000-row table lays out to 1 021 pages in about 1.2 s and 1.5 MB on a
two-core cloud VM. The three-page sample invoice renders in about 5 ms at
roughly 100 kB including the logo and two subset fonts.
