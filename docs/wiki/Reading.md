# Reading a PDF

`PdfReader` reads what a file holds: its pages, text, form fields, bookmarks and
attachments. It changes nothing and runs nothing.

```csharp
using Arkki.Pdf.Reading;

PdfReader reader = PdfReader.Open(File.ReadAllBytes("received.pdf"));
Console.WriteLine($"{reader.PageCount} pages, \"{reader.Info.Title}\"");
string text = reader.ExtractText(0);        // pages are counted from zero
```

A reader opens a file with a damaged cross-reference by scanning it, and an
encrypted one with its user or owner password. One reader is used by one thread
at a time.

**Coordinates.** Boxes are given as the page's canvas takes them: points from the
top-left corner of the visible page (its crop box), y down, before the page's
rotation. A box read from a page can be handed straight to `PdfCanvas` or
`AddSignatureField` on the same page of a `PdfDocument`.

## Find text

`SearchText` looks through the whole document, or one page of it:

```csharp
foreach (PdfTextMatch m in reader.SearchText("Invoice number 12345"))
    Console.WriteLine($"page {m.PageIndex + 1}: {m.Text} at {m.Boxes[0].X}, {m.Boxes[0].Y}");

// Put a signature field under a label that wraps onto two lines.
var loose = new PdfTextSearchOptions { IgnoreCase = true, IgnoreCharacterForms = true, WholeWords = true };
PdfTextMatch label = reader.SearchText(0, "signature of the authorised representative", loose)[0];
PdfBox last = label.Boxes[^1];
doc.Pages[0].AddSignatureField("signer", last.X, last.Bottom + 4, 180, 40);
```

- White space in the query matches any white space: a line break, or the gap between
  two texts the page draws separately. A match has one box for each line it touches.
- Text that wraps inside a column is found, and so is text across the page.
- `IgnoreCharacterForms` lets characters match that differ only in form: the ligature
  "ﬁ" and "fi", a full-width "１" and "1".
- Not found: text that runs from one page to the next, and a word divided with a
  hyphen at the end of a line.
- `FindText` is the simple form: it looks inside each run (text written in one go) and
  returns runs.

## Text in reading order

`ExtractText(page)` gives the text in the order the file draws it. `GetTextLines`
puts it in reading order, and `ExtractText(page, box)` reads one part of the page:

```csharp
foreach (PdfTextLine line in reader.GetTextLines(0))
    Console.WriteLine($"{line.Text}   ({line.Runs.Count} pieces)");

string buyer = reader.ExtractText(0, new PdfBox(50, 120, 220, 60));   // x, y, width, height
```

Text on one baseline is one line, so a label and the amount far to its right stay
together. Two columns of prose side by side therefore give lines across both: read
each column with its own box. Text in another direction, such as a watermark, comes
last.

## Comments, marked text and links

`GetAnnotations` lists what has been put on a page, in the file's order:

```csharp
for (int page = 0; page < reader.PageCount; page++)
{
    IReadOnlyList<PdfAnnotationInfo> notes = reader.GetAnnotations(page);
    foreach (PdfAnnotationInfo a in notes)
    {
        if (a.Kind == PdfAnnotationKind.Link)
            Console.WriteLine($"link to {a.Uri ?? $"page index {a.Destination?.PageIndex}"}");
        if (a.Kind is PdfAnnotationKind.Highlight or PdfAnnotationKind.StrikeOut)
            Console.WriteLine($"{a.Author} marked \"{string.Join(" ", a.Boxes.Select(b => reader.ExtractText(page, b)))}\": {a.Contents}");
        if (a.ReplyTo is int to)
            Console.WriteLine($"{a.Author} answered {notes[to].Author}: {a.Contents}");
    }
}
```

- `Kind` names the usual kinds; `Subtype` is the file's own word, also for the others
  ("Stamp", "Ink").
- `Bounds` is the annotation's rectangle and `Boxes` what it marks, one box for each
  line of marked text, both in canvas coordinates.
- `Flags` says whether it is hidden or printed, `ModifiedText` the date as written and
  `Modified` the same as a date when it can be read.
