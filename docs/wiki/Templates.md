# Templates

A template is a document layout stored as JSON: the page set-up and the same
tree of elements that [[Layout]] builds in code, with placeholders where the
data goes. It is for a layout that lives in a database and not in code, such as
an invoice that each tenant of a system adjusts.

It is also the answer to "can I give Arkki HTML?". No: there is no browser
engine in Arkki. A template is the layout as data, read into the elements you
would otherwise write in C#.

```csharp
DocumentTemplate template = DocumentTemplate.Parse(json);       // once; safe to share between threads

var doc = new PdfDocument();
var fonts = new FontFamily(doc.AddFont(regular), doc.AddFont(bold));
var resources = new TemplateResources().AddFont("sans", fonts).AddImage("logo", logo);
var data = new TemplateData()
    .Set("number", "1187")
    .Set("lines", lines.Select(l => new TemplateData().Set("name", l.Name).Set("amount", l.Amount)));

template.Bind(resources, data).RenderTo(doc);
```

`Bind` returns an ordinary `FlowDocument`. The same template, resources and
data always give the same bytes.

## A whole template

```json
{
  "version": 1,
  "page": { "size": "A4", "margins": { "left": "20mm", "top": "15mm", "right": "15mm", "bottom": "15mm" } },
  "styles": {
    "body": { "font": "sans", "size": 9 },
    "bold": { "base": "body", "bold": true },
    "title": { "base": "bold", "size": 18, "ink": "#1a3c6e" }
  },
  "header": { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "12mm" },
  "footer": { "type": "text", "text": "Page {{page}} ({{pages}})", "style": "body", "align": "center" },
  "content": { "type": "column", "spacing": 8, "children": [
    { "type": "text", "text": "Invoice {{number}}", "style": "title" },
    { "type": "text", "when": "reference", "text": "Your reference: {{reference}}", "style": "body" },
    { "type": "table", "textStyle": "body", "headerRule": "#000000",
      "columns": [ { "width": "*" }, { "width": "30mm", "align": "right" } ],
      "header": { "textStyle": "bold", "cells": [ "Item", "Amount" ] },
      "rows": [
        { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{amount}}" ] } },
        { "when": "discount", "cells": [ "Discount", "{{discount}}" ] },
        { "style": { "ruleAbove": "#000000" }, "textStyle": "bold", "cells": [ "Total", "{{total}}" ] }
      ] }
  ] }
}
```

`"version"` and `"content"` are required. A key the format does not know is an
error, not something to skip: a mistyped key should not vanish in silence.

## Resources: what a template names

A template never names a file or an address, and Arkki never opens one. It
names fonts, images, styles and hyphenators, and the application supplies the
objects:

```csharp
var resources = new TemplateResources()
    .AddFont("sans", fonts)                       // "font": "sans"
    .AddImage("logo", logo)                       // "image": "logo"
    .AddStyle("legal", new TextStyle(fonts, 6))   // "style": "legal"
    .AddHyphenator("fi", finnish);                // "hyphenator": "fi"
```

Fonts belong to one `PdfDocument`, so make the resources for each document. The
parsed `DocumentTemplate` and the images are shared.

A name is 1 to 64 letters, digits, `_`, `.` or `-`.

## Data: placeholders, repeats and "when"

There are three ways for data to enter a template, and no more. There are no
expressions, no arithmetic and no formats: dates, numbers and money look
different in every country, so the application formats them and passes texts.

**A placeholder** `{{name}}` in any text takes the text set under that name.
Spaces inside the braces are allowed. A name the data does not have is an
error. A value set to `null` is an empty text. Values are not read again, so
braces in the data print as they are. A template's own text cannot hold `{{`
other than as a placeholder.

**A repeat** stands where an entry of a list stands: among the `"children"` of
a column, the `"rows"` of a table and the `"items"` of a list. Its `"item"` is
read once for each item of the data's list:

```json
{ "repeat": "lines", "item": { "cells": [ "{{name}}", "{{amount}}" ] } }
```

```csharp
data.Set("lines", lines.Select(l => new TemplateData().Set("name", l.Name).Set("amount", l.Amount)));
```

Inside the item a name is looked up in the item first and then in the data
around it, so a row can also show the document's currency. A repeat may hold a
repeat. An empty list gives nothing.

**"when"** on an element or a table row names a value; the element is part of
the document only when the value is a text that is not empty or a list that is
not empty. A name the data does not have counts as absent. In a list of
children, rows or items the element is left out. Where exactly one element is
needed, such as a table cell or a box's child, an empty place of no height is
left.

**The page number and the page count** are `{{page}}` and `{{pages}}`, known in
the header and the footer only. The data cannot use those two names.

## The page

All keys of `"page"` are optional; without them the page is `FlowDocument`'s
own: A4, margins of 20 mm on the left and 15 mm elsewhere.

| Key | Value |
|---|---|
| `size` | `A0`–`A7`, `B4`, `B5`, `C4`–`C6`, `DL`, `Letter`, `Legal`, `Tabloid`, `Executive` |
| `width`, `height` | A size of your own, in place of `size` |
| `landscape` | `true` turns the page on its side |
| `margins` | One length for all sides, or `left`, `top`, `right`, `bottom` |
| `headerGap`, `footerGap` | The space below the header and above the footer |
| `lastPageReserve` | Space kept free at the bottom of the last page |

`"header"` and `"footer"` are elements, read again for each page.

Overlays are code, so they are given at binding:
`template.Bind(resources, data, pageOverlay, lastPageOverlay)`. That is how a
payment slip is drawn into the space `lastPageReserve` keeps free.

