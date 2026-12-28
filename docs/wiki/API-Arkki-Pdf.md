# Arkki.Pdf

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [Color](#color-record-struct) | record struct | An RGB color with components in the 0..1 range. |
| [LineCap](#linecap-enum) | enum | How the ends of a stroked line, and of each dash, are drawn. |
| [LineJoin](#linejoin-enum) | enum | How the corner where two stroked segments of a path meet is drawn. |
| [NumberStyle](#numberstyle-record) | record | How numbers and amounts of money are written: `NumberStyle.Finnish.Money(1234.5m)` is 1 234,50 €. |
| [PageSize](#pagesize-static-class) | static class | Common paper sizes in points, portrait (width less than height). |
| [PdfAProfile](#pdfaprofile-enum) | enum | The kind of archival file [`PdfDocument.PdfA`](#pdfa) asks for: a part of the PDF/A standard (2 or 3) and a level of conformance in it. |
| [PdfAttachment](#pdfattachment-class) | class | A file embedded in the document, listed by viewers among its attachments: one added with [`PdfDocument.Attach`](#attach), or one found in a file that was read. |
| [PdfAttachmentRelationship](#pdfattachmentrelationship-enum) | enum | What an attached file is to the document it is attached to (the PDF's /AFRelationship). |
| [PdfBookmark](#pdfbookmark-class) | class | A bookmark of the document outline: a title that opens a page, with bookmarks of its own under it. |
| [PdfCanvas](#pdfcanvas-class) | class | Immediate-mode drawing surface for one page. |
| [PdfDocument](#pdfdocument-class) | class | A PDF document: built from scratch, or opened from an existing file to be stamped, filled, reordered or merged. |
| [PdfEncryption](#pdfencryption-class) | class | Password protection with AES-256 (PDF 2.0 standard security handler, revision 6). |
| [PdfFieldKind](#pdffieldkind-enum) | enum | The kind of a form field. |
| [PdfFont](#pdffont-class) | class | A font as used by one document. |
| [PdfFontUsage](#pdffontusage-class) | class | What one font of a document has drawn so far: the characters, the glyphs that will be embedded, and the characters it had no glyph for. |
| [PdfForm](#pdfform-class) | class | The form of a document: the fields of the pages it imported (see [`PdfDocument.Open(byte[], string)`](#open-1)) and the ones added with [`PdfPage.AddTextField`](#addtextfield), [`PdfPage.AddCheckBox`](#addcheckbox), [`PdfPage.AddRadioButton(string, string, double, double, double, bool, bool)`](#addradiobutton), [`PdfPage.AddComboBox`](#addcombobox), [`PdfPage.AddListBox`](#addlistbox) and [`PdfPage.AddSignatureField`](#addsignaturefield). |
| [PdfFormField](#pdfformfield-class) | class | A form field (AcroForm) by its fully qualified name, such as "customer.name". |
| [PdfGraphic](#pdfgraphic-class) | class | One page of an existing PDF, or an SVG file, as a picture: a letterhead kept as a PDF, or a logo that exists only as vector art. |
| [PdfHeaderScope](#pdfheaderscope-enum) | enum | What a header cell of a table heads. |
| [PdfImage](#pdfimage-class) | class | A raster image. |
| [PdfInfo](#pdfinfo-class) | class | The document's metadata (the information dictionary). |
| [PdfOutline](#pdfoutline-class) | class | The outline (bookmarks) viewers show beside the pages. |
| [PdfPage](#pdfpage-class) | class | One page of a [`PdfDocument`](#pdfdocument-class): a new page drawn with [`PdfPage.Canvas`](#canvas), or a page imported from another PDF, which can be drawn on too (stamping: whatever the canvas draws lies on top of the page's own content). |
| [PdfPasswordException](#pdfpasswordexception-class) | class | The password given does not open the encrypted document. |
| [PdfPermissions](#pdfpermissions-enum) | enum | What a reader of an encrypted document may do without the owner password. |
| [PdfRedactionAreaReport](#pdfredactionareareport-class) | class | What was removed for one marked area. |
| [PdfRedactionPlan](#pdfredactionplan-class) | class | What [`PdfRedactor.Redact`](#redact) removes: areas of pages, every place a text is written, and which items of the document to keep. |
| [PdfRedactionResult](#pdfredactionresult-class) | class | The redacted file and what was removed to make it. |
| [PdfRedactor](#pdfredactor-static-class) | static class | Secure redaction: removes what lies in marked areas of an existing file from the file itself, not only from view. |
| [PdfTag](#pdftag-enum) | enum | What a piece of a page is to someone who cannot see it, for [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag): the standard structure types of a tagged PDF that Arkki writes. |
| [PdfTagOptions](#pdftagoptions-class) | class | What a tag on the canvas says of its content beyond its kind: a description, a language, a text to read in its place, and for the cells of a table drawn by hand, what a header heads and how many rows and columns a cell takes. |
| [PdfXmpProperty](#pdfxmpproperty-class) | class | One property of a [`PdfXmpSchema`](#pdfxmpschema-class): a name and its text value. |
| [PdfXmpSchema](#pdfxmpschema-class) | class | Properties of your own in the document's XMP metadata: a namespace, the prefix its properties are written with, and the properties, each a name and a text value. |
| [SvgOptions](#svgoptions-class) | class | What [`PdfGraphic.FromSvg(string, SvgOptions)`](#fromsvg) needs besides the file: the fonts of its text, and the colour it leaves open. |
| [TextAnchor](#textanchor-enum) | enum | Which line of the text a [`PdfCanvas`](#pdfcanvas-class) text call's y coordinate gives. |
| [Unit](#unit-static-class) | static class | Unit conversions. |

## Color record struct

```csharp
public readonly record struct Color
```

An RGB color with components in the 0..1 range.

[All types](#types) · Members: [`B`](#b), [`G`](#g), [`R`](#r), [`Black`](#black), [`White`](#white), [`FromHex`](#fromhex), [`Gray`](#gray)

### Constructors

```csharp
Color(double R, double G, double B)
```

- `R`: Red, from 0 (none) to 1 (full).
- `G`: Green, from 0 (none) to 1 (full).
- `B`: Blue, from 0 (none) to 1 (full).

### Properties

#### `B`

```csharp
double B { get; init; }
```

Blue, from 0 (none) to 1 (full).

#### `G`

```csharp
double G { get; init; }
```

Green, from 0 (none) to 1 (full).

#### `R`

```csharp
double R { get; init; }
```

Red, from 0 (none) to 1 (full).

### Fields

#### `Black`

```csharp
static readonly Color Black
```

Black.

#### `White`

```csharp
static readonly Color White
```

White.

### Methods

#### `FromHex`

```csharp
static Color FromHex(string hex)
```

Parses "#RRGGBB" or "RRGGBB".

**Throws** `FormatException`: The text is not of that form.

#### `Gray`

```csharp
static Color Gray(double level)
```

A grey from 0 (black) to 1 (white).

## LineCap enum

```csharp
public enum LineCap
```

How the ends of a stroked line, and of each dash, are drawn.

| Value | Meaning |
|---|---|
| `Butt` | The line stops square at its end point. The default. |
| `Round` | A half circle around the end point, half the line width in radius. |
| `Square` | The line continues square for half its width past the end point. |

[All types](#types)

## LineJoin enum

```csharp
public enum LineJoin
```

How the corner where two stroked segments of a path meet is drawn.

| Value | Meaning |
|---|---|
| `Miter` | The outer edges continue until they meet in a point. The default. |
| `Round` | A circle around the corner point: a rounded corner. |
| `Bevel` | The corner is cut off straight. |

[All types](#types)

## NumberStyle record

```csharp
public sealed record NumberStyle
```

How numbers and amounts of money are written: `NumberStyle.Finnish.Money(1234.5m)` is 1 234,50 €. The rules are held here and not read from the culture data of the machine, so a document is the same wherever it is made, also in a container without that data. Arkki never picks a style: the program does. The ready ones can be changed with `with`.

Spaces inside a number, and before a currency or a percent sign, are no-break spaces, so nothing is split at the end of a line.

[All types](#types) · Members: [`Currency`](#currency), [`CurrencyFirst`](#currencyfirst), [`Danish`](#danish), [`DecimalSeparator`](#decimalseparator), [`English`](#english), [`Estonian`](#estonian), [`Finnish`](#finnish), [`German`](#german), [`GroupSeparator`](#groupseparator), [`NegativeSign`](#negativesign), [`Norwegian`](#norwegian), [`PercentSign`](#percentsign), [`Rounding`](#rounding), [`Swedish`](#swedish), [`Money`](#money), [`Number`](#number), [`Percent`](#percent)

### Properties

#### `Currency`

```csharp
string Currency { get; init; }
```

The currency [`NumberStyle.Money`](#money) writes unless it is given another: € by default.

#### `CurrencyFirst`

```csharp
bool CurrencyFirst { get; init; }
```

Whether the currency stands before the number. False by default.

#### `Danish`

```csharp
static NumberStyle Danish { get; }
```

1.234,50 kr. and 25,5 %.

#### `DecimalSeparator`

```csharp
char DecimalSeparator { get; init; }
```

What stands before the decimals: a comma by default. A table column lines up on it when it is given as [`TableColumn.DecimalSeparator`](API-Arkki-Pdf-Layout#decimalseparator).

#### `English`

```csharp
static NumberStyle English { get; }
```

€1,234.50 and 25.5%. For pounds or dollars set [`NumberStyle.Currency`](#currency), or give it to [`NumberStyle.Money`](#money).

#### `Estonian`

```csharp
static NumberStyle Estonian { get; }
```

1 234,50 € and 25,5%.

#### `Finnish`

```csharp
static NumberStyle Finnish { get; }
```

1 234,50 € and 25,5 %.

#### `German`

```csharp
static NumberStyle German { get; }
```

1.234,50 € and 25,5 %.

#### `GroupSeparator`

```csharp
string GroupSeparator { get; init; }
```

What stands between groups of three digits: a no-break space by default, "" for none.

#### `NegativeSign`

```csharp
string NegativeSign { get; init; }
```

What stands before a negative number: the minus sign (U+2212) by default. Set "-" for a font without it, or for a program that reads the text.

#### `Norwegian`

```csharp
static NumberStyle Norwegian { get; }
```

kr 1 234,50 and 25,5 %.

#### `PercentSign`

```csharp
string PercentSign { get; init; }
```

What follows a percentage, with its space when it has one: a no-break space and % by default.

#### `Rounding`

```csharp
MidpointRounding Rounding { get; init; }
```

Which way a number exactly halfway is rounded: away from zero by default, as invoices do (0.125 is 0.13).

#### `Swedish`

```csharp
static NumberStyle Swedish { get; }
```

1 234,50 kr and 25,5 %.

### Methods

#### `Money`

```csharp
string Money(decimal value, string? currency = null, int decimals = 2)
```

An amount with its currency: 1 234,50 €, €1,234.50, kr 1 234,50. A currency placed first that ends in a letter gets a space after it, and one placed last always gets one before it. "" writes the number alone.

- `value`: The amount.
- `currency`: A symbol or a code, such as "£" or "USD"; [`NumberStyle.Currency`](#currency) when null.
- `decimals`: How many decimals: 0 for whole crowns or yen.

**Throws** `ArgumentOutOfRangeException`: `decimals` is not 0 to 28.

#### `Number`

```csharp
string Number(decimal value, int decimals = 2)
```

A number rounded to `decimals` decimals, always written out: 1 234,50.

**Throws** `ArgumentOutOfRangeException`: `decimals` is not 0 to 28.

```csharp
string Number(decimal value, int minDecimals, int maxDecimals)
```

A number rounded to `maxDecimals` decimals, without the zeros at its end past `minDecimals`: with 0 and 3, a quantity of 2.500 is 2,5 and one of 3 is 3.

**Throws** `ArgumentOutOfRangeException`: A count is not 0 to 28, or the largest is below the smallest.

#### `Percent`

```csharp
string Percent(decimal value, int minDecimals = 0, int maxDecimals = 2)
```

A percentage: 25.5 is 25,5 %. The number is written as it is and not multiplied by a hundred.

- `value`: The percentage.
- `minDecimals`: The fewest decimals.
- `maxDecimals`: The most decimals; zeros at the end are left out down to `minDecimals`.

**Throws** `ArgumentOutOfRangeException`: A count is not 0 to 28, or the largest is below the smallest.

## PageSize static class

```csharp
public static class PageSize
```

Common paper sizes in points, portrait (width less than height). [`PageSize.Landscape`](#landscape) turns one on its side. ISO 216 A and B series, ISO 269 envelopes, and the North American sizes.

[All types](#types) · Members: [`A0`](#a0), [`A1`](#a1), [`A2`](#a2), [`A3`](#a3), [`A4`](#a4), [`A5`](#a5), [`A6`](#a6), [`A7`](#a7), [`B4`](#b4), [`B5`](#b5), [`C4`](#c4), [`C5`](#c5), [`C6`](#c6), [`DL`](#dl), [`Executive`](#executive), [`Legal`](#legal), [`Letter`](#letter), [`Tabloid`](#tabloid), [`Landscape`](#landscape), [`Mm`](#mm), [`Portrait`](#portrait)

### Fields

#### `A0`

```csharp
static readonly (double Width, double Height) A0
```

A0, 841 × 1189 mm.

#### `A1`

```csharp
static readonly (double Width, double Height) A1
```

A1, 594 × 841 mm.

#### `A2`

```csharp
static readonly (double Width, double Height) A2
```

A2, 420 × 594 mm.

#### `A3`

```csharp
static readonly (double Width, double Height) A3
```

A3, 297 × 420 mm.

#### `A4`

```csharp
static readonly (double Width, double Height) A4
```

A4, 210 × 297 mm.

#### `A5`

```csharp
static readonly (double Width, double Height) A5
```

A5, 148 × 210 mm.

#### `A6`

```csharp
static readonly (double Width, double Height) A6
```

A6, 105 × 148 mm.

#### `A7`

```csharp
static readonly (double Width, double Height) A7
```

A7, 74 × 105 mm.

#### `B4`

```csharp
static readonly (double Width, double Height) B4
```

B4, 250 × 353 mm.

#### `B5`

```csharp
static readonly (double Width, double Height) B5
```

B5, 176 × 250 mm.

#### `C4`

```csharp
static readonly (double Width, double Height) C4
```

Envelope for an unfolded A4 sheet.

#### `C5`

```csharp
static readonly (double Width, double Height) C5
```

Envelope for an A4 sheet folded once.

#### `C6`

```csharp
static readonly (double Width, double Height) C6
```

Envelope for an A4 sheet folded twice.

#### `DL`

```csharp
static readonly (double Width, double Height) DL
```

The DL envelope, for an A4 sheet folded in three.

#### `Executive`

```csharp
static readonly (double Width, double Height) Executive
```

Executive, 7.25 × 10.5 in.

#### `Legal`

```csharp
static readonly (double Width, double Height) Legal
```

US Legal, 8.5 × 14 in.

#### `Letter`

```csharp
static readonly (double Width, double Height) Letter
```

US Letter, 8.5 × 11 in.

#### `Tabloid`

```csharp
static readonly (double Width, double Height) Tabloid
```

Tabloid, 11 × 17 in.

### Methods

#### `Landscape`

```csharp
static (double Width, double Height) Landscape((double Width, double Height) size)
```

The size with its longer side horizontal.

#### `Mm`

```csharp
static (double Width, double Height) Mm(double width, double height)
```

A custom size in millimetres.

#### `Portrait`

```csharp
static (double Width, double Height) Portrait((double Width, double Height) size)
```

The size with its longer side vertical.

## PdfAProfile enum

```csharp
public enum PdfAProfile
```

The kind of archival file [`PdfDocument.PdfA`](#pdfa) asks for: a part of the PDF/A standard (2 or 3) and a level of conformance in it. Part 3 is part 2 that also allows attachments; Arkki writes XML ones, such as an invoice's data.

| Value | Meaning |
|---|---|
| `None` | An ordinary PDF. |
| `A2b` | PDF/A-2b: the pages look the same for ever. No attachments. |
| `A2u` | PDF/A-2u: as `PdfAProfile.A2b`, and every drawn character can be searched and copied. No attachments. |
| `A2a` | PDF/A-2a: as `PdfAProfile.A2u`, and the document is tagged ([`PdfDocument.Tagged`](#tagged)). No attachments. |
| `A3b` | PDF/A-3b: the pages look the same for ever. XML attachments are allowed. |
| `A3u` | PDF/A-3u: as `PdfAProfile.A3b`, and every drawn character can be searched and copied. |
| `A3a` | PDF/A-3a: as `PdfAProfile.A3u`, and the document is tagged ([`PdfDocument.Tagged`](#tagged)). |

[All types](#types)

## PdfAttachment class

```csharp
public sealed class PdfAttachment
```

A file embedded in the document, listed by viewers among its attachments: one added with [`PdfDocument.Attach`](#attach), or one found in a file that was read.

[All types](#types) · Members: [`Data`](#data), [`Description`](#description), [`MimeType`](#mimetype), [`Name`](#name), [`Relationship`](#relationship)

### Properties

#### `Data`

```csharp
byte[] Data { get; }
```

The file's contents. Those of an attachment found in a read file are decoded when first asked for, so listing attachments costs nothing; a damaged attachment then fails with `InvalidDataException`, one stored with a filter Arkki does not decode with `NotSupportedException`, and one that decodes past 256 MB is refused.

#### `Description`

```csharp
string? Description { get; }
```

A description shown with the attachment.

#### `MimeType`

```csharp
string? MimeType { get; }
```

The MIME type, such as application/xml.

#### `Name`

```csharp
string Name { get; }
```

The file name shown in the viewer.

#### `Relationship`

```csharp
PdfAttachmentRelationship? Relationship { get; set; }
```

What the file is to the document. Null (the default) writes [`PdfAttachmentRelationship.Data`](#pdfattachmentrelationship-enum) in a PDF/A document and [`PdfAttachmentRelationship.Unspecified`](#pdfattachmentrelationship-enum) in any other; a hybrid invoice usually wants [`PdfAttachmentRelationship.Alternative`](#pdfattachmentrelationship-enum). For an attachment found in a read file it is what the file states, or null when it states nothing.

## PdfAttachmentRelationship enum

```csharp
public enum PdfAttachmentRelationship
```

What an attached file is to the document it is attached to (the PDF's /AFRelationship). Programs that read hybrid documents, such as an invoice with its data attached, look at it to tell the data from other attachments.

| Value | Meaning |
|---|---|
| `Source` | The file the document was made from, such as the text a report was typeset from. |
| `Data` | The data the document shows, such as the figures behind a table. |
| `Alternative` | The same content in another form, such as an invoice as XML next to its printed pages. |
| `Supplement` | Something that adds to the document, such as a more detailed appendix. |
| `Unspecified` | The relationship is not known or fits none of the others. |

[All types](#types)

## PdfBookmark class

```csharp
public sealed class PdfBookmark
```

A bookmark of the document outline: a title that opens a page, with bookmarks of its own under it.

[All types](#types) · Members: [`Children`](#children), [`Open`](#open), [`Page`](#page), [`Title`](#title), [`Top`](#top), [`Add`](#add)

### Properties

#### `Children`

```csharp
IReadOnlyList<PdfBookmark> Children { get; }
```

Nested bookmarks.

#### `Open`

```csharp
bool Open { get; set; }
```

True to show the bookmark's children when the document opens.

#### `Page`

```csharp
PdfPage? Page { get; }
```

The page the bookmark opens; null for a heading that only groups others.

#### `Title`

```csharp
string Title { get; }
```

The text shown in the viewer's bookmark panel.

#### `Top`

```csharp
double Top { get; }
```

Points from the top of the page that the bookmark scrolls to.

### Methods

#### `Add`

```csharp
PdfBookmark Add(string title, PdfPage page, double top = 0)
```

Adds a bookmark under this one.

## PdfCanvas class

```csharp
public sealed class PdfCanvas
```

Immediate-mode drawing surface for one page. The origin is the top-left corner of the page and y grows downwards; units are points. Every call appends PDF operators directly to the page's content stream, so there is no intermediate object model to allocate.

[All types](#types) · Members: [`Page`](#page-1), [`Artifact`](#artifact), [`Barcode`](#barcode), [`Bars`](#bars), [`BeginArtifact`](#beginartifact), [`BeginTag`](#begintag), [`ClipRect`](#cliprect), [`ClosePath`](#closepath), [`CurveTo`](#curveto), [`EndArtifact`](#endartifact), [`EndTag`](#endtag), [`Fill`](#fill), [`FillAndStroke`](#fillandstroke), [`FillEllipse`](#fillellipse), [`FillPolygon`](#fillpolygon), [`FillRect`](#fillrect), [`FillRoundedRect`](#fillroundedrect), [`Graphic`](#graphic), [`Image`](#image), [`Line`](#line), [`LineTo`](#lineto), [`Link`](#link), [`MoveTo`](#moveto), [`Restore`](#restore), [`Save`](#save), [`SetDash`](#setdash), [`SetFillColor`](#setfillcolor), [`SetLineCap`](#setlinecap), [`SetLineJoin`](#setlinejoin), [`SetLineWidth`](#setlinewidth), [`SetOpacity`](#setopacity), [`SetStrokeColor`](#setstrokecolor), [`Stroke`](#stroke), [`StrokeEllipse`](#strokeellipse), [`StrokePolygon`](#strokepolygon), [`StrokeRect`](#strokerect), [`StrokeRoundedRect`](#strokeroundedrect), [`Tag`](#tag), [`Text`](#text), [`TextCentered`](#textcentered), [`TextRight`](#textright), [`TextRotated`](#textrotated)

### Properties

#### `Page`

```csharp
PdfPage Page { get; }
```

The page this canvas draws on.

### Methods

#### `Artifact`

```csharp
void Artifact(Action draw)
```

Runs `draw` as decoration, which a screen reader passes over, also inside a tag. The same as [`PdfCanvas.BeginArtifact`](#beginartifact), the drawing and [`PdfCanvas.EndArtifact`](#endartifact).

- `draw`: Draws it, on this canvas. It ends every tag and artifact scope it begins.

**Throws** `InvalidOperationException`: The drawing left a scope open.

#### `Barcode`

```csharp
void Barcode(BarcodeMatrix matrix, double x, double y, double width, double height)
```

Draws a barcode's dark modules into the given rectangle, without its quiet zone. Each row's runs of dark modules become one rectangle; all of them are filled once.

#### `Bars`

```csharp
void Bars(ReadOnlySpan<byte> modules, double x, double y, double moduleWidth, double height)
```

Fills a run of bars. `modules` holds alternating bar/space widths in modules, starting with a bar. All bars are emitted as one path and filled once.

#### `BeginArtifact`

```csharp
void BeginArtifact()
```

Says that what is drawn until [`PdfCanvas.EndArtifact`](#endartifact) is decoration, not content, also inside a tag: a page number, a watermark, a row of dots. Tags begun meanwhile are ignored.

#### `BeginTag`

```csharp
void BeginTag(PdfTag tag, PdfTagOptions options)
```

As `PdfCanvas.BeginTag(PdfTag, string)`, with all a tag can say of its content: see [`PdfTagOptions`](#pdftagoptions-class). What does not go with the kind of tag, such as a scope on a paragraph, is left out.

- `tag`: What it is.
- `options`: What it says of its content.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun.

```csharp
void BeginTag(PdfTag tag, string? alt = null)
```

Says that what is drawn until [`PdfCanvas.EndTag`](#endtag) is a `tag`: a paragraph, a heading, a cell. A tag begun inside another becomes a part of it. In a tagged document ([`PdfDocument.Tagged`](#tagged)) what is drawn with no tag open is decoration, which a screen reader passes over, so text drawn on the canvas needs one. In any other document, and between [`PdfCanvas.BeginArtifact`](#beginartifact) and [`PdfCanvas.EndArtifact`](#endartifact), tags do nothing.

- `tag`: What it is.
- `alt`: What a screen reader says instead of the content: the description of a [`PdfTag.Figure`](#pdftag-enum), which needs one, or of a [`PdfTag.Link`](#pdftag-enum).

**Throws** `InvalidOperationException`: The tag does not belong where it is begun: a table holds rows and rows hold cells, a list holds items and an item holds its label and body.

[`PdfTag.Sect`](#pdftag-enum), [`PdfTag.Div`](#pdftag-enum), [`PdfTag.L`](#pdftag-enum), [`PdfTag.LI`](#pdftag-enum), [`PdfTag.Table`](#pdftag-enum) and [`PdfTag.TR`](#pdftag-enum) only group other tags. Lines and fills drawn straight into one are decoration, and text is refused with `InvalidOperationException`.

#### `ClipRect`

```csharp
void ClipRect(double x, double y, double width, double height)
```

Limits drawing to the rectangle until the next [`PdfCanvas.Restore`](#restore).

#### `ClosePath`

```csharp
void ClosePath()
```

Closes the current part of the path with a straight line back to where it started.

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `CurveTo`

```csharp
void CurveTo(double x1, double y1, double x2, double y2, double x, double y)
```

Adds a cubic Bezier curve from the current point to (x, y). The curve leaves towards the first control point (x1, y1) and arrives from the second (x2, y2).

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `EndArtifact`

```csharp
void EndArtifact()
```

Ends the artifact scope begun last.

**Throws** `InvalidOperationException`: No artifact scope is open, or a tag begun after it still is.

#### `EndTag`

```csharp
void EndTag()
```

Ends the tag begun last.

**Throws** `InvalidOperationException`: No tag is open, or an artifact scope begun after it still is.

#### `Fill`

```csharp
void Fill()
```

Fills the path in the fill colour. Open parts are closed first. The path is then used up.

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `FillAndStroke`

```csharp
void FillAndStroke()
```

Fills the path and then draws its outline on top. The path is then used up.

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `FillEllipse`

```csharp
void FillEllipse(double x, double y, double width, double height)
```

Fills an ellipse that touches the four sides of the rectangle; a square gives a circle.

#### `FillPolygon`

```csharp
void FillPolygon(params ReadOnlySpan<(double X, double Y)> points)
```

Fills the closed shape whose corners are `points`, in order; at least three.

#### `FillRect`

```csharp
void FillRect(double x, double y, double width, double height)
```

Fills a rectangle (top-left corner, width, height) in the fill colour.

#### `FillRoundedRect`

```csharp
void FillRoundedRect(double x, double y, double width, double height, double radius)
```

Fills a rectangle whose corners are rounded with the given radius; the radius is at most half the shorter side.

#### `Graphic`

```csharp
void Graphic(PdfGraphic graphic, double x, double y, double width, double height)
```

Draws a page of another PDF into the given rectangle, as a viewer shows that page. The rectangle is filled exactly: give it the proportions of [`PdfGraphic.Width`](#width-1) and [`PdfGraphic.Height`](#height) to keep the shape.

#### `Image`

```csharp
void Image(PdfImage image, double x, double y, double width, double height)
```

Draws an image into the given rectangle.

#### `Line`

```csharp
void Line(double x1, double y1, double x2, double y2)
```

Draws a straight line in the stroke colour.

#### `LineTo`

```csharp
void LineTo(double x, double y)
```

Adds a straight line from the current point to (x, y).

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `Link`

```csharp
void Link(double x, double y, double width, double height, PdfPage target, double top = 0)
```

Makes the rectangle a link to a place in the document.

```csharp
void Link(double x, double y, double width, double height, Uri target)
```

Makes the rectangle a link to a web address; see [`PdfPage.AddLink(double, double, double, double, Uri)`](#addlink).

#### `MoveTo`

```csharp
void MoveTo(double x, double y)
```

Starts a part of the path at (x, y). A path is built with `PdfCanvas.MoveTo`, [`PdfCanvas.LineTo`](#lineto), [`PdfCanvas.CurveTo`](#curveto) and [`PdfCanvas.ClosePath`](#closepath) and drawn by [`PdfCanvas.Fill`](#fill), [`PdfCanvas.Stroke`](#stroke) or [`PdfCanvas.FillAndStroke`](#fillandstroke), in the colours and stroke style set when it is drawn.

#### `Restore`

```csharp
void Restore()
```

Restores the state saved by the last [`PdfCanvas.Save`](#save); does nothing without one.

#### `Save`

```csharp
void Save()
```

Saves the graphics state (colours, line width, opacity, clipping) until the matching [`PdfCanvas.Restore`](#restore).

#### `SetDash`

```csharp
void SetDash(params ReadOnlySpan<double> pattern)
```

Makes lines and outlines dashed: the lengths, in points, of a dash, the gap after it, the next dash and so on, repeated along the line. One length gives dashes and gaps of that length. Call it with no lengths for a solid line again.

#### `SetFillColor`

```csharp
void SetFillColor(Color c)
```

Sets the colour that text and filled shapes are drawn in. Components are clamped to 0..1.

#### `SetLineCap`

```csharp
void SetLineCap(LineCap cap)
```

Sets how the ends of lines and dashes are drawn.

#### `SetLineJoin`

```csharp
void SetLineJoin(LineJoin join)
```

Sets how the corners of outlines and paths are drawn.

#### `SetLineWidth`

```csharp
void SetLineWidth(double width)
```

Sets the width of lines and outlines in points; 0 is the thinnest line the device can draw.

#### `SetOpacity`

```csharp
void SetOpacity(double opacity)
```

Sets the opacity (0 transparent to 1 opaque) of everything drawn after it, until [`PdfCanvas.Restore`](#restore) or the next call. A watermark under [`PdfCanvas.Save`](#save)/[`PdfCanvas.Restore`](#restore) is the typical use.

#### `SetStrokeColor`

```csharp
void SetStrokeColor(Color c)
```

Sets the colour of lines and outlines. Components are clamped to 0..1.

#### `Stroke`

```csharp
void Stroke()
```

Draws the outline of the path in the stroke colour, line width and stroke style. The path is then used up.

**Throws** `InvalidOperationException`: The path has no starting point: [`PdfCanvas.MoveTo`](#moveto) was not called.

#### `StrokeEllipse`

```csharp
void StrokeEllipse(double x, double y, double width, double height)
```

Outlines an ellipse that touches the four sides of the rectangle; a square gives a circle.

#### `StrokePolygon`

```csharp
void StrokePolygon(params ReadOnlySpan<(double X, double Y)> points)
```

Outlines the closed shape whose corners are `points`, in order; at least three.

#### `StrokeRect`

```csharp
void StrokeRect(double x, double y, double width, double height)
```

Outlines a rectangle in the stroke colour.

#### `StrokeRoundedRect`

```csharp
void StrokeRoundedRect(double x, double y, double width, double height, double radius)
```

Outlines a rectangle whose corners are rounded with the given radius; the radius is at most half the shorter side.

#### `Tag`

```csharp
void Tag(PdfTag tag, Action draw)
```

Runs `draw` with a tag open around it: what it draws is one `tag` to a screen reader, such as a label with its value, or a table when it tags the rows and cells itself. The same as [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag), the drawing and [`PdfCanvas.EndTag`](#endtag), except that the tag is always ended, also when the drawing throws. In a document that is not tagged it only draws.

- `tag`: What it is.
- `draw`: Draws it, on this canvas. It ends every tag and artifact scope it begins.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun (see [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag)), or the drawing left a scope open.

```csharp
void Tag(PdfTag tag, PdfTagOptions options, Action draw)
```

Draws inside a tag that says more of its content than its kind: a language, a text to read in its place, the scope of a header cell.

- `tag`: What it is.
- `options`: What it says of its content.
- `draw`: Draws the content.

```csharp
void Tag(PdfTag tag, string alt, Action draw)
```

Runs `draw` with a tag open around it that a screen reader says as `alt`: a picture, a chart or a barcode as a [`PdfTag.Figure`](#pdftag-enum), told in words.

- `tag`: What it is.
- `alt`: What a screen reader says instead of the content.
- `draw`: Draws it, on this canvas. It ends every tag and artifact scope it begins.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun (see [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag)), or the drawing left a scope open.

#### `Text`

```csharp
void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text)
```

Draws text with its baseline starting at (x, y).

```csharp
void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, PdfTag tag)
```

Draws text with its baseline starting at (x, y), as a `tag` of its own: a paragraph, a heading, a cell.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun (see [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag)).

```csharp
void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, TextAnchor anchor)
```

Draws text starting at `x`, with the line `anchor` names at `y`.

#### `TextCentered`

```csharp
void TextCentered(
    PdfFont font,
    double size,
    double xCenter,
    double y,
    ReadOnlySpan<char> text,
    PdfTag tag)
```

Draws text centred on `xCenter`, as a `tag` of its own.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun (see [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag)).

```csharp
void TextCentered(
    PdfFont font,
    double size,
    double xCenter,
    double y,
    ReadOnlySpan<char> text,
    TextAnchor anchor)
```

Draws text centred on `xCenter`, with the line `anchor` names at `y`.

```csharp
void TextCentered(PdfFont font, double size, double xCenter, double y, ReadOnlySpan<char> text)
```

Draws text centred on `xCenter`, with its baseline at `y`.

#### `TextRight`

```csharp
void TextRight(
    PdfFont font,
    double size,
    double xRight,
    double y,
    ReadOnlySpan<char> text,
    PdfTag tag)
```

Draws text aligned so that it ends at `xRight`, as a `tag` of its own.

**Throws** `InvalidOperationException`: The tag does not belong where it is begun (see [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag)).

```csharp
void TextRight(
    PdfFont font,
    double size,
    double xRight,
    double y,
    ReadOnlySpan<char> text,
    TextAnchor anchor)
```

Draws text ending at `xRight`, with the line `anchor` names at `y`.

```csharp
void TextRight(PdfFont font, double size, double xRight, double y, ReadOnlySpan<char> text)
```

Draws text aligned so that it ends at `xRight`, with its baseline at `y`.

#### `TextRotated`

```csharp
void TextRotated(
    PdfFont font,
    double size,
    double x,
    double y,
    double degrees,
    ReadOnlySpan<char> text)
```

Draws text rotated counter-clockwise by `degrees` around its baseline origin.

## PdfDocument class

```csharp
public sealed class PdfDocument
```

A PDF document: built from scratch, or opened from an existing file to be stamped, filled, reordered or merged. Add fonts, images and pages, draw on the page canvases, then call [`PdfDocument.Save`](#save-1). A document instance is not thread-safe, but any number of documents can be built in parallel and they can share [`TrueTypeFont`](API-Arkki-Pdf-Fonts#truetypefont-class) and [`PdfImage`](#pdfimage-class) instances.

[All types](#types) · Members: [`Attachments`](#attachments), [`CompressObjects`](#compressobjects), [`Compression`](#compression), [`Encryption`](#encryption), [`FontUsage`](#fontusage), [`Form`](#form), [`Info`](#info), [`Language`](#language), [`Outline`](#outline), [`Pages`](#pages), [`PdfA`](#pdfa), [`PdfA3b`](#pdfa3b), [`PdfUA1`](#pdfua1), [`PrintAtActualSize`](#printatactualsize), [`SubsetCffFonts`](#subsetcfffonts), [`Tagged`](#tagged), [`ThrowOnMissingGlyph`](#throwonmissingglyph), [`XmpSchemas`](#xmpschemas), [`Producer`](#producer), [`AddFont`](#addfont), [`AddPage`](#addpage), [`AddXmpSchema`](#addxmpschema), [`Attach`](#attach), [`ExtractPages`](#extractpages), [`ImportPage`](#importpage), [`ImportPages`](#importpages), [`InsertPage`](#insertpage), [`Merge`](#merge), [`MovePage`](#movepage), [`Open`](#open-1), [`RemovePageAt`](#removepageat), [`Save`](#save-1), [`Split`](#split), [`ToArray`](#toarray)

### Properties

#### `Attachments`

```csharp
IReadOnlyList<PdfAttachment> Attachments { get; }
```

Files embedded in the document.

#### `CompressObjects`

```csharp
bool CompressObjects { get; set; }
```

Compresses the objects that describe the document too (pages, links, form fields, and the tags of a tagged document), not only its contents, fonts and images: they are written in object streams with a cross-reference stream (PDF 1.5). It makes a tagged document ([`PdfDocument.Tagged`](#tagged)) much smaller, and one of many pages or links somewhat smaller. False by default, which writes files as before. Every reader of the last twenty years opens such a file, and it can be PDF/A, PDF/UA, encrypted and signed; leave it false for a program that reads PDF 1.4 only. Form fields that look alike then share one appearance, which makes a form of many boxes a fraction of its size. It does nothing when [`PdfDocument.Compression`](#compression) is `CompressionLevel.NoCompression`.

#### `Compression`

```csharp
CompressionLevel Compression { get; set; }
```

How hard content streams and fonts are compressed: Optimal (default) or Fastest for speed.

#### `Encryption`

```csharp
PdfEncryption? Encryption { get; set; }
```

Password protection and permissions; null (default) saves the file unencrypted.

#### `FontUsage`

```csharp
IReadOnlyList<PdfFontUsage> FontUsage { get; }
```

What each font added to this document has drawn so far, in the order the fonts were added: the characters, the number of glyphs that will be embedded, and the characters the font had no glyph for. Fonts that drew nothing are left out; they are not embedded either. Read it after the document is laid out (before or after saving) to log what a document needed, or to catch a missing character without making drawing throw ([`PdfDocument.ThrowOnMissingGlyph`](#throwonmissingglyph)). The form's [`PdfForm.FieldFont`](#fieldfont) is not among them.

#### `Form`

```csharp
PdfForm Form { get; }
```

The form fields: the imported pages' and the ones added to pages of this document.

#### `Info`

```csharp
PdfInfo Info { get; }
```

Title, author and the other metadata written to the file.

#### `Language`

```csharp
string? Language { get; set; }
```

Natural language of the document as a BCP 47 tag, e.g. "fi-FI". A font may draw some letters, digits or signs otherwise for one language written from right to left, as the four, six and seven of Urdu ("ur"), and does so for text that is measured and drawn after that language is set here.

#### `Outline`

```csharp
PdfOutline Outline { get; }
```

The bookmarks viewers show beside the pages.

#### `Pages`

```csharp
IReadOnlyList<PdfPage> Pages { get; }
```

The pages in order.

#### `PdfA`

```csharp
PdfAProfile PdfA { get; set; }
```

Writes a new document as an archival file of this profile, with an sRGB output intent; [`PdfAProfile.None`](#pdfaprofile-enum) (the default) writes an ordinary PDF. Supports embedded fonts, RGB and grayscale images, links, and in part 3 XML attachments. Saving throws `InvalidOperationException` when the document has something the profile does not allow or Arkki cannot vouch for: imported pages, page graphics, encryption, form fields, a character the font has no glyph for. A CFF font is embedded as a subset, whatever [`PdfDocument.SubsetCffFonts`](#subsetcfffonts) says. Level A makes the document [`PdfDocument.Tagged`](#tagged), so set it before drawing.

#### `PdfA3b`

```csharp
bool PdfA3b { get; set; }
```

True when [`PdfDocument.PdfA`](#pdfa) is [`PdfAProfile.A3b`](#pdfaprofile-enum). Setting it to false ends that profile and leaves any other.

#### `PdfUA1`

```csharp
bool PdfUA1 { get; set; }
```

Writes an accessible document of the standard PDF/UA-1 (ISO 14289-1): a tagged one ([`PdfDocument.Tagged`](#tagged)) that is checked when it is saved. Saving throws `InvalidOperationException`, saying what to set, when the document has no [`PdfInfo.Title`](#title-1) or [`PdfDocument.Language`](#language), a picture or barcode has neither a description nor the mark of a decoration, heading levels skip one, a form field has no [`PdfFormField.Description`](#description-1), field text has no embedded font ([`PdfForm.FieldFont`](#fieldfont)), a font lacks a drawn character, the encryption forbids reading the text aloud, or a page or graphic comes from another file. It cannot know whether a description says what the picture shows: that is the author's part. Can be combined with [`PdfDocument.PdfA`](#pdfa). Set it before drawing.

**Throws** `InvalidOperationException`: Something is drawn already and the document is not tagged.

#### `PrintAtActualSize`

```csharp
bool PrintAtActualSize { get; set; }
```

When true (default) viewers are told not to scale the page when printing, which keeps forms and barcodes at their exact physical size. False for a document made from existing files with Open, Merge, ExtractPages or Split.

#### `SubsetCffFonts`

```csharp
bool SubsetCffFonts { get; set; }
```

When true (the default), an OpenType font with CFF outlines (.otf) is embedded with only the glyphs the document draws, as a TrueType font always is. When false the whole font is embedded, which is several hundred kilobytes for a Latin font and megabytes for one with Chinese, Japanese or Korean characters: set it for a file whose text someone will edit in another program. A font whose outlines cannot be read is embedded whole either way. PDF/A always subsets, and a CID-keyed font whose character ids are not its glyph numbers is always subset, since viewers would draw wrong glyphs from the whole one.

Until 1.4.0 the default was false.

#### `Tagged`

```csharp
bool Tagged { get; set; }
```

Writes a structure tree that says what everything on the pages is, so that a screen reader can read the document aloud: headings, paragraphs, lists, tables and pictures come from the layout, with [`TextBlock.HeadingLevel`](API-Arkki-Pdf-Layout#headinglevel), [`ImageBox.Alt`](API-Arkki-Pdf-Layout#alt-1) and the like for what the layout cannot know, and what is drawn by hand is tagged with [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag). False by default, and always true with [`PdfDocument.PdfUA1`](#pdfua1) or level A of [`PdfDocument.PdfA`](#pdfa). By itself it claims no conformance.

Set it before drawing: the tags are written with the drawing. New form fields of a tagged document cannot be flattened.

The tags of an opened file are kept whether this is set or not. Setting it adds to them what is drawn here, and saving then refuses a page from a file without tags; without it, what is drawn on a tagged page is decoration.

**Throws** `InvalidOperationException`: Something is drawn already, and this would change whether the document is tagged.

#### `ThrowOnMissingGlyph`

```csharp
bool ThrowOnMissingGlyph { get; set; }
```

When true, drawing a character that the font has no glyph for throws an `ArgumentException` that names the character and the font, at the call that draws it. When false (the default) the character is drawn as the font's empty box. In the layout engine a character is missing only when neither the style's font nor any of its fallback families ([`FontFamily.Fallbacks`](API-Arkki-Pdf-Layout#fallbacks)) has it.

#### `XmpSchemas`

```csharp
IReadOnlyList<PdfXmpSchema> XmpSchemas { get; }
```

The schemas of custom XMP properties added with [`PdfDocument.AddXmpSchema`](#addxmpschema).

### Fields

#### `Producer`

```csharp
const string Producer = "Arkki 1.0"
```

The /Producer written into every document's metadata.

### Methods

#### `AddFont`

```csharp
PdfFont AddFont(TrueTypeFont face)
```

Adds a font to the document; only the glyphs used are embedded (for a CFF font, see [`PdfDocument.SubsetCffFonts`](#subsetcfffonts)).

```csharp
PdfFont AddFont(byte[] trueTypeData)
```

Parses a .ttf or .otf file and adds it. Parse once with [`TrueTypeFont.Load`](API-Arkki-Pdf-Fonts#load) to share a font between documents.

#### `AddPage`

```csharp
PdfPage AddPage((double Width, double Height) size)
```

Adds a page of the given size, such as [`PageSize.A4`](#a4) or `PageSize.Landscape(PageSize.A5)`.

```csharp
PdfPage AddPage()
```

Adds an A4 page.

```csharp
PdfPage AddPage(double width, double height)
```

Adds a page of the given size in points.

#### `AddXmpSchema`

```csharp
PdfXmpSchema AddXmpSchema(string namespaceUri, string prefix, string? description = null)
```

Adds a schema of your own properties to the document's XMP metadata; set them on the returned schema. A document with such properties is saved with an XMP packet that also repeats its title, author and dates. In a PDF/A document the packet describes the schema too, as PDF/A requires: `description` and the properties' descriptions go there.

- `namespaceUri`: The namespace that identifies the schema; by convention it ends in '/' or '#'.
- `prefix`: The short name the properties are written with, such as "ord".
- `description`: What the schema is, in a few words.

**Throws** `ArgumentException`: The prefix is not an XML name, the prefix or the namespace is one XMP itself uses, or the document already has a schema with the prefix or the namespace.

#### `Attach`

```csharp
PdfAttachment Attach(string name, byte[] data, string? mimeType = null, string? description = null)
```

Embeds a file in the document. Viewers list it among the document's attachments. What the file is to the document can be set on the returned attachment's [`PdfAttachment.Relationship`](#relationship).

#### `ExtractPages`

```csharp
static PdfDocument ExtractPages(byte[] pdf, params int[] pages)
```

A new document of the chosen pages (zero-based, in the order given) of `pdf`.

#### `ImportPage`

```csharp
PdfPage ImportPage(PdfReader source, int index)
```

Appends a copy of one page of `source` (zero-based `index`).

#### `ImportPages`

```csharp
IReadOnlyList<PdfPage> ImportPages(PdfReader source)
```

Appends copies of all pages of `source`. The pages keep their content, resources and annotations exactly; nothing is re-rendered. The reader must stay alive until the document is saved.

#### `InsertPage`

```csharp
PdfPage InsertPage(int index, (double Width, double Height) size)
```

Inserts a new page at `index` (zero-based); the pages from there on move one down.

#### `Merge`

```csharp
static PdfDocument Merge(IEnumerable<byte[]> pdfs)
```

Combines whole PDF files into one, in order. Resources that are identical across the inputs, such as a logo or a font subset repeated in every invoice of a batch, are stored once.

#### `MovePage`

```csharp
void MovePage(int from, int to)
```

Moves a page from one position to another (both zero-based).

#### `Open`

```csharp
static PdfDocument Open(Stream stream)
```

Opens an existing PDF from a stream for changes, as `PdfDocument.Open(byte[], string)` does. The stream is read to its end and not kept; it stays open. A password goes into `PdfDocument.Open(Stream, PdfReaderOptions)`.

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and needs a password.

```csharp
static PdfDocument Open(Stream stream, PdfReaderOptions options)
```

Opens an existing PDF from a stream for changes, with a password and limits of the application's own. The stream is read to its end and not kept; it stays open.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and the password does not open it.

```csharp
static PdfDocument Open(byte[] pdf, PdfReaderOptions options)
```

Opens an existing PDF for changes, as `PdfDocument.Open(byte[], string)` does, with a password and limits of the application's own: see [`PdfReaderOptions`](API-Arkki-Pdf-Reading#pdfreaderoptions-class).

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and the password does not open it.

```csharp
static PdfDocument Open(byte[] pdf, string? password = null)
```

Opens an existing PDF for changes: every page is imported (and can be drawn on), along with the document information, the language, the form fields, the bookmarks, the attachments, the page labels and the named places. Save writes a new file; the input is not changed.

- `pdf`: The file's bytes.
- `password`: The user or owner password of an encrypted file.

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and the password does not open it.

#### `RemovePageAt`

```csharp
void RemovePageAt(int index)
```

Removes the page at `index`. Links and bookmarks to it are dropped when saving.

#### `Save`

```csharp
void Save(Stream output)
```

Writes the document to `output`, which stays open.

**Throws** `InvalidOperationException`: The document has no pages, or something that [`PdfDocument.PdfA`](#pdfa), [`PdfDocument.PdfUA1`](#pdfua1) or [`PdfDocument.Tagged`](#tagged) does not allow; the message says what.

#### `Split`

```csharp
static IReadOnlyList<PdfDocument> Split(byte[] pdf)
```

One document per page of `pdf`.

#### `ToArray`

```csharp
byte[] ToArray()
```

Writes the document and returns its bytes.

**Throws** `InvalidOperationException`: As for [`PdfDocument.Save`](#save-1).

## PdfEncryption class

```csharp
public sealed class PdfEncryption
```

Password protection with AES-256 (PDF 2.0 standard security handler, revision 6). The user password opens the document; the owner password opens it with every permission. An empty user password lets anyone open the file but keeps the permissions, which viewers honour.

[All types](#types) · Members: [`EncryptMetadata`](#encryptmetadata), [`OwnerPassword`](#ownerpassword), [`Permissions`](#permissions), [`UserPassword`](#userpassword)

### Constructors

```csharp
PdfEncryption(
    string userPassword,
    string? ownerPassword = null,
    PdfPermissions permissions = PdfPermissions.All)
```

Encryption with a user password (may be empty: the file opens without one) and an owner password (random when null) that lifts the restrictions.

### Properties

#### `EncryptMetadata`

```csharp
bool EncryptMetadata { get; init; }
```

Encrypt the XMP metadata too (default). Search tools can index unencrypted metadata.

#### `OwnerPassword`

```csharp
string? OwnerPassword { get; }
```

Null makes a random one: nobody can then lift the permissions.

#### `Permissions`

```csharp
PdfPermissions Permissions { get; }
```

What a user who opened the file with the user password may do.

#### `UserPassword`

```csharp
string UserPassword { get; }
```

The password that opens the file.

## PdfFieldKind enum

```csharp
public enum PdfFieldKind
```

The kind of a form field.

| Value | Meaning |
|---|---|
| `Text` | A text field. |
| `CheckBox` | A check box. |
| `RadioButton` | A group of radio buttons; the value is the chosen option. |
| `Choice` | A list or combo box. |
| `PushButton` | A button with no value. |
| `Signature` | A signature field. |
| `Unknown` | A field type Arkki does not know. |

[All types](#types)

## PdfFont class

```csharp
public sealed class PdfFont
```

A font as used by one document. Tracks which glyphs the document actually draws so that only those are embedded. Text is encoded as two-byte glyph ids (Identity-H), and a ToUnicode map is written so the text stays searchable and copyable.

[All types](#types) · Members: [`Ascent`](#ascent), [`CapHeight`](#capheight), [`Descent`](#descent), [`Face`](#face), [`Width`](#width)

### Properties

#### `Ascent`

```csharp
double Ascent { get; }
```

Ascent above the baseline for a font size of 1.

#### `CapHeight`

```csharp
double CapHeight { get; }
```

Height of capital letters at size 1.

#### `Descent`

```csharp
double Descent { get; }
```

Descent below the baseline for a font size of 1 (negative).

#### `Face`

```csharp
TrueTypeFont Face { get; }
```

The parsed font file this font embeds.

### Methods

#### `Width`

```csharp
double Width(ReadOnlySpan<char> text, double size)
```

Width of `text` in points at the given font size, as [`PdfCanvas.Text(PdfFont, double, double, double, ReadOnlySpan<char>)`](#text) draws it: Hebrew and Arabic with their letters shaped.

## PdfFontUsage class

```csharp
public sealed class PdfFontUsage
```

What one font of a document has drawn so far: the characters, the glyphs that will be embedded, and the characters it had no glyph for. Returned by [`PdfDocument.FontUsage`](#fontusage).

[All types](#types) · Members: [`Characters`](#characters), [`Font`](#font), [`GlyphCount`](#glyphcount), [`IsSubset`](#issubset), [`MissingCharacters`](#missingcharacters), [`ToString`](#tostring)

### Properties

#### `Characters`

```csharp
string Characters { get; }
```

Every character drawn with the font, each once, in code point order.

#### `Font`

```csharp
PdfFont Font { get; }
```

The font, as added with [`PdfDocument.AddFont(TrueTypeFont)`](#addfont).

#### `GlyphCount`

```csharp
int GlyphCount { get; }
```

The number of glyphs the font program embedded in the file will hold: a TrueType font is subset to these, and so is an OpenType font with CFF outlines when [`PdfDocument.SubsetCffFonts`](#subsetcfffonts) or PDF/A asks for it.

#### `IsSubset`

```csharp
bool IsSubset { get; }
```

True when only the drawn glyphs are embedded, false when the whole font is. A font with TrueType outlines is always a subset. One with CFF outlines is when [`PdfDocument.SubsetCffFonts`](#subsetcfffonts) or PDF/A asks for it, as the document was set when this report was made, and when its character ids are not its glyph numbers.

#### `MissingCharacters`

```csharp
IReadOnlyList<Rune> MissingCharacters { get; }
```

The characters drawn with this font that it has no glyph for, in code point order. They show as the font's empty box. Empty when every character was found (in the layout engine, a character a fallback family drew counts against that family's font, not this one).

### Methods

#### `ToString`

```csharp
override string ToString()
```

The font's name and what it drew, for logs.

## PdfForm class

```csharp
public sealed class PdfForm
```

The form of a document: the fields of the pages it imported (see [`PdfDocument.Open(byte[], string)`](#open-1)) and the ones added with [`PdfPage.AddTextField`](#addtextfield), [`PdfPage.AddCheckBox`](#addcheckbox), [`PdfPage.AddRadioButton(string, string, double, double, double, bool, bool)`](#addradiobutton), [`PdfPage.AddComboBox`](#addcombobox), [`PdfPage.AddListBox`](#addlistbox) and [`PdfPage.AddSignatureField`](#addsignaturefield). Filling a field gives it a new appearance, so it shows the value in every viewer.

[`PdfForm.Flatten()`](#flatten) turns filled fields into ordinary page content. [`PdfForm.Fill`](#fill-1) fills a file that is signed without breaking its signatures.

[All types](#types) · Members: [`AllowBreakingPdfA`](#allowbreakingpdfa), [`FieldFont`](#fieldfont), [`Fields`](#fields-3), [`this[]`](#this), [`Fill`](#fill-1), [`Find`](#find), [`Flatten`](#flatten), [`SetChecked`](#setchecked), [`SetValue`](#setvalue), [`SetValues`](#setvalues)

### Properties

#### `AllowBreakingPdfA`

```csharp
bool AllowBreakingPdfA { get; set; }
```

Lets [`PdfForm.Fill`](#fill-1) fill a PDF/A file in a way that ends its conformance. False by default: such a fill is refused, and the message says what the standard does not allow, most often text in Helvetica, which is not embedded; [`PdfForm.FieldFont`](#fieldfont) mends that. When it is allowed the file still says it is PDF/A, and is not. Set it inside the fill action. It means nothing for a file that is not PDF/A, or for a form being created.

#### `FieldFont`

```csharp
TrueTypeFont? FieldFont { get; set; }
```

The font that text fields, combo boxes and list boxes draw their values in, or null (the default) for Helvetica, which every viewer has but which writes only Western European characters (others show as "?").

Set a TrueType font when values may hold other letters: Czech, Polish, Baltic, Greek or Cyrillic names, the Sámi alphabets, or symbols such as "≤". The font is embedded once, as a subset of the glyphs the values use, so the appearance looks the same in every viewer and in print. A character the font does not have shows as its empty box; check with [`TrueTypeFont.HasGlyph`](API-Arkki-Pdf-Fonts#hasglyph) or [`TrueTypeFont.MissingCharacters`](API-Arkki-Pdf-Fonts#missingcharacters).

It applies to the appearances written when the document is saved (fields created with [`PdfPage.AddTextField`](#addtextfield) and the like, and fields of an opened file that were filled) and to the appearances [`PdfForm.Fill`](#fill-1) appends; set it inside the fill action for that. Fields created in this document also name the font as the one a viewer types in (their /DA). A viewer that lets a person type a letter the subset lacks draws that letter with a font of its own choosing until the file is filled again. Fields of an existing file keep the typing font they had, so a fill changes nothing but the values and their appearances: what a certification that allows form filling permits. Check boxes and radio buttons are not affected.

Setting a font is opt-in: a form that does not set one is written exactly as before.

#### `Fields`

```csharp
IReadOnlyList<PdfFormField> Fields { get; }
```

Every field: those of imported pages and those created in this document. When several imported files have a field of the same name, only the first is here; a flattened field is not here any more.

#### `this[]`

```csharp
PdfFormField this[string name] { get; }
```

The field with this full name; throws `KeyNotFoundException` when there is none.

### Methods

#### `Fill`

```csharp
static byte[] Fill(byte[] pdf, Action<PdfForm> fill)
```

Fills the form of an existing file by appending to it (an incremental update): every byte the file had stays as it was, so the signatures in it stay valid. This is how the next party fills a contract that was certified with form filling allowed, before signing it in turn. [`PdfDocument.Open(byte[], string)`](#open-1) followed by a save writes a new file instead, which ends the validity of every signature.

`fill` gets the file's form and sets values with [`PdfForm.SetValue`](#setvalue), [`PdfForm.SetChecked`](#setchecked) and [`PdfForm.SetValues`](#setvalues). A field the file's signatures do not let change refuses with `InvalidOperationException`: every field when a certification allows no changes, and the fields a signature has locked. A signature that is no certification and locks nothing allows filling; it then no longer covers the whole file, as after any later signature.

A PDF/A file stays PDF/A. A fill that would end that, such as text without [`PdfForm.FieldFont`](#fieldfont), is refused unless [`PdfForm.AllowBreakingPdfA`](#allowbreakingpdfa) is set.

- `pdf`: The file's bytes; they are not changed.
- `fill`: Sets the values.

**Returns:** The file with the update appended, or `pdf` itself when no value was set.

**Throws** `InvalidDataException`: The data is not a PDF file, or is too damaged to be appended to.

**Throws** `NotSupportedException`: The file is encrypted, or its form is an XFA form.

**Throws** `InvalidOperationException`: A field is locked, or `fill` flattened fields, which an update cannot do; or the file is PDF/A and would no longer be.

#### `Find`

```csharp
PdfFormField? Find(string name)
```

The field with this full name, or null.

#### `Flatten`

```csharp
void Flatten()
```

Flattens the form: every field becomes ordinary page content showing what the field shows now, and leaves the form, so the saved file is a finished paper with nothing to edit. Fill the fields first.

Signature fields stay: an empty one is still there to be signed after flattening. To flatten one too, name it in `PdfForm.Flatten(string[])`.

A field that is hidden, or shown only in print, is removed without being drawn. A text or choice field without an appearance gets one first. Fields of every imported file are flattened, also those whose name another file's field already had. Fields added or imported after the call are not affected.

```csharp
void Flatten(params string[] names)
```

Flattens the fields with these full names and leaves the others as fields; see `PdfForm.Flatten()`.

A signature field named here is flattened like any other: an empty one leaves its box on the page, a signed one leaves the picture of its signature. That picture is not a signature any more. (Saving an opened document writes a new file, which ends the validity of the signatures it had in any case.)

**Throws** `KeyNotFoundException`: The form has no field with one of the names; nothing is flattened then.

#### `SetChecked`

```csharp
void SetChecked(string name, bool on)
```

Checks or unchecks a check box.

**Throws** `KeyNotFoundException`: The form has no field of this name.

**Throws** `InvalidOperationException`: The field is not a check box, or a signature locked it.

#### `SetValue`

```csharp
void SetValue(string name, string value)
```

Sets a text field's text, chooses an option of a combo or list box, or chooses a radio button by its export value ("Off" chooses none). A choice must be one of [`PdfFormField.Options`](#options), unless the field is an editable combo box. A check box is cleared by "Off" or an empty text and checked by any other.

**Throws** `KeyNotFoundException`: The form has no field of this name.

**Throws** `ArgumentException`: The field has no such option or button.

**Throws** `InvalidOperationException`: The field is a push button or a signature field, or a signature locked it.

#### `SetValues`

```csharp
void SetValues(string name, IEnumerable<string> values)
```

Chooses the options of a combo or list box: several for a list box that allows it ([`PdfFormField.IsMultiSelect`](#ismultiselect)), one otherwise, none to clear the choice.

**Throws** `KeyNotFoundException`: The form has no field of this name.

**Throws** `ArgumentException`: The field has no such option.

**Throws** `InvalidOperationException`: The field is not a combo or list box, takes only one value, or a signature locked it.

## PdfFormField class

```csharp
public sealed class PdfFormField
```

A form field (AcroForm) by its fully qualified name, such as "customer.name".

[All types](#types) · Members: [`Description`](#description-1), [`IsChecked`](#ischecked), [`IsComboBox`](#iscombobox), [`IsEditable`](#iseditable), [`IsMultiSelect`](#ismultiselect), [`Kind`](#kind), [`Name`](#name-1), [`Options`](#options), [`ReadOnly`](#readonly), [`Required`](#required), [`Value`](#value), [`Values`](#values), [`ToString`](#tostring-1)

### Properties

#### `Description`

```csharp
string? Description { get; set; }
```

What a screen reader says for the field, such as "Your e-mail address", and most viewers show when the pointer rests on it; null (the default) for none. A radio group has one description for all its buttons. A field of an opened file tells the description it has, which cannot be changed.

**Throws** `InvalidOperationException`: The field came with an opened file.

#### `IsChecked`

```csharp
bool IsChecked { get; }
```

True for a check box or radio button that is on.

#### `IsComboBox`

```csharp
bool IsComboBox { get; }
```

True for a choice field that is a combo box (a drop-down list); false for a list box and other kinds.

#### `IsEditable`

```csharp
bool IsEditable { get; }
```

True for a combo box that also takes text that is not among its options.

#### `IsMultiSelect`

```csharp
bool IsMultiSelect { get; }
```

True for a list box in which several options can be chosen at once.

#### `Kind`

```csharp
PdfFieldKind Kind { get; }
```

What kind of field it is.

#### `Name`

```csharp
string Name { get; }
```

The field's full name, with parent names joined by dots ("customer.email").

#### `Options`

```csharp
IReadOnlyList<string> Options { get; }
```

The choices of a choice field as the reader sees them, or the export values of a radio group's buttons.

#### `ReadOnly`

```csharp
bool ReadOnly { get; }
```

True when the form does not let a user change the field.

#### `Required`

```csharp
bool Required { get; set; }
```

True for a field that must be filled before the form is sent. A screen reader says so with the field's name, which an asterisk in a label does not do; false by default. Nothing is drawn for it, so say it in the label too. A field of an opened file tells what the file says, which cannot be changed.

**Throws** `InvalidOperationException`: The field came with an opened file.

#### `Value`

```csharp
string? Value { get; }
```

The value: the text of a text field, the value the form stores for the chosen option (it can differ from the text in [`PdfFormField.Options`](#options)), the export value of the chosen button ("Yes", or "Off" when a check box is not checked), null when the field has none.

#### `Values`

```csharp
IReadOnlyList<string> Values { get; }
```

The chosen values: every chosen option of a list box that allows several, otherwise [`PdfFormField.Value`](#value) alone, and nothing when the field has no value.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The field's name, kind and value, for debugging.

## PdfGraphic class

```csharp
public sealed class PdfGraphic
```

One page of an existing PDF, or an SVG file, as a picture: a letterhead kept as a PDF, or a logo that exists only as vector art. It is drawn with [`PdfCanvas.Graphic`](#graphic) or placed in the flow with [`ImageBox`](API-Arkki-Pdf-Layout#imagebox-class), and stays vector: nothing is rendered to pixels. The page is shown the way a viewer shows it, turned by its rotation and cut to its crop box; its links, form fields and other annotations are not part of the picture. Instances are immutable: load a letterhead once at start-up and reuse it in every document, from any thread. A document stores the page's content, fonts and images once, however many of its pages draw it.

[All types](#types) · Members: [`Height`](#height), [`Width`](#width-1), [`FromSvg`](#fromsvg), [`Load`](#load)

### Properties

#### `Height`

```csharp
double Height { get; }
```

Height in points, as the page is shown.

#### `Width`

```csharp
double Width { get; }
```

Width in points, as the page is shown: a page turned on its side reports its sides swapped.

### Methods

#### `FromSvg`

```csharp
static PdfGraphic FromSvg(byte[] svg, SvgOptions? options = null)
```

Makes a graphic of the bytes of an SVG file, as `PdfGraphic.FromSvg(string, SvgOptions)` does. The coding is UTF-8 or what the file says; a compressed .svgz file is unpacked.

- `svg`: The file's bytes.
- `options`: The fonts of its text, and the colour of `currentColor`; null for a file without text.

**Throws** `InvalidDataException`: The file is not SVG, is damaged, or draws more than any drawing does.

**Throws** `NotSupportedException`: The file uses something Arkki does not draw; the message names it and its line.

**Throws** `ArgumentException`: The file has text, and no font was given that has its characters.

```csharp
static PdfGraphic FromSvg(string svg, SvgOptions? options = null)
```

Makes a graphic of an SVG file: a logo, an icon or a chart, which stays vector. It draws shapes and paths, transformations, gradients, patterns, clipping, masks, opacity, markers, text in the fonts of `options`, PNG and JPEG pictures inside the file, and style sheets with simple selectors. A pixel is 3/4 of a point.

A file that uses anything else is refused, never drawn with a part missing: filters, blend modes, animation, scripts, HTML content, text along a path, and links to other files, of which none is ever opened.

Unlike a page of another PDF, the graphic can be used in a PDF/A or PDF/UA-1 document: its fonts are embedded.

- `svg`: The text of the file.
- `options`: The fonts of its text, and the colour of `currentColor`; null for a file without text.

**Throws** `InvalidDataException`: The text is not SVG, is damaged, or draws more than any drawing does.

**Throws** `NotSupportedException`: The file uses something Arkki does not draw; the message names it and its line.

**Throws** `ArgumentException`: The file has text, and no font was given that has its characters.

#### `Load`

```csharp
static PdfGraphic Load(byte[] pdf, int pageIndex = 0, string? password = null)
```

Makes a graphic of one page of a PDF file.

- `pdf`: The file's bytes.
- `pageIndex`: Which page, counting from zero.
- `password`: The user or owner password of an encrypted file.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair or has no pages.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and the password does not open it.

**Throws** `NotSupportedException`: The page's content is stored in a way Arkki does not read.

## PdfHeaderScope enum

```csharp
public enum PdfHeaderScope
```

What a header cell of a table heads.

| Value | Meaning |
|---|---|
| `Column` | The cells below it. |
| `Row` | The cells of its row. |
| `Both` | Both: the corner cell of a table with headers along the top and down the side. |

[All types](#types)

## PdfImage class

```csharp
public sealed class PdfImage
```

A raster image. JPEG data is passed through untouched (DCTDecode) and drawn the way its EXIF orientation says; PNG data is decoded once and stored losslessly, with the alpha channel as a soft mask. Instances are immutable: load a logo once at start-up and reuse it in every document, from any thread. The decoded and compressed form is kept, so reuse costs nothing per document.

[All types](#types) · Members: [`EncodedLength`](#encodedlength), [`Height`](#height-1), [`Width`](#width-2), [`Load`](#load-1)

### Properties

#### `EncodedLength`

```csharp
int EncodedLength { get; }
```

Size of the encoded image data in bytes, soft mask included: what embedding it adds to a file.

#### `Height`

```csharp
int Height { get; }
```

Height in pixels, as the image is shown.

#### `Width`

```csharp
int Width { get; }
```

Width in pixels, as the image is shown: a JPEG that its EXIF orientation turns on its side reports its sides swapped.

### Methods

#### `Load`

```csharp
static PdfImage Load(byte[] data)
```

Loads a PNG or JPEG image.

**Throws** `InvalidDataException`: The image file is damaged.

**Throws** `NotSupportedException`: The file is not a PNG or JPEG image, or is of a kind that is not read.

```csharp
static PdfImage Load(byte[] data, int maxPixelWidth, int maxPixelHeight)
```

Loads a PNG or JPEG image, shrinking a PNG that is larger than `maxPixelWidth` × `maxPixelHeight` (0 means no limit). Pick the limits from the printed size: a 60 mm wide logo needs about 710 pixels at 300 dpi. JPEG data is never re-encoded, so a JPEG keeps its size.

**Throws** `InvalidDataException`: The image file is damaged.

**Throws** `NotSupportedException`: The file is not a PNG or JPEG image, or is of a kind that is not read.

## PdfInfo class

```csharp
public sealed class PdfInfo
```

The document's metadata (the information dictionary).

[All types](#types) · Members: [`Author`](#author), [`CreationDate`](#creationdate), [`Creator`](#creator), [`Keywords`](#keywords), [`ModificationDate`](#modificationdate), [`Producer`](#producer-1), [`Subject`](#subject), [`Title`](#title-1)

### Properties

#### `Author`

```csharp
string? Author { get; set; }
```

Who wrote the document.

#### `CreationDate`

```csharp
DateTimeOffset? CreationDate { get; set; }
```

When the document was created; null (the default) is the time of saving. Set it to a fixed value to get byte-identical output for identical input. An encrypted document differs all the same: its keys are random.

#### `Creator`

```csharp
string? Creator { get; set; }
```

The application that created the content (Arkki itself is the producer).

#### `Keywords`

```csharp
string? Keywords { get; set; }
```

Search keywords.

#### `ModificationDate`

```csharp
DateTimeOffset? ModificationDate { get; set; }
```

When the file was last changed. Read from a file; a saved document uses its creation date.

#### `Producer`

```csharp
string? Producer { get; set; }
```

The program that wrote the file. Read from a file; a saved document always names Arkki.

#### `Subject`

```csharp
string? Subject { get; set; }
```

What the document is about.

#### `Title`

```csharp
string? Title { get; set; }
```

The document's title. Viewers are told to show it in the title bar when [`PdfDocument.PdfUA1`](#pdfua1) is set; otherwise most show the file's name there.

## PdfOutline class

```csharp
public sealed class PdfOutline
```

The outline (bookmarks) viewers show beside the pages.

[All types](#types)

### Properties

#### `Items`

```csharp
IReadOnlyList<PdfBookmark> Items { get; }
```

The top-level bookmarks.

### Methods

#### `Add`

```csharp
PdfBookmark Add(string title, PdfPage page, double top = 0)
```

Adds a top-level bookmark to `page`, `top` points from its top.

## PdfPage class

```csharp
public sealed class PdfPage
```

One page of a [`PdfDocument`](#pdfdocument-class): a new page drawn with [`PdfPage.Canvas`](#canvas), or a page imported from another PDF, which can be drawn on too (stamping: whatever the canvas draws lies on top of the page's own content).

[All types](#types) · Members: [`Canvas`](#canvas), [`Height`](#height-2), [`IsImported`](#isimported), [`Rotation`](#rotation), [`Width`](#width-3), [`AddCheckBox`](#addcheckbox), [`AddComboBox`](#addcombobox), [`AddLink`](#addlink), [`AddListBox`](#addlistbox), [`AddRadioButton`](#addradiobutton), [`AddSignatureField`](#addsignaturefield), [`AddTextField`](#addtextfield)

### Properties

#### `Canvas`

```csharp
PdfCanvas Canvas { get; }
```

Drawing surface of the page: origin at the top-left corner, y down, units in points. On an imported page it draws over the page's existing content.

#### `Height`

```csharp
double Height { get; }
```

Page height in points.

#### `IsImported`

```csharp
bool IsImported { get; }
```

True for a page copied from another PDF with [`PdfDocument.ImportPages`](#importpages).

#### `Rotation`

```csharp
int Rotation { get; set; }
```

How viewers turn the page when showing and printing it, clockwise: 0, 90, 180 or 270 degrees. The canvas still draws in the unrotated page's coordinates. An imported page starts with the rotation it had.

#### `Width`

```csharp
double Width { get; }
```

Page width in points.

### Methods

#### `AddCheckBox`

```csharp
PdfFormField AddCheckBox(
    string name,
    double x,
    double y,
    double size,
    bool isChecked = false,
    bool readOnly = false)
```

Adds a check box of `size` points square; its value is "Yes" when checked and "Off" when not.

#### `AddComboBox`

```csharp
PdfFormField AddComboBox(
    string name,
    double x,
    double y,
    double width,
    double height,
    IEnumerable<string> options,
    string? value = null,
    double fontSize = 10,
    bool editable = false,
    bool readOnly = false)
```

Adds a combo box: a drop-down list of `options` showing `value`, the chosen one (null for none). `editable` lets the reader also type text that is not an option.

#### `AddLink`

```csharp
void AddLink(double x, double y, double width, double height, PdfPage target, double top = 0)
```

Makes the rectangle a link to a place in this document: `top` points from the top of `target`.

```csharp
void AddLink(double x, double y, double width, double height, Uri target)
```

Makes the rectangle a link to a web address (or any URI).

#### `AddListBox`

```csharp
PdfFormField AddListBox(
    string name,
    double x,
    double y,
    double width,
    double height,
    IEnumerable<string> options,
    string? value = null,
    double fontSize = 10,
    bool multiSelect = false,
    bool readOnly = false)
```

Adds a list box showing `options` with `value` chosen (null for none). With `multiSelect` the reader can choose several; choose them here with [`PdfForm.SetValues`](#setvalues). Make the box tall enough for its options: a row is 1.25 times the font size.

#### `AddRadioButton`

```csharp
PdfFormField AddRadioButton(
    string group,
    string value,
    double x,
    double y,
    double size,
    bool selected = false,
    bool readOnly = false)
```

Adds a radio button of `size` points square to the group `group`; the first button of a name creates the group, and its buttons can lie on any pages of the document. Choosing a button gives the group that button's `value`, which is a plain name: ASCII letters, digits, '.', '_' and '-', not "Off", and not one the group already has. `selected` chooses this button; `readOnly` locks the whole group.

```csharp
PdfFormField AddRadioButton(
    string group,
    string value,
    double x,
    double y,
    double size,
    string label,
    bool selected = false,
    bool readOnly = false)
```

Adds a radio button as `PdfPage.AddRadioButton(string, string, double, double, double, bool, bool)` does, with a name of its own: `label` is what a screen reader says for this button, after the group's [`PdfFormField.Description`](#description-1), which is the question all its buttons answer. Give the words that stand beside the button. They are not drawn here, and they are written in a tagged document only ([`PdfDocument.Tagged`](#tagged)): elsewhere a button has nothing but its `value`.

#### `AddSignatureField`

```csharp
PdfFormField AddSignatureField(string name, double x, double y, double width, double height)
```

Adds an empty signature field: a box that marks where a signature goes. Sign it with `PdfSigner` of the Arkki.Pdf.Signing package by giving the field's name, or leave it for the reader to sign in a viewer.

#### `AddTextField`

```csharp
PdfFormField AddTextField(
    string name,
    double x,
    double y,
    double width,
    double height,
    string value = "",
    double fontSize = 10,
    bool multiline = false,
    bool readOnly = false,
    int maxLength = 0)
```

Adds a text field the reader can type in. `name` is the field's name in the form; dots make it a path, so "customer.name" and "customer.email" are the fields "name" and "email" under one parent, "customer". `fontSize` 0 sizes the text to the box. `multiline` lets it have several lines, `readOnly` keeps the reader from changing it, and `maxLength` is the most characters it takes, 0 for no limit.

## PdfPasswordException class

```csharp
public sealed class PdfPasswordException : Exception
```

The password given does not open the encrypted document.

[All types](#types)

### Constructors

```csharp
PdfPasswordException(string message)
```

## PdfPermissions enum

```csharp
[Flags]
public enum PdfPermissions
```

What a reader of an encrypted document may do without the owner password.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No permissions. |
| `Print` | 4 | Print. |
| `Modify` | 8 | Change the content. |
| `Copy` | 16 | Copy text and images. |
| `Annotate` | 32 | Add comments and fill forms. |
| `FillForms` | 256 | Fill forms. |
| `ExtractForAccessibility` | 512 | Extract content for accessibility tools. |
| `Assemble` | 1024 | Insert, rotate and delete pages. |
| `PrintHighQuality` | 2048 | Print at full quality. |
| `All` | 3900 | Everything. |

[All types](#types)

## PdfRedactionAreaReport class

```csharp
public sealed class PdfRedactionAreaReport
```

What was removed for one marked area. Something that lay in two areas is counted in the first.

[All types](#types) · Members: [`Annotations`](#annotations), [`Box`](#box), [`Fields`](#fields-4), [`Glyphs`](#glyphs), [`ImagesBlanked`](#imagesblanked), [`ImagesRemoved`](#imagesremoved), [`OtherRemoved`](#otherremoved), [`PageIndex`](#pageindex), [`Paths`](#paths), [`RemovedAnything`](#removedanything), [`Text`](#text-1), [`TextsRemovedWhole`](#textsremovedwhole)

### Properties

#### `Annotations`

```csharp
int Annotations { get; }
```

Annotations removed because their box touches the area, form field widgets included.

#### `Box`

```csharp
PdfBox Box { get; }
```

The area, in the coordinates of the page's canvas.

#### `Fields`

```csharp
int Fields { get; }
```

Form fields removed with their values because one of their widgets touches the area.

#### `Glyphs`

```csharp
int Glyphs { get; }
```

Glyphs taken out of the page's text, including text in forms the page paints and text no one sees.

#### `ImagesBlanked`

```csharp
int ImagesBlanked { get; }
```

Images whose samples or blocks were blanked where the area covers them.

#### `ImagesRemoved`

```csharp
int ImagesRemoved { get; }
```

Images removed whole: inline images, images the area covers wholly, and images whose coding cannot be blanked in part.

#### `OtherRemoved`

```csharp
int OtherRemoved { get; }
```

Shadings and other painting operations removed whole because they reach the area.

#### `PageIndex`

```csharp
int PageIndex { get; }
```

The zero-based page of the area.

#### `Paths`

```csharp
int Paths { get; }
```

Paths cut at the area's edge, or not painted when their paint could not be cut.

#### `RemovedAnything`

```csharp
bool RemovedAnything { get; }
```

True when anything was removed for the area.

#### `Text`

```csharp
string? Text { get; }
```

The text given to [`PdfRedactionPlan.Text`](#text-2) that this area is a match of; null for an area marked by place.

#### `TextsRemovedWhole`

```csharp
int TextsRemovedWhole { get; }
```

Pieces of text removed whole because their places could not be known exactly (a font without exact widths, a Type 3 font, vertical writing) and their line could reach the area.

## PdfRedactionPlan class

```csharp
public sealed class PdfRedactionPlan
```

What [`PdfRedactor.Redact`](#redact) removes: areas of pages, every place a text is written, and which items of the document to keep. Areas are in the coordinates [`PdfTextRun`](API-Arkki-Pdf-Reading#pdftextrun-class) boxes use (points from the top-left corner of the page's crop box, y down, before the page's rotation), so a box that [`PdfReader.FindText`](API-Arkki-Pdf-Reading#findtext) or [`PdfReader.SearchText(string, PdfTextSearchOptions)`](API-Arkki-Pdf-Reading#searchtext) returns can be marked as it is.

[All types](#types) · Members: [`KeepAttachments`](#keepattachments), [`KeepBookmarks`](#keepbookmarks), [`KeepDocumentInfo`](#keepdocumentinfo), [`Area`](#area), [`Text`](#text-2)

### Properties

#### `KeepAttachments`

```csharp
bool KeepAttachments { get; set; }
```

Keeps the document's attached files. They are kept as they are: nothing inside them is redacted.

#### `KeepBookmarks`

```csharp
bool KeepBookmarks { get; set; }
```

Keeps the bookmarks, as titles and the places they open; their actions are not kept. A bookmark whose title holds a text given to [`PdfRedactionPlan.Text`](#text-2) is left out, and its children take its place.

#### `KeepDocumentInfo`

```csharp
bool KeepDocumentInfo { get; set; }
```

Keeps the document information (title, author, subject, keywords and the rest) in the redacted file. An entry that holds a text given to [`PdfRedactionPlan.Text`](#text-2) is left out all the same.

### Methods

#### `Area`

```csharp
PdfRedactionPlan Area(
    int pageIndex,
    double x,
    double y,
    double width,
    double height,
    Color? color = null)
```

Marks an area of a page; what lies in it is removed and the area is painted over.

- `pageIndex`: The zero-based page.
- `x`: Points from the left edge of the page's crop box.
- `y`: Points down from the top edge of the page's crop box.
- `width`: The area's width in points; more than zero.
- `height`: The area's height in points; more than zero.
- `color`: The colour the area is painted with; black when null.

**Returns:** This plan, to mark the next.

**Throws** `ArgumentOutOfRangeException`: The page index is negative, or a number is not finite or the size not positive.

```csharp
PdfRedactionPlan Area(int pageIndex, PdfBox box, Color? color = null)
```

Marks an area of a page given as a box, such as one that text search returned.

- `pageIndex`: The zero-based page.
- `box`: The area, in the coordinates of the page's canvas.
- `color`: The colour the area is painted with; black when null.

**Returns:** This plan, to mark the next.

**Throws** `ArgumentOutOfRangeException`: The page index is negative, or the box is not finite or has no size.

#### `Text`

```csharp
PdfRedactionPlan Text(string text, Color? color = null)
```

Marks every place a text is written, on every page, as [`PdfReader.SearchText(string, PdfTextSearchOptions)`](API-Arkki-Pdf-Reading#searchtext) finds it with case and character forms ignored; each line a match touches becomes an area. Annotations and form fields whose text holds it are removed, and the result is searched again for it.

Only text is found: a picture of the words, or text a page draws as outlines, is not.

- `text`: What to remove; not empty or only white space.
- `color`: The colour each match is painted with; black when null.

**Returns:** This plan, to mark the next.

**Throws** `ArgumentException`: The text is empty or only white space.

## PdfRedactionResult class

```csharp
public sealed class PdfRedactionResult
```

The redacted file and what was removed to make it.

[All types](#types) · Members: [`AnnotationsWithText`](#annotationswithtext), [`Areas`](#areas), [`FieldsWithText`](#fieldswithtext), [`Pdf`](#pdf), [`RemovedFromDocument`](#removedfromdocument)

### Properties

#### `AnnotationsWithText`

```csharp
int AnnotationsWithText { get; }
```

Annotations removed anywhere in the document because their text holds a text given to [`PdfRedactionPlan.Text`](#text-2).

#### `Areas`

```csharp
IReadOnlyList<PdfRedactionAreaReport> Areas { get; }
```

One report for each marked area, in the order the plan marked them; areas of a text follow, page by page.

#### `FieldsWithText`

```csharp
int FieldsWithText { get; }
```

Form fields removed with their widgets because their value or names hold a text given to [`PdfRedactionPlan.Text`](#text-2).

#### `Pdf`

```csharp
byte[] Pdf { get; }
```

The new file. It holds none of the source's earlier revisions and is not encrypted.

#### `RemovedFromDocument`

```csharp
IReadOnlyList<string> RemovedFromDocument { get; }
```

The items of the document the source had and the new file does not, such as "XMP metadata", "Document information", "Bookmarks", "Named destinations", "Attachments", "Signatures" and "Structure tree".

## PdfRedactor static class

```csharp
public static class PdfRedactor
```

Secure redaction: removes what lies in marked areas of an existing file from the file itself, not only from view. Afterwards no glyph, image sample or path segment that lay in an area is in the page's content, the document-level items that could repeat removed words are absent unless kept, and nothing of an earlier revision is in the file. The result is read back and checked before it is returned; what cannot be checked, or placed, fails closed.

[All types](#types)

### Methods

#### `Redact`

```csharp
static PdfRedactionResult Redact(
    byte[] pdf,
    Action<PdfRedactionPlan> plan,
    PdfReaderOptions? options = null)
```

Redacts a file. `plan` marks areas and texts; the call removes what lies in them, paints each area with a filled box, writes a new file and checks it.

- Text: every glyph whose box reaches into an area is taken out of its string, in the page's content and in every form it paints, visible or not; the glyphs that stay keep their places. Text whose place cannot be known exactly (a font without exact widths, a Type 3 font, vertical writing) is removed whole when its line can reach an area.
- Images: blanked where an area covers them when they are stored as samples (unfiltered or Flate) or as sequential Huffman JPEG, with their masks; removed whole otherwise, and always when inline.
- Drawings: paths are cut at the area's edge; what lies outside is painted as before.
- Annotations whose box touches an area go, and form fields go with their values.
- The document loses its XMP metadata, document information, bookmarks, named destinations, attachments and signatures, unless the plan keeps the information, bookmarks or attachments.
- The tags of a tagged file stay, without the elements whose content went, and without the alternative texts, replacement texts and titles of those that lost some of it.

It does not hide the length of removed text, find words drawn as pictures or outlines, or remove the same words elsewhere: the caller marks them.

- `pdf`: The file's bytes; they are not changed.
- `plan`: Marks what to remove.
- `options`: The password and limits to open the file with; null opens it with the built-in limits.

**Returns:** The new file, which is not encrypted, and a report of what was removed.

**Throws** `ArgumentOutOfRangeException`: An area names a page the file does not have.

**Throws** `InvalidDataException`: The file is damaged, or a redacted page's content cannot be read to its end or exactly; or a limit is reached.

**Throws** `NotSupportedException`: A redacted page's content is coded with a filter Arkki does not decode.

**Throws** [`PdfPasswordException`](#pdfpasswordexception-class): The file is encrypted and the password does not open it.

**Throws** `InvalidOperationException`: The new file still holds something in an area, or a marked text: nothing is returned.

## PdfTag enum

```csharp
public enum PdfTag
```

What a piece of a page is to someone who cannot see it, for [`PdfCanvas.BeginTag(PdfTag, string)`](#begintag): the standard structure types of a tagged PDF that Arkki writes. The layout engine tags its own elements.

| Value | Meaning |
|---|---|
| `P` | A paragraph. |
| `H1` | A heading of the first level: the document's title or a chapter. |
| `H2` | A heading of the second level. |
| `H3` | A heading of the third level. |
| `H4` | A heading of the fourth level. |
| `H5` | A heading of the fifth level. |
| `H6` | A heading of the sixth level. |
| `Span` | A part of a paragraph. |
| `Link` | A link: its text and the area made with [`PdfCanvas.Link(double, double, double, double, Uri)`](#link). |
| `Figure` | A picture, a chart or a barcode, described by its alternative text. |
| `Caption` | The caption of a picture or a table. |
| `Sect` | A section: it groups other tags and holds nothing drawn itself. |
| `Div` | A group with no meaning of its own; it holds nothing drawn itself. |
| `L` | A list, of `PdfTag.LI`; it holds nothing drawn itself. |
| `LI` | A list item, holding `PdfTag.Lbl` and `PdfTag.LBody`; it holds nothing drawn itself. |
| `Lbl` | A list item's bullet or number. |
| `LBody` | A list item's content. |
| `Table` | A table, of `PdfTag.TR`; it holds nothing drawn itself. |
| `TR` | A table row, of `PdfTag.TH` and `PdfTag.TD`; it holds nothing drawn itself. |
| `TH` | A cell that heads its column. |
| `TD` | A table cell. |
| `Note` | A footnote or an endnote, said apart from the text it belongs to. |
| `Reference` | What points to something elsewhere in the document: the mark of a footnote, an entry of a list of contents. |
| `BlockQuote` | A quotation of one or more paragraphs. |
| `Quote` | A quotation within a line of text. |
| `Code` | Program text. |
| `Formula` | A formula; like a `PdfTag.Figure` it needs a description of what it says. |
| `TOC` | A list of contents, of `PdfTag.TOCI`; it holds nothing drawn itself. |
| `TOCI` | One entry of a list of contents. |
| `Part` | A large part of a document, such as a volume or a chapter; it only groups other tags. |
| `Art` | An article: a text that stands by itself among others; it only groups other tags. |

[All types](#types)

## PdfTagOptions class

```csharp
public sealed class PdfTagOptions
```

What a tag on the canvas says of its content beyond its kind: a description, a language, a text to read in its place, and for the cells of a table drawn by hand, what a header heads and how many rows and columns a cell takes.

[All types](#types) · Members: [`ActualText`](#actualtext), [`Alt`](#alt), [`ColSpan`](#colspan), [`Expansion`](#expansion), [`Language`](#language-1), [`RowSpan`](#rowspan), [`Scope`](#scope), [`Summary`](#summary)

### Properties

#### `ActualText`

```csharp
string? ActualText { get; init; }
```

What a screen reader says in place of the text that is drawn: "yes" for a tick.

#### `Alt`

```csharp
string? Alt { get; init; }
```

What a screen reader says instead of the content: the description of a figure, a formula or a link.

#### `ColSpan`

```csharp
int ColSpan { get; init; }
```

For [`PdfTag.TH`](#pdftag-enum) and [`PdfTag.TD`](#pdftag-enum): how many columns the cell takes; 1 by default.

**Throws** `ArgumentOutOfRangeException`: The value is less than 1.

#### `Expansion`

```csharp
string? Expansion { get; init; }
```

What an abbreviation in the content stands for, such as "value added tax" for "VAT".

#### `Language`

```csharp
string? Language { get; init; }
```

The language of the content when it is not the document's, as a tag such as "sv" or "en-GB".

**Throws** `ArgumentException`: The value is not a language tag.

#### `RowSpan`

```csharp
int RowSpan { get; init; }
```

For [`PdfTag.TH`](#pdftag-enum) and [`PdfTag.TD`](#pdftag-enum): how many rows the cell takes; 1 by default.

**Throws** `ArgumentOutOfRangeException`: The value is less than 1.

#### `Scope`

```csharp
PdfHeaderScope Scope { get; init; }
```

For [`PdfTag.TH`](#pdftag-enum): what the header cell heads. A column, by default.

**Throws** `ArgumentOutOfRangeException`: The value is not a scope.

#### `Summary`

```csharp
string? Summary { get; init; }
```

For [`PdfTag.Table`](#pdftag-enum): what the table is about and how it is laid out, for someone who cannot glance over it.

## PdfXmpProperty class

```csharp
public sealed class PdfXmpProperty
```

One property of a [`PdfXmpSchema`](#pdfxmpschema-class): a name and its text value.

[All types](#types)

### Properties

#### `Description`

```csharp
string? Description { get; }
```

What the property means, for the schema description a PDF/A file carries; null uses the name.

#### `Name`

```csharp
string Name { get; }
```

The property's name inside its schema, without the prefix.

#### `Value`

```csharp
string Value { get; }
```

The value, as text.

## PdfXmpSchema class

```csharp
public sealed class PdfXmpSchema
```

Properties of your own in the document's XMP metadata: a namespace, the prefix its properties are written with, and the properties, each a name and a text value. Standards that mark a PDF as one of theirs, such as hybrid invoices, ask for these. Create one with [`PdfDocument.AddXmpSchema`](#addxmpschema). In a PDF/A document Arkki also writes the description of the schema that PDF/A requires for properties it does not know.

[All types](#types) · Members: [`Description`](#description-3), [`NamespaceUri`](#namespaceuri), [`Prefix`](#prefix), [`Properties`](#properties-22), [`Set`](#set)

### Properties

#### `Description`

```csharp
string? Description { get; }
```

What the schema is, for the schema description a PDF/A file carries; null uses the prefix.

#### `NamespaceUri`

```csharp
string NamespaceUri { get; }
```

The namespace that identifies the schema, such as "http://example.com/ns/orders/1.0/".

#### `Prefix`

```csharp
string Prefix { get; }
```

The short name the properties are written with, as in "ord:Number".

#### `Properties`

```csharp
IReadOnlyList<PdfXmpProperty> Properties { get; }
```

The properties, in the order they were first set.

### Methods

#### `Set`

```csharp
PdfXmpSchema Set(string name, string value, string? description = null)
```

Sets a property to a text value and returns the schema, so calls chain. Setting a name again replaces its value. `description` says what the property means; a PDF/A file carries it in its description of the schema.

**Throws** `ArgumentException`: The name is not an XML name, or the value has characters XML cannot hold.

## SvgOptions class

```csharp
public sealed class SvgOptions
```

What [`PdfGraphic.FromSvg(string, SvgOptions)`](#fromsvg) needs besides the file: the fonts of its text, and the colour it leaves open.

[All types](#types)

### Properties

#### `CurrentColor`

```csharp
Color CurrentColor { get; init; }
```

The colour `currentColor` stands for where the file does not set one: an icon drawn in it takes this. Black by default.

### Methods

#### `AddFont`

```csharp
SvgOptions AddFont(
    string family,
    TrueTypeFont regular,
    TrueTypeFont? bold = null,
    TrueTypeFont? italic = null,
    TrueTypeFont? boldItalic = null)
```

Gives the font for text whose `font-family` names `family`. The first font added also draws text in a family that was not added. A missing face falls back to the nearest one there is.

- `family`: The name in the file, such as "Inter" or "sans-serif"; upper and lower case are the same.
- `regular`: The upright face of normal weight.
- `bold`: The face for a weight of 600 or more.
- `italic`: The italic face.
- `boldItalic`: The bold italic face.

## TextAnchor enum

```csharp
public enum TextAnchor
```

Which line of the text a [`PdfCanvas`](#pdfcanvas-class) text call's y coordinate gives.

| Value | Meaning |
|---|---|
| `Baseline` | The baseline, the line the letters sit on. |
| `Top` | The top of the font's ascent above the baseline, so y is the top edge of a line of text. |

[All types](#types)

## Unit static class

```csharp
public static class Unit
```

Unit conversions. All Arkki coordinates are in PDF points (1/72 inch).

[All types](#types)

### Fields

#### `PointsPerMm`

```csharp
const double PointsPerMm = 2.834645669291339
```

Points in a millimetre (72 points to the inch).

### Methods

#### `Inch`

```csharp
static double Inch(double inches)
```

Inches to points.

#### `Mm`

```csharp
static double Mm(double mm)
```

Millimetres to points.