- `Uri` is what the file says, whatever the scheme: check it before you open it or
  show it as a link. A link that does something else than open an address or a place
  has neither `Uri` nor `Destination`.
- Annotations are read only: Arkki does not add or delete comments.

## Check a file from outside for active content

A PDF can do more than show pages: run scripts, start programs, open addresses, carry
files. `GetActiveContent` reports all of it before anyone opens the file:

```csharp
PdfActiveContent report = reader.GetActiveContent();
if (report.HasJavaScript || report.HasLaunchActions || report.HasEmbeddedFiles || !report.IsComplete)
    Console.WriteLine("Hold this file for a closer look.");

foreach (PdfActiveContentItem item in report.Items)
    Console.WriteLine(item);     // "JavaScript in page (page index 0), when the page is opened: 120 characters"
foreach (PdfActiveContentItem item in report.Items.Where(i => i.Kind == PdfActiveContentKind.Uri))
    Console.WriteLine($"page index {item.PageIndex}: {item.Detail}");
```

- Arkki runs, opens and fetches nothing, also not to make this report. A script is
  told by its length.
- `RunsOnOpen` marks what needs no click.
- `IsComplete` is false when a part of the file could not be read, or there was more
  than 100 000 findings. Treat such a file as suspect.
- What stands in an unusual place, or in an object nothing refers to, is reported with
  `Place` `Elsewhere` and the object's number.
- An XFA form is reported as one finding; the scripts inside its XML are not listed.
- It is not a virus scanner: it does not judge scripts or embedded files, nor find
  attacks through damaged fonts and images.
- Removing active content is not supported.

## Page labels, named places and page boxes

```csharp
IReadOnlyList<string>? labels = reader.GetPageLabels();        // "i", "ii", "1", "2", "A-1"; null when there are none
int page = labels is null ? 3 : labels.ToList().IndexOf("iv"); // the page a reader calls "iv"

foreach (PdfDestination d in reader.GetNamedDestinations())     // what manual.pdf#chapter-3 opens
    Console.WriteLine($"{d.Name}: page index {d.PageIndex}, {d.Top} points down");

PdfPageBoxes boxes = reader.GetPageBoxes(0);
Console.WriteLine($"finished size {boxes.TrimBox.Width} x {boxes.TrimBox.Height} points, turned {boxes.Rotation} degrees");
PdfBox trim = boxes.ToCanvas(boxes.TrimBox);                    // where to draw on the page's canvas
```

- `PdfRectangle`, the type of the page boxes, is in the file's own coordinates, y up.
  `ToCanvas` converts one.
- A box the file leaves out has the standard's default: the crop box is the media box,
  and the others are the crop box. All are cut to the media box.
- `PdfDocument.Open` keeps labels and named places when the document is saved. Pages keep
  their label when they are moved; a new page gets its number. `ExtractPages` and
  `ImportPages` leave them out.

## Limits for files from strangers

The reader has limits of its own: 256 MB for one decoded stream, 256 levels of
nesting, 4 000 000 characters on a page. They are far above any real document. A
service that takes files from the internet can set stricter ones:

```csharp
var options = new PdfReaderOptions
{
    MaxPages = 500,
    MaxObjects = 200_000,
    MaxDecodedStreamBytes = 32 * 1024 * 1024,      // one stream
    MaxTotalDecodedBytes = 256L * 1024 * 1024,     // all of them together
    MaxNestingDepth = 64,
    MaxCharactersPerPage = 200_000,
};
try
{
    PdfReader upload = PdfReader.Open(stream, options);
    Console.WriteLine(upload.ExtractText());
}
catch (InvalidDataException e)
{
    Console.WriteLine($"Refused: {e.Message}");    // the message names the limit
}
```

- A limit can only be tightened. A value above the built-in one throws
  `ArgumentOutOfRangeException` at once.
- A limit is checked where the data is read: the pages and objects when the file is
  opened, a page's text when it is asked for. Catch `InvalidDataException` around
  both.
- `MaxTotalDecodedBytes` counts every decoding by that reader. Reading the text of
  one page twice counts it twice.
- `Password` is a property of the options too. `PdfDocument.Open` takes the same
  options.
