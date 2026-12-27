# Reading a PDF

`PdfReader` reads what a file holds: its pages, text, comments, form fields,
bookmarks, attachments and named places. It changes nothing and runs nothing.
Ready-made examples for whole tasks are in [[Cookbook Existing Files]].

<!-- contents -->
**On this page:** [Text that cannot be read](#text-that-cannot-be-read) ·
[Find text](#find-text) ·
[Text in reading order, and in one part of a page](#text-in-reading-order-and-in-one-part-of-a-page) ·
[Comments, marked text and links](#comments-marked-text-and-links) ·
[Check a file from outside for active content](#check-a-file-from-outside-for-active-content) ·
[Page labels](#page-labels) ·
[Named places](#named-places) ·
[Page boxes](#page-boxes) ·
[Limits for files from strangers](#limits-for-files-from-strangers) ·
[Damaged files](#damaged-files)

`using Arkki.Pdf;` and `using Arkki.Pdf.Reading;` bring in everything on this page.

<!-- snippet: reading-open -->
```csharp
PdfReader reader = PdfReader.Open(received);          // a byte[] or a Stream
Console.WriteLine($"{reader.PageCount} pages, \"{reader.Info.Title}\", PDF {reader.Version}");

string first = reader.ExtractText(0);                 // pages are counted from zero
string everything = reader.ExtractText();
```

| To read | Use |
|---|---|
| Text, in the order the file draws it | `ExtractText()`, `ExtractText(page)` |
| Text in reading order, or in one part of a page | `GetTextLines(page)`, `ExtractText(page, box)` |
| Where a text is | `SearchText`; for a short label also `FindText` |
| Each piece of text with its box and size | `ExtractTextRuns(page)` |
| What of the text could not be read | `GetReadReport()`, `GetReadReport(page)` |
| Comments, marked text, links | `GetAnnotations(page)` |
| Scripts, launches, addresses and files inside | `GetActiveContent()` |
| Form fields and their values | `GetFormFields()`, see [[Forms]] |
| Bookmarks and attachments | `GetBookmarks()`, `GetAttachments()`, see [[Editing and Merging]] |
| The document's language, a page's rotation | `Language`, `GetPageRotation(page)` |
| Page labels, named places, page boxes | `GetPageLabels()`, `GetNamedDestinations()`, `GetPageBoxes(page)` |
| Signatures | `PdfSignatureVerifier`, see [[Encryption and Signing]] |

An encrypted file opens with its user or owner password:
`PdfReader.Open(bytes, password)`. One reader is used by one thread at a time.

**Coordinates.** Boxes are given as the page's canvas takes them: points (1/72
inch) from the top-left corner of the visible page (its crop box), y down, before
the page's rotation. A box read from a page can be handed straight to `PdfCanvas`
or `AddSignatureField` on the same page of a `PdfDocument`.

**What is not read.** Arkki does not recognise text in pictures: a scanned page
without a text layer has no text. Text in Type 3 fonts and vertical writing gets
no place on the page, so `SearchText`, `GetTextLines` and areas do not see it.

## Text that cannot be read

A PDF shows glyphs, and does not have to say which characters they are. Arkki looks for
the answer in the font's ToUnicode map, then in its encoding and the names of its glyphs,
and last in the font program inside the file. When none of them tells, the character is
U+FFFD (�) in the text. It is never guessed. The report says where that happened:

<!-- snippet: reading-report -->
```csharp
PdfReader reader = PdfReader.Open(received);
PdfReadReport report = reader.GetReadReport();          // or of one page: GetReadReport(0)
if (!report.IsComplete)
    foreach (PdfReadIssue issue in report.Issues)
        Console.WriteLine(issue);      // "page index 0: 2 unidentified character(s) in font Oddity"
```

| `PdfReadIssueKind` | What it means |
|---|---|
| `UnknownCharacters` | `Count` characters of the font `FontName` are U+FFFD in the text |
| `UnreadableContent` | A part of the page could not be decoded, and its text is missing; `Detail` says why |
| `UnreadableImage` | A picture in a coding Arkki does not read: JBIG2, JPEG 2000, or a progressive JPEG. The text is whole all the same, and `IsTextComplete` stays true |

The filters Arkki decodes are Flate, LZW, ASCII85, ASCIIHex, RunLength, CCITT fax (Group 3
and 4) and sequential JPEG.

A search or a redaction by text cannot find a word whose characters are not known. Look at
the report first when nothing may be missed, and mark such places by their area.

Two kinds of font are not worked out: a composite font whose encoding is an older
Chinese, Japanese or Korean character set (such as `90ms-RKSJ-H`), and one whose glyphs
are only numbered. Both can be read when they have a ToUnicode map, as most do.

To see what a page looks like, draw it: [[Pages as Pictures]].

## Find text

`SearchText` looks through the whole document, or one page of it:

<!-- snippet: reading-search -->
```csharp
foreach (PdfTextMatch m in reader.SearchText("Invoice number 12345"))
    Console.WriteLine($"page {m.PageIndex + 1}: {m.Text}");
```

The text is found although a page draws it in several pieces or wraps it onto the
next line. This puts a signature field under a label that takes two lines:

<!-- snippet: reading-search-label -->
```csharp
var loose = new PdfTextSearchOptions
{
    IgnoreCase = true,
    IgnoreCharacterForms = true,
    WholeWords = true,
};
PdfTextMatch label = reader.SearchText(0, "signature of the authorised representative", loose)[0];

// The label wraps, so it has two boxes. The field goes under the last one.
PdfBox last = label.Boxes[^1];
PdfDocument doc = PdfDocument.Open(received);
doc.Pages[0].AddSignatureField("signer", last.X, last.Bottom + 4, 180, 40);
byte[] prepared = doc.ToArray();
```

How a text matches:

- **White space** in the query matches any white space: a line break, or the gap
  between two pieces of text. White space at the ends of the query is ignored.
- **Lines.** Text that wraps inside a column is found, and so is text that runs
  across the page. A match has one box for each line it touches, and its `Text` has
  a `\n` where it wraps.
- **Letters** must be the same characters, unless an option says otherwise. No
  option depends on a language or on the machine's settings.
- **Order.** Matches come page by page, from the top of each page down.
- **Not found:** text that runs from one page to the next, and a word divided with
  a hyphen at the end of a line.
- A page whose content cannot be decoded holds no text, and does not stop the
  search. An empty query throws `ArgumentException`.

| `PdfTextSearchOptions` | Matches |
|---|---|
| `IgnoreCase` | "INVOICE" and "invoice" |
| `IgnoreCharacterForms` | Characters that differ only in form: the ligature "ﬁ" and "fi", a full-width "１" and "1", "ä" and an "a" followed by a combining diaeresis. "a" still does not match "ä". |
| `WholeWords` | "total" but not "subtotal" or "total2": no letter, digit or underscore may stand next to a letter or digit at either end |

`FindText(page, text)` is the simple form. It looks inside each piece of text
written in one go, and returns pieces.

## Text in reading order, and in one part of a page

`ExtractText(page)` gives the text in the order the file draws it, which can be any
order. `GetTextLines` puts it in reading order, from top to bottom:

<!-- snippet: reading-lines -->
```csharp
foreach (PdfTextLine line in reader.GetTextLines(0))
    Console.WriteLine($"{line.Text}   ({line.Runs.Count} pieces)");      // "Total 378,00   (2 pieces)"
```

Text on one baseline is one line, so a label and the amount far to its right stay
together. Two columns of prose side by side therefore give lines that run across
both. Read each column with its own box:

<!-- snippet: reading-area -->
```csharp
string buyer = reader.ExtractText(0, new PdfBox(X: 50, Y: 115, Width: 220, Height: 60));
string seller = reader.ExtractText(0, new PdfBox(X: 300, Y: 115, Width: 220, Height: 60));
```

- A character belongs to the box when its middle lies inside.
- The lines are separated by `\n`; an area without text gives an empty string.
- Text in another direction than most of the page, such as a watermark, comes last
  in `GetTextLines`.
- `line.Runs` has the pieces of a line with their boxes: the cells of a table row,
  for example.

## Comments, marked text and links

`GetAnnotations` lists what has been put on a page, in the file's order. A reply
points to the note it answers, so a discussion can be printed as one:

<!-- snippet: reading-comments -->
```csharp
IReadOnlyList<PdfAnnotationInfo> notes = reader.GetAnnotations(0);

// ReplyTo is the place of the answered note in the same list.
ILookup<int?, int> replies = Enumerable.Range(0, notes.Count).ToLookup(i => notes[i].ReplyTo);

void Print(int index, int depth)
{
    PdfAnnotationInfo note = notes[index];
    string indent = new(' ', depth * 2);
    if (note.Contents is not null) Console.WriteLine($"{indent}{note.Author}: {note.Contents}");
    if (depth < 50) foreach (int reply in replies[index]) Print(reply, depth + 1);
}
foreach (int start in replies[null]) Print(start, 0);
// Maija: Too high
//   Ville: It includes delivery
//     Maija: Fine then
```

Replies in a damaged file can point at each other in a ring. Such a ring is never
reached from a note that answers nothing, and the depth is limited because each
level is a call.

Marked text is read from its boxes, one for each line it covers:

<!-- snippet: reading-marked -->
```csharp
foreach (PdfAnnotationInfo a in reader.GetAnnotations(0))
{
    string words = string.Join(" ", a.Boxes.Select(b => reader.ExtractText(0, b)));
    if (a.Kind is PdfAnnotationKind.Highlight or PdfAnnotationKind.StrikeOut)
        Console.WriteLine($"{a.Kind}: \"{words}\"");
    if (a.Kind == PdfAnnotationKind.Link)
        Console.WriteLine($"Link to {a.Uri ?? $"page {a.Destination?.PageIndex + 1}"}");
}
```

| `PdfAnnotationInfo` | Meaning |
|---|---|
| `Kind`, `Subtype` | The usual kinds by name; `Subtype` is the file's own word, also for the others ("Stamp", "Ink") |
| `Author`, `Contents`, `Subject` | What the file says. The author's name proves nothing. |
| `Bounds`, `Boxes` | The annotation's rectangle, and the places it marks |
| `Modified`, `ModifiedText` | When it was changed: as a date when it can be read as one, and as the file writes it |
| `ReplyTo` | The index, in the same list, of the note this one answers |
| `Uri`, `Destination` | Where a link leads: an address, or a place in this document |
| `Flags`, `IsOpen`, `Color` | How viewers show it: hidden, printed, open, in which colour |

- `Uri` is what the file says, whatever the scheme, `javascript:` and `file:`
  included. Check it before you open it or show it as a link.
- A link that does something else than open an address or a place in the document
  has neither `Uri` nor `Destination`; `GetActiveContent` tells what it does.
- Annotations are read only: Arkki does not add, change or delete comments.

## Check a file from outside for active content

A PDF can do more than show pages: run scripts, start programs, open addresses, carry
files. `GetActiveContent` reports all of it before a person opens the file:

<!-- snippet: reading-active-content -->
```csharp
PdfActiveContent report = reader.GetActiveContent();
bool hold = !report.IsComplete                       // something could not be read: suspect
    || report.HasJavaScript || report.HasLaunchActions || report.HasEmbeddedFiles
    || report.Has(PdfActiveContentKind.SubmitForm)
    || report.Has(PdfActiveContentKind.ExternalStream)
    || report.Has(PdfActiveContentKind.XfaForm);
Console.WriteLine(hold ? "Hold this file for a closer look." : "Nothing found.");

foreach (PdfActiveContentItem item in report.Items)
    Console.WriteLine(item);   // "JavaScript in document, when the document is opened: 12 characters"
```

A checklist for a file from outside:

| Ask | Because |
|---|---|
| `!IsComplete`? | A part of the file could not be read, or there were more than 100 000 findings. Treat it as if it had what you look for. |
| `HasJavaScript`? | A script can change what the page shows, or attack the viewer |
| `HasLaunchActions`? | It asks the viewer to start a program or open a file. No ordinary document does. |
| `HasEmbeddedFiles`? | An attachment can be anything, a program included. Expected in a Factur-X invoice: look at the names. |
| `Has(PdfActiveContentKind.SubmitForm)`? | It sends what a person fills in to an address |
| `Has(PdfActiveContentKind.ExternalStream)`? | The viewer would fetch a part of the file from elsewhere |
| `Has(PdfActiveContentKind.XfaForm)`? | Some viewers show the XFA form in place of the pages. It is one finding; scripts inside its XML are not listed. |
| `RunsOnOpen`? | It needs no click |
| `HasExternalLinks`? | Common and mostly harmless; show the addresses (`Detail`) as text |

- Arkki runs, opens and fetches nothing, also not to make this report. A script is
  told by its length.
- `Place` says where a thing is, `PageIndex` and `Name` which page, field or
  bookmark. What none of these places leads to, and every stream whose data is
  kept outside the file, is reported with `Place` `Elsewhere` and the object's number.
- It is not a virus scanner: it does not judge scripts or embedded files, nor find
  attacks through damaged fonts and images. An empty report is no promise.
- Removing active content is not supported.

The whole routine for a service that takes uploads is in [[Security Model]].

## Page labels

A label is what a viewer shows as the page's number: "iv" in a preface, "A-1" in an
appendix.

<!-- snippet: reading-labels -->
```csharp
IReadOnlyList<string>? labels = reader.GetPageLabels();       // "i", "ii", "1", "2", "A-1", "A-2"
string shown = labels?[4] ?? "5";                             // null: the pages have numbers only
// The page a person calls "2"; -1 when there is none.
int index = labels is null ? 3 : labels.ToList().IndexOf("2");
```

`null` means the document labels no pages. A label can be empty, and two pages can
have the same one.

## Named places

Links from inside and outside a document use names, as in `manual.pdf#chapter-1`:

<!-- snippet: reading-destinations -->
```csharp
foreach (PdfDestination d in reader.GetNamedDestinations())   // what manual.pdf#chapter-1 opens
    Console.WriteLine($"{d.Name}: page index {d.PageIndex}, {d.Top} points down");
```

A name that leads nowhere is listed without a page. When a name is given twice, the
first counts. `PdfDocument.Open` keeps labels and named places when the document is
saved: pages keep their label when they are moved, and a new page gets its number.
`ExtractPages`, `Merge` and `ImportPages` leave them out.

## Page boxes

A page can have five boxes. Think of a business card printed on a larger sheet:

| Box | On the sheet | When the file leaves it out |
|---|---|---|
| `MediaBox` | The whole sheet of paper that goes through the press, with crop marks around the edges | (every page has one) |
| `CropBox` | What a viewer shows, and what Arkki's canvas covers. Often the whole sheet. | The media box |
| `BleedBox` | The card and a few millimetres around it, printed over so that no white edge shows if the knife slips | The crop box |
| `TrimBox` | The card itself, after it is cut | The crop box |
| `ArtBox` | The part of the card that has content: inside its margins | The crop box |

They lie inside one another, from the media box inwards: sheet, bleed, trim, art.

<!-- snippet: reading-boxes -->
```csharp
PdfPageBoxes boxes = reader.GetPageBoxes(0);
Console.WriteLine($"finished size {boxes.TrimBox.Width} x {boxes.TrimBox.Height} points, "
    + $"turned {boxes.Rotation} degrees");

PdfBox trim = boxes.ToCanvas(boxes.TrimBox);                  // where to draw on the page's canvas
doc.Pages[0].Canvas.StrokeRect(trim.X, trim.Y, trim.Width, trim.Height);
```

- The boxes are `PdfRectangle`s in the file's own coordinates, y up. `ToCanvas`
  converts one to the canvas's.
- A damaged box has the value of a missing one, and all are cut to the media box.
- For the finished size of a document, ask for `TrimBox`, not `GetPageSize`, which
  gives the crop box.

## Limits for files from strangers

A small file can ask for much work. The reader has limits of its own, far above any
real document, and `PdfReaderOptions` sets stricter ones:

<!-- snippet: reading-limits -->
```csharp
var limits = new PdfReaderOptions
{
    MaxPages = 500,
    MaxObjects = 200_000,
    MaxDecodedStreamBytes = 32 * 1024 * 1024,        // one stream
    MaxTotalDecodedBytes = 256L * 1024 * 1024,       // all of them together
    MaxNestingDepth = 64,
    MaxCharactersPerPage = 200_000,
};
try
{
    PdfReader upload = PdfReader.Open(stream, limits);
    Console.WriteLine(upload.ExtractText());          // the limits hold here too
}
catch (InvalidDataException e)
{
    Console.WriteLine($"Refused: {e.Message}");       // the message names the limit
}
```

| `PdfReaderOptions` | Built in, and the most it can be | For a web service | What it stops |
|---|---|---|---|
| `MaxDecodedStreamBytes` | 256 MB | 32 MB | A decompression bomb: a kilobyte that unpacks to a gigabyte |
| `MaxTotalDecodedBytes` | none | 256 MB | Many streams just under the limit for one |
| `MaxObjects` | 10 000 000 | 200 000 | A cross-reference of millions of entries |
| `MaxPages` | none | 500, or what your service is for | Work for each page |
| `MaxNestingDepth` | 256 | 64 | Arrays inside arrays inside arrays |
| `MaxCharactersPerPage` | 4 000 000 | 200 000 | A page that draws the same text over and over |

The values for a web service leave room for long reports and scanned documents. A
print shop or an archive needs more for the first two.

- A limit can only be tightened. A value below 1, or above the built-in one, throws
  `ArgumentOutOfRangeException` at once. Only `MaxObjects` takes a higher value, and a
  file with more than 10 000 000 objects is refused all the same.
- A file over a limit is refused with `InvalidDataException`, whose message names the
  limit. The pages and objects are counted when the file is opened, a page's text
  when it is asked for: put both inside the `try`.
- `MaxTotalDecodedBytes` is a budget for the reader's whole life. Every decoding
  counts, so reading the text of one page twice counts it twice.
- `Password` is a property of the options too, and `PdfDocument.Open` takes the same
  options.
- Limit the size of the upload itself before you open it: the reader keeps the file
  in memory.

These limits have no option. What is over them is left out, not refused:

| What | Limit |
|---|---|
| Annotations listed for one page | 100 000 |
| Bookmarks, and how deep they nest | 200 000, 64 |
| Names or labels in one list, and how deep its tree nests | 1 000 000, 32 |
| How deep form fields and the page tree nest | 32, 64 |
| Options of one choice field | 100 000 |
| Drawings inside drawings, when text is read | 12 deep, 100 000 on a page |
| Findings of active content (`IsComplete` tells) | 100 000 |

## Damaged files

<!-- snippet: reading-failures -->
```csharp
try
{
    PdfReader file = PdfReader.Open(upload, password);
    Console.WriteLine(file.ExtractText());
}
catch (PdfPasswordException) { Console.WriteLine("The file needs a password, or another one."); }
catch (InvalidDataException e) { Console.WriteLine($"The file is damaged or refused: {e.Message}"); }
catch (NotSupportedException e) { Console.WriteLine($"Arkki does not read this: {e.Message}"); }
```

Reading ends in a result or in one of these three exceptions, and never in a hang. The
tests change every sample file in thousands of ways to keep it so.

| The damage | What happens |
|---|---|
| The cross-reference (the file's table of contents) is wrong or missing, or the end of the file is cut off | The file is scanned and its table rebuilt; what is left can be read |
| No document catalog is left, the object everything starts from | `InvalidDataException` from `Open` |
| One page's content cannot be decoded | That page has no text; the others are read |
| An annotation is broken | It is listed as `Other`, with nothing in it |
| A list as a whole (attachments, bookmarks, labels, a page's annotations) is broken | `InvalidDataException` from the method that reads it; the rest of the file can still be read |
| Something is unreadable while active content is looked for | No exception: `IsComplete` is false |
| Objects refer to each other in a circle | Each is followed once |

A file that was damaged and mended this way opens, but a program that signs or judges it
should be stricter: `PdfSignatureVerifier` never calls later changes permitted in a file
whose cross-reference had to be rebuilt.
