# Arkki.Pdf.Reading

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Reading;`

| Type | Kind | Summary |
|---|---|---|
| [PdfActiveContent](#pdfactivecontent-class) | class | What a document could make a viewer do beyond showing pages: scripts, programs to start, addresses to open, files inside it. |
| [PdfActiveContentItem](#pdfactivecontentitem-class) | class | One piece of active content: what it is, where it is and what sets it off. |
| [PdfActiveContentKind](#pdfactivecontentkind-enum) | enum | What a piece of active content does when a viewer lets it: see `PdfReader.GetActiveContent`. |
| [PdfActiveContentPlace](#pdfactivecontentplace-enum) | enum | Where in a document active content was found: see `PdfReader.GetActiveContent`. |
| [PdfAnnotationFlags](#pdfannotationflags-enum) | enum | How viewers are asked to treat an annotation. |
| [PdfAnnotationInfo](#pdfannotationinfo-class) | class | An annotation of a page: a reviewer's comment, marked text, a link, or a form field's place. |
| [PdfAnnotationKind](#pdfannotationkind-enum) | enum | What an annotation is: see `PdfReader.GetAnnotations`. |
| [PdfBookmarkInfo](#pdfbookmarkinfo-class) | class | A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it. |
| [PdfBox](#pdfbox-record-struct) | record struct | A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the visible page (its crop box), y down, before the page's rotation. |
| [PdfDestination](#pdfdestination-class) | class | A place in the document that a link leads to, or that a name stands for: a page and where on it. |
| [PdfPageBoxes](#pdfpageboxes-class) | class | The boxes of a page, which say what each part of a sheet is for: a printer cuts at the trim box, a viewer shows the crop box. |
| [PdfReader](#pdfreader-class) | class | Reads an existing PDF file so that its pages can be imported into a `PdfDocument`. |
| [PdfReaderOptions](#pdfreaderoptions-class) | class | How a file is opened: its password, and limits stricter than the reader's own, for a service that takes files from anywhere. |
| [PdfRectangle](#pdfrectangle-record-struct) | record struct | A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's media box places, usually its bottom-left corner. |
| [PdfTextLine](#pdftextline-class) | class | A line of text on a page: the runs that stand on one baseline, from left to right as the text reads. |
| [PdfTextMatch](#pdftextmatch-class) | class | A place where searched text was found: see `PdfReader.SearchText`. |
| [PdfTextRun](#pdftextrun-class) | class | A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. |
| [PdfTextSearchOptions](#pdftextsearchoptions-class) | class | How `PdfReader.SearchText` compares letters. |

## PdfActiveContent class

```csharp
public sealed class PdfActiveContent
```

What a document could make a viewer do beyond showing pages: scripts, programs to start, addresses to open, files inside it. Made by `PdfReader.GetActiveContent`, which runs and opens nothing.

An empty report is not a promise that a file is harmless: a file can also attack a viewer through damaged fonts or images, which this does not look for.

### Properties

```csharp
bool HasEmbeddedFiles { get; }
```

True when there are files inside the document, attached to it, to a page or to a comment.

```csharp
bool HasExternalLinks { get; }
```

True when something opens an address or another document.

```csharp
bool HasJavaScript { get; }
```

True when the file holds a script outside an XFA form, a link to a `javascript:` address included.

```csharp
bool HasLaunchActions { get; }
```

True when something starts a program or opens a file on the computer.

```csharp
bool IsComplete { get; }
```

False when a part of the file could not be read, or held more than is listed (100 000 findings): there may then be more than `PdfActiveContent.Items` tells. Treat such a file as if it had what you look for.

```csharp
IReadOnlyList<PdfActiveContentItem> Items { get; }
```

Everything found: first what belongs to the document, then its form, its pages in order, its bookmarks, and last what was found elsewhere in the file.

```csharp
bool RunsOnOpen { get; }
```

True when something is set off by opening the document or one of its pages, without a click.

### Methods

```csharp
bool Has(PdfActiveContentKind kind)
```

True when something of this kind was found.

## PdfActiveContentItem class

```csharp
public sealed class PdfActiveContentItem
```

One piece of active content: what it is, where it is and what sets it off. See `PdfReader.GetActiveContent`.

### Properties

```csharp
string? Detail { get; init; }
```

What it is about: the address, the file's name, the viewer command, or for a script its length ("120 characters"). Null when there is nothing to tell. It is text from the file: do not open it, or show it as a link, unchecked.

```csharp
PdfActiveContentKind Kind { get; init; }
```

What it does.

```csharp
string? Name { get; init; }
```

The name of the form field, bookmark or listed script it belongs to; null when it has none.

```csharp
int? ObjectNumber { get; init; }
```

The number of the object it was found in, for `PdfActiveContentPlace.Elsewhere`; otherwise null.

```csharp
int? PageIndex { get; init; }
```

The page, counted from zero, for a page, an annotation, or a form field seen on a page; otherwise null.

```csharp
PdfActiveContentPlace Place { get; init; }
```

Where it was found.

```csharp
bool RunsOnOpen { get; init; }
```

True when it needs no click: it is set off by opening the document or one of its pages, in a viewer that allows it.

```csharp
string? Trigger { get; init; }
```

What sets it off, in words, such as "the page is opened" or "a key is typed"; null when it is a click, or not known.

```csharp
string Type { get; init; }
```

The kind as the file names it, such as "JavaScript", "GoToR" or "FileAttachment".

### Methods

```csharp
string ToString()
```

The finding in words, for a log.

## PdfActiveContentKind enum

```csharp
public enum PdfActiveContentKind
```

What a piece of active content does when a viewer lets it: see `PdfReader.GetActiveContent`.

| Value | Meaning |
|---|---|
| `Other` | An action of a kind this list does not name; `PdfActiveContentItem.Type` tells which. |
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

## PdfActiveContentPlace enum

```csharp
public enum PdfActiveContentPlace
```

Where in a document active content was found: see `PdfReader.GetActiveContent`.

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

## PdfAnnotationFlags enum

```csharp
public enum PdfAnnotationFlags
```

How viewers are asked to treat an annotation. The values are those of the PDF standard (ISO 32000-2, 12.5.3).

| Value | Meaning |
|---|---|
| `None` | Nothing special. Such an annotation is shown on screen but not printed. |
| `Invisible` | Not shown when the viewer does not know the annotation's kind. |
| `Hidden` | Neither shown nor printed. |
| `Print` | Printed with the page. |
| `NoZoom` | Keeps its size when the page is zoomed. |
| `NoRotate` | Stays upright when the page is turned. |
| `NoView` | Not shown on screen, though it may be printed. |
| `ReadOnly` | The user may not change it. |
| `Locked` | It may not be moved or deleted. |
| `ToggleNoView` | `PdfAnnotationFlags.NoView` is turned round while the pointer is over it. |
| `LockedContents` | Its text may not be changed. |

## PdfAnnotationInfo class

```csharp
public sealed class PdfAnnotationInfo
```

An annotation of a page: a reviewer's comment, marked text, a link, or a form field's place. Everything in it is what the file says; the author's name, for one, is proof of nothing. See `PdfReader.GetAnnotations`.

### Properties

```csharp
string? Author { get; init; }
```

Who made it, as the program that wrote it put it; null when not given. For a form field, null.

```csharp
PdfBox Bounds { get; init; }
```

The rectangle the annotation takes, in the page's canvas coordinates.

```csharp
IReadOnlyList<PdfBox> Boxes { get; init; }
```

The places marked, in the page's canvas coordinates: a highlight over three lines has three boxes. The bounds alone when the file does not list them. `PdfReader.ExtractText` gives the text in one.

```csharp
Color? Color { get; init; }
```

Its colour; null when it has none. A grey or CMYK colour is converted to RGB.

```csharp
string? Contents { get; init; }
```

The comment's text, or the description of what has none; null when not given.

```csharp
PdfDestination? Destination { get; init; }
```

The place in this document a link leads to; null when it leads to none.

```csharp
PdfAnnotationFlags Flags { get; init; }
```

Whether it is hidden, printed, locked and so on.

```csharp
bool? IsOpen { get; init; }
```

Whether it is shown open, for a note or its pop-up window; null when the file does not say.

```csharp
PdfAnnotationKind Kind { get; init; }
```

What the annotation is.

```csharp
DateTimeOffset? Modified { get; init; }
```

When it was last changed; null when not given or not written as a PDF date.

```csharp
string? ModifiedText { get; init; }
```

When it was last changed, exactly as the file writes it, which can be in any form; null when not given.

```csharp
int? ReplyTo { get; init; }
```

The index, in the same list, of the annotation this one replies to; null when it is not a reply.

```csharp
string? Subject { get; init; }
```

What it is about; null when not given.

```csharp
string Subtype { get; init; }
```

The kind as the file names it, such as "Highlight" or "Stamp"; empty when it names none.

```csharp
string? Uri { get; init; }
```

The address a link opens; null when it opens none. It is as the file writes it and may be of any kind, a `javascript:` or `file:` address included: check it before opening or showing it as a link.

### Methods

```csharp
string ToString()
```

The kind and the text, for debugging.

## PdfAnnotationKind enum

```csharp
public enum PdfAnnotationKind
```

What an annotation is: see `PdfReader.GetAnnotations`.

| Value | Meaning |
|---|---|
| `Other` | A kind this list does not name, such as a stamp or a drawing; `PdfAnnotationInfo.Subtype` tells which. |
| `Text` | A note shown as an icon that opens. |
| `FreeText` | Text written straight on the page. |
| `Link` | A link to a web address or a place in the document. |
| `Highlight` | Text marked with a highlighter. |
| `Underline` | Underlined text. |
| `StrikeOut` | Text struck out. |
| `Squiggly` | Text underlined with a wavy line. |
| `Widget` | A form field's place on the page; `PdfReader.GetFormFields` gives its value. |

## PdfBookmarkInfo class

```csharp
public sealed class PdfBookmarkInfo
```

A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it.

### Properties

```csharp
IReadOnlyList<PdfBookmarkInfo> Children { get; }
```

Nested bookmarks.

```csharp
bool IsOpen { get; }
```

True when the bookmark's children show when the document opens.

```csharp
int? PageIndex { get; }
```

The zero-based page the bookmark opens; null for a heading that only groups others, and for a bookmark that does something else, such as opening a web address.

```csharp
string Title { get; }
```

The text shown in the viewer's bookmark panel.

```csharp
double Top { get; }
```

Points from the top of the page that the bookmark scrolls to; 0 when it names no position.

## PdfBox record struct

```csharp
public record struct PdfBox
```

A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the visible page (its crop box), y down, before the page's rotation. Its numbers can be handed straight to `PdfCanvas`, or to a method such as `PdfPage.AddSignatureField`, on the same page.

- `X`: The left edge.
- `Y`: The top edge.
- `Width`: The width.
- `Height`: The height.

### Constructors

```csharp
PdfBox(double X, double Y, double Width, double Height)
```

A rectangle on a page, in the coordinates the page's canvas draws in: points from the top-left corner of the visible page (its crop box), y down, before the page's rotation. Its numbers can be handed straight to `PdfCanvas`, or to a method such as `PdfPage.AddSignatureField`, on the same page.

- `X`: The left edge.
- `Y`: The top edge.
- `Width`: The width.
- `Height`: The height.

### Properties

```csharp
double Bottom { get; }
```

The bottom edge.

```csharp
double Height { get; init; }
```

The height.

```csharp
double Right { get; }
```

The right edge.

```csharp
double Width { get; init; }
```

The width.

```csharp
double X { get; init; }
```

The left edge.

```csharp
double Y { get; init; }
```

The top edge.

## PdfDestination class

```csharp
public sealed class PdfDestination
```

A place in the document that a link leads to, or that a name stands for: a page and where on it. See `PdfReader.GetNamedDestinations` and `PdfAnnotationInfo.Destination`.

### Properties

```csharp
double? Left { get; }
```

How far from the left edge of the page the place is, in the page's canvas coordinates; null when not given.

```csharp
string? Name { get; }
```

The destination's name, such as "chapter-3"; null when a link gives the place itself.

```csharp
int? PageIndex { get; }
```

The page, counted from zero; null when the file does not say, or names a page or a destination it does not have.

```csharp
double? Top { get; }
```

How far down from the top of the page the place is, in the page's canvas coordinates; null when not given.

### Methods

```csharp
string ToString()
```

The name and the page, for debugging.

## PdfPageBoxes class

```csharp
public sealed class PdfPageBoxes
```

The boxes of a page, which say what each part of a sheet is for: a printer cuts at the trim box, a viewer shows the crop box. They are in PDF user space, y up, before the page's rotation. A box the file leaves out has the value the standard gives it (ISO 32000-2, 14.11.2), and every box is cut to the media box.

### Properties

```csharp
PdfRectangle ArtBox { get; }
```

The page's meaningful content, as its maker states it. The crop box when the file gives none.

```csharp
PdfRectangle BleedBox { get; }
```

What a printer needs, with the bleed that is cut away. The crop box when the file gives none.

```csharp
PdfRectangle CropBox { get; }
```

The visible page: what a viewer shows and the canvas covers. The media box when the file gives none.

```csharp
PdfRectangle MediaBox { get; }
```

The whole sheet the page is printed on.

```csharp
int Rotation { get; }
```

How viewers turn the page, clockwise: 0, 90, 180 or 270 degrees. The boxes are of the page before that.

```csharp
PdfRectangle TrimBox { get; }
```

The finished page after cutting. The crop box when the file gives none.

### Methods

```csharp
PdfBox ToCanvas(PdfRectangle rectangle)
```

A rectangle of this page, such as `PdfPageBoxes.TrimBox`, in the page's canvas coordinates. What lies outside the visible page gets coordinates below zero or beyond its size.

## PdfReader class

```csharp
public sealed class PdfReader
```

Reads an existing PDF file so that its pages can be imported into a `PdfDocument`. Supports cross-reference tables and streams, object streams, incremental updates, and rebuilds a damaged cross-reference by scanning the file. Encrypted files open with their user or owner password. A reader is immutable after `PdfReader.Open` apart from an internal object cache, so one reader is used by one thread at a time.

### Properties

```csharp
PdfInfo Info { get; }
```

The document information: title, author and the rest, as the file states them.

```csharp
bool IsEncrypted { get; }
```

True when the file is encrypted (and was opened with a password that works).

```csharp
string? Language { get; }
```

The natural language the catalog declares, such as "fi-FI"; null when none.

```csharp
int PageCount { get; }
```

Number of pages.

```csharp
PdfPermissions Permissions { get; }
```

What the file permits a reader without the owner password; `PdfPermissions.All` for an unencrypted file or the owner.

```csharp
string Version { get; }
```

The version from the file header, for example "1.7".

### Methods

```csharp
(double, double) GetPageSize(int index)
```

Page size in points, as the page's crop box (falling back to its media box) gives it, before rotation.

```csharp
string ExtractText()
```

The text of every page, pages separated by a blank line.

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
- `area`: The rectangle, in the page's canvas coordinates (see `PdfBox`).

**Throws** `ArgumentException`: The rectangle's width or height is negative, or a number is not finite.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

```csharp
IReadOnlyList<PdfTextRun> ExtractTextRuns(int pageIndex)
```

The text of a page (zero-based) as runs with the boxes they cover, in drawing order. A run is text written in one go on one line: a word or a line of a paragraph, a table cell. The boxes are in the coordinates the page's canvas draws in (see `PdfTextRun`), so text that is turned, or drawn on a page whose visible area does not start at the sheet's corner, still gets the box it shows in.

**Throws** `InvalidDataException`: The page holds more text than any real page does.

```csharp
IReadOnlyList<PdfTextRun> FindText(int pageIndex, string text, bool ignoreCase = false)
```

Finds every place `text` is written on a page (zero-based) and returns each as a run holding just the found text and its box: for putting a signature field next to "Signature:", say. The text is looked for inside each run of `PdfReader.ExtractTextRuns`, so it is found when it lies on one line; letters are compared one by one, with or without regard to case.

Use this for a short label that is written in one go. For text that the page may draw in several pieces or wrap onto the next line, for a whole document, or for whole words, use `PdfReader.SearchText`.

**Throws** `ArgumentException`: `text` is empty.

```csharp
PdfActiveContent GetActiveContent()
```

Reports what the document could make a viewer do beyond showing its pages: scripts, programs it would start, addresses and files it opens, and the files inside it, each with its place and what sets it off. For checking a file from outside before a person opens it. Nothing is run, opened or fetched.

Every object of the file is looked at, so on a large file this takes as long as reading all of it.

**Throws** `InvalidDataException`: The file is over a limit set in `PdfReaderOptions`. Damage does not throw: it makes `PdfActiveContent.IsComplete` false.

```csharp
IReadOnlyList<PdfAnnotationInfo> GetAnnotations(int pageIndex)
```

The annotations of a page (zero-based), in the order the file lists them, which is the order they are drawn in: reviewers' comments and marked text, links, and the places of form fields. One that is damaged is listed as `PdfAnnotationKind.Other` with nothing in it. At most 100 000 are listed.

**Throws** `InvalidDataException`: The page's list is damaged.

```csharp
IReadOnlyList<PdfAttachment> GetAttachments()
```

The files embedded in the document, in the order the file lists them: each with its name, description, MIME type and relationship to the document. An attachment's bytes are read when its `PdfAttachment.Data` is first asked for.

**Throws** `InvalidDataException`: The list of attachments is damaged.

```csharp
IReadOnlyList<PdfBookmarkInfo> GetBookmarks()
```

The document's outline: the top-level bookmarks, each with its title, the page it opens and the bookmarks under it. Empty when the document has none.

**Throws** `InvalidDataException`: The outline is damaged.

```csharp
IReadOnlyList<PdfFormField> GetFormFields()
```

The form fields (AcroForm) of the document, by their fully qualified names.

**Throws** `InvalidDataException`: The form is damaged.

```csharp
IReadOnlyList<PdfDestination> GetNamedDestinations()
```

The places of the document that have a name, which links from inside and outside use ("manual.pdf#chapter-3"), in the order the file lists them. One that leads nowhere is listed without a page. When a name is given twice, the first counts. Empty when the document names no places.

**Throws** `InvalidDataException`: The list is damaged.

```csharp
PdfPageBoxes GetPageBoxes(int pageIndex)
```

The boxes of a page (zero-based): the sheet, the visible page, and what a printer cuts and keeps. A box that is missing or damaged has the value the standard gives a missing one.

**Throws** `InvalidDataException`: An object the page refers to is damaged.

```csharp
IReadOnlyList<string>? GetPageLabels()
```

The label of every page as viewers show it, in page order: "iv" for the fourth page of a book whose preface has roman numbers, "A-1" for the first page of an appendix. Null when the document does not label its pages; they are then known by their numbers. A label can be empty, and two pages can have the same one.

**Throws** `InvalidDataException`: The labels are damaged.

```csharp
int GetPageRotation(int index)
```

The page's /Rotate, normalised to 0, 90, 180 or 270.

```csharp
IReadOnlyList<PdfTextLine> GetTextLines(int pageIndex)
```

The text of a page (zero-based) as lines in reading order, from top to bottom, whatever order the file draws it in. Text on one baseline is one line, read from left to right.

Columns are not told apart: two columns of prose side by side give lines that run across both, as a label and its amount on an invoice should. To read one column, ask for its part of the page with `PdfReader.ExtractText`, or take `PdfTextLine.Runs`, whose boxes tell the columns apart. Text written in another direction than most of the page, such as a watermark, comes last.

**Throws** `InvalidDataException`: The page holds more text than any real page does, or is damaged.

```csharp
static PdfReader Open(Stream stream, PdfReaderOptions options)
```

Reads a PDF from a stream with a password and limits of the application's own: see `PdfReaderOptions`. The stream is read to its end and not kept; it stays open.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** `PdfPasswordException`: The file is encrypted and the password does not open it.

```csharp
static PdfReader Open(Stream stream, string? password = null)
```

Reads a PDF from a stream (read to its end).

```csharp
static PdfReader Open(byte[] data, PdfReaderOptions options)
```

Reads a PDF file with a password and limits of the application's own: see `PdfReaderOptions`.

**Throws** `InvalidDataException`: The data is not a PDF file, is damaged beyond repair, or goes over a limit.

**Throws** `PdfPasswordException`: The file is encrypted and the password does not open it.

```csharp
static PdfReader Open(byte[] data, string? password = null)
```

Reads a PDF file. An encrypted file opens with its user or owner password (or none, when its user password is empty).

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** `PdfPasswordException`: The file is encrypted and the password does not open it.

```csharp
IReadOnlyList<PdfTextMatch> SearchText(int pageIndex, string text, PdfTextSearchOptions? options = null)
```

Finds every place a text is written on one page (zero-based), as `PdfReader.SearchText` does.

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

### Properties

```csharp
int MaxCharactersPerPage { get; init; }
```

The most characters of text read from one page. The built-in value, which is also the maximum, is 4 000 000; a dense page of text has some thousands.

```csharp
int MaxDecodedStreamBytes { get; init; }
```

The most bytes one compressed or plain stream (a page's content, a font's character map, an attachment) may hold once decoded. The built-in value, which is also the maximum, is 256 MB (268 435 456).

```csharp
int MaxNestingDepth { get; init; }
```

How deep arrays and dictionaries may nest inside one another in one object. The built-in value, which is also the maximum, is 256; ordinary files stay below ten.

```csharp
int MaxObjects { get; init; }
```

The most objects the file may list in its cross-reference, unused ones included. Unless it is set, only a file that lists more than 10 000 000 is refused.

```csharp
int MaxPages { get; init; }
```

The most pages the file may have. Unlimited unless set.

```csharp
long MaxTotalDecodedBytes { get; init; }
```

The most bytes all the streams one reader decodes may hold together, from opening the file on. Every decoding counts, so reading the text of the same page twice counts its content twice. Unlimited unless set.

```csharp
string? Password { get; init; }
```

The user or owner password of an encrypted file; null for none.

## PdfRectangle record struct

```csharp
public record struct PdfRectangle
```

A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's media box places, usually its bottom-left corner. `PdfPageBoxes.ToCanvas` converts it to the canvas's coordinates.

- `Left`: The left edge.
- `Bottom`: The bottom edge.
- `Right`: The right edge.
- `Top`: The top edge.

### Constructors

```csharp
PdfRectangle(double Left, double Bottom, double Right, double Top)
```

A rectangle in PDF user space, the coordinates a file itself uses: points with y up, from an origin the page's media box places, usually its bottom-left corner. `PdfPageBoxes.ToCanvas` converts it to the canvas's coordinates.

- `Left`: The left edge.
- `Bottom`: The bottom edge.
- `Right`: The right edge.
- `Top`: The top edge.

### Properties

```csharp
double Bottom { get; init; }
```

The bottom edge.

```csharp
double Height { get; }
```

The height.

```csharp
double Left { get; init; }
```

The left edge.

```csharp
double Right { get; init; }
```

The right edge.

```csharp
double Top { get; init; }
```

The top edge.

```csharp
double Width { get; }
```

The width.

## PdfTextLine class

```csharp
public sealed class PdfTextLine
```

A line of text on a page: the runs that stand on one baseline, from left to right as the text reads. Made by `PdfReader.GetTextLines`.

### Properties

```csharp
PdfBox Box { get; }
```

The box around the whole line, in the page's canvas coordinates.

```csharp
IReadOnlyList<PdfTextRun> Runs { get; }
```

The runs of the line, each with its own box: the cells of a table row, for example.

```csharp
string Text { get; }
```

The text, with one space where two runs stand apart, however wide the gap between them is.

### Methods

```csharp
string ToString()
```

The text, for debugging.

## PdfTextMatch class

```csharp
public sealed class PdfTextMatch
```

A place where searched text was found: see `PdfReader.SearchText`.

### Properties

```csharp
IReadOnlyList<PdfBox> Boxes { get; }
```

Where the text is, in the page's canvas coordinates: one box for each line it touches, in reading order. There is always at least one.

```csharp
int PageIndex { get; }
```

The page the text is on, counted from zero.

```csharp
string Text { get; }
```

The text as the page has it, with a line break (`\n`) where it wraps.

### Methods

```csharp
string ToString()
```

The text and its page, for debugging.

## PdfTextRun class

```csharp
public sealed class PdfTextRun
```

A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. The box is in the coordinates the page's canvas draws in: the origin at the top-left corner of the visible page (its crop box), y down, in points, before the page's rotation. So a box can be handed straight to `PdfCanvas` or to a method such as `PdfPage.AddSignatureField` on the same page.

### Properties

```csharp
double FontSize { get; }
```

The size the text shows at, in points, after any scaling the page applies.

```csharp
double Height { get; }
```

The height of the box: from the top of the font's tall letters to the bottom of its descenders.

```csharp
string Text { get; }
```

The text.

```csharp
double Width { get; }
```

The width of the box.

```csharp
double X { get; }
```

The left edge of the box.

```csharp
double Y { get; }
```

The top edge of the box.

## PdfTextSearchOptions class

```csharp
public sealed class PdfTextSearchOptions
```

How `PdfReader.SearchText` compares letters. With nothing set, letters must be the same characters. No option depends on a language or on the machine's settings.

### Properties

```csharp
bool IgnoreCase { get; init; }
```

Upper and lower case match each other.

```csharp
bool IgnoreCharacterForms { get; init; }
```

Characters that differ only in form match each other (Unicode's compatibility equivalence, NFKC): the ligature "ﬁ" matches "fi", a full-width "１" matches "1", and "ä" matches an "a" followed by a combining diaeresis, which is how some programs write it. An "a" still does not match "ä".

```csharp
bool WholeWords { get; init; }
```

The text is found only as whole words: no letter, digit or underscore may stand next to a letter or digit at either end of it.
