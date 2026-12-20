# Fonts, images and barcodes

## Fonts

Fonts are loaded from bytes you pass in; Arkki never looks for system fonts.

- **TrueType** fonts (.ttf) are embedded as subsets of the glyphs used.
- **OpenType fonts with CFF outlines** (.otf) are embedded whole.
- A `TrueTypeFont` is parsed once and can be shared by any number of documents
  and threads.

```csharp
TrueTypeFont face = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
Console.WriteLine($"{face.PostScriptName}: {face.GlyphCount} glyphs, has ä {face.HasGlyph('ä')}");

var doc = new PdfDocument();
PdfFont font = doc.AddFont(face);
double width = font.Width("Order 1187", 12);   // in points at 12 pt
```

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
style's font nor any fallback family has. `TrueTypeFont.HasGlyph` tells you
before you draw.

### Kerning and ligatures

Pair kerning and standard ligatures are options of a `TextStyle`, off by
default; see [[Layout]]. `PdfFont.Width` and `PdfCanvas.Text` never apply them.

### Scripts

Text is set left to right, one character at a time: Latin, Greek and Cyrillic.
Right-to-left and complex-script shaping (Arabic, Indic) are not included, and
fallback families do not change that.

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

## A PDF page as a graphic

A letterhead kept as a PDF, or a logo that exists only as vector art, goes in
as a `PdfGraphic`: one page of a PDF file, drawn like an image but still
vector, so it stays sharp at any size. This is how vector art gets into a
document; export an SVG to PDF with the drawing program first.

```csharp
PdfGraphic letterhead = PdfGraphic.Load(File.ReadAllBytes("letterhead.pdf"));            // the first page
PdfGraphic logo = PdfGraphic.Load(File.ReadAllBytes("brand.pdf"), pageIndex: 2);         // another page
PdfGraphic secret = PdfGraphic.Load(File.ReadAllBytes("locked.pdf"), 0, password: "open");
Console.WriteLine($"{logo.Width} × {logo.Height} points");

// On the canvas, into a rectangle:
var doc = new PdfDocument();
PdfPage page = doc.AddPage();
page.Canvas.Graphic(logo, Unit.Mm(20), Unit.Mm(20), Unit.Mm(40), Unit.Mm(40) * logo.Height / logo.Width);

// In the flow, scaled to fit a box, like an image:
var inFlow = new ImageBox(logo, maxWidth: Unit.Mm(40), maxHeight: Unit.Mm(20));

// Under every page of a flow document:
var flow = new FlowDocument
{
    PageBackground = (canvas, context) => canvas.Graphic(letterhead, 0, 0, PageSize.A4.Width, PageSize.A4.Height),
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
- PDF/A-3b mode refuses a page graphic, as it refuses imported pages: Arkki
  cannot vouch for what another file's page holds.
- `Canvas.Graphic` fills the rectangle you give; keep the proportions of
  `Width` and `Height` unless you mean to stretch it.

## Barcodes

Code 128, EAN-13 and QR code are drawn as vector rectangles, so they stay sharp
at any size.

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.Canvas.Barcode(new Code128().Encode("A-1187"), x: 50, y: 50, width: 150, height: 36);
page.Canvas.Barcode(new Ean13().Encode(Ean13.WithCheckDigit("640123456789")), x: 50, y: 110, width: 110, height: 60);
page.Canvas.Barcode(new QrCode(QrErrorCorrection.M).Encode("https://example.com"), x: 50, y: 190, width: 80, height: 80);

// In the flow:
var inFlow = new BarcodeBox(new QrCode(), "https://example.com", width: 80, height: 80, HAlign.Center);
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
