# Fonts, images and barcodes

What a page is made of besides text and lines: the fonts it is written in, pictures,
pages of other PDFs, and barcodes.

<!-- contents: full -->
- [Fonts](#fonts)
  - [Subsets of .otf fonts](#subsets-of-otf-fonts)
  - [Families: bold and italic](#families-bold-and-italic)
  - [Fallback families](#fallback-families)
  - [A character no font has](#a-character-no-font-has)
  - [Kerning and ligatures](#kerning-and-ligatures)
  - [Scripts](#scripts)
- [Images](#images)
  - [Fitting a picture into a frame](#fitting-a-picture-into-a-frame)
  - [A frame that keeps its shape](#a-frame-that-keeps-its-shape)
  - [Large pictures, and photos on their side](#large-pictures-and-photos-on-their-side)
  - [Pictures for a screen reader](#pictures-for-a-screen-reader)
- [A PDF page as a graphic](#a-pdf-page-as-a-graphic)
- [An SVG file as a graphic](#an-svg-file-as-a-graphic)
- [Barcodes](#barcodes)
  - [Data Matrix](#data-matrix)
  - [PDF417](#pdf417)
  - [ITF-14](#itf-14)
  - [Another symbology](#another-symbology)
- [Size](#size)

## Fonts

Fonts are loaded from bytes you pass in; Arkki never looks for system fonts.

- **TrueType** fonts (.ttf) are embedded as subsets of the glyphs used.
- **OpenType fonts with CFF outlines** (.otf) are embedded whole, unless you
  ask for a subset; see below.
- A `TrueTypeFont` is parsed once and can be shared by any number of documents
  and threads.

```csharp
TrueTypeFont face = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
Console.WriteLine($"{face.PostScriptName}: {face.GlyphCount} glyphs, has ä {face.HasGlyph('ä')}");

var doc = new PdfDocument();
PdfFont font = doc.AddFont(face);
double width = font.Width("Order 1187", 12);   // in points at 12 pt
```

### Subsets of .otf fonts

A font with CFF outlines is written as a TrueType font is: only the glyphs the
document draws. Whole, it is several hundred kilobytes for a Latin font and
megabytes for a Japanese one; `SubsetCffFonts = false` writes it whole, for a
file whose text someone will edit in another program. (Until 1.4.0 that was the
default.)

```csharp
var doc = new PdfDocument();                       // SubsetCffFonts is true
PdfFont font = doc.AddFont(File.ReadAllBytes("SourceSans3-Regular.otf"));
doc.AddPage().Canvas.Text(font, 12, 40, 60, "Order 1187");
```

- The pages look the same and their text is the same; the font program gets
  smaller. One line in Source Sans 3 is a file of 9 kB instead of 203 kB.
- PDF/A documents always have subsets, whatever the switch says.
- So does a CID-keyed font whose character ids are not its glyph numbers
  (many cut-down Chinese, Japanese and Korean fonts): embedded whole, some
  viewers would draw wrong characters from it.
- A font whose outlines cannot be read, or that makes accented letters in an
  old way, is embedded whole. In PDF/A saving then throws.
- Variable fonts with CFF2 outlines and font collections (.ttc) are not
  supported.

### Families: bold and italic

Each weight and slant is its own font file: a family needs a regular and a
bold font, and italic needs its own font file too.

```csharp
var doc = new PdfDocument();
PdfFont regular = doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf"));
PdfFont bold = doc.AddFont(File.ReadAllBytes("Inter-Bold.ttf"));
PdfFont italic = doc.AddFont(File.ReadAllBytes("Inter-Italic.ttf"));
PdfFont boldItalic = doc.AddFont(File.ReadAllBytes("Inter-BoldItalic.ttf"));

var fonts = new FontFamily(regular, bold, Italic: italic, BoldItalic: boldItalic);
var body = new TextStyle(fonts, 10);
var emphasis = body with { Italic = true };
```

### Fallback families

A text font rarely has every character a document meets: a customer's name in
Cyrillic or Greek, a check mark, an arrow. A family can name other families to
try, in order, for a character its own font lacks:

```csharp
var doc = new PdfDocument();
PdfFont regular = doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf"));
PdfFont bold = doc.AddFont(File.ReadAllBytes("Inter-Bold.ttf"));
PdfFont symbols = doc.AddFont(File.ReadAllBytes("NotoSansSymbols2-Regular.ttf"));

var fonts = new FontFamily(regular, bold) { Fallbacks = [new FontFamily(symbols, symbols)] };
var body = new TextStyle(fonts, 10);
var done = new TextBlock("Delivered ✓", body);   // the check mark comes from the symbol font
```

- The choice is made character by character, in the layout engine: `TextBlock`,
  tables and list markers. The canvas draws with the one font you pass it.
- The fallback face has the style's weight and slant, so a bold name is bold.
- Only the families listed are tried, not their own fallbacks.
- Only the fonts that end up drawing something are embedded.

### A character no font has

By default a character without a glyph is drawn as the font's empty box. To
find out instead, at the call that draws it:

```csharp
var doc = new PdfDocument { ThrowOnMissingGlyph = true };
PdfFont font = doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf"));
try { doc.AddPage().Canvas.Text(font, 12, 50, 50, "Delivered ✓"); }
catch (ArgumentException e) { Console.WriteLine(e.Message); }   // names the character and the font
```

In the layout engine the exception comes only for a character that neither the
style's font nor any fallback family has. `TrueTypeFont.HasGlyph` and
`TrueTypeFont.MissingCharacters` tell you before you draw,
`FontFamily.Coverage` which letters a fallback family would draw, and
`PdfDocument.FontUsage` what each font drew and lacked afterwards. See
[[Diagnostics]].

### Kerning and ligatures

Pair kerning and standard ligatures are options of a `TextStyle`, off by
default; see [[Layout]]. `PdfFont.Width` and `PdfCanvas.Text` never apply them.

### Scripts

Latin, Greek, Cyrillic, Arabic and Hebrew. For Arabic and Hebrew see
[[Right-to-left text|Right-to-Left-Text]]. Indic scripts are not shaped.

## Images

PNG and JPEG. A PNG's transparency becomes a soft mask, and PNGs are stored in
the cheapest lossless form; interlaced PNGs are read too. An image used many
times is embedded once.

```csharp
PdfImage logo = PdfImage.Load(File.ReadAllBytes("logo.png"));
Console.WriteLine($"{logo.Width} × {logo.Height} pixels");

// On the canvas, at an exact place and size:
var doc = new PdfDocument();
PdfPage page = doc.AddPage();
page.Canvas.Image(logo, Unit.Mm(20), Unit.Mm(20), Unit.Mm(40), Unit.Mm(15));

// In the flow, scaled to fit a box:
var inFlow = new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20), HAlign.Right);
```

### Fitting a picture into a frame

An `ImageBox` keeps the picture's shape. By default it shows all of it, as
large as fits in the box (`ImageFit.Contain`). `ImageFit.Cover` fills the
box exactly instead, centred, and cuts off what reaches past it; `Crop` cuts
fractions off each side of the picture first:

<!-- snippet: images-fit -->
```csharp
// A passport-style portrait: the frame is filled exactly, the photo centred and cut to it.
var portrait = new ImageBox(photo, Unit.Mm(30), Unit.Mm(40)) { Fit = ImageFit.Cover };

// A product shot without its white margins: a tenth off each side, then fitted whole.
var product = new ImageBox(photo, Unit.Mm(60), Unit.Mm(60), HAlign.Center)
{
    Crop = new ImageCrop(0.1, 0.1, 0.1, 0.1),
};
```

- The crop fractions apply to the picture as it is shown, after a JPEG's
  EXIF orientation has turned it upright, and leave part of it: left plus
  right, and top plus bottom, stay below 1.
- A cover box is as wide as the room allows, up to `maxWidth`, and exactly
  `maxHeight` tall.
- Nothing is re-encoded: the whole image is embedded once and clipped where it
  is drawn. To make a file smaller, shrink the picture as you load it (below).
- Both work for a page graphic (`PdfGraphic`) as well, and in templates
  (`"fit": "cover"`, `"crop": [0.1, 0, 0.1, 0]`).

### A frame that keeps its shape

A cover box keeps its height while its width follows the column, so its shape
changes with the column. `AspectRatio`, the width divided by the height, makes
the height follow the width instead. `Anchor` says which part of the picture
stays when it is cut, or where the picture stands when its frame is larger:

<!-- snippet: images-frame -->
```csharp
// A portrait in a column of any width: always three to four, cut at the bottom and never at the top.
var portrait = new ImageBox(photo, maxWidth: Unit.Mm(60), maxHeight: Unit.Mm(80))
{
    Fit = ImageFit.Cover,
    AspectRatio = 3.0 / 4,
    Anchor = new ImageAnchor(HAlign.Center, VAlign.Top),
};
```

The steps always come in the same order: **crop** the picture, **fit** what is
left to the frame, **anchor** it there, and **clip** what is not to be seen.
Every combination:

| `Fit` | `AspectRatio` | The frame | What is seen, and what `Anchor` does |
|---|---|---|---|
| `Contain` | none | As large as the picture gets within `maxWidth` and `maxHeight` | All of the picture; the frame is its size, so `Anchor` changes nothing |
| `Contain` | set | The largest of that shape within the room, `maxWidth` and `maxHeight` | All of the picture; `Anchor` places it in the room left on two sides |
| `Cover` | none | As wide as the room allows up to `maxWidth`, exactly `maxHeight` tall | The frame filled; `Anchor` picks the part that is kept |
| `Cover` | set | The largest of that shape within the room, `maxWidth` and `maxHeight` | The frame filled; `Anchor` picks the part that is kept |

With a `Crop`, read "the picture" in each row as what the crop leaves of it: the
sides cut away are never seen, not even in the room beside a contained picture.

- `Anchor` is the middle by default. Two alignments, two names: the box's
  alignment (`HAlign.Right` in the constructor, `"align"` in a template) says
  where the frame sits in the column, `Anchor` where the picture sits in the
  frame.
- Where the frame sits in a taller row is up to the row: `Row.VerticalAlign`,
  or a table's.
- In a template: `"aspectRatio": 0.75, "anchor": ["center", "top"]`.

### Large pictures, and photos on their side

A PNG that is larger than it prints can be shrunk as it is loaded. Pick the
limits from the printed size: a 60 mm wide logo needs about 710 pixels at
300 dpi.

```csharp
PdfImage small = PdfImage.Load(File.ReadAllBytes("photo.png"), maxPixelWidth: 710, maxPixelHeight: 710);
```

JPEG data is never re-encoded, so a JPEG keeps its size.

A photo from a phone or a camera is often stored on its side, with a note in
its EXIF data on how to turn it. Arkki draws such a JPEG upright, the way
viewers show it, and `Width` and `Height` report the picture as shown.

### Pictures for a screen reader

In a tagged document give an `ImageBox` or a `BarcodeBox` an `Alt` text, or mark
it `Decorative`; see [[Accessibility]].

## A PDF page as a graphic

A letterhead kept as a PDF, or a logo that exists only as vector art, goes in
as a `PdfGraphic`: one page of a PDF file, drawn like an image but still
vector, so it stays sharp at any size. An SVG file makes the same kind of
graphic; see [An SVG file as a graphic](#an-svg-file-as-a-graphic).

```csharp
PdfGraphic letterhead = PdfGraphic.Load(File.ReadAllBytes("letterhead.pdf"));  // the first page
PdfGraphic logo = PdfGraphic.Load(File.ReadAllBytes("brand.pdf"), pageIndex: 2);
PdfGraphic secret = PdfGraphic.Load(File.ReadAllBytes("locked.pdf"), 0, password: "open");
Console.WriteLine($"{logo.Width} × {logo.Height} points");

// On the canvas, into a rectangle:
var doc = new PdfDocument();
PdfPage page = doc.AddPage();
page.Canvas.Graphic(logo, Unit.Mm(20), Unit.Mm(20),
    Unit.Mm(40), Unit.Mm(40) * logo.Height / logo.Width);

// In the flow, scaled to fit a box, like an image:
var inFlow = new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20));

// Under every page of a flow document:
var flow = new FlowDocument
{
    PageBackground = (canvas, context) =>
        canvas.Graphic(letterhead, 0, 0, PageSize.A4.Width, PageSize.A4.Height),
    Content = inFlow,
};
```

- The page is shown the way a viewer shows it: turned by its rotation and cut
  to its crop box. `Width` and `Height` are that shown size in points.
- Like a `PdfImage`, a `PdfGraphic` is immutable: load it once at start-up and
  share it between documents and threads. A document stores the page's content,
  fonts and images once, however many pages draw it.
- The page's links, form fields and other annotations are not part of the
  picture.
- PDF/A and PDF/UA-1 refuse a graphic made of a PDF page, as they refuse imported pages: Arkki
  cannot vouch for what another file's page holds.
- `Canvas.Graphic` fills the rectangle you give; keep the proportions of
  `Width` and `Height` unless you mean to stretch it.

## An SVG file as a graphic

Logos, icons and charts often come as SVG. `PdfGraphic.FromSvg` takes the text
or the bytes of the file and gives a graphic that is used like any other: on the
canvas, in an `ImageBox`, in a template. It stays vector, and its text stays
text that can be searched and copied.

<!-- snippet: images-svg -->
```csharp
string svg = """
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 40">
      <circle cx="20" cy="20" r="16" fill="currentColor"/>
      <path d="M12 20l6 6 11-12" fill="none" stroke="white" stroke-width="4"/>
      <text x="44" y="26" font-family="Inter, sans-serif" font-size="18">Paid</text>
    </svg>
    """;
SvgOptions options = new SvgOptions { CurrentColor = Color.FromHex("#2E8B57") }
    .AddFont("Inter", TrueTypeFont.Load(fontFile));   // bold and italic faces can follow
PdfGraphic badge = PdfGraphic.FromSvg(svg, options);  // load once, share it

PdfPage page = doc.AddPage();
page.Canvas.Graphic(badge, 50, 50, badge.Width, badge.Height);
var inFlow = new ImageBox(badge, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20)) { Alt = "Paid" };
```

What is drawn:

- paths, rectangles, circles, ellipses, lines and polygons, with every kind of
  line end, corner and dash
- transformations, view boxes, `<use>`, `<symbol>`, nested `<svg>`, markers
- linear and radial gradients, also repeated and fading, and patterns
- clipping, masks and opacity
- text in the fonts you give, with `<tspan>`, anchors, spacing, underlines and
  `text-transform` to capitals or small letters
- style sheets whose selectors are types, classes, ids, `a b` and `a > b`
- PNG and JPEG pictures inside the file, in base64
- a background colour on the root element, as drawing programs write it

What is refused, with a `NotSupportedException` that names it and its line:
filters, blend modes, animation, scripts, HTML in `foreignObject`, text along a
path, vertical and right-to-left text, small capitals, a line over text, dashes
measured by a `pathLength`, `calc()`, and anything in another file.
Nothing is left out in silence, and no other file is ever opened. A damaged file
is an `InvalidDataException`.

- A pixel is 3/4 of a point, as in a browser. A file without a size has that of
  its view box.
- Text needs a font: add each family with `SvgOptions.AddFont`. The first one
  also stands in for families that were not added. A character none of them has
  is an `ArgumentException`, not an empty box.
- Rules inside `@media screen` and `@media all` count, and those for `print` or with states such as `:hover` do
  not. A rule under another condition, or with a selector of another kind (`[width]`, `:first-child`, `a + b`), is
  refused: left out, it would be missing from the drawing without a word.
- What only a viewer can decide is drawn one way: of a `<switch>` the branch that asks for no language, and
  nothing of what a click or a pointer would start.
- A graphic made of SVG can be used in PDF/A and PDF/UA-1 documents. As with any
  picture, a tagged document wants an `Alt` or `Decorative`.

## Barcodes

Barcodes are drawn as vector rectangles, so they stay sharp at any size.

| Symbology | Class | Text it takes |
|---|---|---|
| Code 128 | `Code128` | Printable ASCII; an even number of digits takes half the width |
| EAN-13 | `Ean13` | 12 digits, or 13 with the check digit |
| ITF-14 | `Itf14` | 13 digits of a GTIN-14, or 14 with the check digit |
| QR code | `QrCode` | Any text (UTF-8), error correction L to H |
| Data Matrix | `DataMatrix` | Latin-1 text, or a GS1 element string with `Gs1 = true` |
| PDF417 | `Pdf417` | Latin-1 text |

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.Canvas.Barcode(new Code128().Encode("A-1187"), x: 50, y: 50, width: 150, height: 36);
page.Canvas.Barcode(new Ean13().Encode(Ean13.WithCheckDigit("640123456789")),
    x: 50, y: 110, width: 110, height: 60);
page.Canvas.Barcode(new QrCode(QrErrorCorrection.M).Encode("https://example.com"),
    x: 50, y: 190, width: 80, height: 80);

// In the flow:
var inFlow = new BarcodeBox(new QrCode(), "https://example.com", width: 80, height: 80, HAlign.Center);
```

`Canvas.Barcode` draws the dark modules into the rectangle you give and leaves
the light margin around it to you: `BarcodeMatrix.QuietZone` says how many
modules a scanner needs. A `BarcodeBox` keeps that margin inside its size.

### Data Matrix

`DataMatrix` picks the smallest square symbol that holds the text, from 10 × 10
to 144 × 144 modules (ECC 200). Pairs of digits take half the room of other
characters. The text is stored as ISO 8859-1; a character outside it, such as
€, is an `ArgumentException`.

With `Gs1 = true` the text is a GS1 element string as it is written for people,
each application identifier in parentheses. The parentheses are not encoded:
the symbol starts with FNC1, and an element whose length its identifier does
not fix ends with FNC1 unless it is the last, so a scanner reports GS1 data.

```csharp
var pack = new BarcodeBox(new DataMatrix { Gs1 = true },
    "(01)09506000134352(17)271231(10)A1B2", width: 60, height: 60);
var part = new BarcodeBox(new DataMatrix(), "P/N 4471-B  S/N 000318", width: 50, height: 50);
```

An identifier with a predefined length, such as (01) or (17), must have a
value of exactly that length.

### PDF417

`Pdf417` packs runs of 13 or more digits as numbers, printable ASCII as text
and everything else as bytes (ISO 8859-1). Two things are chosen from the data
unless you set them:

- `ErrorCorrectionLevel`, 0 to 8. Unset, it is the level the standard
  recommends for the amount of data: 2 for short texts, up to 5 for long ones.
- `Columns`, 1 to 30 data columns. Unset, the symbol is about three times as
  wide as it is high. Set it when the label's width is given: the symbol is
  17 × columns + 69 modules wide and grows downwards.

```csharp
var carrier = new Pdf417 { Columns = 8 };
BarcodeMatrix symbol = carrier.Encode("Arkki Oy;Satamakatu 1;00160;Helsinki;FI;12,5 kg");
double module = 0.9;   // points: the width of the narrowest bar
var label = new BarcodeBox(symbol,
    (symbol.Columns + 2 * symbol.QuietZone) * module,
    (symbol.Rows + 2 * symbol.QuietZone) * module);
```

Each row of the symbol is three modules high in the matrix, the least a scanner
should be given, so a box with the matrix's proportions reads. A taller box
makes taller rows. A symbol holds at most 925 codewords of data: about 1 800
capital letters, 2 700 digits or 1 100 bytes.

### ITF-14

`Itf14` prints a GTIN-14 for a carton in Interleaved 2 of 5, with a bearer bar
along the top and the bottom. Give it 13 digits and it adds the check digit, or
14 and it checks it. Unlike the other symbologies, its matrix is the whole
symbol: the light margins are inside it and `QuietZone` is 0, so the rectangle
you give to `Canvas.Barcode` or `BarcodeBox` is everything that is printed.
Each bearer bar takes an eighth of the height.

```csharp
// GS1's full-size symbol is about 142 mm × 41 mm with its margins and bearer bars.
var carton = new BarcodeBox(new Itf14(), "0950600013435", Unit.Mm(142), Unit.Mm(41));
string digits = Itf14.WithCheckDigit("0950600013435");   // print these under the bars
```

### Another symbology

Implement `IBarcodeSymbology` to return a `BarcodeMatrix`, and it works with
`Canvas.Barcode` and `BarcodeBox` like the built-in ones:

```csharp
sealed class Stripes : IBarcodeSymbology
{
    public BarcodeMatrix Encode(string text)
    {
        var matrix = new BarcodeMatrix(columns: text.Length * 2, rows: 1, quietZone: 10);
        for (int i = 0; i < text.Length; i++) matrix[i * 2, 0] = true;   // a dark module
        return matrix;
    }
}
```

## Size

Fonts are subset, images are embedded once, and merging stores identical
objects once. The three-page sample invoice is roughly 100 kB including the
logo and two subset fonts.