## Values

- **Length:** a number of points, or a text with a unit: `"20mm"`, `"12pt"`.
  From 0 to 100 000 points.
- **Width** of a table column or a row cell: a length, or a share of what the
  fixed widths leave: `"*"`, `"2*"`.
- **Colour:** `"#RRGGBB"`, or `[red, green, blue]` with numbers from 0 to 1.
- **Alignment:** `"left"`, `"center"`, `"right"`, `"justify"`.
- **Style:** the name of a style, or an object that defines one in place.

A style starts from a `"font"`, or from a `"base"` style whose properties it
changes: `size`, `bold`, `italic`, `ink`, `lineHeight`. Styles under `"styles"`
are read in the order written, so a style builds on one above it or on one the
application supplies. A template's style takes the place of an application's
style of the same name, which is how a tenant changes the house style:

```json
"styles": { "heading": { "base": "heading", "ink": "#aa0000" } }
```

## Elements

Every element is an object with a `"type"`. The defaults are those of the
classes on [[Layout]].

| `type` | Keys |
|---|---|
| `text` | `text` or `spans` (each `{ "text", "style" }`), `style`, `align`, `hyphenator`, `spaceBefore`, `spaceAfter` |
| `column` | `children`, `spacing` |
| `row` | `cells` (each `{ "width", "content" }`), `spacing` |
| `box` | `child`, `padding` or `left`, `top`, `right`, `bottom`, `background`, `borderColor`, `borderWidth` |
| `keepTogether`, `keepWithNext` | `child` |
| `list` | `style`, `items` (texts or elements), `marker` (`bullet`, `dash`, `number`, `lowerLetter`, `none`), `indent`, `spacing`, `start`, `align` |
| `table` | `columns` (each `{ "width", "align" }`), `rows`, `header`, `textStyle`, `cellPaddingX`, `cellPaddingY`, `headerBackground`, `headerRule`, `rowRule`, `ruleWidth` |
| `columnSpan` | `columns`, `content` |
| `cellFill` | `content`, `background`, `border`, `borderWidth` |
| `spacer` | `height` |
| `rule` | `color`, `thickness` |
| `pageBreak` | |
| `image` | `image`, `maxWidth`, `maxHeight`, `align` |
| `barcode` | `symbology` (`code128`, `ean13`, `qr`), `text`, `width`, `height`, `align`, and for `qr` `errorCorrection` (`L`, `M`, `Q`, `H`) |

A table row, and the table's `header`, is `{ "cells": [ … ] }` with an optional
`"style"` (`background`, `ruleAbove`, `ruleBelow`, `ruleWidth`, `paddingTop`,
`paddingBottom`, `minHeight`, `keepWithNext`) and `"textStyle"`. A cell is an
element, or just a text: that becomes a paragraph in the row's `textStyle`, or
else the table's, aligned as its column says.

A paragraph that mixes styles:

```json
{ "type": "text", "style": "body", "spans": [
  { "text": "Due " }, { "text": "{{due}}", "style": { "base": "body", "bold": true } } ] }
```

## A template is untrusted input

A tenant writes the template, so Arkki reads it as it reads a PDF from a
stranger. Every mistake ends in `InvalidDataException` with the place as a JSON
path:

```
Template, at $.content.children[2].rows[0].cells[1]: the data has no value named 'ammount'.
Template, at $.styles.title.font: no font is named 'serif'; the application supplies: sans.
```

A template of a newer `"version"` than the library reads fails with
`NotSupportedException`.

- `DocumentTemplate.Parse` checks that the text is JSON.
- `template.Validate(resources)` checks all of it without data, also what a
  `"when"` would leave out. Call it when a tenant saves a template.
- `template.Bind(resources, data)` checks what it reads, and the names of the
  values. To check the names when a template is saved, bind it to sample data.

The limits, so that no template can grow without end:

| | Limit |
|---|---|
| The template | 4 MiB of UTF-8 |
| Elements nested | 64 deep |
| Elements, rows and repeated items in one document | 250 000 |
| Text in one document, placeholders filled | 16 000 000 characters |
| A barcode's text | 8 000 characters |
| A page | 14 400 points on a side |

A bound document is laid out like any other. Content that cannot fit on a page,
such as an image or a `keepTogether` taller than the page, fails in `RenderTo`
with `InvalidOperationException`, the same as for a tree built in code.

## Writing a template from code

`DocumentTemplate.From` turns a document built in code into a template: the
starting point that tenants then adjust.

```csharp
var flow = new FlowDocument { Content = new TextBlock("Invoice {{number}}", title) };
var footer = new TextBlock("Page {{page}} ({{pages}})", body, HAlign.Right);
DocumentTemplate template = DocumentTemplate.From(flow, header: null, footer, resources);
string json = template.ToJson();     // indented, with line feeds; ToUtf8Json() for bytes
```

- The resources give the names: a font family, an image or a hyphenator the
  tree uses must be in them. A text style they do not name is defined in the
  template as `style1`, `style2`, ….
- Texts keep their placeholders. Repeats and `"when"` have no element in code;
  add them to the JSON.
- What is code cannot be data and is refused with `NotSupportedException`: a
  `Custom` element, an element class of your own, `FlowDocument.Header`,
  `Footer` and the overlays (pass the header and footer as elements), and a
  `BarcodeBox` made from a finished matrix instead of a symbology and a text.
- Lengths are written in points, and a value equal to its default is left out.
