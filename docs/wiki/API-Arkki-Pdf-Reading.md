# Arkki.Pdf.Reading

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Reading;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [PdfActiveContent](#pdfactivecontent-class) | class | What a document could make a viewer do beyond showing pages: scripts, programs to start, addresses to open, files inside it. |
| [PdfActiveContentItem](#pdfactivecontentitem-class) | class | One piece of active content: what it is, where it is and what sets it off. |
| [PdfActiveContentKind](#pdfactivecontentkind-enum) | enum | What a piece of active content does when a viewer lets it: see [`PdfReader.GetActiveContent`](#getactivecontent). |
| [PdfActiveContentPlace](#pdfactivecontentplace-enum) | enum | Where in a document active content was found: see [`PdfReader.GetActiveContent`](#getactivecontent). |
| [PdfAnnotationFlags](#pdfannotationflags-enum) | enum | How viewers are asked to treat an annotation. |
| [PdfAnnotationInfo](#pdfannotationinfo-class) | class | An annotation of a page: a reviewer's comment, marked text, a link, or a form field's place. |
| [PdfAnnotationKind](#pdfannotationkind-enum) | enum | What an annotation is: see [`PdfReader.GetAnnotations`](#getannotations). |
| [PdfBookmarkInfo](#pdfbookmarkinfo-class) | class | A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it. |
| [PdfBox](#pdfbox-record-struct) | record struct | A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the visible page (its crop box), y down, before the page's rotation. |
| [PdfDestination](#pdfdestination-class) | class | A place in the document that a link leads to, or that a name stands for: a page and where on it. |
| [PdfImageDifference](#pdfimagedifference-class) | class | What differs between two pictures of a page, made by [`PdfPageImage.Compare`](#compare). |
| [PdfPageBoxes](#pdfpageboxes-class) | class | The boxes of a page, which say what each part of a sheet is for: a printer cuts at the trim box, a viewer shows the crop box. |
| [PdfPageImage](#pdfpageimage-class) | class | A page as a picture, made by [`PdfReader.RenderPage`](#renderpage). |
| [PdfReadIssue](#pdfreadissue-class) | class | One thing on a page that could not be read. |
| [PdfReadIssueKind](#pdfreadissuekind-enum) | enum | What a [`PdfReadIssue`](#pdfreadissue-class) is about. |
| [PdfReadReport](#pdfreadreport-class) | class | What of a document's text and pictures could not be read. |
| [PdfReader](#pdfreader-class) | class | Reads an existing PDF file so that its pages can be imported into a [`PdfDocument`](API-Arkki-Pdf#pdfdocument-class). |
| [PdfReaderOptions](#pdfreaderoptions-class) | class | How a file is opened: its password, and limits stricter than the reader's own, for a service that takes files from anywhere. |
| [PdfRectangle](#pdfrectangle-record-struct) | record struct | A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's media box places, usually its bottom-left corner. |
| [PdfRenderIssue](#pdfrenderissue-class) | class | One thing that is not in a page's picture as the file has it. |
| [PdfRenderIssueKind](#pdfrenderissuekind-enum) | enum | What a [`PdfRenderIssue`](#pdfrenderissue-class) is about. |
| [PdfRenderOptions](#pdfrenderoptions-class) | class | How [`PdfReader.RenderPage`](#renderpage) draws a page. |
| [PdfTagIssue](#pdftagissue-class) | class | One thing wrong with the tags of a file. |
| [PdfTagIssueKind](#pdftagissuekind-enum) | enum | What a [`PdfTagIssue`](#pdftagissue-class) is about. |
| [PdfTagReport](#pdftagreport-class) | class | What a program can find wrong with the tags of a file, the structure a screen reader reads it by. |
| [PdfTextLine](#pdftextline-class) | class | A line of text on a page: the runs that stand on one baseline, from left to right as the text reads. |
| [PdfTextMatch](#pdftextmatch-class) | class | A place where searched text was found: see [`PdfReader.SearchText(string, PdfTextSearchOptions)`](#searchtext). |
| [PdfTextRun](#pdftextrun-class) | class | A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. |
| [PdfTextSearchOptions](#pdftextsearchoptions-class) | class | How [`PdfReader.SearchText(string, PdfTextSearchOptions)`](#searchtext) compares letters. |

## PdfActiveContent class

```csharp
public sealed class PdfActiveContent
```

What a document could make a viewer do beyond showing pages: scripts, programs to start, addresses to open, files inside it. Made by [`PdfReader.GetActiveContent`](#getactivecontent), which runs and opens nothing.

An empty report is not a promise that a file is harmless: a file can also attack a viewer through damaged fonts or images, which this does not look for.

[All types](#types) · Members: [`HasEmbeddedFiles`](#hasembeddedfiles), [`HasExternalLinks`](#hasexternallinks), [`HasJavaScript`](#hasjavascript), [`HasLaunchActions`](#haslaunchactions), [`IsComplete`](#iscomplete), [`Items`](#items), [`RunsOnOpen`](#runsonopen), [`Has`](#has)

### Properties

#### `HasEmbeddedFiles`

```csharp
bool HasEmbeddedFiles { get; }
```

True when there are files inside the document, attached to it, to a page or to a comment.

#### `HasExternalLinks`

```csharp
bool HasExternalLinks { get; }
```

True when something opens an address or another document.

#### `HasJavaScript`

```csharp
bool HasJavaScript { get; }
```

True when the file holds a script outside an XFA form, a link to a `javascript:` address included.

#### `HasLaunchActions`

```csharp
bool HasLaunchActions { get; }
```

True when something starts a program or opens a file on the computer.

#### `IsComplete`

```csharp
bool IsComplete { get; }
```

False when a part of the file could not be read, or held more than is listed (100 000 findings): there may then be more than [`PdfActiveContent.Items`](#items) tells. Treat such a file as if it had what you look for.

#### `Items`

```csharp
IReadOnlyList<PdfActiveContentItem> Items { get; }
```

Everything found: first what belongs to the document, then its form, its pages in order, its bookmarks, and last what was found elsewhere in the file.

#### `RunsOnOpen`

```csharp
bool RunsOnOpen { get; }
```

True when something is set off by opening the document or one of its pages, without a click.

### Methods

#### `Has`

```csharp
bool Has(PdfActiveContentKind kind)
```

True when something of this kind was found.

## PdfActiveContentItem class

```csharp
public sealed class PdfActiveContentItem
```

One piece of active content: what it is, where it is and what sets it off. See [`PdfReader.GetActiveContent`](#getactivecontent).

[All types](#types) · Members: [`Detail`](#detail), [`Kind`](#kind), [`Name`](#name), [`ObjectNumber`](#objectnumber), [`PageIndex`](#pageindex), [`Place`](#place), [`RunsOnOpen`](#runsonopen-1), [`Trigger`](#trigger), [`Type`](#type), [`ToString`](#tostring)

### Properties

#### `Detail`

```csharp
string? Detail { get; init; }
```

What it is about: the address, the file's name, the viewer command, or for a script its length ("120 characters"). Null when there is nothing to tell. It is text from the file: do not open it, or show it as a link, unchecked.

#### `Kind`

```csharp
required PdfActiveContentKind Kind { get; init; }
```

What it does.

#### `Name`

```csharp
string? Name { get; init; }
```

The name of the form field, bookmark or listed script it belongs to; null when it has none.

#### `ObjectNumber`

```csharp
int? ObjectNumber { get; init; }
```

The number of the object it was found in, for [`PdfActiveContentPlace.Elsewhere`](#pdfactivecontentplace-enum); otherwise null.

#### `PageIndex`

```csharp
int? PageIndex { get; init; }
```

The page, counted from zero, for a page, an annotation, or a form field seen on a page; otherwise null.

#### `Place`

```csharp
required PdfActiveContentPlace Place { get; init; }
```

Where it was found.

#### `RunsOnOpen`

```csharp
bool RunsOnOpen { get; init; }
```

True when it needs no click: it is set off by opening the document or one of its pages, in a viewer that allows it.

#### `Trigger`

```csharp
string? Trigger { get; init; }
```

What sets it off, in words, such as "the page is opened" or "a key is typed"; null when it is a click, or not known.

#### `Type`

```csharp
required string Type { get; init; }
```

The kind as the file names it, such as "JavaScript", "GoToR" or "FileAttachment".

### Methods

#### `ToString`

```csharp
override string ToString()
```

The finding in words, for a log.

## PdfActiveContentKind enum

```csharp
public enum PdfActiveContentKind
```

What a piece of active content does when a viewer lets it: see [`PdfReader.GetActiveContent`](#getactivecontent).

| Value | Meaning |
|---|---|
| `Other` | An action of a kind this list does not name; [`PdfActiveContentItem.Type`](#type) tells which. |
| `JavaScript` | Runs a script. |
| `Launch` | Starts a program or opens a file on the computer. |
| `Uri` | Opens an address, usually on the web. |
| `SubmitForm` | Sends the form's values to an address. |
| `ImportData` | Fills the form from a file. |
| `ResetForm` | Empties the form's fields. |
| `RemoteDocument` | Opens a place in another PDF file. |
| `EmbeddedDocument` | Opens a place in a PDF file embedded in this one. |
| `Named` | Runs a command of the viewer by its name, such as "Print" or "NextPage". |
| `Hide` | Hides or shows fields and annotations. |
| `Sound` | Plays a sound. |
| `Movie` | Plays a film. |
| `Rendition` | Plays media, possibly from outside the file. |
| `RichMedia` | Interactive media, such as Flash or a 3D model, with files and scripts of its own. |
| `EmbeddedFile` | A file inside this one, which a person can save or open. |
| `XfaForm` | An XFA form: a second, XML description of the form, which some viewers use in place of the pages. It can hold scripts and addresses of its own, which are not listed. |
| `ExternalStream` | Data the file leaves in another file or at an address, for the viewer to fetch. |

[All types](#types)

## PdfActiveContentPlace enum

```csharp
public enum PdfActiveContentPlace
```

Where in a document active content was found: see [`PdfReader.GetActiveContent`](#getactivecontent).

| Value | Meaning |
|---|---|
| `Elsewhere` | In an object that none of the other places leads to: left over, or put where viewers may not look. |
| `DocumentOpen` | What the document does when it is opened. |
| `DocumentEvent` | What the document does when it is closed, saved or printed. |
| `ScriptList` | The document's list of named scripts, which run when it is opened. |
| `Attachments` | The document's list of attachments. |
| `Form` | The form as a whole. |
| `FormField` | A form field. |
| `Page` | A page: what it does when it is opened or closed. |
| `Annotation` | An annotation on a page, such as a link. |
| `Bookmark` | A bookmark. |

[All types](#types)

## PdfAnnotationFlags enum

```csharp
[Flags]
public enum PdfAnnotationFlags
```

How viewers are asked to treat an annotation. The values are those of the PDF standard (ISO 32000-2, 12.5.3).

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Nothing special. Such an annotation is shown on screen but not printed. |
| `Invisible` | 1 | Not shown when the viewer does not know the annotation's kind. |
| `Hidden` | 2 | Neither shown nor printed. |
| `Print` | 4 | Printed with the page. |
| `NoZoom` | 8 | Keeps its size when the page is zoomed. |
| `NoRotate` | 16 | Stays upright when the page is turned. |
| `NoView` | 32 | Not shown on screen, though it may be printed. |
| `ReadOnly` | 64 | The user may not change it. |
| `Locked` | 128 | It may not be moved or deleted. |
| `ToggleNoView` | 256 | `PdfAnnotationFlags.NoView` is turned round while the pointer is over it. |
| `LockedContents` | 512 | Its text may not be changed. |

[All types](#types)

## PdfAnnotationInfo class

```csharp
public sealed class PdfAnnotationInfo
```

An annotation of a page: a reviewer's comment, marked text, a link, or a form field's place. Everything in it is what the file says; the author's name, for one, is proof of nothing. See [`PdfReader.GetAnnotations`](#getannotations).

[All types](#types) · Members: [`Author`](#author), [`Bounds`](#bounds), [`Boxes`](#boxes), [`Color`](#color), [`Contents`](#contents), [`Destination`](#destination), [`Flags`](#flags), [`IsOpen`](#isopen), [`Kind`](#kind-1), [`Modified`](#modified), [`ModifiedText`](#modifiedtext), [`ReplyTo`](#replyto), [`Subject`](#subject), [`Subtype`](#subtype), [`Uri`](#uri), [`ToString`](#tostring-1)

### Properties

#### `Author`

```csharp
string? Author { get; init; }
```

Who made it, as the program that wrote it put it; null when not given. For a form field, null.

#### `Bounds`

```csharp
required PdfBox Bounds { get; init; }
```

The rectangle the annotation takes, in the page's canvas coordinates.

#### `Boxes`

```csharp
required IReadOnlyList<PdfBox> Boxes { get; init; }
```

The places marked, in the page's canvas coordinates: a highlight over three lines has three boxes. The bounds alone when the file does not list them. [`PdfReader.ExtractText(int, PdfBox)`](#extracttext) gives the text in one.

#### `Color`

```csharp
Color? Color { get; init; }
```

Its colour; null when it has none. A grey or CMYK colour is converted to RGB.

#### `Contents`

```csharp
string? Contents { get; init; }
```

The comment's text, or the description of what has none; null when not given.

#### `Destination`

```csharp
PdfDestination? Destination { get; init; }
```

The place in this document a link leads to; null when it leads to none.

#### `Flags`

```csharp
PdfAnnotationFlags Flags { get; init; }
```

Whether it is hidden, printed, locked and so on.

#### `IsOpen`

```csharp
bool? IsOpen { get; init; }
```

Whether it is shown open, for a note or its pop-up window; null when the file does not say.

#### `Kind`

```csharp
required PdfAnnotationKind Kind { get; init; }
```

What the annotation is.

#### `Modified`

```csharp
DateTimeOffset? Modified { get; init; }
```

When it was last changed; null when not given or not written as a PDF date.

#### `ModifiedText`

```csharp
string? ModifiedText { get; init; }
```

When it was last changed, exactly as the file writes it, which can be in any form; null when not given.

#### `ReplyTo`

```csharp
int? ReplyTo { get; init; }
```

The index, in the same list, of the annotation this one replies to; null when it is not a reply.

#### `Subject`

```csharp
string? Subject { get; init; }
```

What it is about; null when not given.

#### `Subtype`

```csharp
required string Subtype { get; init; }
```

The kind as the file names it, such as "Highlight" or "Stamp"; empty when it names none.

#### `Uri`

```csharp
string? Uri { get; init; }
```

The address a link opens; null when it opens none. It is as the file writes it and may be of any kind, a `javascript:` or `file:` address included: check it before opening or showing it as a link.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The kind and the text, for debugging.

## PdfAnnotationKind enum

```csharp
public enum PdfAnnotationKind
```

What an annotation is: see [`PdfReader.GetAnnotations`](#getannotations).

| Value | Meaning |
|---|---|
| `Other` | A kind this list does not name, such as a stamp or a drawing; [`PdfAnnotationInfo.Subtype`](#subtype) tells which. |
| `Text` | A note shown as an icon that opens. |
| `FreeText` | Text written straight on the page. |
| `Link` | A link to a web address or a place in the document. |
| `Highlight` | Text marked with a highlighter. |
| `Underline` | Underlined text. |
| `StrikeOut` | Text struck out. |
| `Squiggly` | Text underlined with a wavy line. |
| `Widget` | A form field's place on the page; [`PdfReader.GetFormFields`](#getformfields) gives its value. |

[All types](#types)

## PdfBookmarkInfo class

```csharp
public sealed class PdfBookmarkInfo
```

A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it.

[All types](#types) · Members: [`Children`](#children), [`IsOpen`](#isopen-1), [`PageIndex`](#pageindex-1), [`Title`](#title), [`Top`](#top)

### Properties

#### `Children`

```csharp
IReadOnlyList<PdfBookmarkInfo> Children { get; }
```

Nested bookmarks.

#### `IsOpen`

```csharp
bool IsOpen { get; }
```

True when the bookmark's children show when the document opens.

#### `PageIndex`

```csharp
int? PageIndex { get; }
```

The zero-based page the bookmark opens; null for a heading that only groups others, and for a bookmark that does something else, such as opening a web address.

#### `Title`

```csharp
string Title { get; }
```

The text shown in the viewer's bookmark panel.

#### `Top`

```csharp
double Top { get; }
```

Points from the top of the page that the bookmark scrolls to; 0 when it names no position.

## PdfBox record struct

```csharp
public readonly record struct PdfBox
```

A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the visible page (its crop box), y down, before the page's rotation. Its numbers can be handed straight to [`PdfCanvas`](API-Arkki-Pdf#pdfcanvas-class), or to a method such as [`PdfPage.AddSignatureField`](API-Arkki-Pdf#addsignaturefield), on the same page.

[All types](#types) · Members: [`Bottom`](#bottom), [`Height`](#height), [`Right`](#right), [`Width`](#width), [`X`](#x), [`Y`](#y)

### Constructors

```csharp
PdfBox(double X, double Y, double Width, double Height)
```

- `X`: The left edge.
- `Y`: The top edge.
- `Width`: The width.
- `Height`: The height.

### Properties

#### `Bottom`

```csharp
double Bottom { get; }
```

The bottom edge.

#### `Height`

```csharp
double Height { get; init; }
```

The height.

#### `Right`

```csharp
double Right { get; }
```

The right edge.

#### `Width`

```csharp
double Width { get; init; }
```

The width.

#### `X`

```csharp
double X { get; init; }
```

The left edge.

#### `Y`

```csharp
double Y { get; init; }
```

The top edge.

## PdfDestination class

```csharp
public sealed class PdfDestination
```

A place in the document that a link leads to, or that a name stands for: a page and where on it. See [`PdfReader.GetNamedDestinations`](#getnameddestinations) and [`PdfAnnotationInfo.Destination`](#destination).

[All types](#types) · Members: [`Left`](#left), [`Name`](#name-1), [`PageIndex`](#pageindex-2), [`Top`](#top-1), [`ToString`](#tostring-2)

### Properties

#### `Left`

```csharp
double? Left { get; }
```

How far from the left edge of the page the place is, in the page's canvas coordinates; null when not given.

#### `Name`

```csharp
string? Name { get; }
```

The destination's name, such as "chapter-3"; null when a link gives the place itself.

#### `PageIndex`

```csharp
int? PageIndex { get; }
```

The page, counted from zero; null when the file does not say, or names a page or a destination it does not have.

#### `Top`

```csharp
double? Top { get; }
```

How far down from the top of the page the place is, in the page's canvas coordinates; null when not given.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The name and the page, for debugging.

## PdfImageDifference class

```csharp
public sealed class PdfImageDifference
```

What differs between two pictures of a page, made by [`PdfPageImage.Compare`](#compare).

[All types](#types) · Members: [`Areas`](#areas), [`DifferentPixels`](#differentpixels), [`Height`](#height-1), [`IsSame`](#issame), [`Width`](#width-1), [`ToPng`](#topng), [`ToString`](#tostring-3)

### Properties

#### `Areas`

```csharp
IReadOnlyList<PdfBox> Areas { get; }
```

Where the pictures differ: a box around each group of differing pixels that lie close together, so that a changed word is one box and not one for each letter. The boxes are in the coordinates of the first picture's page, as [`PdfReader.ExtractText(int, PdfBox)`](#extracttext) takes them, from the top of the page down.

#### `DifferentPixels`

```csharp
int DifferentPixels { get; }
```

How many pixels are not the same in both pictures. A pixel that only one of them has is counted.

#### `Height`

```csharp
int Height { get; }
```

The height that was compared, in pixels: that of the higher picture.

#### `IsSame`

```csharp
bool IsSame { get; }
```

True when the pictures are of one size and no pixel differs.

#### `Width`

```csharp
int Width { get; }
```

The width that was compared, in pixels: that of the wider picture.

### Methods

#### `ToPng`

```csharp
byte[] ToPng()
```

The first picture in pale grey with every differing pixel in red, as a PNG file: something to look at when a test fails.

#### `ToString`

```csharp
override string ToString()
```

The number of differing pixels and of areas on one line.

## PdfPageBoxes class

```csharp
public sealed class PdfPageBoxes
```

The boxes of a page, which say what each part of a sheet is for: a printer cuts at the trim box, a viewer shows the crop box. They are in PDF user space, y up, before the page's rotation. A box the file leaves out has the value the standard gives it (ISO 32000-2, 14.11.2), and every box is cut to the media box.

[All types](#types) · Members: [`ArtBox`](#artbox), [`BleedBox`](#bleedbox), [`CropBox`](#cropbox), [`MediaBox`](#mediabox), [`Rotation`](#rotation), [`TrimBox`](#trimbox), [`ToCanvas`](#tocanvas)

### Properties

#### `ArtBox`

```csharp
PdfRectangle ArtBox { get; }
```

The page's meaningful content, as its maker states it. The crop box when the file gives none.

#### `BleedBox`

```csharp
PdfRectangle BleedBox { get; }
```

What a printer needs, with the bleed that is cut away. The crop box when the file gives none.

#### `CropBox`

```csharp
PdfRectangle CropBox { get; }
```

The visible page: what a viewer shows and the canvas covers. The media box when the file gives none.

#### `MediaBox`

```csharp
PdfRectangle MediaBox { get; }
```

The whole sheet the page is printed on.

#### `Rotation`

```csharp
int Rotation { get; }
```

How viewers turn the page, clockwise: 0, 90, 180 or 270 degrees. The boxes are of the page before that.

#### `TrimBox`

```csharp
PdfRectangle TrimBox { get; }
```

The finished page after cutting. The crop box when the file gives none.

### Methods

#### `ToCanvas`

```csharp
PdfBox ToCanvas(PdfRectangle rectangle)
```

A rectangle of this page, such as [`PdfPageBoxes.TrimBox`](#trimbox), in the page's canvas coordinates. What lies outside the visible page gets coordinates below zero or beyond its size.

## PdfPageImage class

```csharp
public sealed class PdfPageImage
```

A page as a picture, made by [`PdfReader.RenderPage`](#renderpage).

[All types](#types) · Members: [`Dpi`](#dpi), [`Height`](#height-2), [`IsComplete`](#iscomplete-1), [`Issues`](#issues), [`Pixels`](#pixels), [`Width`](#width-2), [`Compare`](#compare), [`ToJpeg`](#tojpeg), [`ToPng`](#topng-1)

### Properties

#### `Dpi`

```csharp
double Dpi { get; }
```

How many pixels an inch of the page takes.

#### `Height`

```csharp
int Height { get; }
```

The height in pixels.

#### `IsComplete`

```csharp
bool IsComplete { get; }
```

True when everything on the page was drawn, though perhaps with letters of another font; false when the picture lacks something or simplifies it.

#### `Issues`

```csharp
IReadOnlyList<PdfRenderIssue> Issues { get; }
```

What is not in the picture as the file has it: letters of another font, pictures and content that could not be drawn.

#### `Pixels`

```csharp
ReadOnlyMemory<byte> Pixels { get; }
```

The pixels row by row from the top, each as red, green, blue and opacity. The colours are not multiplied by the opacity.

#### `Width`

```csharp
int Width { get; }
```

The width in pixels.

### Methods

#### `Compare`

```csharp
PdfImageDifference Compare(PdfPageImage other, int tolerance = 0)
```

Compares the picture with another, pixel by pixel: one of the same page made by an earlier version of a program, or of another file. It answers the question of a test that holds a document's looks, "did anything move?", and says where. Pictures of different sizes can be compared: what only one of them has counts as different.

- `other`: The picture to compare with, at the same resolution.
- `tolerance`: How far a pixel's red, green, blue or opacity may be from the other's, from 0 to 255, and still be the same. 0 unless set: Arkki draws the same pixels on every machine, so its own pictures need none. A picture that went through JPEG needs some.

**Returns:** How many pixels differ and where on the page they are.

**Throws** `ArgumentNullException`: `other` is null.

**Throws** `ArgumentOutOfRangeException`: `tolerance` is not from 0 to 255.

#### `ToJpeg`

```csharp
byte[] ToJpeg(int quality = 90)
```

The picture as a JPEG file, which is smaller for pages with photographs. Transparent parts become white.

- `quality`: From 1, the smallest file, to 100, the best picture.

**Throws** `InvalidOperationException`: The picture is wider or higher than the 65 535 pixels a JPEG file can have.

#### `ToPng`

```csharp
byte[] ToPng()
```

The picture as a PNG file, which keeps every pixel as it is.

## PdfReadIssue class

```csharp
public sealed class PdfReadIssue
```

One thing on a page that could not be read. See [`PdfReader.GetReadReport()`](#getreadreport).

[All types](#types) · Members: [`Count`](#count), [`Detail`](#detail-1), [`FontName`](#fontname), [`Kind`](#kind-2), [`PageIndex`](#pageindex-3), [`ToString`](#tostring-4)

### Properties

#### `Count`

```csharp
required int Count { get; init; }
```

How many characters, how many pieces of content, or how many different pictures.

#### `Detail`

```csharp
string? Detail { get; init; }
```

Why content or a picture could not be decoded, in words; null for characters.

#### `FontName`

```csharp
string? FontName { get; init; }
```

The font of the characters, without the letters that mark a subset; null for content and pictures, and when the font has no name.

#### `Kind`

```csharp
required PdfReadIssueKind Kind { get; init; }
```

What could not be read.

#### `PageIndex`

```csharp
required int PageIndex { get; init; }
```

The page, counted from zero.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The finding in words, for a log.

## PdfReadIssueKind enum

```csharp
public enum PdfReadIssueKind
```

What a [`PdfReadIssue`](#pdfreadissue-class) is about.

| Value | Meaning |
|---|---|
| `UnknownCharacters` | Characters whose font does not say what they are. They are U+FFFD in the text. |
| `UnreadableContent` | A part of the page's content that could not be decoded. Its text is missing. |
| `UnreadableImage` | A picture in a coding Arkki does not decode, such as JBIG2, JPEG 2000 or a progressive JPEG. The text is not affected; the picture is kept as it is, and redaction removes it whole where an area touches it. |

[All types](#types)

## PdfReadReport class

```csharp
public sealed class PdfReadReport
```

What of a document's text and pictures could not be read. Made by [`PdfReader.GetReadReport()`](#getreadreport). Look at it before you trust the text of a file from outside: a character that cannot be identified is U+FFFD in the text, never a guess.

[All types](#types)

### Properties

#### `IsComplete`

```csharp
bool IsComplete { get; }
```

True when nothing was found: all content could be decoded, every character identified, and every picture is in a coding Arkki reads.

#### `IsTextComplete`

```csharp
bool IsTextComplete { get; }
```

True when the text is whole, whatever the pictures are: all content could be decoded and every character identified. Words in a picture are not text and are not reported.

#### `Issues`

```csharp
IReadOnlyList<PdfReadIssue> Issues { get; }
```

Everything found, page by page.

## PdfReader class

```csharp
public sealed class PdfReader
```

Reads an existing PDF file so that its pages can be imported into a [`PdfDocument`](API-Arkki-Pdf#pdfdocument-class). Supports cross-reference tables and streams, object streams, incremental updates, and rebuilds a damaged cross-reference by scanning the file. Encrypted files open with their user or owner password. A reader is immutable after [`PdfReader.Open(byte[], string)`](#open) apart from an internal object cache, so one reader is used by one thread at a time.

[All types](#types) · Members: [`Info`](#info), [`IsEncrypted`](#isencrypted), [`Language`](#language), [`PageCount`](#pagecount), [`Permissions`](#permissions), [`Version`](#version), [`ExtractText`](#extracttext), [`ExtractTextRuns`](#extracttextruns), [`FindText`](#findtext), [`GetActiveContent`](#getactivecontent), [`GetAnnotations`](#getannotations), [`GetAttachments`](#getattachments), [`GetBookmarks`](#getbookmarks), [`GetFormFields`](#getformfields), [`GetNamedDestinations`](#getnameddestinations), [`GetPageBoxes`](#getpageboxes), [`GetPageLabels`](#getpagelabels), [`GetPageRotation`](#getpagerotation), [`GetPageSize`](#getpagesize), [`GetReadReport`](#getreadreport), [`GetTagReport`](#gettagreport), [`GetTextLines`](#gettextlines), [`GetXmpMetadata`](#getxmpmetadata), [`Open`](#open), [`RenderPage`](#renderpage), [`SearchText`](#searchtext)

### Properties

#### `Info`

```csharp
PdfInfo Info { get; }
```

The document information: title, author and the rest, as the file states them.

#### `IsEncrypted`

```csharp
bool IsEncrypted { get; }
```

True when the file is encrypted (and was opened with a password that works).

#### `Language`

```csharp
string? Language { get; }
```

The natural language the catalog declares, such as "fi-FI"; null when none.

#### `PageCount`

```csharp
int PageCount { get; }
```

Number of pages.

#### `Permissions`

```csharp
PdfPermissions Permissions { get; }
```

What the file permits a reader without the owner password; [`PdfPermissions.All`](API-Arkki-Pdf#pdfpermissions-enum) for an unencrypted file or the owner.

#### `Version`

```csharp
string Version { get; }
```

The version from the file header, for example "1.7".

### Methods

#### `ExtractText`

```csharp
string ExtractText()
```

The text of every page, pages separated by a blank line.

**Throws** `InvalidDataException`: A page is damaged, or goes over a limit of [`PdfReaderOptions`](#pdfreaderoptions-class).

```csharp
string ExtractText(int pageIndex)
```

The text of a page (zero-based), in drawing order, with a line break where the baseline moves. Meant for tests and search, not for layout reconstruction.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

```csharp
string ExtractText(int pageIndex, PdfBox area)
```

The text inside a rectangle of a page (zero-based), in lines from top to bottom separated by line breaks: one box of a form, one column of a page. A character belongs to it when its middle lies inside. Empty when there is no text there.

- `pageIndex`: The page.
- `area`: The rectangle, in the page's canvas coordinates (see [`PdfBox`](#pdfbox-record-struct)).

**Throws** `ArgumentException`: The rectangle's width or height is negative, or a number is not finite.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

#### `ExtractTextRuns`

```csharp
IReadOnlyList<PdfTextRun> ExtractTextRuns(int pageIndex)
```

The text of a page (zero-based) as runs with the boxes they cover, in drawing order. A run is text written in one go on one line: a word or a line of a paragraph, a table cell. The boxes are in the coordinates the page's canvas draws in (see [`PdfTextRun`](#pdftextrun-class)), so text that is turned, or drawn on a page whose visible area does not start at the sheet's corner, still gets the box it shows in.

**Throws** `InvalidDataException`: The page holds more text than any real page does.

#### `FindText`

```csharp
IReadOnlyList<PdfTextRun> FindText(int pageIndex, string text, bool ignoreCase = false)
```

Finds every place `text` is written on a page (zero-based) and returns each as a run holding just the found text and its box: for putting a signature field next to "Signature:", say. The text is looked for inside each run of [`PdfReader.ExtractTextRuns`](#extracttextruns), so it is found when it lies on one line; letters are compared one by one, with or without regard to case.

Use this for a short label that is written in one go. For text that the page may draw in several pieces or wrap onto the next line, for a whole document, or for whole words, use [`PdfReader.SearchText(int, string, PdfTextSearchOptions)`](#searchtext).

**Throws** `ArgumentException`: `text` is empty.

#### `GetActiveContent`

```csharp
PdfActiveContent GetActiveContent()
```

Reports what the document could make a viewer do beyond showing its pages: scripts, programs it would start, addresses and files it opens, and the files inside it, each with its place and what sets it off. For checking a file from outside before a person opens it. Nothing is run, opened or fetched.

Every object of the file is looked at, so on a large file this takes as long as reading all of it.

**Throws** `InvalidDataException`: The file is over a limit set in [`PdfReaderOptions`](#pdfreaderoptions-class). Damage does not throw: it makes [`PdfActiveContent.IsComplete`](#iscomplete) false.

#### `GetAnnotations`

```csharp
IReadOnlyList<PdfAnnotationInfo> GetAnnotations(int pageIndex)
```

The annotations of a page (zero-based), in the order the file lists them, which is the order they are drawn in: reviewers' comments and marked text, links, and the places of form fields. One that is damaged is listed as [`PdfAnnotationKind.Other`](#pdfannotationkind-enum) with nothing in it. At most 100 000 are listed.

**Throws** `InvalidDataException`: The page's list is damaged.

#### `GetAttachments`

```csharp
IReadOnlyList<PdfAttachment> GetAttachments()
```

The files embedded in the document, in the order the file lists them: each with its name, description, MIME type and relationship to the document. An attachment's bytes are read when its [`PdfAttachment.Data`](API-Arkki-Pdf#data) is first asked for.

**Throws** `InvalidDataException`: The list of attachments is damaged.

#### `GetBookmarks`

```csharp
IReadOnlyList<PdfBookmarkInfo> GetBookmarks()
```

The document's outline: the top-level bookmarks, each with its title, the page it opens and the bookmarks under it. Empty when the document has none.

**Throws** `InvalidDataException`: The outline is damaged.

#### `GetFormFields`

```csharp
IReadOnlyList<PdfFormField> GetFormFields()
```

The form fields (AcroForm) of the document, by their fully qualified names.

**Throws** `InvalidDataException`: The form is damaged.

#### `GetNamedDestinations`

```csharp
IReadOnlyList<PdfDestination> GetNamedDestinations()
```

The places of the document that have a name, which links from inside and outside use ("manual.pdf#chapter-3"), in the order the file lists them. One that leads nowhere is listed without a page. When a name is given twice, the first counts. Empty when the document names no places.

**Throws** `InvalidDataException`: The list is damaged.

#### `GetPageBoxes`

```csharp
PdfPageBoxes GetPageBoxes(int pageIndex)
```

The boxes of a page (zero-based): the sheet, the visible page, and what a printer cuts and keeps. A box that is missing or damaged has the value the standard gives a missing one.

**Throws** `InvalidDataException`: An object the page refers to is damaged.

#### `GetPageLabels`

```csharp
IReadOnlyList<string>? GetPageLabels()
```

The label of every page as viewers show it, in page order: "iv" for the fourth page of a book whose preface has roman numbers, "A-1" for the first page of an appendix. Null when the document does not label its pages; they are then known by their numbers. A label can be empty, and two pages can have the same one.

**Throws** `InvalidDataException`: The labels are damaged.

#### `GetPageRotation`

```csharp
int GetPageRotation(int index)
```

The page's /Rotate, normalised to 0, 90, 180 or 270.

#### `GetPageSize`

```csharp
(double Width, double Height) GetPageSize(int index)
```

Page size in points, as the page's crop box (falling back to its media box) gives it, before rotation.

#### `GetReadReport`

```csharp
PdfReadReport GetReadReport()
```

What of the whole document could not be read; see `PdfReader.GetReadReport(int)`.

**Throws** `InvalidDataException`: A page holds more text than any real page does, or goes over a limit of [`PdfReaderOptions`](#pdfreaderoptions-class).

```csharp
PdfReadReport GetReadReport(int pageIndex)
```

What of a page (zero-based) could not be read: characters whose font does not say what they are, which text extraction gives as U+FFFD, content that could not be decoded, and pictures in a coding Arkki does not read.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or goes over a limit of [`PdfReaderOptions`](#pdfreaderoptions-class).

#### `GetTagReport`

```csharp
PdfTagReport GetTagReport()
```

Looks at the tags of the file, the structure a screen reader reads it by, and lists what a program can find wrong with them: content that is not tagged, pictures without a description, headings that skip a level, tables, lists and annotations put together wrongly, tags that do not lead to their content, a missing title or language. These are among the things PDF/UA-1 asks for, but the report is not a proof of that standard: it does not look at fonts or colours, and it cannot tell whether the tags say the right things.

**Returns:** The findings; for a file without tags, one that says so.

**Throws** `InvalidDataException`: The file goes over a limit of [`PdfReaderOptions`](#pdfreaderoptions-class), or its tags ask for more work than those of any real file.

#### `GetTextLines`

```csharp
IReadOnlyList<PdfTextLine> GetTextLines(int pageIndex)
```

The text of a page (zero-based) as lines in reading order, from top to bottom, whatever order the file draws it in. Text on one baseline is one line, read from left to right.

Columns are not told apart: two columns of prose side by side give lines that run across both, as a label and its amount on an invoice should. To read one column, ask for its part of the page with [`PdfReader.ExtractText(int, PdfBox)`](#extracttext), or take [`PdfTextLine.Runs`](#runs), whose boxes tell the columns apart. Text written in another direction than most of the page, such as a watermark, comes last.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

#### `GetXmpMetadata`

```csharp
byte[]? GetXmpMetadata()
```

The document's XMP metadata as the file has it: the XML packet in which a file says, among other things, which standards it claims to follow (PDF/A, PDF/UA, Factur-X). The bytes are the file's own and are not looked at, so read them as XML from a stranger: without a document type, and with a limit on the nesting.

**Returns:** The packet, usually UTF-8; null when the document has none.

**Throws** `InvalidDataException`: The metadata is damaged, or decodes past the reader's limits.

**Throws** `NotSupportedException`: The metadata is stored with a filter Arkki does not decode.

#### `Open`

```csharp
static PdfReader Open(Stream stream, PdfReaderOptions options)
```

Reads a PDF from a stream with a password and limits of the application's own: see [`PdfReaderOptions`](#pdfreaderoptions-class). The stream is read to its end and not kept; it stays open.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

```csharp
static PdfReader Open(Stream stream, string? password = null)
```

Reads a PDF from a stream, which is read to its end and stays open.

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

```csharp
static PdfReader Open(byte[] data, PdfReaderOptions options)
```

Reads a PDF file with a password and limits of the application's own: see [`PdfReaderOptions`](#pdfreaderoptions-class).

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

```csharp
static PdfReader Open(byte[] data, string? password = null)
```

Reads a PDF file. An encrypted file opens with its user or owner password (or none, when its user password is empty).

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** [`PdfPasswordException`](API-Arkki-Pdf#pdfpasswordexception-class): The file is encrypted and the password does not open it.

#### `RenderPage`

```csharp
PdfPageImage RenderPage(
    int pageIndex,
    PdfRenderOptions? options = null,
    CancellationToken cancellationToken = default)
```

Draws a page (zero-based) as a picture, turned the way it is shown. It is made for ordinary documents, such as invoices, reports, forms and scans, from any program. What could not be drawn as the file has it is listed in [`PdfPageImage.Issues`](#issues). The same file gives the same pixels on every machine.

- `pageIndex`: The page, counted from zero.
- `options`: The size, the background and more; null for the whole page on white at 96 pixels to the inch.
- `cancellationToken`: Stops the drawing: a service that draws files from strangers gives each page a time it may take.

**Throws** `ArgumentException`: [`PdfRenderOptions.Area`](#area) has no size or lies outside the page.

**Throws** `InvalidDataException`: The picture would have more pixels than [`PdfRenderOptions.MaxPixels`](#maxpixels), the page asks for more work or memory than any real page does, or it goes over a limit of [`PdfReaderOptions`](#pdfreaderoptions-class).

**Throws** `OperationCanceledException`: `cancellationToken` was cancelled.

#### `SearchText`

```csharp
IReadOnlyList<PdfTextMatch> SearchText(
    int pageIndex,
    string text,
    PdfTextSearchOptions? options = null)
```

Finds every place a text is written on one page (zero-based), as `PdfReader.SearchText(string, PdfTextSearchOptions)` does.

**Throws** `ArgumentException`: `text` is empty or only white space.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

```csharp
IReadOnlyList<PdfTextMatch> SearchText(string text, PdfTextSearchOptions? options = null)
```

Finds every place a text is written in the document, page by page and from the top of each page down. The text is found also when the page draws it in several pieces or wraps it onto the next line: white space in `text` matches any white space, a line break and the gap between two pieces included, and white space at its ends is ignored. Text that wraps inside a column is found as well as text across the page.

A text is not found across two pages, nor when a word in it is divided with a hyphen at the end of a line. A page whose content cannot be decoded holds no text.

- `text`: What to look for.
- `options`: How letters are compared; null compares them exactly.

**Returns:** The matches; none overlaps another that reads the same way.

**Throws** `ArgumentException`: `text` is empty or only white space.

**Throws** `InvalidDataException`: A page holds more text than any real page does, or is damaged.

## PdfReaderOptions class

```csharp
public sealed class PdfReaderOptions
```

How a file is opened: its password, and limits stricter than the reader's own, for a service that takes files from anywhere. Every limit starts at its built-in value, so options that set nothing open the same files as opening without options does. A limit can only be tightened: a value above the built-in one, or below 1, is refused with `ArgumentOutOfRangeException`.

A file that goes over a limit set here is refused with `InvalidDataException`, whose message names the limit: when the file is opened, or later by the method that reads the part concerned.

[All types](#types) · Members: [`MaxCharactersPerPage`](#maxcharactersperpage), [`MaxDecodedStreamBytes`](#maxdecodedstreambytes), [`MaxNestingDepth`](#maxnestingdepth), [`MaxObjects`](#maxobjects), [`MaxPages`](#maxpages), [`MaxTotalDecodedBytes`](#maxtotaldecodedbytes), [`Password`](#password)

### Properties

#### `MaxCharactersPerPage`

```csharp
int MaxCharactersPerPage { get; init; }
```

The most characters of text read from one page. The built-in value, which is also the maximum, is 4 000 000; a dense page of text has some thousands.

#### `MaxDecodedStreamBytes`

```csharp
int MaxDecodedStreamBytes { get; init; }
```

The most bytes one compressed or plain stream (a page's content, a font's character map, an attachment) may hold once decoded. The built-in value, which is also the maximum, is 256 MB (268 435 456).

#### `MaxNestingDepth`

```csharp
int MaxNestingDepth { get; init; }
```

How deep arrays and dictionaries may nest inside one another in one object. The built-in value, which is also the maximum, is 256; ordinary files stay below ten.

#### `MaxObjects`

```csharp
int MaxObjects { get; init; }
```

The most objects the file may list in its cross-reference, unused ones included. Unless it is set, only a file that lists more than 10 000 000 is refused.

#### `MaxPages`

```csharp
int MaxPages { get; init; }
```

The most pages the file may have. Unlimited unless set.

#### `MaxTotalDecodedBytes`

```csharp
long MaxTotalDecodedBytes { get; init; }
```

The most bytes all the streams one reader decodes may hold together, from opening the file on. Every decoding counts, so reading the text of the same page twice counts its content twice. Unlimited unless set.

#### `Password`

```csharp
string? Password { get; init; }
```

The user or owner password of an encrypted file; null for none.

## PdfRectangle record struct

```csharp
public readonly record struct PdfRectangle
```

A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's media box places, usually its bottom-left corner. [`PdfPageBoxes.ToCanvas`](#tocanvas) converts it to the canvas's coordinates.

[All types](#types) · Members: [`Bottom`](#bottom-1), [`Height`](#height-3), [`Left`](#left-1), [`Right`](#right-1), [`Top`](#top-2), [`Width`](#width-3)

### Constructors

```csharp
PdfRectangle(double Left, double Bottom, double Right, double Top)
```

- `Left`: The left edge.
- `Bottom`: The bottom edge.
- `Right`: The right edge.
- `Top`: The top edge.

### Properties

#### `Bottom`

```csharp
double Bottom { get; init; }
```

The bottom edge.

#### `Height`

```csharp
double Height { get; }
```

The height.

#### `Left`

```csharp
double Left { get; init; }
```

The left edge.

#### `Right`

```csharp
double Right { get; init; }
```

The right edge.

#### `Top`

```csharp
double Top { get; init; }
```

The top edge.

#### `Width`

```csharp
double Width { get; }
```

The width.

## PdfRenderIssue class

```csharp
public sealed class PdfRenderIssue
```

One thing that is not in a page's picture as the file has it. See [`PdfPageImage.Issues`](#issues).

[All types](#types) · Members: [`Count`](#count-1), [`Detail`](#detail-2), [`FontName`](#fontname-1), [`Kind`](#kind-3), [`ToString`](#tostring-5)

### Properties

#### `Count`

```csharp
required int Count { get; init; }
```

How many characters, or how many times something was painted.

#### `Detail`

```csharp
string? Detail { get; init; }
```

The reason in words; null for characters.

#### `FontName`

```csharp
string? FontName { get; init; }
```

The font of the characters, without the letters that mark a subset; null when the finding is not about a font, or the font has no name.

#### `Kind`

```csharp
required PdfRenderIssueKind Kind { get; init; }
```

What happened.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The finding in words, for a log.

## PdfRenderIssueKind enum

```csharp
public enum PdfRenderIssueKind
```

What a [`PdfRenderIssue`](#pdfrenderissue-class) is about.

| Value | Meaning |
|---|---|
| `FontReplaced` | The file does not have the font, only its name, and letters of a similar one were drawn. The words are the same and stand in the same places; the shapes of the letters differ. [`PdfRenderOptions.FindFont`](#findfont) can give the right one. |
| `CharacterNotDrawn` | Characters that are not in the picture: their font is damaged, or no font at hand has them. |
| `ImageNotDrawn` | A picture on the page that was left out, because it is in a coding Arkki does not decode, such as JBIG2, JPEG 2000 or a progressive JPEG, or is damaged. |
| `ContentNotDrawn` | A part of the page that was left out: content, a pattern or a shading that could not be read, or an annotation that does not say how it looks. |
| `Simplified` | Something that was drawn in a simpler way than the file asks for, such as a group whose parts are to cut each other out. |

[All types](#types)

## PdfRenderOptions class

```csharp
public sealed class PdfRenderOptions
```

How [`PdfReader.RenderPage`](#renderpage) draws a page. Options that set nothing give the whole page on white at 96 pixels to the inch, the size it has on a screen.

[All types](#types) · Members: [`Annotations`](#annotations), [`Area`](#area), [`Background`](#background), [`Dpi`](#dpi-1), [`FindFont`](#findfont), [`MaxPixels`](#maxpixels), [`Width`](#width-4)

### Properties

#### `Annotations`

```csharp
bool Annotations { get; init; }
```

Whether annotations are drawn: the fields of a form, stamps, highlights and signatures. True unless set. Those the file hides on a screen are not drawn.

#### `Area`

```csharp
PdfBox? Area { get; init; }
```

The part of the page to draw, in the coordinates the page's canvas draws in; null for all of it.

#### `Background`

```csharp
Color? Background { get; init; }
```

The colour of the paper; white unless set, and null for a picture that is transparent where nothing is drawn.

#### `Dpi`

```csharp
double Dpi { get; init; }
```

How many pixels an inch of the page takes, from 1 to 4800: 96 for a screen, 150 to 300 for printing or for reading text from the picture. Not used when [`PdfRenderOptions.Width`](#width-4) is set.

#### `FindFont`

```csharp
Func<string, byte[]?>? FindFont { get; init; }
```

Gives a font the file only names: it is called with the name, such as "Calibri-Bold", and returns the bytes of a TrueType, OpenType or Type 1 font, or null to have Arkki use its own letters. Arkki never looks for fonts on the machine by itself, so that a page looks the same everywhere.

#### `MaxPixels`

```csharp
int MaxPixels { get; init; }
```

The most pixels the picture may have; a page that would take more is refused. 50 million unless set, and at most 400 million. A pixel takes four bytes of memory.

#### `Width`

```csharp
int? Width { get; init; }
```

The picture's width in pixels, for a thumbnail or a place on a web page; the height follows from the page. Null to use [`PdfRenderOptions.Dpi`](#dpi-1).

## PdfTagIssue class

```csharp
public sealed class PdfTagIssue
```

One thing wrong with the tags of a file. See [`PdfReader.GetTagReport`](#gettagreport).

[All types](#types) · Members: [`Count`](#count-2), [`Detail`](#detail-3), [`Element`](#element), [`Kind`](#kind-4), [`PageIndex`](#pageindex-4), [`ToString`](#tostring-6)

### Properties

#### `Count`

```csharp
required int Count { get; init; }
```

How many: pieces of content, annotations, or elements when one finding stands for several.

#### `Detail`

```csharp
string? Detail { get; init; }
```

More about the finding in words, such as the tag that is not known or the name of the field; null when there is no more to say.

#### `Element`

```csharp
string? Element { get; init; }
```

The element, as the way to it from the top of the tree, such as `Document > Table[2] > TR[1] > TH[3]`: each tag as the file writes it, with its number among the elements of that tag under the same parent when there are several. Null for what is not about one element.

#### `Kind`

```csharp
required PdfTagIssueKind Kind { get; init; }
```

What is wrong.

#### `PageIndex`

```csharp
int? PageIndex { get; init; }
```

The page, counted from zero; null for what is about the whole document, and for an element that has nothing on a page.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The finding in words, for a log.

## PdfTagIssueKind enum

```csharp
public enum PdfTagIssueKind
```

What a [`PdfTagIssue`](#pdftagissue-class) is about. Each is something a program can tell; whether the tags say the right things takes a person.

| Value | Meaning |
|---|---|
| `NotTagged` | The file has no tags, or tags that hold nothing of its pages. Nothing else is looked at. |
| `NotMarkedAsTagged` | The file has tags but does not say that it is a tagged PDF (`/MarkInfo /Marked`), so a reader may not use them. |
| `Suspect` | The file says that its tags may be wrong or may not cover everything (`/Suspects`), as one merged with an untagged file does. |
| `NoTitle` | The document has no title, in its information or its metadata. A screen reader says the title first. |
| `TitleNotShown` | The document does not ask for its title to be shown in the window (`/DisplayDocTitle`), so the file's name is shown. |
| `NoLanguage` | The language of some text is not said: neither the document nor the element or one above it gives one, or what is given is not a language tag. |
| `UnknownTag` | A tag that is not one of the standard and that the file's role map does not lead to one. A reader cannot know what it is. |
| `FigureWithoutDescription` | A picture or a formula with no words in its place (`/Alt` or `/ActualText`). |
| `HeadingLevelSkipped` | A heading whose level skips one, such as 3 after 1, or a first heading that is not of level 1. |
| `TableStructure` | A part of a table in the wrong place: a row outside a table, a cell outside a row, or something else straight inside a table or a row. |
| `HeaderCellWithoutScope` | A header cell that does not say whether it heads its row or its column, in a table whose cells do not name their headers either. |
| `ListStructure` | A part of a list in the wrong place: an item outside a list, or something else straight inside a list or an item. |
| `ContentNotTagged` | Content of a page that is neither tagged nor marked as decoration. A screen reader passes it by, or reads it at a place of its own choosing. |
| `ArtifactNesting` | Decoration marked inside tagged content, or tagged content inside decoration. |
| `ContentWithoutElement` | Content that is marked for the tags, with a number, but that no element holds. |
| `ElementWithoutContent` | An element that holds marked content its page does not have. |
| `ParentTreeMismatch` | The table that leads from a page's content back to its elements (`/ParentTree`) is missing, or names another element than the one that holds the content. |
| `AnnotationNotTagged` | A link, a form field or another annotation that is shown and that no element holds. |
| `AnnotationInWrongTag` | A link that is not in a Link element, a form field not in a Form element, or another annotation not in an Annot element. |
| `AnnotationWithoutDescription` | A form field without a name to say (`/TU`), a link without a description (`/Contents`), or another annotation with neither a description nor an alternative text on its element. |
| `TabOrderNotByStructure` | A page with annotations that does not ask for them to be gone through in the order of the tags (`/Tabs /S`). |
| `ContentNotRead` | A page's content could not be decoded, so what is tagged on it could not be looked at. |

[All types](#types)

## PdfTagReport class

```csharp
public sealed class PdfTagReport
```

What a program can find wrong with the tags of a file, the structure a screen reader reads it by. Made by [`PdfReader.GetTagReport`](#gettagreport). An empty report does not make a document accessible: whether a description says what its picture shows, and whether the order of the tags is the order a person would read in, takes a person to say.

[All types](#types) · Members: [`IsClean`](#isclean), [`IsComplete`](#iscomplete-3), [`IsTagged`](#istagged), [`Issues`](#issues-2), [`PdfUAPart`](#pdfuapart)

### Properties

#### `IsClean`

```csharp
bool IsClean { get; }
```

True when the file is tagged, all of it could be looked at and nothing was found.

#### `IsComplete`

```csharp
bool IsComplete { get; }
```

True when all of the file could be looked at; false when a page's content could not be decoded, so more may be wrong than is listed.

#### `IsTagged`

```csharp
bool IsTagged { get; }
```

True when the file has tags that hold something of its pages.

#### `Issues`

```csharp
IReadOnlyList<PdfTagIssue> Issues { get; }
```

Everything found: first what is about the whole document, then the elements in the order of the tags, then the pages.

#### `PdfUAPart`

```csharp
int? PdfUAPart { get; }
```

The part of PDF/UA the file's metadata says it follows, such as 1; null when it makes no such claim. The claim is the file's own and is not proven by an empty report.

## PdfTextLine class

```csharp
public sealed class PdfTextLine
```

A line of text on a page: the runs that stand on one baseline, from left to right as the text reads. Made by [`PdfReader.GetTextLines`](#gettextlines).

[All types](#types) · Members: [`Box`](#box), [`Runs`](#runs), [`Text`](#text), [`ToString`](#tostring-7)

### Properties

#### `Box`

```csharp
PdfBox Box { get; }
```

The box around the whole line, in the page's canvas coordinates.

#### `Runs`

```csharp
IReadOnlyList<PdfTextRun> Runs { get; }
```

The runs of the line, each with its own box: the cells of a table row, for example.

#### `Text`

```csharp
string Text { get; }
```

The text, with one space where two runs stand apart, however wide the gap between them is.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The text, for debugging.

## PdfTextMatch class

```csharp
public sealed class PdfTextMatch
```

A place where searched text was found: see [`PdfReader.SearchText(string, PdfTextSearchOptions)`](#searchtext).

[All types](#types) · Members: [`Boxes`](#boxes-1), [`PageIndex`](#pageindex-5), [`Text`](#text-1), [`ToString`](#tostring-8)

### Properties

#### `Boxes`

```csharp
IReadOnlyList<PdfBox> Boxes { get; }
```

Where the text is, in the page's canvas coordinates: one box for each line it touches, in reading order. There is always at least one.

#### `PageIndex`

```csharp
int PageIndex { get; }
```

The page the text is on, counted from zero.

#### `Text`

```csharp
string Text { get; }
```

The text as the page has it, with a line break (`\n`) where it wraps.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The text and its page, for debugging.

## PdfTextRun class

```csharp
public sealed class PdfTextRun
```

A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. The box is in the coordinates the page's canvas draws in: the origin at the top-left corner of the visible page (its crop box), y down, in points, before the page's rotation. So a box can be handed straight to [`PdfCanvas`](API-Arkki-Pdf#pdfcanvas-class) or to a method such as [`PdfPage.AddSignatureField`](API-Arkki-Pdf#addsignaturefield) on the same page.

[All types](#types) · Members: [`FontSize`](#fontsize), [`Height`](#height-4), [`Text`](#text-2), [`Width`](#width-5), [`X`](#x-1), [`Y`](#y-1)

### Properties

#### `FontSize`

```csharp
double FontSize { get; }
```

The size the text shows at, in points, after any scaling the page applies.

#### `Height`

```csharp
double Height { get; }
```

The height of the box: from the top of the font's tall letters to the bottom of its descenders.

#### `Text`

```csharp
string Text { get; }
```

The text.

#### `Width`

```csharp
double Width { get; }
```

The width of the box.

#### `X`

```csharp
double X { get; }
```

The left edge of the box.

#### `Y`

```csharp
double Y { get; }
```

The top edge of the box.

## PdfTextSearchOptions class

```csharp
public sealed class PdfTextSearchOptions
```

How [`PdfReader.SearchText(string, PdfTextSearchOptions)`](#searchtext) compares letters. With nothing set, letters must be the same characters. No option depends on a language or on the machine's settings.

[All types](#types)

### Properties

#### `IgnoreCase`

```csharp
bool IgnoreCase { get; init; }
```

Upper and lower case match each other.

#### `IgnoreCharacterForms`

```csharp
bool IgnoreCharacterForms { get; init; }
```

Characters that differ only in form match each other (Unicode's compatibility equivalence, NFKC): the ligature "ﬁ" matches "fi", a full-width "１" matches "1", and "ä" matches an "a" followed by a combining diaeresis, which is how some programs write it. An "a" still does not match "ä".

#### `WholeWords`

```csharp
bool WholeWords { get; init; }
```

The text is found only as whole words: no letter, digit or underscore may stand next to a letter or digit at either end of it.
