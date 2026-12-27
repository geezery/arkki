# Right-to-left text

Arabic, Persian, Urdu, Hebrew and other languages written from right to left.
Arabic letters take the form their neighbours call for and join, vowel signs
stand on their letters, and numbers and Latin words inside the text keep their
own direction. All of it is managed code, and gives the same bytes on every
machine.

The [gallery](https://geezery.github.io/arkki/gallery.html) has a quotation in
Arabic and a letter in Hebrew.

## A document from right to left

Two things are needed: a font that has the letters, and
`FlowDocument.Direction`.

<!-- snippet: rtl-document -->
```csharp
// Latin letters come from the family you already have.
var arabic = new FontFamily(doc.AddFont(arabicRegular), doc.AddFont(arabicBold)) { Fallbacks = [latin] };
var body = new TextStyle(arabic, 11);

var table = new Table([new(Len.Star()), new(Len.Pt(90)) { DecimalSeparator = '.' }]);
table.AddRow(new TextBlock("طاولة مكتب", body), new TextBlock("1,450.00", body));
table.AddRow(new TextBlock("مصباح مكتب LED", body), new TextBlock("129.90", body));

doc.Language = "ar";
new FlowDocument
{
    Direction = TextDirection.RightToLeft,
    Content = new Column(
        new TextBlock("عرض سعر", body with { Size = 20, Bold = true }),
        new TextBlock("نشكركم على طلبكم، ويسعدنا أن نقدم لكم العرض التالي.", body),
        table),
}.RenderTo(doc);
```

Everything that has a start and an end is then turned around:

| | From right to left |
|---|---|
| Paragraphs | `HAlign.Left` is where a line starts, so at the right; `HAlign.Right` is at the left. Tab stops are measured from the right. |
| Tables | The first column is the rightmost. Spans, stripes, rules and columns lined up on their decimal separator follow. |
| Rows | The first item stands at the right. |
| Lists | The markers stand at the right, and the text is indented from there. |
| Boxes, images, barcodes, fields | `Padding`'s left is where the content starts. A check box stands right of its label. |

What you place in points stays where you put it: page margins,
`ImageBox.Anchor`, and everything drawn on the canvas.

## The direction of one paragraph or part

| Set | For |
|---|---|
| `FlowDocument.Direction` | The whole document. |
| `element.Direction(TextDirection.RightToLeft)` | An element and all that is in it. |
| `TextBlock.Direction` | One paragraph: the order of its words, not its alignment. |

`TextDirection.Auto`, the default, looks at each paragraph: it runs the way of
its first letter. That is right for an English document with an Arabic name in
it. Such a paragraph stays aligned as in the rest of the document, at the left.

<!-- snippet: rtl-part -->
```csharp
// A contract in two languages, side by side: each column in its own direction.
Element contract = new Row { Spacing = 20 }
    .Add(Len.Star(), new ListBlock(style, ListMarker.Number)
        .Add("The Supplier delivers the goods within four weeks."))
    .Add(Len.Star(), new ListBlock(style, ListMarker.Number)
        .Add("يسلّم المورّد البضاعة خلال أربعة أسابيع.")
        .Direction(TextDirection.RightToLeft));
```

In a JSON template the root and `text` take `"direction"`, and the element
`directed` sets it for its `child`; see [[Templates]].

## Numbers and mixed text

The order of words, numbers and punctuation follows the Unicode Bidirectional
Algorithm, as in browsers and word processors. Two of its rules surprise many:

- **Groups of digits with a space between are separate numbers**, and so stand
  in the order of the text: `1 250.00` shows as `250.00 1`. Write a no-break
  space (`\u00A0`) in amounts; [`NumberStyle`](Layout#numbers-and-money) does.
- **A telephone number or a code of several parts** is best put between U+2066
  and U+2069: `"\u2066+971 2 555 0118\u2069"`. They are not drawn.

## Fonts

The font has to have the letters and, for Arabic, the tables that join them
(OpenType GSUB and GPOS), as fonts made for Arabic do. Noto, Amiri and IBM Plex
Sans Arabic are free ones. Without the tables the letters are drawn apart.

An Arabic font often has few Latin letters: give the family a fallback, or make
the Arabic font the fallback of your Latin one. A font family's fallbacks are
chosen letter by letter, and a vowel sign stays with its letter.
`FontFamily.Coverage` tells beforehand which letters no font has.

`PdfCanvas.Text`, `PdfFont.Width` and the values of form fields shape the text
as well; the canvas takes the direction from the text's first letter.

## Reading

`ExtractText`, `GetTextLines` and `SearchText` give Hebrew and Arabic in the
order it is read, from files of any producer, though a page keeps only where
each letter stands. A line's direction is worked out from its punctuation and
the letters around it, so a line of both languages can now and then come out in
the other order.

## Limits

- A change of style inside an Arabic word ends the joining there.
- Each word is shaped by itself, so that it is as wide alone as in a line. What a
  few fonts do across a space, such as pulling two words closer, is not done.
- The value of a form field starts at the left of the field.
- Text in SVG files from right to left is refused.
- Lines are justified by the spaces between words, not by stretching letters.
- Indic and other scripts that need their own shaping (Devanagari, Tamil, Thai
  line breaking, Khmer) are not included.
