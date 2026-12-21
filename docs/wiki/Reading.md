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
