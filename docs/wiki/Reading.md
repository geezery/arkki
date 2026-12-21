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
