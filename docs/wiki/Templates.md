# Templates

A template is a document layout stored as JSON: the page set-up and the same
tree of elements that [[Layout]] builds in code, with placeholders where the
data goes. It is for a layout that lives in a database and not in code, such as
an invoice that each tenant of a system adjusts.

<!-- contents -->
**On this page:** [A whole template](#a-whole-template) ·
[Resources: what a template names](#resources-what-a-template-names) ·
[Data: placeholders, repeats and "when"](#data-placeholders-repeats-and-when) ·
[Themes: one template, many brands](#themes-one-template-many-brands) ·
[Parts: elements shared by many templates](#parts-elements-shared-by-many-templates) ·
[The page](#the-page) ·
[Values](#values) ·
[Elements](#elements) ·
[Form fields](#form-fields) ·
[The format's version](#the-formats-version) ·
[A template is untrusted input](#a-template-is-untrusted-input) ·
[Writing a template from code](#writing-a-template-from-code)

It is also the answer to "can I give Arkki HTML?". No: there is no browser
engine in Arkki. A template is the layout as data, read into the elements you
would otherwise write in C#.

Below, `json` is the template's text, `regular` and `bold` are the bytes of two
font files, `logo` is a `PdfImage` and `lines` is a list of your own:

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

Finished examples: the [gallery](https://geezery.github.io/arkki/gallery.html#tag=JSON%20template) has a statement, a
repair estimate to fill in, a letter, a gift card, a timetable and payslips in four languages, each with its
template and its data.

## A whole template

```json
{
  "version": 1,
  "page": { "size": "A4",
            "margins": { "left": "20mm", "top": "15mm", "right": "15mm", "bottom": "15mm" } },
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

A template never names a file, and Arkki never opens one. It names fonts,
images, page graphics, styles and hyphenators, and the application supplies
the objects:

```csharp
var resources = new TemplateResources()
    .AddFont("sans", fonts)                       // "font": "sans"
    .AddImage("logo", logo)                       // "image": "logo"
    .AddGraphic("letterhead", letterhead)         // "graphic": "letterhead", a PdfGraphic
    .AddStyle("legal", new TextStyle(fonts, 6))   // "style": "legal"
    .AddHyphenator("fi", finnish);                // "hyphenator": "fi"
```

Fonts belong to one `PdfDocument`, so make the resources for each document. The
parsed `DocumentTemplate`, the images and the graphics are shared. Fallback
fonts are part of the `FontFamily` you supply (`Fallbacks`), so a template
gets them with the font it names.

What only code can draw is set on the resources as well, and becomes the bound
document's `PageBackground`, `PageOverlay` and `LastPageOverlay`:

```csharp
resources.LastPageOverlay = (canvas, page) => DrawPaymentSlip(canvas);
```

That is how a payment slip is drawn into the space `"lastPageReserve"` keeps
free.

A name is 1 to 64 letters, digits, `_`, `.` or `-`.

## Data: placeholders, repeats and "when"

There are three ways for data to enter a template, and no more. There are no
expressions and no arithmetic. A number may say what it is, see
[Numbers and money](#numbers-and-money); anything else, such as a date, comes
as a finished text.

**A placeholder** `{{name}}` in any text takes the value set under that name.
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

### Data from JSON

When the data is JSON already, `TemplateData.Parse` reads it and there is nothing
to copy by hand:

<!-- snippet: templates-json-data -->
```csharp
TemplateData data = TemplateData.Parse("""
    {
      "number": "1187",
      "customer": { "name": "Maija", "city": "Turku" },
      "paid": false,
      "lines": [ { "name": "Machining", "amount": 258.00 }, { "name": "Freight", "amount": 12.00 } ]
    }
    """);
data.Set("today", "23.12.2026");                               // code can add to it
```

The keys are the names. An object inside an object gives its values under names
with a point, `{{customer.name}}`; the object has no value of its own, so `"when"`
and `"repeat"` do not know the name `customer`. A list of objects is for
`"repeat"`. A number is a number, for a placeholder with a
[format](#numbers-and-money); without one it prints as it is written in the
JSON. Send dates as finished texts. `null` and `false` are empty texts and `true` is a text,
so `"when"` works with a yes or no. Anything else, such as a list of plain texts
or the same name twice, is an `InvalidDataException` that says where. The size of
the data has no limit here: set one where you receive it.

### Numbers and money

A placeholder can say what a number is: `{{total:money}}`, `{{quantity:number}}`
or `{{vat:percent}}`. How that looks is said once for the template, by
`"numbers"`:

<!-- snippet: templates-numbers -->
```csharp
DocumentTemplate template = DocumentTemplate.Parse("""
    {
      "version": 1,
      "numbers": "fi",
      "styles": { "body": { "font": "sans", "size": 10 } },
      "content": { "type": "text", "style": "body",
        "text": "{{total:money}}, VAT {{vat:percent}}, {{quantity:number 0-3}} h" }
    }
    """);
var data = new TemplateData().Set("total", 1234.5m).Set("vat", 25.5m).Set("quantity", 1.50m);
FlowDocument bound = template.Bind(resources, data);     // 1 234,50 €, VAT 25,5 %, 1,5 h
```

| Format | Gives, with `"fi"` |
|---|---|
| `number` | 1 234,50: two decimals |
| `number 0` | 1 235: a fixed count, 0 to 28 |
| `number 0-3` | 1 234,5: the fewest and the most decimals |
| `money`, `money 0` | 1 234,50 €, 1 235 €: the currency on its side of the amount |
| `percent`, `percent 1`, `percent 0-3` | 25,5 %: at most two decimals unless it says otherwise. The number is given as it reads, 25.5 |

`"numbers"` is a language, `"fi"`, `"sv"`, `"nb"` (also `"nn"` and `"no"`),
`"da"`, `"et"`, `"de"` or `"en"`, with or without a country after it
(`"en-GB"`), or an object that starts from one and changes it. Both take
placeholders, so one template can serve every language and currency:

```json
"numbers": { "language": "{{language}}", "currency": "{{currency}}" }
```

Its other keys are `currencyFirst`, `groupSeparator`, `decimalSeparator`,
`negativeSign` and `percentSign`, as in [`NumberStyle`](Layout#numbers-and-money).
A template that says nothing is written in the application's style,
`TemplateResources.Numbers`, and with neither a format is an error: Arkki does
not guess a country.

- A format needs a number: `Set("total", 1234.5m)` in code, or a JSON number.
  A text under a format is an error, also one that looks like a number. An
  empty value (`null`) prints nothing; zero prints as zero.
- A part's `"with"` value that is one placeholder and nothing else,
  `"value": "{{total}}"`, passes the number on, so the part can format it.
- `"decimal": "auto"` on a table column lines its numbers up on the separator of
  the template's numbers.

### Carried forward and brought forward

A table that runs over pages can show a row at the bottom of each page's part,
and one at the top of the next:

```json
{ "type": "table", "textStyle": "body",
  "columns": [ { "width": "*" }, { "width": "30mm", "align": "right" } ],
  "rows": [ { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{amount}}" ] } } ],
  "carriedForward": { "cells": [ "Carried forward", "{{runningTotal}}" ] },
  "broughtForward": { "cells": [ "Brought forward", "{{runningTotal}}" ] } }
```

The template does no arithmetic. The placeholders of these two rows take their
values from the last repeated row before the break, so the application sets the
running total on each item of the list, formatted, next to the item's other
values. Set the value in the document's own data as well: it is used when the
table breaks before its first repeated row, and it is what the total starts
from. `"carriedForward"` is left out of the part that ends the table and
`"broughtForward"` out of the part that starts it. Both are rows like any
other, with `"style"` and `"textStyle"`.

## Themes: one template, many brands

A theme names colours and sizes, and a template uses them as `"@name"`
wherever a colour, a length or a number goes: `"ink": "@primary"`,
`"size": "@heading"`, `"spacing": "@gap"`. The application supplies the
tenant's theme with the resources, so one template serves every brand:

<!-- snippet: templates-theme -->
```csharp
var theme = new TemplateTheme()
    .SetColor("primary", new Color(0.10, 0.25, 0.43))
    .SetColor("muted", Color.Gray(0.45))
    .SetSize("heading", 18)
    .SetSize("gap", Unit.Mm(4));
var resources = new TemplateResources { Theme = theme }.AddFont("sans", fonts);
```

A template may give defaults of its own under `"theme"`; the application's
theme takes their place where it names the same value:

```json
{ "version": 1,
  "theme": { "colors": { "primary": "#19416e", "muted": [0.45, 0.45, 0.45] },
             "sizes": { "heading": 18, "gap": "4mm" } },
  "styles": { "h1": { "font": "sans", "size": "@heading", "ink": "@primary", "bold": true } },
  "content": { "type": "column", "spacing": "@gap", "children": [
    { "type": "text", "text": "Invoice {{number}}", "style": "h1" },
    { "type": "rule", "color": "@muted" } ] } }
```

A name the theme does not have is an error that lists the names it has. A
value the theme has and the template does not use is ignored, so one theme
serves many templates. The application's theme is looked up first, then the
template's own `"theme"`.

### Fonts by role

A theme can also name font roles: `theme.SetFont("heading", "serif")`, or
`"fonts": { "heading": "serif" }` in a `"theme"` block, and a style uses the
role as `"font": "@heading"`. The role stands for a font family the application
supplied with `AddFont`, never for a file. One tenant's headings can then be in
a serif and another's in a sans-serif, from the same template.

### A theme stored as data

A system that keeps a template for each tenant usually keeps the tenant's theme
beside it. `TemplateTheme.Parse(json)` reads a theme in the form of a template's
`"theme"` block, and `theme.ToJson()` writes it back, names in order and sizes in
points:

```json
{ "colors": { "primary": "#19416e", "muted": [0.45, 0.45, 0.45] },
  "sizes": { "heading": 18, "gap": "4mm" },
  "fonts": { "heading": "serif" } }
```

A stored theme is untrusted input like a template: a mistake ends in
`InvalidDataException` with its place, such as `$.sizes.gap`.

### What a theme cannot change

- **Structure.** Whole numbers, such as a span's `columns`, a list's `start`
  and a row's `keepWithNext`, take no `"@name"`: a theme changes how a document
  looks, not how it is built.
- **The paper.** The page's `width` and `height` take no theme size; its
  margins do.

A theme is filled once and then shared: any number of documents may bind with
it at the same time, as long as nothing changes it meanwhile.

## Parts: elements shared by many templates

A system with fifty templates should not keep fifty copies of its letterhead,
its address block and its footer. A part is an element kept once and used by
name, `{"type": "part", "name": "address"}`. The application supplies parts
with the resources:

<!-- snippet: templates-parts -->
```csharp
// Kept once by the application, used by every template that names it.
var resources = new TemplateResources()
    .AddFont("sans", fonts)
    .AddPart("address", """
        { "type": "column", "children": [
            { "type": "text", "text": "{{name}}",
              "style": { "font": "sans", "size": 10, "bold": true } },
            { "type": "text", "text": "{{street}}\n{{city}}",
              "style": { "font": "sans", "size": 10 } } ] }
        """);
```

`"with"` gives a part values of its own where it is used, filled from the
data around it, so the same address block shows the seller and the buyer:

```json
{ "type": "row", "spacing": 20, "cells": [
  { "width": "*", "content": { "type": "part", "name": "address",
      "with": { "name": "{{sellerName}}", "street": "{{sellerStreet}}", "city": "{{sellerCity}}" } } },
  { "width": "*", "content": { "type": "part", "name": "address",
      "with": { "name": "{{buyerName}}", "street": "{{buyerStreet}}", "city": "{{buyerCity}}" } } } ] }
```

- A template can define parts of its own under `"parts"`, an object of names
  and elements. They come before the application's parts of the same name, so
  a tenant can replace a shared part in one template.
- A part may use placeholders, repeats, `"when"`, theme values and other
  parts. It is read where it is used, with the data in view there and the
  values of its `"with"` in front.
- A part that uses itself, directly or through others, is refused with the
  chain: `the part 'a' uses itself: a → b → a`.
- A mistake inside a part is reported at its place in the part, and with the
  place it is used: `$.parts.address.children[1].style … The part is used at
  $.content.children[0]`, or `part 'address'.children[1].style …` for the
  application's.
- `"with"` passes texts only. A part that repeats over a list finds the list by
  its own name, so one table part cannot serve both `lines` and `creditLines`;
  give each its own part, or the same name in the data.
- `Validate` reads every part the template defines, also one nothing uses yet.
- Parts count against the element limit like repeats, so parts that use parts
  that use parts cannot multiply without end.
- A template written from code (`From`) has no parts: what code builds is
  written out in full.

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

`"bookmarkHeadings": 2`, beside `"page"`, makes bookmarks of the headings of
levels 1 and 2; see [[Accessibility]].

`"direction": "rightToLeft"` at the root, beside `"page"`, sets the whole
document from right to left; see [[Right-to-left text|Right-to-Left-Text]].

`"header"` and `"footer"` are elements, read again for each page. A page is at
most 14 400 points on a side.

A template is one flow. A document of several sections, each with its own page
set-up, is several templates: bind each and pass the documents to
`FlowDocument.RenderAll`, and `{{page}}` and `{{pages}}` count over all of
them.

## Values

- **Length:** a number of points, or a text with a unit: `"20mm"`, `"12pt"`.
  From 0 to 100 000 points.
- **Width** of a table column or a row cell: a length, a share of what the
  fixed widths leave (`"*"`, `"2*"`), or `"auto"`, the width of the content.
  `"minWidth"` and `"maxWidth"` beside it hold a share or `"auto"` between
  limits.
- **Theme value:** `"@name"` wherever a colour, a length or a number goes,
  except the page's own `width` and `height`: a theme changes how a document
  looks, not the paper. The margins take theme sizes.
- **Colour:** `"#RRGGBB"`, or `[red, green, blue]` with numbers from 0 to 1.
- **Alignment:** `"left"`, `"center"`, `"right"`, `"justify"`.
- **Style:** the name of a style, or an object that defines one in place.

A style starts from a `"font"`, or from a `"base"` style whose properties it
changes: `size`, `bold`, `italic`, `ink`, `lineHeight`, `underline`,
`strikethrough`, `position` (`normal`, `superscript`, `subscript`), `kerning`,
`ligatures`. Styles under `"styles"`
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
| `text` | `text` or `spans` (each `{ "text", "style", "link", "linkDescription", "language", "actualText", "expansion" }`), `style`, `link`, `linkDescription`, `align`, `hyphenator`, `spaceBefore`, `spaceAfter`, `tabStops` (each `{ "position", "align", "leader" }`), `minLinesAtBreak`, `keepSpaces`, `heading` (1 to 6), `language`, `direction` (`auto`, `leftToRight`, `rightToLeft`) |
| `directed` | `child`, `direction` (`leftToRight`, `rightToLeft`): the child and all in it set in that direction |
| `column` | `children`, `spacing` |
| `row` | `cells` (each `{ "width", "content", "minWidth", "maxWidth" }`), `spacing`, `verticalAlign` |
| `box` | `child`, `padding` or `left`, `top`, `right`, `bottom`, `background`, `borderColor`, `borderWidth`, `cornerRadius`, `minHeight`, `verticalAlign` |
| `keepTogether`, `keepWithNext` | `child` |
| `list` | `style`, `items` (texts or elements), `marker` (`bullet`, `dash`, `number`, `lowerLetter`, `none`), `indent`, `spacing`, `start`, `align` |
| `table` | `columns` (each `{ "width", "align", "minWidth", "maxWidth", "decimal", "rowHeader" }`), `rows`, `header`, `carriedForward`, `broughtForward`, `textStyle`, `cellPaddingX`, `cellPaddingY`, `headerBackground`, `headerRule`, `rowRule`, `ruleWidth`, `verticalAlign`, `stripes` (`{ "first", "second" }`, colours), `caption` (an element of the type `text`), `captionGap`, `summary` |
| `columnSpan` | `columns`, `content` |
| `rowSpan` | `rows`, `content` |
| `cellFill` | `content`, `background`, `border`, `borderWidth` |
| `spacer` | `height` |
| `rule` | `color`, `thickness` |
| `pageBreak` | |
| `image` | `image` or `graphic`, `maxWidth`, `maxHeight`, `align`, `fit` (`contain`, `cover`), `crop` (`[left, top, right, bottom]`, fractions), `aspectRatio` (width divided by height, 0.001 to 1000), `anchor` (`["left", "top"]`: `left`, `center` or `right`, then `top`, `middle` or `bottom`), `alt`, `decorative` |
| `part` | `name`, `with` (values for the part, each a text with placeholders) |
| `textField` | `value`, `lines`, `maxLength`, `fontSize`, `height`, and the [keys of every field](#form-fields) |
| `checkBox` | `checked` (true, false or a text with placeholders), `size`, `align` |
| `radioButton` | `value`, `selected` (true, false or a text with placeholders), `size`, `align` |
| `comboBox` | `options` (texts), `value`, `editable`, `fontSize`, `height` |
| `listBox` | `options` (texts), `values` (texts), `multiSelect`, `fontSize`, `height` |
| `signatureField` | `height` |
| `barcode` | `symbology` (`code128`, `ean13`, `itf14`, `qr`, `dataMatrix`, `pdf417`), `text`, `width`, `height`, `align`; for `qr` `errorCorrection` (`L`, `M`, `Q`, `H`); for `dataMatrix` `gs1`; for `pdf417` `errorCorrectionLevel` (0 to 8) and `columns` (1 to 30); `alt`, `decorative` |

Every element also takes `spaceBefore` and `spaceAfter`, as a paragraph does:
the space above and below it where a column or a list stacks it with others.

`heading`, `language`, `linkDescription`, `alt`, `decorative` and `rowHeader`
say to a screen reader what the layout cannot; they change nothing in a
document that is not tagged. See [[Accessibility]].

A table row, and the table's `header`, is `{ "cells": [ … ] }` with an optional
`"style"` (`background`, `ruleAbove`, `ruleBelow`, `ruleWidth`, `paddingTop`,
`paddingBottom`, `minHeight`, `keepWithNext`, `verticalAlign`) and
`"textStyle"`. A cell is an element, or just a text: that becomes a paragraph
in the row's `textStyle`, or else the table's, aligned as its column says.
`verticalAlign` is `top`, `middle` or `bottom`.

A column's `"decimal": ","` lines its numbers up on the comma, and `"auto"` on
the separator of the template's numbers; see [[Tables]].

### Links and mixed styles

A `"link"` on a text or a span is the address it opens when clicked. It may
hold placeholders, so each invoice can open its own payment page, and it must
start with `https:`, `http:`, `mailto:` or `tel:`.

```json
{ "type": "text", "text": "Pay online", "style": "body", "link": "https://example.com/pay/{{number}}" }
```

A paragraph that mixes styles:

```json
{ "type": "text", "style": "body", "spans": [
  { "text": "Due " }, { "text": "{{due}}", "style": { "base": "body", "bold": true } } ] }
```

### Groups of rows

Among a table's `"rows"`, an entry `{"group": {...}}` is a group of rows with a
header that stays with its first row and is repeated on the pages it goes on
to, and a closing row that stays with its last row. Repeat the group to make
one for each customer:

<!-- snippet: templates-groups -->
```csharp
const string json = """
    { "version": 1,
      "content": { "type": "table", "textStyle": "body",
        "columns": [ { "width": "auto" }, { "width": "*" },
                     { "width": "30mm", "align": "right", "decimal": "," } ],
        "header": { "textStyle": "bold", "cells": [ "Code", "Item", "Amount" ] },
        "rows": [
          { "repeat": "customers", "item": { "group": {
              "header": { "textStyle": "bold", "cells": [ "{{name}}" ] },
              "continued": { "textStyle": "bold", "cells": [ "{{name}} (continued)" ] },
              "rows": [ { "repeat": "lines",
                          "item": { "cells": [ "{{code}}", "{{item}}", "{{amount}}" ] } } ],
              "footer": { "style": { "ruleAbove": "#000000" },
                          "cells": [ "", "Subtotal", "{{subtotal}}" ] } } } } ] } }
    """;
```

The group's keys: `"header"` (required), `"continued"` (the row repeated on
later pages; the header when absent), `"rows"` (rows, repeats and `"when"` as
anywhere else; no groups inside) and `"footer"`. The header and footer may
leave columns at the right empty.

## Form fields

A template can hold the fields a reader fills in. They are the elements of
[[Layout]]'s [form fields](Layout#form-fields-in-the-flow), and stand wherever
an element does, also in a repeat:

<!-- snippet: templates-fields -->
```csharp
DocumentTemplate template = DocumentTemplate.Parse("""
    {
      "version": 1,
      "styles": { "body": { "font": "sans", "size": 10 } },
      "content": { "type": "column", "spacing": 8, "children": [
        { "type": "textField", "name": "email", "value": "{{email}}",
          "label": "Email", "labelStyle": "body" },
        { "repeat": "jobs", "item": { "type": "checkBox", "name": "job.{{id}}",
          "label": "{{name}}", "labelStyle": "body" } },
        { "type": "signatureField", "name": "customer",
          "label": "Signature", "labelStyle": "body" } ] }
    }
    """);
TemplateData data = TemplateData.Parse("""
    { "email": "maija@example.com",
      "jobs": [ { "id": "brakes", "name": "New brakes" }, { "id": "oil", "name": "Oil change" } ] }
    """);
template.Bind(resources, data).RenderTo(doc);     // email, job.brakes, job.oil and customer
```

Every field takes these keys beside its own:

| Key | What |
|---|---|
| `name` | The field's name in the form, which must be there. A radio button's is that of its group |
| `label` | A text with a `labelStyle`, or a whole element of the type `text`. It stands above the field, or to the right of a check box or a radio button |
| `labelGap` | The space between the two: 3 points above, 5 beside |
| `description` | What a screen reader calls the field, when not by its label. In a radio group give every button the same: the question it answers |
| `background`, `readOnly` | A fill under the field; a field that cannot be changed |
| `required` | A field that must be filled: a screen reader says so with its name. Nothing is drawn for it, so the label should say it too |

- Each field needs a name of its own. In a repeat, make it from the item's data:
  `"name": "job.{{id}}"`. The dots separate parts, so `job` and `job.oil` cannot
  both be fields.
- `"checked": "{{paid}}"` checks the box unless the value is empty or the text
  `false` or `Off`; `true` and `false` in JSON data do what they say.
  `"selected": "{{delivery}}"` chooses the button whose `value` is the same, so
  all buttons of a group say the same.
- `options` and `values` may hold a `"repeat"`, whose `"item"` is a text. An
  empty `value` chooses nothing.
- A field has one place, so none can stand in what every page repeats: the
  header, the footer, a table's `header`, `continued`, `carriedForward` and
  `broughtForward` rows, and a group's `header` without a `continued` row.
- The font the fields are typed in is set in code, `doc.Form.FieldFont`. A
  document that must be accessible needs one; see [[Accessibility]].

A name that is taken, a value that is no option and the like are found when the
template is bound. `Validate` has no data, so it cannot know the names that
placeholders make. A name an earlier part of the same `PdfDocument` has used is
found only when the document is drawn.

## The format's version

Every template says `"version": 1`. **The number stays 1 for keys that only
add**, and would rise only if an existing key changed meaning, which the 1.x
line never does. Nothing is ever misread: a library meets a key it does not
know and refuses the template with `InvalidDataException` naming the key, and
a template of a higher version with `NotSupportedException`.

So a template that uses a newer key needs a library that reads it. The keys and
the release that first reads each, for an editor that lets tenants write
templates for a known library version:

| Key | First read by |
|---|---|
| Everything else on this page | 1.1.0 |
| `"fit"`, `"crop"` on an image | 1.2.2 |
| `"auto"` widths, `"minWidth"`, `"maxWidth"` on a column or a row cell | 1.2.2 |
| `"decimal"` on a column | 1.2.2 |
| `{"group": …}` rows | 1.2.2 |
| `"parts"`, `{"type": "part"}`, `"with"` | 1.2.2 |
| `"theme"` with `"colors"` and `"sizes"`, `"@name"` values | 1.2.2 |
| `"stripes"` on a table | 1.2.2 |
| `"fonts"` in a theme, `"font": "@role"` | 1.2.2 |
| `"anchor"`, `"aspectRatio"` on an image | 1.2.2 |
| `"spaceBefore"`, `"spaceAfter"` on an element other than a text | 1.3.0 |
| `"keepSpaces"` on a text | 1.3.0 |
| `"minHeight"`, `"verticalAlign"` on a box | 1.3.0 |
| `"heading"`, `"language"` on a text, `"linkDescription"` on a text or a span | 1.3.0 |
| `"alt"`, `"decorative"` on an image or a barcode | 1.3.0 |
| `"rowHeader"` on a column | 1.3.0 |
| `"required"` on a form field; `"language"`, `"actualText"`, `"expansion"` on a span; `"caption"`, `"captionGap"`, `"summary"` on a table; `"bookmarkHeadings"` | 1.4.0 |
| `"numbers"`, `{{name:number}}`, `{{name:money}}`, `{{name:percent}}` | 1.3.1 |
| `"auto"` for `"decimal"` on a column | 1.3.1 |
| `textField`, `checkBox`, `radioButton`, `comboBox`, `listBox`, `signatureField` | 1.3.1 |
| `"direction"` on the root and a text, `directed` | 1.4.0 |

Templates saved for earlier releases bind to the same document in later ones:
the test suite keeps the SHA-256 of documents made from templates of 1.1.0
and of 1.2, and fails if one changes.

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

| What | Limit |
|---|---|
| The template | 4 MiB of UTF-8 |
| Elements nested | 64 deep, parts included |
| Keys of one object | 64; so at most 64 colours, 64 sizes and 64 font roles in a theme. The names under `"styles"`, `"parts"` and `"with"` are not counted |
| Elements, rows and repeated items in one document | 250 000 |
| Text in one document, placeholders filled | 16 000 000 characters |
| Form fields | 10 000, each radio button counted; a name of 256 characters; 5 000 options in one field |
| A barcode's text | 8 000 characters |
| A page | 14 400 points on a side |

A bound document is laid out like any other. What is taller than an empty page
and can break does so as a last resort: a `keepTogether`, a row or a table row
is split there instead of kept whole. What cannot break at all, such as an
image or a single line of text taller than the page, fails in `RenderTo` with
`InvalidOperationException`, the same as for a tree built in code.

## Writing a template from code

`DocumentTemplate.From` turns a document built in code into a template: the
starting point that tenants then adjust.

```csharp
var flow = new FlowDocument { Content = new TextBlock("Invoice {{number}}", title) };
var footer = new TextBlock("Page {{page}} ({{pages}})", body, HAlign.Right);
DocumentTemplate template = DocumentTemplate.From(flow, header: null, footer, resources);
string json = template.ToJson();     // indented, with line feeds; ToUtf8Json() for bytes
```

- The resources give the names: a font family, an image, a page graphic or a
  hyphenator the tree uses must be in them. A text style they do not name is
  defined in the template as `style1`, `style2`, ….
- Texts keep their placeholders. Repeats and `"when"` have no element in code;
  add them to the JSON.
- What is code cannot be data and is refused with `NotSupportedException`: a
  `Custom` element, an element class of your own, `FlowDocument.Header`,
  `Footer`, `PageBackground` and the overlays (pass the header and footer as
  elements), `Table.Footer` and `Table.Opening`, and a `BarcodeBox` made from
  a finished matrix instead of a symbology and a text.
- Lengths are written in points, and a value equal to its default is left out.
