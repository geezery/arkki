# Arkki.Pdf.Reading

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Reading;`

| Type | Kind | Summary |
|---|---|---|
| [PdfBookmarkInfo](#pdfbookmarkinfo-class) | class | A bookmark of a read document's outline: its title, the page it opens, and the bookmarks under it. |
| [PdfReader](#pdfreader-class) | class | Reads an existing PDF file so that its pages can be imported into a `PdfDocument`. |
| [PdfTextRun](#pdftextrun-class) | class | A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. |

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
int Permissions { get; }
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

```csharp
IReadOnlyList<PdfTextRun> ExtractTextRuns(int pageIndex)
```

The text of a page (zero-based) as runs with the boxes they cover, in drawing order. A run is text written in one go on one line: a word or a line of a paragraph, a table cell. The boxes are in the coordinates the page's canvas draws in (see `PdfTextRun`), so text that is turned, or drawn on a page whose visible area does not start at the sheet's corner, still gets the box it shows in.

**Throws** `InvalidDataException`: The page holds more text than any real page does.

```csharp
IReadOnlyList<PdfTextRun> FindText(int pageIndex, string text, bool ignoreCase = false)
```

Finds every place `text` is written on a page (zero-based) and returns each as a run holding just the found text and its box: for putting a signature field next to "Signature:", say. The text is looked for inside each run of `PdfReader.ExtractTextRuns`, so it is found when it lies on one line; letters are compared one by one, with or without regard to case.

**Throws** `ArgumentException`: `text` is empty.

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

```csharp
int GetPageRotation(int index)
```

The page's /Rotate, normalised to 0, 90, 180 or 270.

```csharp
static PdfReader Open(Stream stream, string? password = null)
```

Reads a PDF from a stream (read to its end).

```csharp
static PdfReader Open(byte[] data, string? password = null)
```

Reads a PDF file. An encrypted file opens with its user or owner password (or none, when its user password is empty).

**Throws** `InvalidDataException`: The data is not a PDF file, or is damaged beyond repair.

**Throws** `PdfPasswordException`: The file is encrypted and the password does not open it.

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
