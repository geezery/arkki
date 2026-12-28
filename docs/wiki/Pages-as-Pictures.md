# Pages as pictures

`PdfReader.RenderPage` draws a page of a PDF as a picture: a preview on a web
page, a thumbnail in a list, a page for a program that takes only pictures.
All of it is managed code, with no viewer or browser behind it, and the same
file gives the same pixels on every machine.

The pictures in the [gallery](https://geezery.github.io/arkki/gallery.html)
are made with it.

<!-- contents -->
**On this page:** [A page, every page, a thumbnail](#a-page-every-page-a-thumbnail) ·
[A part of a page](#a-part-of-a-page) ·
[What is not in the picture](#what-is-not-in-the-picture) ·
[Fonts the file does not have](#fonts-the-file-does-not-have) ·
[Did anything change?](#did-anything-change) ·
[What is drawn](#what-is-drawn) ·
[Files from strangers](#files-from-strangers) ·
[Limits](#limits)

## A page, every page, a thumbnail

With `pdf`, the bytes of a PDF from any program:

<!-- snippet: picture-page -->
```csharp
PdfReader reader = PdfReader.Open(pdf);

// The whole page on white, for a screen.
File.WriteAllBytes("page.png", reader.RenderPage(0).ToPng());

// Every page at a resolution for printing.
for (int i = 0; i < reader.PageCount; i++)
{
    PdfPageImage page = reader.RenderPage(i, new PdfRenderOptions { Dpi = 200 });
    File.WriteAllBytes($"page-{i + 1}.jpg", page.ToJpeg());
}

// A thumbnail 200 pixels wide.
PdfPageImage small = reader.RenderPage(0, new PdfRenderOptions { Width = 200 });
```

`ToPng` keeps every pixel as it is and suits text and drawings. `ToJpeg` is
smaller for pages with photographs. `Pixels` has the picture itself, four bytes
to a pixel (red, green, blue, opacity), for an image library of yours.

| `PdfRenderOptions` | |
|---|---|
| `Dpi` | Pixels to an inch of the page: 96 unless set, for a screen; 150 to 300 for printing or for text recognition |
| `Width` | The width in pixels instead, for a thumbnail; the height follows from the page |
| `Background` | The colour of the paper, white unless set; `null` leaves it transparent |
| `Annotations` | Whether form fields, stamps, highlights and signatures are drawn; true unless set |
| `Area` | A part of the page |
| `FindFont` | Gives a font the file does not have inside it |
| `MaxPixels` | The largest picture allowed: 50 million pixels unless set |

An A4 page at 96 to the inch is 794 by 1123 pixels.

## A part of a page

`Area` takes the coordinates that text searches give and the canvas draws in,
so what you find is easy to cut out:

<!-- snippet: picture-area -->
```csharp
// The box around the total, large enough to read, with nothing behind it.
PdfBox total = reader.SearchText("378,00")[0].Boxes[0];
PdfPageImage cut = reader.RenderPage(0, new PdfRenderOptions
{
    Area = new PdfBox(total.X - 5, total.Y - 5, total.Width + 10, total.Height + 10),
    Dpi = 300,
    Background = null,
});
```

## What is not in the picture

A picture that lacks something without a word is worse than none. `Issues`
lists what was not drawn as the file has it, and `IsComplete` is false when
something is missing or simplified:

<!-- snippet: picture-issues -->
```csharp
PdfPageImage picture = reader.RenderPage(0);
foreach (PdfRenderIssue issue in picture.Issues)
    Console.WriteLine(issue);      // "214 character(s) drawn with letters of another font than Calibri"
if (!picture.IsComplete)
    Console.WriteLine("Something on the page is not in the picture.");
```

| `PdfRenderIssueKind` | What it means | `IsComplete` |
|---|---|---|
| `FontReplaced` | The file only names the font; letters of a similar one stand in the same places | stays true |
| `CharacterNotDrawn` | The font is damaged, or no font at hand has the character | false |
| `ImageNotDrawn` | A picture in JBIG2, JPEG 2000 or progressive JPEG, or a damaged one | false |
| `ContentNotDrawn` | A part of the page could not be read, an annotation does not say how it looks, or a form draws itself without end | false |
| `Simplified` | Drawn in a simpler way than the file asks for | false |

## Fonts the file does not have

Most files have their fonts inside. An older one may only name them, such as
Helvetica, Times or Calibri, and count on the reader's machine. Arkki does not
look at the machine's fonts, because the picture would then depend on it. It
draws such text with letters of its own (Latin, Greek and Cyrillic), at the
widths the file gives, and says `FontReplaced`. When you have the right font,
give it:

<!-- snippet: picture-fonts -->
```csharp
var fonts = new Dictionary<string, byte[]> { ["Calibri"] = calibri };
var own = new PdfRenderOptions { FindFont = name => fonts.GetValueOrDefault(name) };
PdfPageImage right = reader.RenderPage(0, own);
```

The name is as the file has it, often with the style: `Calibri-Bold`,
`Arial,Italic`.

## Did anything change?

`Compare` lays two pictures over each other and tells what differs: the page
made by last month's template against today's, or the file you sent against the
one that came back. Since the same file gives the same pixels on every machine,
a test can hold the looks of a document with it, on a laptop and in CI alike.

<!-- snippet: picture-compare -->
```csharp
PdfReader before = PdfReader.Open(approved), after = PdfReader.Open(made);
for (int i = 0; i < Math.Min(before.PageCount, after.PageCount); i++)
{
    PdfImageDifference difference = before.RenderPage(i).Compare(after.RenderPage(i));
    if (difference.IsSame) continue;
    Console.WriteLine($"Page {i + 1}: {difference}");   // "403 of 891662 pixels differ, in 1 area."
    foreach (PdfBox area in difference.Areas)
    {
        string was = before.ExtractText(i, area), now = after.ExtractText(i, area);
        Console.WriteLine($"  \"{was}\" is now \"{now}\"");      // "" is now "PAID"
    }
    File.WriteAllBytes($"page-{i + 1}-changes.png", difference.ToPng());
}
```

- `DifferentPixels` counts the pixels that are not the same, and `IsSame` is
  true when there are none. Pictures of two sizes are never the same: what only
  one of them has counts as different.
- `Areas` are boxes around the differences, in the coordinates of the page, so
  they go straight to `ExtractText(page, area)` or to a stamp that marks the
  place. Differences that lie close together are one area: a changed word is
  one box and not one for each letter.
- `ToPng` is the first picture in pale grey with every difference in red.
- `Compare(other, tolerance)` forgives small differences of colour, from 0 to
  255 for each of red, green, blue and opacity. Arkki's own pictures need none.
  A picture that went through JPEG does.

It compares what the pages look like and nothing else: two files that look the
same may differ in their text, their tags and their metadata. Compare
`ExtractText` for the words, and render both pages at the same resolution.

## What is drawn

Made for the documents businesses send each other: invoices, reports, forms,
letters, tickets, scans.

- Text in embedded TrueType, OpenType, CFF, Type 1 and Type 3 fonts, also as an
  outline, and rotated.
- Paths, dashes, clipping, patterns, and shadings of all seven types.
- Pictures in Flate, LZW, RunLength, CCITT fax and sequential JPEG, with masks.
- Transparency: opacity, groups, soft masks and all blend modes.
- Form fields, stamps, highlights and signatures, as the file says they look.
- Layers (optional content), as they are shown when the file is opened.
- The rotation and crop box of the page, and encrypted files with their password.

## Files from strangers

Drawing is a harder job than reading text, and a file of a few hundred bytes
can ask for hours of work or gigabytes of memory. Arkki counts both as it draws:

| What | Limit | Over it |
|---|---|---|
| The size of the picture | `MaxPixels`, 50 million unless set | `InvalidDataException` |
| Work: every path, pixel, glyph and step of a function | Far above any real page, more for a larger picture | `InvalidDataException` |
| Memory kept at once in clips, masks and layers | 32 MB and 32 bytes for each pixel of the picture | `InvalidDataException` |
| Time | Yours to set, with a `CancellationToken` | `OperationCanceledException` |

The work limit stops a hostile page in some seconds. A service that draws
uploads should not wait that long: give each page the time it may take.

<!-- snippet: picture-timeout -->
```csharp
using var time = new CancellationTokenSource(TimeSpan.FromSeconds(2));
try
{
    var limits = new PdfRenderOptions { Width = 200, MaxPixels = 1_000_000 };
    byte[] thumbnail = PdfReader.Open(upload).RenderPage(0, limits, time.Token).ToJpeg(80);
    File.WriteAllBytes("thumbnail.jpg", thumbnail);
}
catch (OperationCanceledException) { Console.WriteLine("The page took too long to draw."); }
catch (InvalidDataException e) { Console.WriteLine($"The page was refused: {e.Message}"); }
```

The limits of [`PdfReaderOptions`](Reading#limits-for-files-from-strangers) hold
here too. For thumbnails of uploads, set `Width` and a small `MaxPixels`.

A reader is for one thread at a time. To draw many pages at once, open one
reader for each thread.

## Limits

- Colours are turned into sRGB by the kind of colour space, not by its ICC
  profile. CMYK looks as it does on an ordinary screen, not as a print proof;
  spot colours use the alternative the file gives.
- Overprint is not simulated.
- JBIG2, JPEG 2000 and progressive JPEG pictures are left out and reported.
- Small text is not fitted to the pixels by the font's instructions: at 72 to
  the inch it is a little softer than on a Windows screen.
- Chinese, Japanese and Korean text is drawn when the font is in the file and
  its codes are glyph numbers (`Identity-H`, as programs of this century write)
  or Unicode. Text in the older encodings, such as `90ms-RKSJ-H`, is left out
  and reported.
- Text recognition is not included. A page drawn at 300 to the inch is what
  such a program wants.
