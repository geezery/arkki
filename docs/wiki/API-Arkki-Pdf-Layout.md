# Arkki.Pdf.Layout

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Layout;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [BarcodeBox](#barcodebox-class) | class | A barcode of a fixed size. |
| [Box](#box-class) | class | Padding, background and border around a child, and a height the box has at least. |
| [CellFill](#cellfill-class) | class | A table cell with its own background and border, painted over the cell's full width and the row's full height, so the cells of one row line up as equal boxes whatever their content. |
| [CheckBoxField](#checkboxfield-class) | class | A check box with its label to the right of it. |
| [Column](#column-class) | class | Stacks children vertically. |
| [ColumnSpan](#columnspan-class) | class | A table cell that covers several adjacent columns. |
| [ComboBoxField](#comboboxfield-class) | class | A drop-down list, as wide as its place, with its label above. |
| [Custom](#custom-class) | class | Escape hatch: a fixed-height area drawn by a callback with direct canvas access. |
| [Directed](#directed-class) | class | An element, with everything in it, that is set from right to left (or from left to right inside one that is not). |
| [DocumentTemplate](#documenttemplate-class) | class | A document layout stored as JSON: the page set-up and the element tree, with placeholders where the data goes. |
| [Element](#element-class) | class | A node of the document tree. |
| [ElementBox](#elementbox-class) | class | Where one element, or the part of it that is on this page, landed ([`PageReport.Elements`](#elements)). |
| [ElementExtensions](#elementextensions-static-class) | static class | Chainable modifiers: wrap an element instead of nesting builder lambdas. |
| [FieldElement](#fieldelement-class) | class | A form field as an element of the layout, with its label: a [`TextField`](#textfield-class), [`CheckBoxField`](#checkboxfield-class), [`RadioButtonField`](#radiobuttonfield-class), [`ComboBoxField`](#comboboxfield-class), [`ListBoxField`](#listboxfield-class) or [`SignatureField`](#signaturefield-class). |
| [FlowDocument](#flowdocument-class) | class | Paginates an element tree. |
| [FlowMeasure](#flowmeasure-record-struct) | record struct | What [`FlowDocument.Measure`](#measure) found: how many pages a flow takes and how full the last one is. |
| [FontCoverage](#fontcoverage-class) | class | How a font family draws a text: which characters come from a fallback family, and which no family has. |
| [FontFamily](#fontfamily-record) | record | The faces of one typeface. |
| [Fragment](#fragment-class) | class | A laid-out, positioned-on-demand piece of an element: knows its size and how to draw itself. |
| [HAlign](#halign-enum) | enum | Horizontal alignment. |
| [IHyphenator](#ihyphenator-interface) | interface | Finds where a word may be hyphenated. |
| [ImageAnchor](#imageanchor-record-struct) | record struct | Where an [`ImageBox`](#imagebox-class)'s picture sits in its box when the two differ in shape ([`ImageBox.Anchor`](#anchor)): `new ImageAnchor(HAlign.Center, VAlign.Top)` keeps the top of a portrait that is cut to its frame. |
| [ImageBox](#imagebox-class) | class | An image, or a page of another PDF as a graphic, scaled into a box while keeping its aspect ratio: the whole picture inside the box ([`ImageFit.Contain`](#imagefit-enum), the default), or the box filled and the overflow cut off ([`ImageFit.Cover`](#imagefit-enum)). |
| [ImageCrop](#imagecrop-record-struct) | record struct | The parts of a picture an [`ImageBox`](#imagebox-class) cuts away before fitting it, as fractions of its width and height from each side: `new ImageCrop(0.1, 0, 0.1, 0)` drops a tenth on the left and a tenth on the right. |
| [ImageFit](#imagefit-enum) | enum | How an [`ImageBox`](#imagebox-class) fits its picture into its box. |
| [KeepTogether](#keeptogether-class) | class | Keeps its child on one page: it either fits completely or moves to the next page. |
| [KeepWithNext](#keepwithnext-class) | class | Keeps its child on the same page as the start of the next element with content in a [`Column`](#column-class), so a heading never ends a page alone. |
| [LayoutOverflow](#layoutoverflow-class) | class | An element that is wider than the room it had ([`PageReport.Overflows`](#overflows)): a table or a row whose fixed and smallest widths add up to more than its own width, a letter wider than its column, or a number in a decimal column that had to wrap ([`LayoutOverflow.IsWrapped`](#iswrapped)). |
| [LayoutReport](#layoutreport-class) | class | How a [`FlowDocument`](#flowdocument-class) fills its pages, from [`FlowDocument.Diagnose`](#diagnose): for each page the room it had, how much was used, why it ended where it did, where every element landed and which ones are too wide. |
| [LayoutResult](#layoutresult-record-struct) | record struct | The outcome of laying out an element in the space offered. |
| [LayoutStatus](#layoutstatus-enum) | enum | Outcome of asking an element to lay itself out in a given space. |
| [Len](#len-record-struct) | record struct | A column width: a fixed size in points ([`Len.Pt`](#pt), [`Len.Mm`](#mm)), a share of the remaining space ([`Len.Star`](#star)), or the width of the content ([`Len.Auto`](#auto)). |
| [ListBlock](#listblock-class) | class | A bulleted or numbered list with a hanging indent: each item's marker sits in the indent and the item's text wraps under itself, not under the marker. |
| [ListBoxField](#listboxfield-class) | class | A list box that shows its options, as wide as its place, with its label above. |
| [ListMarker](#listmarker-enum) | enum | How a [`ListBlock`](#listblock-class) marks its items. |
| [Margins](#margins-record-struct) | record struct | Space between the page edges and the content, in points. |
| [PageArea](#pagearea-enum) | enum | The part of a page an element of a [`LayoutReport`](#layoutreport-class) stands in. |
| [PageBreak](#pagebreak-class) | class | Ends the current page: whatever follows starts on a new page. |
| [PageBreakKind](#pagebreakkind-enum) | enum | Why one step of a page break happened, in a [`LayoutReport`](#layoutreport-class). |
| [PageBreakStep](#pagebreakstep-class) | class | One step of the explanation of a page break: which element, what happened to it, and the room there was. |
| [PageContext](#pagecontext-record-struct) | record struct | Where a header or footer is drawn: the page number and how many pages there are. |
| [PageReport](#pagereport-class) | class | One page of a [`LayoutReport`](#layoutreport-class). |
| [RadioButtonField](#radiobuttonfield-class) | class | One button of a radio group, with its label to the right of it. |
| [Row](#row-class) | class | Lays children side by side. |
| [RowSpan](#rowspan-class) | class | A table cell that covers several rows: its own and the ones below it. |
| [RowStripes](#rowstripes-record) | record | Two backgrounds that alternate over a table's body rows ([`Table.Stripes`](#stripes)): the first, second, third row and so on take `First`, `Second`, `First`. |
| [RowStyle](#rowstyle-record) | record | How one table row looks: a background, rules above and below it, its own vertical padding (the table's [`Table.CellPaddingY`](#cellpaddingy) otherwise) and a minimum height. |
| [Rule](#rule-class) | class | A horizontal rule across the available width. |
| [SignatureField](#signaturefield-class) | class | An empty signature field, as wide as its place, with its label above: a box that marks where a signature goes. |
| [Spaced](#spaced-class) | class | Space above and below any element when a [`Column`](#column-class) stacks it with others. |
| [Spacer](#spacer-class) | class | Vertical white space. |
| [TabAlign](#tabalign-enum) | enum | Which edge of the text after a tab sits at the [`TabStop`](#tabstop-class). |
| [TabStop](#tabstop-class) | class | A place a tab character in a paragraph moves to ([`TextBlock.TabStops`](#tabstops)). |
| [Table](#table-class) | class | A table that breaks between rows and repeats its header on every page it continues on. |
| [TableColumn](#tablecolumn-record) | record | A table column. |
| [TablePart](#tablepart-record-struct) | record struct | One page's part of a table, as [`Table.Footer`](#footer-1) and [`Table.Opening`](#opening) see it. |
| [TemplateData](#templatedata-class) | class | The values a template is filled with, by name: texts and numbers for its placeholders and lists for its repeated rows. |
| [TemplateResources](#templateresources-class) | class | The objects a template names: font families, text styles, images, page graphics and hyphenators. |
| [TemplateTheme](#templatetheme-class) | class | Named colours, sizes and fonts that templates refer to instead of writing them out: `"color": "@primary"`, `"size": "@heading"`, `"spacing": "@gap"`, `"font": "@heading"`. |
| [TextBlock](#textblock-class) | class | A paragraph of text in one style or several ([`TextSpan`](#textspan-record)). |
| [TextDirection](#textdirection-enum) | enum | Which way text runs, and with it which side of a page or a table its content starts from. |
| [TextField](#textfield-class) | class | A text field the reader types in, as wide as its place, with its label above. |
| [TextPosition](#textposition-enum) | enum | Where text sits on its line: on the baseline, or smaller and raised or lowered. |
| [TextSpan](#textspan-record) | record | A run of text in one style, for paragraphs that mix styles: `new TextBlock([new("Due ", body), new("today", body with { Bold = true })])`. |
| [TextStyle](#textstyle-record) | record | How text looks: the font family, size in points, weight, slant, colour and line height (a multiple of the size). |
| [VAlign](#valign-enum) | enum | Vertical alignment of content that is shorter than the space it sits in, such as a table's row. |

## BarcodeBox class

```csharp
public sealed class BarcodeBox : Element
```

A barcode of a fixed size. The size includes the symbology's quiet zone on the left and right (and above and below for a 2D code), so the light margin scanners need is always kept.

[All types](#types)

### Constructors

```csharp
BarcodeBox(
    IBarcodeSymbology symbology,
    string text,
    double width,
    double height,
    HAlign align = HAlign.Left)
```

A box that encodes `text` with `symbology` and fits it, quiet zone included, into width × height points.

```csharp
BarcodeBox(BarcodeMatrix matrix, double width, double height, HAlign align = HAlign.Left)
```

### Properties

#### `Alt`

```csharp
string? Alt { get; init; }
```

What a screen reader says for the barcode in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)): what it holds, such as "Payment barcode". The numbers a reader needs belong in the text too. Null (the default) for none.

**Throws** `ArgumentException`: The box is marked [`BarcodeBox.Decorative`](#decorative), or the description is blank.

#### `Decorative`

```csharp
bool Decorative { get; init; }
```

True when the barcode tells nothing that the text does not, so that a screen reader passes over it in a tagged document; false by default.

**Throws** `ArgumentException`: The box has a description, [`BarcodeBox.Alt`](#alt).

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double available, double availableHeight)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## Box class

```csharp
public sealed class Box : Element
```

Padding, background and border around a child, and a height the box has at least.

[All types](#types) · Members: [`Background`](#background), [`BorderColor`](#bordercolor), [`BorderWidth`](#borderwidth), [`Bottom`](#bottom), [`Child`](#child), [`CornerRadius`](#cornerradius), [`Left`](#left), [`MinHeight`](#minheight), [`Right`](#right), [`Top`](#top), [`VerticalAlign`](#verticalalign), [`Layout`](#layout-1)

### Constructors

```csharp
Box(Element child)
```

Wraps `child` in a box with no padding, fill or border.

### Properties

#### `Background`

```csharp
Color? Background { get; init; }
```

Fill behind the box, padding included; null for none.

#### `BorderColor`

```csharp
Color? BorderColor { get; init; }
```

Colour of the border around the box; null for none.

#### `BorderWidth`

```csharp
double BorderWidth { get; init; }
```

Border width in points; 0.5 by default.

#### `Bottom`

```csharp
double Bottom { get; init; }
```

Space below the child, in points.

#### `Child`

```csharp
Element Child { get; }
```

The boxed element.

#### `CornerRadius`

```csharp
double CornerRadius { get; init; }
```

Radius of the rounded corners of the background and the border, in points; 0 (the default) gives square corners. It is at most half the box's shorter side. The child is not clipped to the corners.

#### `Left`

```csharp
double Left { get; init; }
```

Space left of the child, in points.

#### `MinHeight`

```csharp
double MinHeight { get; init; }
```

The least height of the box in points, padding included; 0 (the default) for as tall as its content. Taller content makes the box taller: nothing is clipped or refused. A box whose least height does not fit in the room left moves to the next page whole; one taller than an empty page, in a [`FlowDocument`](#flowdocument-class), fills the page. When the content itself splits over pages, each part is as tall as its content.

#### `Right`

```csharp
double Right { get; init; }
```

Space right of the child, in points.

#### `Top`

```csharp
double Top { get; init; }
```

Space above the child, in points.

#### `VerticalAlign`

```csharp
VAlign VerticalAlign { get; init; }
```

Where the child sits in a box that [`Box.MinHeight`](#minheight) makes taller than it: at the top (the default), in the middle or at the bottom.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## CellFill class

```csharp
public sealed class CellFill : Element
```

A table cell with its own background and border, painted over the cell's full width and the row's full height, so the cells of one row line up as equal boxes whatever their content. Create one with [`ElementExtensions.CellFill`](#cellfill); outside a table it lays out as its content.

[All types](#types) · Members: [`Background`](#background-1), [`Border`](#border), [`BorderWidth`](#borderwidth-1), [`Content`](#content), [`Layout`](#layout-2)

### Constructors

```csharp
CellFill(Element content, Color? background, Color? border = null, double borderWidth = 0.5)
```

A cell with its own fill and border.

### Properties

#### `Background`

```csharp
Color? Background { get; }
```

The cell's fill; null for none.

#### `Border`

```csharp
Color? Border { get; }
```

The cell's border colour; null for none.

#### `BorderWidth`

```csharp
double BorderWidth { get; }
```

The border width in points.

#### `Content`

```csharp
Element Content { get; }
```

The cell's content.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## CheckBoxField class

```csharp
public sealed class CheckBoxField : FieldElement
```

A check box with its label to the right of it. The value is "Yes" when checked and "Off" when not.

```csharp
new CheckBoxField("terms") { Label = new TextBlock("I accept the terms", body) }
```

[All types](#types)

### Constructors

```csharp
CheckBoxField(string name, bool isChecked = false)
```

- `name`: The field's name in the form.
- `isChecked`: True when it is checked from the start.

### Properties

#### `Align`

```csharp
HAlign Align { get; init; }
```

Where the box and its label stand in their place: centred in a table cell, for example.

#### `IsChecked`

```csharp
bool IsChecked { get; }
```

True when the box is checked from the start.

#### `Size`

```csharp
double Size { get; init; }
```

The side of the box in points; 12 by default.

## Column class

```csharp
public sealed class Column : Element
```

Stacks children vertically. Splits between (and inside) children at page breaks. Between two children it leaves the largest of [`Column.Spacing`](#spacing), the space below the upper child and the space above the lower one ([`ElementExtensions.Space`](#space), [`TextBlock.SpaceAfter`](#spaceafter), [`TextBlock.SpaceBefore`](#spacebefore)), not their sum. In a [`FlowDocument`](#flowdocument-class), children kept with the next one that cannot share even an empty page with it stay where they are and the next child starts the following page.

[All types](#types) · Members: [`Children`](#children), [`Spacing`](#spacing), [`Add`](#add), [`Layout`](#layout-3)

### Constructors

```csharp
Column(IEnumerable<Element> children)
```

A column of the given children, top to bottom.

```csharp
Column(params Element[] children)
```

A column of the given children, top to bottom.

### Properties

#### `Children`

```csharp
List<Element> Children { get; }
```

The children, top to bottom.

#### `Spacing`

```csharp
double Spacing { get; init; }
```

Vertical space between children, in points.

### Methods

#### `Add`

```csharp
Column Add(Element child)
```

Adds a child at the bottom.

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## ColumnSpan class

```csharp
public sealed class ColumnSpan : Element
```

A table cell that covers several adjacent columns. Create one with [`ElementExtensions.SpanColumns`](#spancolumns); outside a table it lays out as its content.

[All types](#types)

### Constructors

```csharp
ColumnSpan(Element content, int columns)
```

A cell covering `columns` columns.

### Properties

#### `Columns`

```csharp
int Columns { get; }
```

How many columns the cell covers.

#### `Content`

```csharp
Element Content { get; }
```

The cell's content.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## ComboBoxField class

```csharp
public sealed class ComboBoxField : FieldElement
```

A drop-down list, as wide as its place, with its label above.

```csharp
new ComboBoxField("country", ["Finland", "Sweden"], "Finland") { Label = new TextBlock("Country", body) }
```

[All types](#types) · Members: [`Editable`](#editable), [`FontSize`](#fontsize), [`Height`](#height), [`Options`](#options), [`Value`](#value)

### Constructors

```csharp
ComboBoxField(string name, IEnumerable<string> options, string? value = null)
```

- `name`: The field's name in the form.
- `options`: What can be chosen, each once.
- `value`: The option chosen from the start; null for none.

### Properties

#### `Editable`

```csharp
bool Editable { get; init; }
```

True lets the reader also type text that is not an option; [`ComboBoxField.Value`](#value) can then be such text too.

#### `FontSize`

```csharp
double FontSize { get; init; }
```

The size of the text in it, in points; 10 by default, and 0 sizes the text to the field.

#### `Height`

```csharp
double Height { get; init; }
```

The height of the field without its label, in points; by default twice the font size.

#### `Options`

```csharp
IReadOnlyList<string> Options { get; }
```

What can be chosen.

#### `Value`

```csharp
string? Value { get; }
```

The option chosen from the start; null for none.

## Custom class

```csharp
public sealed class Custom : Element
```

Escape hatch: a fixed-height area drawn by a callback with direct canvas access. In a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)) what it draws is decoration unless the callback tags it with [`PdfCanvas.BeginTag(PdfTag, string)`](API-Arkki-Pdf#begintag).

[All types](#types)

### Constructors

```csharp
Custom(double fixedHeight, Action<PdfCanvas, double, double, double> draw)
```

- `fixedHeight`: The height of the area in points.
- `draw`: Draws the area: the canvas, its left and top edges on the page, and its width, in points.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## Directed class

```csharp
public sealed class Directed : Element
```

An element, with everything in it, that is set from right to left (or from left to right inside one that is not). From right to left everything takes the side it has in an Arabic or Hebrew document: the first column of a table and the first item of a row stand at the right, list markers stand right of their text, and [`HAlign.Left`](#halign-enum) and [`Box.Left`](#left) mean the side where a line starts, which is the right one. Paragraphs run from right to left unless they say otherwise ([`TextBlock.Direction`](#direction-3)). Sizes, page breaks and pictures stay as they are. Create one with [`ElementExtensions.Direction`](#direction-1), or set a whole document with [`FlowDocument.Direction`](#direction-2).

[All types](#types)

### Constructors

```csharp
Directed(Element child, TextDirection direction)
```

Sets `child` in the direction, which cannot be [`TextDirection.Auto`](#textdirection-enum).

### Properties

#### `Child`

```csharp
Element Child { get; }
```

The element that is set in the direction.

#### `Direction`

```csharp
TextDirection Direction { get; }
```

The direction.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## DocumentTemplate class

```csharp
public sealed class DocumentTemplate
```

A document layout stored as JSON: the page set-up and the element tree, with placeholders where the data goes. It is for layouts that live in a database and not in code, such as an invoice that each tenant of a system adjusts. Binding gives the same [`FlowDocument`](#flowdocument-class) and elements that code builds.

```csharp
DocumentTemplate template = DocumentTemplate.Parse(json);          // once; safe to share between threads
var resources = new TemplateResources().AddFont("sans", fonts);    // for each document
var data = new TemplateData().Set("number", "1187");
template.Bind(resources, data).RenderTo(document);
```

A template names its fonts and images and never a file to open; the application supplies the objects. It has placeholders (`{{name}}`), repeated entries (`"repeat"`) and elements that are present only `"when"` a value is, and says of a number what it is (`{{total:money}}`) and not how a country writes it. It has no expressions and calculates nothing.

A template is treated as untrusted input. One that is not valid JSON, has a key or a value the format does not know, names something the application did not supply, is larger than 4 MiB or grows past the limits on nesting, elements and text is refused with `InvalidDataException` and a message that says where, as a JSON path. The same template, resources and data always give the same document.

[All types](#types) · Members: [`Bind`](#bind), [`From`](#from), [`Parse`](#parse), [`ToJson`](#tojson), [`ToUtf8Json`](#toutf8json), [`Validate`](#validate)

### Methods

#### `Bind`

```csharp
FlowDocument Bind(TemplateResources resources, TemplateData data)
```

Fills the template with `data` and gives the document to render. The content is built now; the header and the footer are built again for each page while rendering. The page background and the overlays, which are code, come from the resources.

- `resources`: The fonts, styles, images and hyphenators the template names, made for the document it is rendered to.
- `data`: The values for the placeholders and the lists for the repeats. Do not change it before the document is rendered.

**Throws** `InvalidDataException`: The template has a mistake, or names a value, a font or an image that was not supplied; the message says where.

**Throws** `NotSupportedException`: The template is of a newer format version than this library reads.

#### `From`

```csharp
static DocumentTemplate From(
    FlowDocument document,
    Element? header,
    Element? footer,
    TemplateResources resources)
```

Makes a template from a document built in code, with a header and a footer given as elements. In their texts `{{page}}` and `{{pages}}` stand for the page number and the page count.

- `document`: The page set-up and the content. Its header, footer, background and overlays must be unset: they are code.
- `header`: The element at the top of every page; null for none.
- `footer`: The element at the bottom of every page; null for none.
- `resources`: Names for every font family, image, page graphic and hyphenator the tree uses. A text style the resources do not name is defined in the template.

**Throws** `NotSupportedException`: The tree holds something that is code and not data, such as a [`Custom`](#custom-class) element.

**Throws** `ArgumentException`: The tree uses an object the resources do not name, or a value a template cannot hold.

```csharp
static DocumentTemplate From(FlowDocument document, TemplateResources resources)
```

Makes a template from a document built in code: the starting point that tenants then adjust. Texts keep their placeholders, so write `"Invoice {{number}}"` where the data goes. Repeats and `"when"` have no element in code and are added to the JSON afterwards.

- `document`: The page set-up and the content. Its header, footer, background and overlays must be unset: they are code.
- `resources`: Names for every font family, image, page graphic and hyphenator the tree uses. A text style the resources do not name is defined in the template.

**Throws** `NotSupportedException`: The tree holds something that is code and not data, such as a [`Custom`](#custom-class) element.

**Throws** `ArgumentException`: The tree uses an object the resources do not name, or a value a template cannot hold.

#### `Parse`

```csharp
static DocumentTemplate Parse(ReadOnlySpan<byte> utf8Json)
```

Reads a template from UTF-8 JSON. Only the JSON itself is checked here; the elements are checked by [`DocumentTemplate.Validate`](#validate) and [`DocumentTemplate.Bind`](#bind), which know the fonts.

**Throws** `InvalidDataException`: The text is not a JSON object, or is larger than 4 MiB.

```csharp
static DocumentTemplate Parse(string json)
```

Reads a template from JSON text. See `DocumentTemplate.Parse(ReadOnlySpan<byte>)`.

**Throws** `InvalidDataException`: The text is not a JSON object, or is larger than 4 MiB.

#### `ToJson`

```csharp
string ToJson()
```

The template as indented JSON text.

#### `ToUtf8Json`

```csharp
byte[] ToUtf8Json()
```

The template as indented JSON in UTF-8, with line feeds on every platform.

#### `Validate`

```csharp
void Validate(TemplateResources resources)
```

Checks the whole template against the resources without any data, as when a tenant saves one: every element is read, also those a `"when"` would leave out. Names of values cannot be checked, since only the data knows them; bind sample data to check those.

**Throws** `InvalidDataException`: The template has a mistake; the message says where.

**Throws** `NotSupportedException`: The template is of a newer format version than this library reads.

## Element class

```csharp
public abstract class Element
```

A node of the document tree. Elements are plain data: they can be built in code, by a fluent chain of modifiers, or from a stored template. Layout is a pure function of the element and the space offered, which is what makes pagination and testing simple.

[All types](#types)

### Methods

#### `DrawOn`

```csharp
double DrawOn(PdfCanvas canvas, double x, double y, double width, double? height = null)
```

Draws the element at one place on a page, with its top left corner at (`x`, `y`) in points, and returns the height it took: a table in a corner of a drawing, a paragraph on a label. A flow of pages is a [`FlowDocument`](#flowdocument-class); this draws all of the element or nothing.

- `canvas`: The canvas to draw on.
- `x`: Points from the left edge of the page.
- `y`: Points from the top edge of the page.
- `width`: The width the element is laid out in, in points.
- `height`: The most height it may take, in points; what is left of the page below `y` when null.

**Throws** `InvalidOperationException`: The element does not fit; nothing is drawn.

#### `Layout`

```csharp
abstract LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## ElementBox class

```csharp
public sealed class ElementBox
```

Where one element, or the part of it that is on this page, landed ([`PageReport.Elements`](#elements)). Places are in points from the page's top-left corner, y down, as on a [`PdfCanvas`](API-Arkki-Pdf#pdfcanvas-class).

[All types](#types) · Members: [`Area`](#area), [`Depth`](#depth), [`Element`](#element), [`Height`](#height-1), [`Width`](#width), [`X`](#x), [`Y`](#y), [`ToString`](#tostring)

### Properties

#### `Area`

```csharp
PageArea Area { get; }
```

Whether it stands in the page's content, its header or its footer.

#### `Depth`

```csharp
int Depth { get; }
```

How many elements it is inside of: 0 for the outermost.

#### `Element`

```csharp
string Element { get; }
```

The element, named by its kind and the start of its text, such as `text "Terms of payment"`.

#### `Height`

```csharp
double Height { get; }
```

The height on this page, in points.

#### `Width`

```csharp
double Width { get; }
```

The width in points: the drawn frame of an image or a barcode, and for other elements the width they were given.

#### `X`

```csharp
double X { get; }
```

The distance from the page's left edge to the element's, in points.

#### `Y`

```csharp
double Y { get; }
```

The distance from the page's top edge to the element's, in points.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The box as one line of text.

## ElementExtensions static class

```csharp
public static class ElementExtensions
```

Chainable modifiers: wrap an element instead of nesting builder lambdas.

[All types](#types) · Members: [`Background`](#background-2), [`Border`](#border-1), [`CellFill`](#cellfill), [`Direction`](#direction-1), [`KeepTogether`](#keeptogether), [`KeepWithNext`](#keepwithnext), [`MinHeight`](#minheight-1), [`Padding`](#padding), [`Space`](#space), [`SpanColumns`](#spancolumns), [`SpanRows`](#spanrows)

### Methods

#### `Background`

```csharp
static Box Background(this Element e, Color color)
```

Puts a fill behind the element.

```csharp
static Box Background(this Element e, Color color, double cornerRadius)
```

Puts a fill with rounded corners behind the element; `cornerRadius` is in points.

#### `Border`

```csharp
static Box Border(this Element e, Color color, double width = 0.5)
```

Draws a border around the element.

```csharp
static Box Border(this Element e, Color color, double width, double cornerRadius)
```

Draws a border with rounded corners around the element; `cornerRadius` is in points.

#### `CellFill`

```csharp
static CellFill CellFill(
    this Element e,
    Color? background,
    Color? border = null,
    double borderWidth = 0.5)
```

Gives a table cell its own background and border over the whole cell, the row's full height.

#### `Direction`

```csharp
static Directed Direction(this Element e, TextDirection direction)
```

Sets the element and everything in it from right to left, as Arabic and Hebrew documents are, or from left to right inside such a one (see [`Directed`](#directed-class)).

#### `KeepTogether`

```csharp
static KeepTogether KeepTogether(this Element e)
```

Keeps the element on one page: moved to the next page whole rather than split.

#### `KeepWithNext`

```csharp
static KeepWithNext KeepWithNext(this Element e)
```

Keeps the element on the same page as the start of the next element in a column.

#### `MinHeight`

```csharp
static Box MinHeight(this Element e, double points, VAlign align = VAlign.Top)
```

Makes the box around the element at least `points` tall, with the element at the top, in the middle or at the bottom of it ([`Box.MinHeight`](#minheight)).

#### `Padding`

```csharp
static Box Padding(this Element e, double all)
```

Adds the same space, in points, on all four sides.

```csharp
static Box Padding(this Element e, double left, double top, double right, double bottom)
```

Adds space, in points, on each side.

#### `Space`

```csharp
static Spaced Space(this Element e, double before, double after = 0)
```

Leaves space, in points, above and below the element where a [`Column`](#column-class) stacks it with others. Two neighbours' spaces do not add up: the larger one is used, and none is left at the top or bottom of a page.

#### `SpanColumns`

```csharp
static ColumnSpan SpanColumns(this Element e, int columns)
```

Makes a table cell cover `columns` adjacent columns.

#### `SpanRows`

```csharp
static RowSpan SpanRows(this Element e, int rows)
```

Makes a table cell cover `rows` rows: its own and the ones below it, which then leave its columns out.

## FieldElement class

```csharp
public abstract class FieldElement : Element
```

A form field as an element of the layout, with its label: a [`TextField`](#textfield-class), [`CheckBoxField`](#checkboxfield-class), [`RadioButtonField`](#radiobuttonfield-class), [`ComboBoxField`](#comboboxfield-class), [`ListBoxField`](#listboxfield-class) or [`SignatureField`](#signaturefield-class). It stands in columns, rows and tables like any other element, and the field is made on the page where the layout puts it. The label and the field never part at a page break, and to a screen reader they are one paragraph.

```csharp
new TextField("email") { Label = new TextBlock("Email", body) }
```

A field has one place in a document, so it cannot stand in what repeats on every page: a header, a footer or the header row of a table. Drawing it a second time throws `ArgumentException`, as any name used twice.

[All types](#types) · Members: [`Background`](#background-3), [`Description`](#description), [`Label`](#label), [`LabelGap`](#labelgap), [`Name`](#name), [`ReadOnly`](#readonly), [`Required`](#required), [`Layout`](#layout-8)

### Properties

#### `Background`

```csharp
Color? Background { get; init; }
```

The colour behind the field; null (the default) for none. The border is always the thin grey one of every field Arkki makes.

#### `Description`

```csharp
string? Description { get; init; }
```

What a screen reader says for the field, and most viewers show when the pointer rests on it. Null (the default) for the text of the label. The buttons of a radio group share one description: see [`RadioButtonField`](#radiobuttonfield-class).

#### `Label`

```csharp
TextBlock? Label { get; init; }
```

The text that says what the field is for: beside a check box or a radio button and above any other field. It wraps in the width there is. Null (the default) for none, as in a table whose header says it.

**Throws** `ArgumentException`: The label is a heading.

#### `LabelGap`

```csharp
double LabelGap { get; init; }
```

Space between the label and the field, in points; by default 3 below a label and 5 beside one.

#### `Name`

```csharp
string Name { get; }
```

The field's name in the form; dots make it a path, as in "customer.email". [`PdfForm.Find`](API-Arkki-Pdf#find) finds the field by it once the document is rendered.

#### `ReadOnly`

```csharp
bool ReadOnly { get; init; }
```

True keeps the reader from changing the field.

#### `Required`

```csharp
bool Required { get; init; }
```

True for a field that must be filled: a screen reader then says "required" with its name. Nothing is drawn for it, so the label should say it too. One button of a radio group that has it makes the whole group required.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## FlowDocument class

```csharp
public sealed class FlowDocument
```

Paginates an element tree. Layout runs first and produces positioned fragments for every page; drawing happens afterwards, when the total page count is known, so headers and footers can say "page 2 of 5" without a second layout pass.

Content that was asked to stay whole but is taller than an empty page breaks as a last resort instead of failing: first what is kept with the next element lets go, then a [`KeepTogether`](#keeptogether-class), a [`Row`](#row-class) or a table row breaks where it can. Only what cannot break at all, such as an image or one line of text taller than the page, ends in `InvalidOperationException`.

[All types](#types) · Members: [`BookmarkHeadings`](#bookmarkheadings), [`Content`](#content-2), [`Direction`](#direction-2), [`Footer`](#footer), [`FooterGap`](#footergap), [`Header`](#header), [`HeaderGap`](#headergap), [`LastPageOverlay`](#lastpageoverlay), [`LastPageReserve`](#lastpagereserve), [`Margins`](#margins), [`PageBackground`](#pagebackground), [`PageHeight`](#pageheight), [`PageOverlay`](#pageoverlay), [`PageWidth`](#pagewidth), [`Diagnose`](#diagnose), [`DiagnoseAll`](#diagnoseall), [`Measure`](#measure), [`RenderAll`](#renderall), [`RenderTo`](#renderto)

### Properties

#### `BookmarkHeadings`

```csharp
int BookmarkHeadings { get; init; }
```

Makes bookmarks of the headings: every [`TextBlock`](#textblock-class) with a [`TextBlock.HeadingLevel`](#headinglevel) up to this one gets a bookmark at its place, under the heading of a lower level before it. 0 (the default) makes none. The pane of bookmarks is how someone who reads by keyboard or with a magnifier finds their way in a long document; a screen reader has the headings themselves.

**Throws** `ArgumentOutOfRangeException`: The value is not from 0 to 6.

#### `Content`

```csharp
required Element Content { get; init; }
```

What flows over the pages.

#### `Direction`

```csharp
TextDirection Direction { get; init; }
```

The direction of the document. With [`TextDirection.RightToLeft`](#textdirection-enum) the header, the content and the footer are set as Arabic and Hebrew documents are, from right to left with every table, row and list turned to match (see [`Directed`](#directed-class)). The margins, and what the callbacks draw, stay where they are. The default, [`TextDirection.Auto`](#textdirection-enum), sets everything from left to right but lets each paragraph run the way of its first letter.

#### `Footer`

```csharp
Func<PageContext, Element?>? Footer { get; init; }
```

Builds the footer for a page. Its height must not depend on [`PageContext.PageCount`](#pagecount-2).

#### `FooterGap`

```csharp
double? FooterGap { get; init; }
```

Gap between content and footer, in points; null (the default) uses [`FlowDocument.HeaderGap`](#headergap).

#### `Header`

```csharp
Func<PageContext, Element?>? Header { get; init; }
```

Builds the header for a page. Its height must not depend on [`PageContext.PageCount`](#pagecount-2).

#### `HeaderGap`

```csharp
double HeaderGap { get; init; }
```

Gap between header and content, and between content and footer unless [`FlowDocument.FooterGap`](#footergap) is set, in points; 4 mm by default.

#### `LastPageOverlay`

```csharp
Action<PdfCanvas, PageContext>? LastPageOverlay { get; init; }
```

Draws directly on the last page after its content, e.g. a pre-printed style form. In a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)) tag what it writes with [`PdfCanvas.BeginTag(PdfTag, string)`](API-Arkki-Pdf#begintag), or a screen reader passes over it; the header, the footer, [`FlowDocument.PageBackground`](#pagebackground) and [`FlowDocument.PageOverlay`](#pageoverlay) are always decoration.

#### `LastPageReserve`

```csharp
double LastPageReserve { get; init; }
```

Extra space kept free at the bottom of the last page (below the footer), for a form such as a payment slip that [`FlowDocument.LastPageOverlay`](#lastpageoverlay) draws at a fixed position.

#### `Margins`

```csharp
Margins Margins { get; init; }
```

Space between the page edge and the content: 20 mm at the left and 15 mm at the other sides by default.

#### `PageBackground`

```csharp
Action<PdfCanvas, PageContext>? PageBackground { get; init; }
```

Draws directly on every page before its header, content and footer, so those lie on top: a letterhead (see [`PdfCanvas.Graphic`](API-Arkki-Pdf#graphic)), a tinted page, a frame.

#### `PageHeight`

```csharp
double PageHeight { get; init; }
```

Page height in points (A4 by default).

#### `PageOverlay`

```csharp
Action<PdfCanvas, PageContext>? PageOverlay { get; init; }
```

Draws directly on every page after its content, header and footer, e.g. a watermark.

#### `PageWidth`

```csharp
double PageWidth { get; init; }
```

Page width in points (A4 by default).

### Methods

#### `Diagnose`

```csharp
LayoutReport Diagnose()
```

Paginates the content as [`FlowDocument.Measure`](#measure) does and reports, page by page, the room there was, how much was used, and why each page ended where it did: which element split or moved to the next page, at which row or line, and how much room it needed and had. The report also says where every element landed ([`PageReport.Elements`](#elements)) and which are wider than their room ([`PageReport.Overflows`](#overflows)). Nothing is drawn. `Console.WriteLine(flow.Diagnose())` prints it all but the places.

**Throws** `InvalidOperationException`: Something that cannot break is taller than an empty page.

#### `DiagnoseAll`

```csharp
static LayoutReport DiagnoseAll(params IReadOnlyList<FlowDocument> sections)
```

Reports on several flows as [`FlowDocument.RenderAll`](#renderall) renders them, the sections of one document: one report, whose page numbers run over all of them. See [`FlowDocument.Diagnose`](#diagnose).

**Throws** `InvalidOperationException`: Something that cannot break is taller than an empty page.

#### `Measure`

```csharp
FlowMeasure Measure()
```

Paginates the content without drawing it or adding pages anywhere, and tells how many pages it takes and how full the last one is: the answer to "does this fit on one page, and how much room is left?".

**Throws** `InvalidOperationException`: Something that cannot break is taller than an empty page.

#### `RenderAll`

```csharp
static void RenderAll(PdfDocument document, params IReadOnlyList<FlowDocument> sections)
```

Renders several flows into `document` as the sections of one document: each keeps its own page size, margins, header and footer, while [`PageContext.PageNumber`](#pagenumber) and [`PageContext.PageCount`](#pagecount-2) run over all of them. A portrait report followed by a landscape appendix is two sections. Each section starts on a new page, and its [`FlowDocument.LastPageReserve`](#lastpagereserve) and [`FlowDocument.LastPageOverlay`](#lastpageoverlay) apply to its own last page.

**Throws** `InvalidOperationException`: Something that cannot break is taller than an empty page.

#### `RenderTo`

```csharp
void RenderTo(PdfDocument document)
```

Lays out the content and adds as many pages to `document` as it needs.

**Throws** `InvalidOperationException`: Something that cannot break is taller than an empty page.

## FlowMeasure record struct

```csharp
public readonly record struct FlowMeasure
```

What [`FlowDocument.Measure`](#measure) found: how many pages a flow takes and how full the last one is.

[All types](#types)

### Constructors

```csharp
FlowMeasure(int PageCount, double LastPageUsed, double LastPageFree)
```

- `PageCount`: The number of pages.
- `LastPageUsed`: The height of the content on the last page, in points, without the header and the footer.
- `LastPageFree`: The height left for content below it on the last page, in points, after the footer and [`FlowDocument.LastPageReserve`](#lastpagereserve).

### Properties

#### `LastPageFree`

```csharp
double LastPageFree { get; init; }
```

The height left for content below it on the last page, in points, after the footer and [`FlowDocument.LastPageReserve`](#lastpagereserve).

#### `LastPageUsed`

```csharp
double LastPageUsed { get; init; }
```

The height of the content on the last page, in points, without the header and the footer.

#### `PageCount`

```csharp
int PageCount { get; init; }
```

The number of pages.

## FontCoverage class

```csharp
public sealed class FontCoverage
```

How a font family draws a text: which characters come from a fallback family, and which no family has. Returned by [`FontFamily.Coverage`](#coverage).

[All types](#types)

### Properties

#### `FromFallbacks`

```csharp
IReadOnlyList<(Rune Character, PdfFont Font)> FromFallbacks { get; }
```

The characters the family's own face lacks and a fallback family draws, each once in the order they first occur, with the face that draws it.

#### `IsComplete`

```csharp
bool IsComplete { get; }
```

True when every character is drawn by the family's own face.

#### `Missing`

```csharp
IReadOnlyList<Rune> Missing { get; }
```

The characters neither the family nor any fallback has, each once in the order they first occur. They are drawn as the face's empty box, or fail when [`PdfDocument.ThrowOnMissingGlyph`](API-Arkki-Pdf#throwonmissingglyph) is set.

## FontFamily record

```csharp
public sealed record FontFamily
```

The faces of one typeface. A missing italic face falls back to the upright one.

[All types](#types) · Members: [`Bold`](#bold), [`BoldItalic`](#bolditalic), [`Fallbacks`](#fallbacks), [`Italic`](#italic), [`Regular`](#regular), [`Coverage`](#coverage), [`Select`](#select)

### Constructors

```csharp
FontFamily(PdfFont Regular, PdfFont Bold, PdfFont? Italic = null, PdfFont? BoldItalic = null)
```

- `Regular`: The upright face of normal weight.
- `Bold`: The upright bold face.
- `Italic`: The italic face; null to use `Regular`.
- `BoldItalic`: The bold italic face; null to use `Bold`.

### Properties

#### `Bold`

```csharp
PdfFont Bold { get; init; }
```

The upright bold face.

#### `BoldItalic`

```csharp
PdfFont? BoldItalic { get; init; }
```

The bold italic face; null to use `Bold`.

#### `Fallbacks`

```csharp
IReadOnlyList<FontFamily> Fallbacks { get; init; }
```

Families to try, in order, for a character this family's face has no glyph for: a Cyrillic name in a Latin font, a check mark, an arrow. The fallback face has the same weight and slant. Only these families are tried, not their own fallbacks. The choice is made character by character; a Hebrew or Arabic vowel sign stays with its letter, and Arabic letters join within one face.

#### `Italic`

```csharp
PdfFont? Italic { get; init; }
```

The italic face; null to use `Regular`.

#### `Regular`

```csharp
PdfFont Regular { get; init; }
```

The upright face of normal weight.

### Methods

#### `Coverage`

```csharp
FontCoverage Coverage(string text, bool bold = false, bool italic = false)
```

Says how this family would draw `text` in the given weight and slant: which characters its fallback families draw and which no family has. Line breaks, tabs and other control characters are left out. Ask before laying out text from outside, such as names in an address block, to choose fonts or to warn early.

- `text`: The text to check.
- `bold`: Check the bold face.
- `italic`: Check the italic face (the upright one when the family has no italic).

#### `Select`

```csharp
PdfFont Select(bool bold, bool italic)
```

The face for the weight and slant; a missing italic falls back to the upright face.

## Fragment class

```csharp
public abstract class Fragment
```

A laid-out, positioned-on-demand piece of an element: knows its size and how to draw itself.

[All types](#types)

### Properties

#### `Height`

```csharp
double Height { get; protected init; }
```

Height in points.

#### `Width`

```csharp
double Width { get; protected init; }
```

Width in points.

### Methods

#### `Draw`

```csharp
abstract void Draw(PdfCanvas canvas, double x, double y)
```

Draws the fragment with its top-left corner at (x, y).

## HAlign enum

```csharp
public enum HAlign
```

Horizontal alignment. `HAlign.Justify` applies to text: every wrapped line is stretched to the full width by widening its spaces, except the last line of a paragraph; boxes treat it as `HAlign.Left`.

| Value | Meaning |
|---|---|
| `Left` | Flush left. |
| `Center` | Centred. |
| `Right` | Flush right. |
| `Justify` | Both edges flush; the last line of a paragraph flush left, or right when it runs from right to left. |

[All types](#types)

## IHyphenator interface

```csharp
public interface IHyphenator
```

Finds where a word may be hyphenated. Arkki ships no language dictionaries: plug in your own rules for the language you set. A soft hyphen (U+00AD) in the text is always a break point and needs no hyphenator; a word that holds soft hyphens is broken only at them.

[All types](#types)

### Methods

#### `BreakPoints`

```csharp
IEnumerable<int> BreakPoints(string word)
```

The positions inside `word` (1 to length-1) before which a hyphen may break it, e.g. "kirjasto" → [3, 5] for "kir-jas-to". Positions out of range are ignored.

## ImageAnchor record struct

```csharp
public readonly record struct ImageAnchor
```

Where an [`ImageBox`](#imagebox-class)'s picture sits in its box when the two differ in shape ([`ImageBox.Anchor`](#anchor)): `new ImageAnchor(HAlign.Center, VAlign.Top)` keeps the top of a portrait that is cut to its frame.

[All types](#types)

### Constructors

```csharp
ImageAnchor(HAlign Horizontal, VAlign Vertical)
```

- `Horizontal`: The side of the picture that meets the box's: left, centre or right.
- `Vertical`: The edge of the picture that meets the box's: top, middle or bottom.

### Properties

#### `Center`

```csharp
static ImageAnchor Center { get; }
```

The middle of the picture in the middle of the box, the default.

#### `Horizontal`

```csharp
HAlign Horizontal { get; init; }
```

The side of the picture that meets the box's: left, centre or right.

#### `Vertical`

```csharp
VAlign Vertical { get; init; }
```

The edge of the picture that meets the box's: top, middle or bottom.

## ImageBox class

```csharp
public sealed class ImageBox : Element
```

An image, or a page of another PDF as a graphic, scaled into a box while keeping its aspect ratio: the whole picture inside the box ([`ImageFit.Contain`](#imagefit-enum), the default), or the box filled and the overflow cut off ([`ImageFit.Cover`](#imagefit-enum)). [`ImageBox.Crop`](#crop) cuts away the sides of the picture first, [`ImageBox.AspectRatio`](#aspectratio) gives the box a shape of its own, and [`ImageBox.Anchor`](#anchor) says where the picture sits in it. The order is always the same: crop, fit, anchor, and then the clip that cuts off what is not to be seen.

[All types](#types) · Members: [`Alt`](#alt-1), [`Anchor`](#anchor), [`AspectRatio`](#aspectratio), [`Crop`](#crop), [`Decorative`](#decorative-1), [`Fit`](#fit), [`Layout`](#layout-9)

### Constructors

```csharp
ImageBox(PdfGraphic graphic, double maxWidth, double maxHeight, HAlign align = HAlign.Left)
```

Places a page graphic, such as a vector logo, at most `maxWidth` wide and `maxHeight` tall, in points.

```csharp
ImageBox(PdfImage image, double maxWidth, double maxHeight, HAlign align = HAlign.Left)
```

Places an image at most `maxWidth` wide and `maxHeight` tall, in points.

### Properties

#### `Alt`

```csharp
string? Alt { get; init; }
```

What a screen reader says for the picture in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)): what it shows. Null (the default) for none.

**Throws** `ArgumentException`: The box is marked [`ImageBox.Decorative`](#decorative-1), or the description is blank.

#### `Anchor`

```csharp
ImageAnchor Anchor { get; init; }
```

Where the picture sits in the box when the two differ in shape: which part is kept when [`ImageFit.Cover`](#imagefit-enum) cuts it off, and where the room is left when an [`ImageBox.AspectRatio`](#aspectratio) makes the box larger than a contained picture. [`ImageAnchor.Center`](#center) by default. Where the box itself sits in the width offered is the alignment given to the constructor.

#### `AspectRatio`

```csharp
double? AspectRatio { get; init; }
```

The shape of the box as its width divided by its height, such as 3.0 / 4 for a portrait; null (the default) for none. The box is then as wide as the room allows and its height follows, so it keeps its shape in a column of any width; it stays within both the largest width and the largest height. With [`ImageFit.Cover`](#imagefit-enum) the picture fills the box, and with [`ImageFit.Contain`](#imagefit-enum) the whole picture stands in it with room to spare on two sides. From 0.001 to 1000.

#### `Crop`

```csharp
ImageCrop Crop { get; init; }
```

The sides cut away from the picture before it is fitted; [`ImageCrop.None`](#none) by default.

#### `Decorative`

```csharp
bool Decorative { get; init; }
```

True when the picture tells nothing that the text does not, so that a screen reader passes over it in a tagged document; false by default.

**Throws** `ArgumentException`: The box has a description, [`ImageBox.Alt`](#alt-1).

#### `Fit`

```csharp
ImageFit Fit { get; init; }
```

How the picture fits the box: [`ImageFit.Contain`](#imagefit-enum) (the default) keeps all of it and shrinks the box to it; [`ImageFit.Cover`](#imagefit-enum) fills a box as wide as the room allows, up to the maximum width, and exactly the maximum height, cutting off what overflows.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## ImageCrop record struct

```csharp
public readonly record struct ImageCrop
```

The parts of a picture an [`ImageBox`](#imagebox-class) cuts away before fitting it, as fractions of its width and height from each side: `new ImageCrop(0.1, 0, 0.1, 0)` drops a tenth on the left and a tenth on the right. The fractions apply to the picture as it is shown, after a JPEG's EXIF orientation has turned it upright.

[All types](#types) · Members: [`Bottom`](#bottom-1), [`IsNone`](#isnone), [`Left`](#left-1), [`None`](#none), [`Right`](#right-1), [`Top`](#top-1)

### Constructors

```csharp
ImageCrop(double Left, double Top, double Right, double Bottom)
```

- `Left`: The fraction of the width cut from the left side.
- `Top`: The fraction of the height cut from the top.
- `Right`: The fraction of the width cut from the right side.
- `Bottom`: The fraction of the height cut from the bottom.

### Properties

#### `Bottom`

```csharp
double Bottom { get; init; }
```

The fraction of the height cut from the bottom.

#### `IsNone`

```csharp
bool IsNone { get; }
```

True when nothing is cut away.

#### `Left`

```csharp
double Left { get; init; }
```

The fraction of the width cut from the left side.

#### `None`

```csharp
static ImageCrop None { get; }
```

Nothing is cut away.

#### `Right`

```csharp
double Right { get; init; }
```

The fraction of the width cut from the right side.

#### `Top`

```csharp
double Top { get; init; }
```

The fraction of the height cut from the top.

## ImageFit enum

```csharp
public enum ImageFit
```

How an [`ImageBox`](#imagebox-class) fits its picture into its box.

| Value | Meaning |
|---|---|
| `Contain` | The whole picture, as large as fits inside the box, keeping its shape (the default). The box shrinks to the picture, so one side may be smaller than the box asks for. |
| `Cover` | The box filled exactly, keeping the picture's shape: the picture is scaled until it covers the box, placed as [`ImageBox.Anchor`](#anchor) says (centred by default), and what reaches past the box is cut off. For a photo that must fill a frame, such as an ID card's portrait or a product tile. |

[All types](#types)

## KeepTogether class

```csharp
public sealed class KeepTogether : Element
```

Keeps its child on one page: it either fits completely or moves to the next page. A child taller than an empty page cannot be kept whole, so in a [`FlowDocument`](#flowdocument-class) it breaks where it can instead.

[All types](#types)

### Constructors

```csharp
KeepTogether(Element child)
```

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## KeepWithNext class

```csharp
public sealed class KeepWithNext : Element
```

Keeps its child on the same page as the start of the next element with content in a [`Column`](#column-class), so a heading never ends a page alone. White space between them, such as a [`Spacer`](#spacer-class), moves along. When the child can split, at least its last line stays with the next element and the rest may remain on the page before. Elsewhere it lays out as its child.

[All types](#types)

### Constructors

```csharp
KeepWithNext(Element child)
```

### Properties

#### `Child`

```csharp
Element Child { get; }
```

The element kept with the one after it.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## LayoutOverflow class

```csharp
public sealed class LayoutOverflow
```

An element that is wider than the room it had ([`PageReport.Overflows`](#overflows)): a table or a row whose fixed and smallest widths add up to more than its own width, a letter wider than its column, or a number in a decimal column that had to wrap ([`LayoutOverflow.IsWrapped`](#iswrapped)). Layout never fails for these; what does not fit reaches past the right edge.

[All types](#types) · Members: [`Area`](#area-1), [`Element`](#element-1), [`Excess`](#excess), [`IsWrapped`](#iswrapped), [`Room`](#room), [`X`](#x-1), [`Y`](#y-1), [`ToString`](#tostring-1)

### Properties

#### `Area`

```csharp
PageArea Area { get; }
```

Whether it stands in the page's content, its header or its footer.

#### `Element`

```csharp
string Element { get; }
```

The element, named by its kind and the start of its text.

#### `Excess`

```csharp
double Excess { get; }
```

How much more than [`LayoutOverflow.Room`](#room) it takes, in points.

#### `IsWrapped`

```csharp
bool IsWrapped { get; }
```

True for a cell of a column with a [`TableColumn.DecimalSeparator`](#decimalseparator) that was wrapped for want of width: nothing reaches past the edge, but the number is broken over lines and off the column's separator. Make the column wider, or automatic ([`Len.Auto`](#auto)).

#### `Room`

```csharp
double Room { get; }
```

The width it had, in points.

#### `X`

```csharp
double X { get; }
```

The distance from the page's left edge to the element's, in points.

#### `Y`

```csharp
double Y { get; }
```

The distance from the page's top edge to the element's, in points.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The overflow as one line of text.

## LayoutReport class

```csharp
public sealed class LayoutReport
```

How a [`FlowDocument`](#flowdocument-class) fills its pages, from [`FlowDocument.Diagnose`](#diagnose): for each page the room it had, how much was used, why it ended where it did, where every element landed and which ones are too wide. For finding out why a table moved to the next page, why a page ends with white space, or how close a one-page invoice is to a second page. [`LayoutReport.ToString`](#tostring-2) gives the report as text for a log, without the elements' places.

[All types](#types)

### Properties

#### `PageCount`

```csharp
int PageCount { get; }
```

The number of pages.

#### `Pages`

```csharp
IReadOnlyList<PageReport> Pages { get; }
```

The pages, first to last.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The report as lines of text, one block per page: the room, why the page ended, and what is too wide.

## LayoutResult record struct

```csharp
public readonly record struct LayoutResult
```

The outcome of laying out an element in the space offered.

[All types](#types) · Members: [`Fragment`](#fragment), [`Remainder`](#remainder), [`Status`](#status), [`Full`](#full), [`None`](#none-1)

### Constructors

```csharp
LayoutResult(LayoutStatus Status, Fragment? Fragment, Element? Remainder)
```

- `Status`: Whether all, part or none of the element fit.
- `Fragment`: What fit, ready to draw; null when nothing did.
- `Remainder`: What did not fit, to lay out on the next page; null when everything fit.

### Properties

#### `Fragment`

```csharp
Fragment? Fragment { get; init; }
```

What fit, ready to draw; null when nothing did.

#### `Remainder`

```csharp
Element? Remainder { get; init; }
```

What did not fit, to lay out on the next page; null when everything fit.

#### `Status`

```csharp
LayoutStatus Status { get; init; }
```

Whether all, part or none of the element fit.

### Methods

#### `Full`

```csharp
static LayoutResult Full(Fragment fragment)
```

Everything fits in this fragment.

#### `None`

```csharp
static LayoutResult None(Element self)
```

Nothing fits: the whole element waits for the next page.

## LayoutStatus enum

```csharp
public enum LayoutStatus
```

Outcome of asking an element to lay itself out in a given space.

| Value | Meaning |
|---|---|
| `Full` | Everything fitted. |
| `Partial` | Part of the element fitted; [`LayoutResult.Remainder`](#remainder), if any, continues on the next page. |
| `None` | Nothing fitted; the element must move to the next page as a whole. |

[All types](#types)

## Len record struct

```csharp
public readonly record struct Len
```

A column width: a fixed size in points ([`Len.Pt`](#pt), [`Len.Mm`](#mm)), a share of the remaining space ([`Len.Star`](#star)), or the width of the content ([`Len.Auto`](#auto)). A share and an automatic width can be kept between a smallest and a largest width with [`Len.Min`](#min) and [`Len.Max`](#max).

[All types](#types) · Members: [`IsAuto`](#isauto), [`IsStar`](#isstar), [`Max`](#max), [`Min`](#min), [`Value`](#value-1), [`Auto`](#auto), [`Mm`](#mm), [`Pt`](#pt), [`Star`](#star)

### Constructors

```csharp
Len(double Value, bool IsStar)
```

- `Value`: Points for a fixed width, the weight for a share; 0 for an automatic width.
- `IsStar`: True for a share of the remaining space.

### Properties

#### `IsAuto`

```csharp
bool IsAuto { get; init; }
```

True for a width taken from the content ([`Len.Auto`](#auto)).

#### `IsStar`

```csharp
bool IsStar { get; init; }
```

True for a share of the remaining space.

#### `Max`

```csharp
double Max { get; init; }
```

The largest width in points a share or an automatic width may get; positive infinity (the default) for no limit. Setting one on a fixed width throws `ArgumentException`.

#### `Min`

```csharp
double Min { get; init; }
```

The smallest width in points a share or an automatic width may get; 0 by default. Setting one on a fixed width throws `ArgumentException`: set the fixed width itself instead.

#### `Value`

```csharp
double Value { get; init; }
```

Points for a fixed width, the weight for a share; 0 for an automatic width.

### Methods

#### `Auto`

```csharp
static Len Auto(double min = 0, double max = double.PositiveInfinity)
```

As wide as the content needs without wrapping (the widest cell of a table column, padding included), within `min` and `max`. When the automatic columns together want more than the room left by the fixed ones, each gives up width in proportion to what it can spare above its minimum, and its text wraps. Shares ([`Len.Star`](#star)) get what the automatic columns leave. Text, images, barcodes and the containers that hold them say how wide they are; other elements count as zero.

- `min`: The smallest width in points.
- `max`: The largest width in points; positive infinity for no limit.

#### `Mm`

```csharp
static Len Mm(double mm)
```

A fixed width in millimetres.

#### `Pt`

```csharp
static Len Pt(double points)
```

A fixed width in points.

#### `Star`

```csharp
static Len Star(double weight = 1)
```

A share of the width the fixed and automatic columns leave; a weight of 2 takes twice as much as 1.

## ListBlock class

```csharp
public sealed class ListBlock : Element
```

A bulleted or numbered list with a hanging indent: each item's marker sits in the indent and the item's text wraps under itself, not under the marker. An item can be any element (a nested list too) and splits across pages like its content; the marker is drawn with the item's first part only. An item that is itself a list is a nested list: indented, with no marker of its own.

```csharp
new ListBlock(body, ListMarker.Number).Add("First step").Add("Second step")
```

[All types](#types) · Members: [`Align`](#align-1), [`Indent`](#indent), [`Items`](#items), [`Marker`](#marker), [`Spacing`](#spacing-1), [`Start`](#start), [`Style`](#style), [`Add`](#add-1), [`Layout`](#layout-12), [`MarkerText`](#markertext)

### Constructors

```csharp
ListBlock(TextStyle style, ListMarker marker = ListMarker.Bullet, double indent = 14)
```

An empty list; add its items with [`ListBlock.Add(string)`](#add-1).

- `style`: The style of the markers, and of items added as text.
- `marker`: How items are marked.
- `indent`: The width of the marker column in points; items start this far right.

### Properties

#### `Align`

```csharp
HAlign Align { get; init; }
```

Alignment of items added as text.

#### `Indent`

```csharp
double Indent { get; }
```

Width of the marker column in points.

#### `Items`

```csharp
IReadOnlyList<Element> Items { get; }
```

The items, in order.

#### `Marker`

```csharp
ListMarker Marker { get; }
```

How items are marked.

#### `Spacing`

```csharp
double Spacing { get; init; }
```

Vertical space between items, in points.

#### `Start`

```csharp
int Start { get; init; }
```

The number the first item gets in a numbered or lettered list; 1 by default.

#### `Style`

```csharp
TextStyle Style { get; }
```

The style of the markers and of items added as text.

### Methods

#### `Add`

```csharp
ListBlock Add(Element item)
```

Adds an item of any content.

```csharp
ListBlock Add(string text)
```

Adds an item in the list's style.

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

#### `MarkerText`

```csharp
string MarkerText(int index)
```

The marker text of the item at `index` (0-based).

## ListBoxField class

```csharp
public sealed class ListBoxField : FieldElement
```

A list box that shows its options, as wide as its place, with its label above.

```csharp
new ListBoxField("days", ["Mon", "Tue", "Wed"]) { Label = new TextBlock("Days", body), MultiSelect = true, Values = ["Mon", "Wed"] }
```

[All types](#types) · Members: [`FontSize`](#fontsize-1), [`Height`](#height-3), [`MultiSelect`](#multiselect), [`Options`](#options-1), [`Values`](#values)

### Constructors

```csharp
ListBoxField(string name, IEnumerable<string> options)
```

- `name`: The field's name in the form.
- `options`: What can be chosen, each once.

### Properties

#### `FontSize`

```csharp
double FontSize { get; init; }
```

The size of the text in it, in points; 10 by default, also for 0.

#### `Height`

```csharp
double Height { get; init; }
```

The height of the field without its label, in points; by default what shows every option. In a lower one the reader scrolls.

#### `MultiSelect`

```csharp
bool MultiSelect { get; init; }
```

True lets the reader choose several options.

#### `Options`

```csharp
IReadOnlyList<string> Options { get; }
```

What can be chosen.

#### `Values`

```csharp
IReadOnlyList<string> Values { get; init; }
```

The options chosen from the start; none by default. Several need [`ListBoxField.MultiSelect`](#multiselect).

## ListMarker enum

```csharp
public enum ListMarker
```

How a [`ListBlock`](#listblock-class) marks its items.

| Value | Meaning |
|---|---|
| `Bullet` | A bullet (•). |
| `Dash` | An en dash (–). |
| `Number` | 1. 2. 3. |
| `LowerLetter` | a) b) c) |
| `None` | No marker; the indent stays. |

[All types](#types)

## Margins record struct

```csharp
public readonly record struct Margins
```

Space between the page edges and the content, in points.

[All types](#types) · Members: [`Bottom`](#bottom-2), [`Left`](#left-2), [`Right`](#right-2), [`Top`](#top-2), [`Mm`](#mm-1)

### Constructors

```csharp
Margins(double Left, double Top, double Right, double Bottom)
```

- `Left`: Left margin.
- `Top`: Top margin; the header sits inside it.
- `Right`: Right margin.
- `Bottom`: Bottom margin; the footer sits inside it.

### Properties

#### `Bottom`

```csharp
double Bottom { get; init; }
```

Bottom margin; the footer sits inside it.

#### `Left`

```csharp
double Left { get; init; }
```

Left margin.

#### `Right`

```csharp
double Right { get; init; }
```

Right margin.

#### `Top`

```csharp
double Top { get; init; }
```

Top margin; the header sits inside it.

### Methods

#### `Mm`

```csharp
static Margins Mm(double left, double top, double right, double bottom)
```

Margins given in millimetres.

## PageArea enum

```csharp
public enum PageArea
```

The part of a page an element of a [`LayoutReport`](#layoutreport-class) stands in.

| Value | Meaning |
|---|---|
| `Content` | The content that flows over the pages ([`FlowDocument.Content`](#content-2)). |
| `Header` | The page's header ([`FlowDocument.Header`](#header)). |
| `Footer` | The page's footer ([`FlowDocument.Footer`](#footer)). |

[All types](#types)

## PageBreak class

```csharp
public sealed class PageBreak : Element
```

Ends the current page: whatever follows starts on a new page.

[All types](#types)

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## PageBreakKind enum

```csharp
public enum PageBreakKind
```

Why one step of a page break happened, in a [`LayoutReport`](#layoutreport-class).

| Value | Meaning |
|---|---|
| `Split` | The element began on this page and goes on on the next: a paragraph between lines, a table between rows. |
| `MovedWhole` | The element did not fit in the room left and moves whole to the next page. |
| `KeptWithNext` | The element moves to the next page to stay with what follows it ([`KeepWithNext`](#keepwithnext-class), a row's `KeepWithNext`, a group's header). |
| `ForcedBreak` | A [`PageBreak`](#pagebreak-class) ended the page. |
| `ReservedArea` | The content fitted, but not together with [`FlowDocument.LastPageReserve`](#lastpagereserve), so its end moved to one more page. |
| `WaitedForRoom` | The page stayed empty because what comes next fits whole only on the next page, which has more room. |
| `KeepGivenUp` | Something that was to stay on one page could not, because a page is too short for it: a [`KeepTogether`](#keeptogether-class), a [`Row`](#row-class) or a table row that split as a last resort, or an element, a table row or a group's header that was to stay with what follows it and does not. |
| `KeptLines` | Lines of a paragraph that would have fitted moved to the next page so that at least [`TextBlock.MinLinesAtBreak`](#minlinesatbreak) lines stand together on each side of the break. |

[All types](#types)

## PageBreakStep class

```csharp
public sealed class PageBreakStep
```

One step of the explanation of a page break: which element, what happened to it, and the room there was.

[All types](#types) · Members: [`Detail`](#detail), [`Element`](#element-2), [`Kind`](#kind), [`LeavesOrphan`](#leavesorphan), [`LeavesWidow`](#leaveswidow), [`Needed`](#needed), [`RoomLeft`](#roomleft), [`ToString`](#tostring-3)

### Properties

#### `Detail`

```csharp
string Detail { get; }
```

Where in its container it is, or which of its own rows or lines the break fell at.

#### `Element`

```csharp
string Element { get; }
```

The element, named by its kind and the start of its text, such as `text "Terms of payment"`.

#### `Kind`

```csharp
PageBreakKind Kind { get; }
```

What happened.

#### `LeavesOrphan`

```csharp
bool LeavesOrphan { get; }
```

True when a paragraph split after its first line, which stands alone at the bottom of the page (an orphan). [`TextBlock.MinLinesAtBreak`](#minlinesatbreak) prevents it.

#### `LeavesWidow`

```csharp
bool LeavesWidow { get; }
```

True when a paragraph split before its last line, which stands alone at the top of the next page (a widow). [`TextBlock.MinLinesAtBreak`](#minlinesatbreak) prevents it.

#### `Needed`

```csharp
double? Needed { get; }
```

For an element that moved whole, the height it takes on an empty page, in points; for one that was to stay whole and could not ([`PageBreakKind.KeepGivenUp`](#pagebreakkind-enum)), the height all of it takes. Null otherwise.

#### `RoomLeft`

```csharp
double RoomLeft { get; }
```

The room left on the page where the element stood, in points.

### Methods

#### `ToString`

```csharp
override string ToString()
```

The step as one line of text.

## PageContext record struct

```csharp
public readonly record struct PageContext
```

Where a header or footer is drawn: the page number and how many pages there are.

[All types](#types) · Members: [`IsFirst`](#isfirst), [`IsLast`](#islast), [`PageCount`](#pagecount-2), [`PageNumber`](#pagenumber)

### Constructors

```csharp
PageContext(int PageNumber, int PageCount)
```

- `PageNumber`: The page number, from 1.
- `PageCount`: The number of pages in the flow.

### Properties

#### `IsFirst`

```csharp
bool IsFirst { get; }
```

True on the first page.

#### `IsLast`

```csharp
bool IsLast { get; }
```

True on the last page.

#### `PageCount`

```csharp
int PageCount { get; init; }
```

The number of pages in the flow.

#### `PageNumber`

```csharp
int PageNumber { get; init; }
```

The page number, from 1.

## PageReport class

```csharp
public sealed class PageReport
```

One page of a [`LayoutReport`](#layoutreport-class).

[All types](#types) · Members: [`Available`](#available), [`Break`](#break), [`Elements`](#elements), [`Free`](#free), [`Overflows`](#overflows), [`PageNumber`](#pagenumber-1), [`Used`](#used)

### Properties

#### `Available`

```csharp
double Available { get; }
```

The height the page had for content, in points, between the header and the footer.

#### `Break`

```csharp
IReadOnlyList<PageBreakStep> Break { get; }
```

Why the page ended, from the outermost element in to the one where the break fell: "the column's third element, a table, split; its row 41 moved whole: it needs 28.4 points and 12.1 were left". Empty on the last page.

#### `Elements`

```csharp
IReadOnlyList<ElementBox> Elements { get; }
```

Where each element landed on the page: the header's elements, then the content's, then the footer's, each container before what it holds. White space and page breaks are left out. What [`FlowDocument`](#flowdocument-class)'s callbacks draw straight on the canvas is not an element and is not here.

#### `Free`

```csharp
double Free { get; }
```

The height left below the content, in points.

#### `Overflows`

```csharp
IReadOnlyList<LayoutOverflow> Overflows { get; }
```

The elements that are wider than the room they had; empty on a page where everything fits.

#### `PageNumber`

```csharp
int PageNumber { get; }
```

The page's number, from 1; over all the sections in a report from [`FlowDocument.DiagnoseAll`](#diagnoseall).

#### `Used`

```csharp
double Used { get; }
```

The height the content takes on the page, in points.

## RadioButtonField class

```csharp
public sealed class RadioButtonField : FieldElement
```

One button of a radio group, with its label to the right of it. The buttons with the same group name are one field, of which the reader chooses one; they can stand anywhere in the document.

```csharp
new Column(
    new RadioButtonField("delivery", "post", selected: true) { Label = new TextBlock("By post", body), Description = "Delivery" },
    new RadioButtonField("delivery", "pickup") { Label = new TextBlock("I pick it up", body) })
```

The group has one [`FieldElement.Description`](#description), the question its buttons answer. Give it on one of them; a label is never taken for it, because it tells of one button only.

[All types](#types) · Members: [`Align`](#align-2), [`Selected`](#selected), [`Size`](#size-1), [`Value`](#value-2)

### Constructors

```csharp
RadioButtonField(string group, string value, bool selected = false)
```

- `group`: The group's name in the form.
- `value`: The group's value when this button is chosen: ASCII letters, digits, '.', '_' and '-', not "Off", and not one the group already has.
- `selected`: True when this button is chosen from the start.

### Properties

#### `Align`

```csharp
HAlign Align { get; init; }
```

Where the button and its label stand in their place: centred in a table cell, for example.

#### `Selected`

```csharp
bool Selected { get; }
```

True when the button is chosen from the start.

#### `Size`

```csharp
double Size { get; init; }
```

The width of the button in points; 12 by default.

#### `Value`

```csharp
string Value { get; }
```

The group's value when this button is chosen.

## Row class

```csharp
public sealed class Row : Element
```

Lays children side by side. A row does not split across pages: when it does not fit it moves to the next page whole. Only a row taller than an empty page breaks, in a [`FlowDocument`](#flowdocument-class), and then each cell continues on the next page.

[All types](#types) · Members: [`Spacing`](#spacing-2), [`VerticalAlign`](#verticalalign-1), [`Add`](#add-2), [`Layout`](#layout-14)

### Properties

#### `Spacing`

```csharp
double Spacing { get; init; }
```

Horizontal space between cells, in points.

#### `VerticalAlign`

```csharp
VAlign VerticalAlign { get; init; }
```

Where a cell shorter than the row sits in it: at the top (the default), in the middle or at the bottom.

### Methods

#### `Add`

```csharp
Row Add(Len width, Element child)
```

Adds a cell of the given width: points, millimetres, the width of its content ([`Len.Auto`](#auto)) or a share of what is left ([`Len.Star`](#star)).

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## RowSpan class

```csharp
public sealed class RowSpan : Element
```

A table cell that covers several rows: its own and the ones below it. The rows below leave the cell's columns out, and the rows a cell joins stay on one page. Create one with [`ElementExtensions.SpanRows`](#spanrows); outside a table it lays out as its content.

[All types](#types)

### Constructors

```csharp
RowSpan(Element content, int rows)
```

A cell covering `rows` rows.

### Properties

#### `Content`

```csharp
Element Content { get; }
```

The cell's content.

#### `Rows`

```csharp
int Rows { get; }
```

How many rows the cell covers.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## RowStripes record

```csharp
public sealed record RowStripes
```

Two backgrounds that alternate over a table's body rows ([`Table.Stripes`](#stripes)): the first, second, third row and so on take `First`, `Second`, `First`. Either may be null for no fill, as in `new RowStripes(First: null, Second: Color.Gray(0.95))`.

[All types](#types)

### Constructors

```csharp
RowStripes(Color? First, Color? Second)
```

- `First`: The background of the first body row and every second one after it; null for none.
- `Second`: The background of the second body row and every second one after it; null for none.

### Properties

#### `First`

```csharp
Color? First { get; init; }
```

The background of the first body row and every second one after it; null for none.

#### `Second`

```csharp
Color? Second { get; init; }
```

The background of the second body row and every second one after it; null for none.

## RowStyle record

```csharp
public sealed record RowStyle
```

How one table row looks: a background, rules above and below it, its own vertical padding (the table's [`Table.CellPaddingY`](#cellpaddingy) otherwise) and a minimum height. `KeepWithNext` keeps the row on the same page as that many following rows.

[All types](#types) · Members: [`Background`](#background-4), [`KeepWithNext`](#keepwithnext-1), [`MinHeight`](#minheight-2), [`PaddingBottom`](#paddingbottom), [`PaddingTop`](#paddingtop), [`RuleAbove`](#ruleabove), [`RuleBelow`](#rulebelow), [`RuleWidth`](#rulewidth), [`VerticalAlign`](#verticalalign-2)

### Constructors

```csharp
RowStyle(
    Color? Background = null,
    Color? RuleAbove = null,
    Color? RuleBelow = null,
    double RuleWidth = 0.5,
    double? PaddingTop = null,
    double? PaddingBottom = null,
    double MinHeight = 0,
    int KeepWithNext = 0)
```

- `Background`: The fill behind the row; null for none.
- `RuleAbove`: The colour of a line along the top of the row; null for none.
- `RuleBelow`: The colour of a line along the bottom of the row; null for none.
- `RuleWidth`: The width of those lines in points.
- `PaddingTop`: The space above the cells' content in points; null for the table's [`Table.CellPaddingY`](#cellpaddingy).
- `PaddingBottom`: The space below the cells' content in points; null for the table's [`Table.CellPaddingY`](#cellpaddingy).
- `MinHeight`: The least height of the row in points.
- `KeepWithNext`: How many of the rows after this one it stays on one page with.

### Properties

#### `Background`

```csharp
Color? Background { get; init; }
```

The fill behind the row; null for none.

#### `KeepWithNext`

```csharp
int KeepWithNext { get; init; }
```

How many of the rows after this one it stays on one page with.

#### `MinHeight`

```csharp
double MinHeight { get; init; }
```

The least height of the row in points.

#### `PaddingBottom`

```csharp
double? PaddingBottom { get; init; }
```

The space below the cells' content in points; null for the table's [`Table.CellPaddingY`](#cellpaddingy).

#### `PaddingTop`

```csharp
double? PaddingTop { get; init; }
```

The space above the cells' content in points; null for the table's [`Table.CellPaddingY`](#cellpaddingy).

#### `RuleAbove`

```csharp
Color? RuleAbove { get; init; }
```

The colour of a line along the top of the row; null for none.

#### `RuleBelow`

```csharp
Color? RuleBelow { get; init; }
```

The colour of a line along the bottom of the row; null for none.

#### `RuleWidth`

```csharp
double RuleWidth { get; init; }
```

The width of those lines in points.

#### `VerticalAlign`

```csharp
VAlign? VerticalAlign { get; init; }
```

Where cells shorter than the row sit in it; null (the default) uses the table's [`Table.VerticalAlign`](#verticalalign-3).

## Rule class

```csharp
public sealed class Rule : Element
```

A horizontal rule across the available width.

[All types](#types)

### Constructors

```csharp
Rule(Color color, double thickness = 0.5)
```

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## SignatureField class

```csharp
public sealed class SignatureField : FieldElement
```

An empty signature field, as wide as its place, with its label above: a box that marks where a signature goes. Sign it with `PdfSigner` of the Arkki.Pdf.Signing package by giving the field's name, or leave it for the reader to sign in a viewer.

```csharp
new SignatureField("buyer") { Label = new TextBlock("Signature of the buyer", body) }
```

[All types](#types)

### Constructors

```csharp
SignatureField(string name)
```

- `name`: The field's name in the form.

### Properties

#### `Height`

```csharp
double Height { get; init; }
```

The height of the field without its label, in points; 44 by default.

## Spaced class

```csharp
public sealed class Spaced : Element
```

Space above and below any element when a [`Column`](#column-class) stacks it with others. The space behaves as [`TextBlock.SpaceBefore`](#spacebefore) and [`TextBlock.SpaceAfter`](#spaceafter) do: two neighbours' spaces do not add up, the larger one is used, and none is left at the top or the bottom of a column or a page. It takes the place of the space the element itself asks for. Elsewhere, in a table cell say, it lays out as its child. Create one with [`ElementExtensions.Space`](#space).

[All types](#types) · Members: [`After`](#after), [`Before`](#before), [`Child`](#child-3), [`Layout`](#layout-17)

### Constructors

```csharp
Spaced(Element child, double before, double after = 0)
```

Wraps `child` with `before` points of space above it and `after` below.

### Properties

#### `After`

```csharp
double After { get; }
```

Space below the element, in points.

#### `Before`

```csharp
double Before { get; }
```

Space above the element, in points.

#### `Child`

```csharp
Element Child { get; }
```

The element with the space around it.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## Spacer class

```csharp
public sealed class Spacer : Element
```

Vertical white space. Collapses at the bottom of a page instead of forcing a break.

[All types](#types)

### Constructors

```csharp
Spacer(double height)
```

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double available)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## TabAlign enum

```csharp
public enum TabAlign
```

Which edge of the text after a tab sits at the [`TabStop`](#tabstop-class).

| Value | Meaning |
|---|---|
| `Left` | The text starts at the stop. |
| `Right` | The text ends at the stop: a page number in a table of contents, an amount. |

[All types](#types)

## TabStop class

```csharp
public sealed class TabStop
```

A place a tab character in a paragraph moves to ([`TextBlock.TabStops`](#tabstops)). A table of contents line is text, a tab and a page number, with a right-aligned stop at the right edge and dots as the leader: `new TextBlock("Terms of delivery\t12", body) { TabStops = [new TabStop(double.MaxValue, TabAlign.Right, ".")] }`.

[All types](#types)

### Constructors

```csharp
TabStop(double position, TabAlign align = TabAlign.Left, string? leader = null)
```

A stop at `position`.

- `position`: Distance from the paragraph's left edge in points. A stop past the right edge sits at the edge.
- `align`: Whether the text after the tab starts or ends at the stop.
- `leader`: Text repeated to fill the gap the tab leaves, such as "." for a row of dots; null leaves it empty.

### Properties

#### `Align`

```csharp
TabAlign Align { get; }
```

Whether the text after the tab starts or ends at the stop.

#### `Leader`

```csharp
string? Leader { get; }
```

Text repeated to fill the gap, or null.

#### `Position`

```csharp
double Position { get; }
```

Distance from the paragraph's left edge in points.

## Table class

```csharp
public sealed class Table : Element
```

A table that breaks between rows and repeats its header on every page it continues on. Cells are ordinary elements, so a cell can hold wrapped text, an image or a nested layout. A cell made with [`ElementExtensions.SpanColumns`](#spancolumns) covers several columns, one made with [`ElementExtensions.SpanRows`](#spanrows) several rows, and a [`RowStyle`](#rowstyle-record) gives one row its own background, rules and padding. [`Table.Footer`](#footer-1) and [`Table.Opening`](#opening) add a row to the bottom and the top of each page's part, for a total carried from page to page.

A row moves to the next page whole when it does not fit. In a [`FlowDocument`](#flowdocument-class), a row taller than an empty page splits between the lines of its cells and continues under the repeated header.

[All types](#types) · Members: [`Caption`](#caption), [`CaptionGap`](#captiongap), [`CellPaddingX`](#cellpaddingx), [`CellPaddingY`](#cellpaddingy), [`Columns`](#columns-1), [`Footer`](#footer-1), [`FooterStyle`](#footerstyle), [`Header`](#header-1), [`HeaderBackground`](#headerbackground), [`HeaderRule`](#headerrule), [`HeaderStyle`](#headerstyle), [`Opening`](#opening), [`OpeningStyle`](#openingstyle), [`RowCount`](#rowcount), [`RowRule`](#rowrule), [`RuleWidth`](#rulewidth-1), [`Stripes`](#stripes), [`Summary`](#summary), [`VerticalAlign`](#verticalalign-3), [`AddGroup`](#addgroup), [`AddRow`](#addrow), [`EndGroup`](#endgroup), [`Layout`](#layout-19), [`SetHeader`](#setheader)

### Constructors

```csharp
Table(IReadOnlyList<TableColumn> columns)
```

A table with the given columns; add rows with [`Table.AddRow(Element[])`](#addrow).

### Properties

#### `Caption`

```csharp
TextBlock? Caption { get; set; }
```

A caption above the table, such as "Table 2. Sales by region": it is drawn on the table's first page, and in a tagged document it is the table's caption, which a screen reader says on entering the table. Null (the default) for none.

#### `CaptionGap`

```csharp
double CaptionGap { get; set; }
```

The space between the [`Table.Caption`](#caption) and the table in points, 4 by default.

**Throws** `ArgumentOutOfRangeException`: The value is negative or not a number.

#### `CellPaddingX`

```csharp
double CellPaddingX { get; set; }
```

Space left and right inside each cell, in points; 3 by default.

#### `CellPaddingY`

```csharp
double CellPaddingY { get; set; }
```

Space above and below inside each cell, in points; 2.5 by default.

#### `Columns`

```csharp
IReadOnlyList<TableColumn> Columns { get; }
```

The columns, left to right.

#### `Footer`

```csharp
Func<TablePart, Element[]?>? Footer { get; set; }
```

Builds a row for the bottom of each page's part of the table, such as a total carried forward; null, or a null result, for none. It is called more than once for a part, first before the part's rows are known: the height of what it returns may depend on [`TablePart.IsLast`](#islast-1) but not on [`TablePart.RowsThrough`](#rowsthrough). The cells cover the columns from the left, like a header's.

#### `FooterStyle`

```csharp
RowStyle? FooterStyle { get; set; }
```

The style of the [`Table.Footer`](#footer-1) row; null for the style of an ordinary row.

#### `Header`

```csharp
Element[]? Header { get; set; }
```

The header cells, repeated at the top of every page; null for none.

#### `HeaderBackground`

```csharp
Color? HeaderBackground { get; set; }
```

Fill behind the header row; null for none.

#### `HeaderRule`

```csharp
Color? HeaderRule { get; set; }
```

Colour of the line under the header; null for none.

#### `HeaderStyle`

```csharp
RowStyle? HeaderStyle { get; set; }
```

The header row's style. A background or a rule below that it leaves unset comes from [`Table.HeaderBackground`](#headerbackground) and [`Table.HeaderRule`](#headerrule).

#### `Opening`

```csharp
Func<TablePart, Element[]?>? Opening { get; set; }
```

Builds a row for the top of each page's part of the table, under the header, such as a total brought forward; null, or a null result, for none. It is called more than once for a part, first before the part's rows are known: the height of what it returns may depend on [`TablePart.RowsBefore`](#rowsbefore) but not on [`TablePart.RowsThrough`](#rowsthrough) or [`TablePart.IsLast`](#islast-1).

#### `OpeningStyle`

```csharp
RowStyle? OpeningStyle { get; set; }
```

The style of the [`Table.Opening`](#opening) row; null for the style of an ordinary row.

#### `RowCount`

```csharp
int RowCount { get; }
```

Number of body rows.

#### `RowRule`

```csharp
Color? RowRule { get; set; }
```

A rule under every row that has no [`RowStyle`](#rowstyle-record) of its own.

#### `RuleWidth`

```csharp
double RuleWidth { get; set; }
```

Width of the rule under each row in points, 0.4 by default; the header's rule is twice as wide. A row with a [`RowStyle`](#rowstyle-record) of its own uses that style's width.

#### `Stripes`

```csharp
RowStripes? Stripes { get; set; }
```

Backgrounds that alternate over the body rows; null (the default) for none. Rows are counted by their place in the table, not on the page, so a row keeps its colour wherever a page breaks; counting starts again after each group's header, so every group opens with [`RowStripes.First`](#first). The header, footer and opening rows and a group's header and closing rows are not counted and not striped. A row's own [`RowStyle.Background`](#background-4) and a cell's [`CellFill`](#cellfill-class) are drawn over the stripe, and such a row still counts. A cell spanning rows takes the stripe of its first row over its whole height.

#### `Summary`

```csharp
string? Summary { get; set; }
```

What the table is about and how it is laid out, for someone who cannot glance over it: "Sales by region, a row for each quarter and a total at the end". It is not drawn; a tagged document tells it to a screen reader. Null (the default) for none.

#### `VerticalAlign`

```csharp
VAlign VerticalAlign { get; set; }
```

Where a cell shorter than its row sits in it: at the top (the default), in the middle or at the bottom. A row's [`RowStyle.VerticalAlign`](#verticalalign-2) overrides it. The parts of a row split across pages hang from the top.

### Methods

#### `AddGroup`

```csharp
Table AddGroup(RowStyle? style, Element[] header, Element[]? continued = null)
```

Starts a group of rows, such as one customer's lines in a report, with a header row that names it. The rows added after it belong to the group until [`Table.EndGroup()`](#endgroup) or the next group starts.

The header row never stands alone at the bottom of a page: it moves to the next page with the group's first row. When the group goes on over a page break, the next page repeats `continued` (the header itself when null), such as "Customer A (continued)", under the table's header and its [`Table.Opening`](#opening) row. A group ended with [`Table.EndGroup(RowStyle, Element[])`](#endgroup) keeps its closing row, such as a subtotal, on the page of its last row.

The header and the closing row cover the columns from the left like the table's header, and may leave columns at the right empty; span one cell over all of them with [`ElementExtensions.SpanColumns`](#spancolumns). Both count as body rows in [`TablePart`](#tablepart-record-struct).

- `style`: The header row's style, also used for the repeated header; null for an ordinary row's.
- `header`: The cells of the group's header row.
- `continued`: The cells repeated at the top of a page the group goes on to; null repeats `header`.

**Throws** `InvalidOperationException`: A cell spanning rows still covers rows to come: a group starts after it ends.

```csharp
Table AddGroup(TextStyle style, string header, string? continued = null, RowStyle? rowStyle = null)
```

Starts a group of rows whose header is one line of text across the whole table; `continued`, when given, is repeated instead on the pages the group goes on to. See `Table.AddGroup(RowStyle, Element[], Element[])`.

#### `AddRow`

```csharp
Table AddRow(RowStyle? style, params Element[] cells)
```

Adds a row with its own style.

```csharp
Table AddRow(TextStyle style, params string[] cells)
```

Adds a row of text cells, each aligned according to its column.

```csharp
Table AddRow(params Element[] cells)
```

Adds a row. Its cells must cover every column exactly once, counting spans; columns that a cell spanning rows covers from above are left out.

#### `EndGroup`

```csharp
Table EndGroup()
```

Ends the group of rows started last, with no closing row. Rows added after it belong to no group.

```csharp
Table EndGroup(RowStyle? style, params Element[] footer)
```

Ends the group of rows started last with a closing row, such as the group's subtotal, which stays on the page of the group's last row. Its cells cover the columns from the left and may leave columns at the right empty.

**Throws** `InvalidOperationException`: No group is open, or a cell spanning rows still covers rows to come.

```csharp
Table EndGroup(TextStyle style, params string[] cells)
```

Ends the group of rows started last with a closing row of text cells, each aligned as its column says.

**Throws** `ArgumentException`: There are more cells than the table has columns.

**Throws** `InvalidOperationException`: No group is open, or a cell spanning rows still covers rows to come.

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

#### `SetHeader`

```csharp
Table SetHeader(RowStyle style, params Element[] cells)
```

Sets the header row with a row style.

```csharp
Table SetHeader(TextStyle style, params string[] cells)
```

Sets a header row of text cells in one style.

```csharp
Table SetHeader(params Element[] cells)
```

Sets the header row, repeated on every page.

## TableColumn record

```csharp
public sealed record TableColumn
```

A table column.

[All types](#types) · Members: [`Align`](#align-4), [`DecimalSeparator`](#decimalseparator), [`RowHeader`](#rowheader), [`Width`](#width-2)

### Constructors

```csharp
TableColumn(Len Width, HAlign Align = HAlign.Left)
```

- `Width`: Fixed ([`Len.Pt`](#pt), [`Len.Mm`](#mm)), a share of what is left ([`Len.Star`](#star)), or the width of the content ([`Len.Auto`](#auto)).
- `Align`: How text added to the column as strings is aligned.

### Properties

#### `Align`

```csharp
HAlign Align { get; init; }
```

How text added to the column as strings is aligned.

#### `DecimalSeparator`

```csharp
char? DecimalSeparator { get; init; }
```

Lines the numbers of the column up on this character, such as ',' or '.', the way a decimal tab does: the separators of every row stand one above the other, and a number without one ends where the separators are. Applies to the body rows, the [`Table.Footer`](#footer-1) and the [`Table.Opening`](#opening) rows, for cells that are one line of text in one style (a [`TextBlock`](#textblock-class) of one span, as [`Table.AddRow(TextStyle, string[])`](#addrow) makes them); the header and other cells keep [`TableColumn.Align`](#align-4). The column's numbers end where the widest fraction of the body rows needs them to, at the right edge. Null (the default) aligns as [`TableColumn.Align`](#align-4) says.

#### `RowHeader`

```csharp
bool RowHeader { get; init; }
```

True when the column's cells name their rows, such as a list of products: in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)) a screen reader then says the cell with the others of its row. It changes nothing in how the table looks. False by default.

#### `Width`

```csharp
Len Width { get; init; }
```

Fixed ([`Len.Pt`](#pt), [`Len.Mm`](#mm)), a share of what is left ([`Len.Star`](#star)), or the width of the content ([`Len.Auto`](#auto)).

## TablePart record struct

```csharp
public readonly record struct TablePart
```

One page's part of a table, as [`Table.Footer`](#footer-1) and [`Table.Opening`](#opening) see it. A row counts from the part it starts on, so a total carried forward at the bottom of a part is the sum of the first `RowsThrough` rows, and the total brought forward at the top of the next part is the sum of its first `RowsBefore` rows: the same number.

[All types](#types) · Members: [`IsFirst`](#isfirst-1), [`IsLast`](#islast-1), [`RowsBefore`](#rowsbefore), [`RowsThrough`](#rowsthrough)

### Constructors

```csharp
TablePart(int RowsBefore, int RowsThrough, bool IsLast)
```

- `RowsBefore`: How many body rows started on the parts before this one.
- `RowsThrough`: How many body rows have started by the end of this part.
- `IsLast`: True on the part that ends the table.

### Properties

#### `IsFirst`

```csharp
bool IsFirst { get; }
```

True on the part that starts the table.

#### `IsLast`

```csharp
bool IsLast { get; init; }
```

True on the part that ends the table.

#### `RowsBefore`

```csharp
int RowsBefore { get; init; }
```

How many body rows started on the parts before this one.

#### `RowsThrough`

```csharp
int RowsThrough { get; init; }
```

How many body rows have started by the end of this part.

## TemplateData class

```csharp
public sealed class TemplateData
```

The values a template is filled with, by name: texts and numbers for its placeholders and lists for its repeated rows. A number is written as its placeholder asks, such as `{{total:money}}`, in the way of the template's language or of [`TemplateResources.Numbers`](#numbers). Anything else, such as a date, arrives as a finished text.

```csharp
var data = new TemplateData()
    .Set("number", "1187")
    .Set("lines", order.Lines.Select(l => new TemplateData()
        .Set("name", l.Name)
        .Set("total", l.Total)));      // a decimal, for {{total:money}}
```

Inside a repeated row a name is looked up in the row's item first and then in the data around it, so a row can also show a value of the whole document.

[All types](#types)

### Methods

#### `Parse`

```csharp
static TemplateData Parse(ReadOnlySpan<byte> utf8Json)
```

Reads the data from UTF-8 JSON, such as the answer of a web service or a file next to the template. The keys of the object are the names:

```csharp
{ "number": "1187", "customer": { "name": "Maija" }, "lines": [ { "name": "Machining", "total": 258.00 } ] }
```

A text is a text, and a list of objects is a list for `"repeat"`. An object inside an object gives its values under names with a point, here `{{customer.name}}`. A number is a number, for `{{total:money}}`; without a format it prints as it is written in the JSON. Null and false are empty texts and true is the text "true", so `"when"` works with a yes or no. [`TemplateData.Set(string, string)`](#set) adds to what was read or replaces it.

**Throws** `InvalidDataException`: The text is not a JSON object, a key cannot be used as a name or comes twice, or a list holds something other than objects. The message says where, as a JSON path.

```csharp
static TemplateData Parse(string json)
```

Reads the data from JSON text. See `TemplateData.Parse(ReadOnlySpan<byte>)`.

**Throws** `InvalidDataException`: As for `TemplateData.Parse(ReadOnlySpan<byte>)`.

#### `Set`

```csharp
TemplateData Set(string name, IEnumerable<TemplateData> items)
```

Sets the list a `"repeat"` entry of the template goes through: one item for each row. An empty list gives no rows, and an element present `"when"` the list is, is left out.

- `name`: Letters, digits, '_', '.' and '-'.
- `items`: The values of each row. The list is copied now; later changes to it are not seen.

```csharp
TemplateData Set(string name, decimal? value)
```

Sets a number. The placeholder says what it is: `{{name:number}}`, `{{name:money}}` or `{{name:percent}}`, with the decimals after it when they matter, such as `{{name:number 0-3}}`. Without a format it prints as plain digits with a point, the same in every language. Null counts as an empty text, also with a format; zero does not.

- `name`: Letters, digits, '_', '.' and '-'.
- `value`: The number. A percentage is given as it reads: 25.5 for 25.5 %.

```csharp
TemplateData Set(string name, string? value)
```

Sets the text for the placeholder `{{name}}`. Null counts as an empty text: the placeholder prints nothing and an element that is present `"when"` the value is, is left out.

- `name`: Letters, digits, '_', '.' and '-'; `page` and `pages` are taken by the page number and the page count.
- `value`: The text, already formatted.

## TemplateResources class

```csharp
public sealed class TemplateResources
```

The objects a template names: font families, text styles, images, page graphics and hyphenators. A template holds names only, never a file path; the application loads the objects and hands them over here. Fonts belong to one [`PdfDocument`](API-Arkki-Pdf#pdfdocument-class), so a set of resources is made for each document. What only code can draw, the page background and the overlays, is given here too.

```csharp
var resources = new TemplateResources().AddFont("sans", fonts).AddImage("logo", logo);
```

[All types](#types) · Members: [`LastPageOverlay`](#lastpageoverlay-1), [`Numbers`](#numbers), [`PageBackground`](#pagebackground-1), [`PageOverlay`](#pageoverlay-1), [`Theme`](#theme), [`AddFont`](#addfont), [`AddGraphic`](#addgraphic), [`AddHyphenator`](#addhyphenator), [`AddImage`](#addimage), [`AddPart`](#addpart), [`AddStyle`](#addstyle)

### Properties

#### `LastPageOverlay`

```csharp
Action<PdfCanvas, PageContext>? LastPageOverlay { get; set; }
```

Becomes [`FlowDocument.LastPageOverlay`](#lastpageoverlay) of the bound document: drawn on the last page, such as a payment slip in the space the template keeps free with `"lastPageReserve"`.

#### `Numbers`

```csharp
NumberStyle? Numbers { get; set; }
```

How numbers are written where a placeholder has a format, such as `{{total:money}}`: [`NumberStyle.Finnish`](API-Arkki-Pdf#finnish) or a style of your own. A template that says `"numbers"` itself is written that way. Null (the default) leaves it to the template, and one that has a format but no `"numbers"` is then refused.

#### `PageBackground`

```csharp
Action<PdfCanvas, PageContext>? PageBackground { get; set; }
```

Becomes [`FlowDocument.PageBackground`](#pagebackground) of the bound document: drawn on every page under its content, such as a letterhead.

#### `PageOverlay`

```csharp
Action<PdfCanvas, PageContext>? PageOverlay { get; set; }
```

Becomes [`FlowDocument.PageOverlay`](#pageoverlay) of the bound document: drawn on every page over its content, such as a watermark.

#### `Theme`

```csharp
TemplateTheme? Theme { get; set; }
```

The colours, sizes and font roles that `"@name"` stands for in a template; they take the place of the template's own `"theme"` values of the same name. Null (the default) leaves the template's own.

### Methods

#### `AddFont`

```csharp
TemplateResources AddFont(string name, FontFamily family)
```

Supplies the font family a template calls `name`.

#### `AddGraphic`

```csharp
TemplateResources AddGraphic(string name, PdfGraphic graphic)
```

Supplies the page graphic, such as a vector logo, that a template calls `name`.

#### `AddHyphenator`

```csharp
TemplateResources AddHyphenator(string name, IHyphenator hyphenator)
```

Supplies the hyphenation rules a template calls `name`.

#### `AddImage`

```csharp
TemplateResources AddImage(string name, PdfImage image)
```

Supplies the image a template calls `name`.

#### `AddPart`

```csharp
TemplateResources AddPart(string name, string json)
```

Supplies a part that templates use by `name` with `{"type": "part", "name": "…"}`: an element kept once and shared by many templates, such as a letterhead, an address block or a footer with the company's details. `json` is one element as a template writes it, and may use placeholders, repeats, `"when"`, theme values and other parts. A template's own `"parts"` of the same name take its place. The part is checked when a template that uses it is validated or bound; only its JSON is checked here.

**Throws** `InvalidDataException`: The text is not a JSON object, or is larger than 4 MiB.

#### `AddStyle`

```csharp
TemplateResources AddStyle(string name, TextStyle style)
```

Supplies a ready text style a template may use by `name`. A template can also define styles of its own from the fonts; one of those with the same name takes the place of this one.

## TemplateTheme class

```csharp
public sealed class TemplateTheme
```

Named colours, sizes and fonts that templates refer to instead of writing them out: `"color": "@primary"`, `"size": "@heading"`, `"spacing": "@gap"`, `"font": "@heading"`. One template then serves several brands, or every tenant of a system, with each one's look supplied by the application through [`TemplateResources.Theme`](#theme). A template may name defaults of its own under `"theme"`; the application's theme takes their place where it names the same value. A font role names a font family the application supplies ([`TemplateResources.AddFont`](#addfont)), never a file.

A theme can be stored as data beside the templates: [`TemplateTheme.Parse`](#parse-2) reads the JSON of a template's own `"theme"` block and [`TemplateTheme.ToJson`](#tojson-1) writes it.

Fill a theme once and then share it: any number of documents may bind with it at the same time, as long as nothing changes it meanwhile.

```csharp
var theme = new TemplateTheme().SetColor("primary", new Color(0.1, 0.25, 0.43)).SetSize("heading", 18);
var resources = new TemplateResources { Theme = theme }.AddFont("sans", fonts);
```

[All types](#types) · Members: [`Colors`](#colors), [`Fonts`](#fonts), [`Sizes`](#sizes), [`Parse`](#parse-2), [`SetColor`](#setcolor), [`SetFont`](#setfont), [`SetSize`](#setsize), [`ToJson`](#tojson-1)

### Properties

#### `Colors`

```csharp
IReadOnlyList<KeyValuePair<string, Color>> Colors { get; }
```

The colours named so far, in name order.

#### `Fonts`

```csharp
IReadOnlyList<KeyValuePair<string, string>> Fonts { get; }
```

The font roles named so far and the fonts they stand for, in role order.

#### `Sizes`

```csharp
IReadOnlyList<KeyValuePair<string, double>> Sizes { get; }
```

The sizes named so far, in name order.

### Methods

#### `Parse`

```csharp
static TemplateTheme Parse(string json)
```

Reads a theme stored as JSON, in the form of a template's `"theme"` block: `{"colors": {"primary": "#19416e"}, "sizes": {"heading": 18, "gap": "4mm"}, "fonts": {"heading": "serif"}}`. A theme is untrusted input like a template: a mistake ends in `InvalidDataException` with its place as a JSON path.

**Throws** `InvalidDataException`: The text is not such a theme, or is larger than 4 MiB.

#### `SetColor`

```csharp
TemplateTheme SetColor(string name, Color color)
```

Names a colour, used in a template as `"@name"` wherever a colour goes. A second call with the name replaces it.

#### `SetFont`

```csharp
TemplateTheme SetFont(string role, string font)
```

Names a font role, used in a template's style as `"font": "@role"`: the role stands for the font family the application supplied as `font`, as in `SetFont("heading", "serif")`. A second call with the role replaces it.

#### `SetSize`

```csharp
TemplateTheme SetSize(string name, double points)
```

Names a size in points, used in a template as `"@name"` wherever a length or a number goes: a font size, a spacing, a column width, a margin. A second call with the name replaces it.

#### `ToJson`

```csharp
string ToJson()
```

The theme as indented JSON, in the form [`TemplateTheme.Parse`](#parse-2) reads, with names in order.

## TextBlock class

```csharp
public sealed class TextBlock : Element
```

A paragraph of text in one style or several ([`TextSpan`](#textspan-record)). Wraps to the offered width and can split between lines.

[All types](#types) · Members: [`Align`](#align-5), [`Direction`](#direction-3), [`HeadingLevel`](#headinglevel), [`Hyphenator`](#hyphenator), [`KeepSpaces`](#keepspaces), [`Language`](#language), [`MinLinesAtBreak`](#minlinesatbreak), [`SpaceAfter`](#spaceafter), [`SpaceBefore`](#spacebefore), [`Spans`](#spans), [`Style`](#style-1), [`TabStops`](#tabstops), [`Text`](#text), [`Layout`](#layout-20)

### Constructors

```csharp
TextBlock(IReadOnlyList<TextSpan> spans, HAlign align = HAlign.Left)
```

A paragraph that mixes styles. Line spacing and the baseline follow the first span's style.

```csharp
TextBlock(string text, TextStyle style, HAlign align = HAlign.Left)
```

A paragraph in one style.

### Properties

#### `Align`

```csharp
HAlign Align { get; }
```

Horizontal alignment of the lines.

#### `Direction`

```csharp
TextDirection Direction { get; init; }
```

Which way the paragraph runs. [`TextDirection.Auto`](#textdirection-enum), the default, is the direction of the document or the element it stands in, and where none is given, that of the paragraph's first letter. It decides the order of words where Hebrew or Arabic stands beside Latin letters and numbers, and where the punctuation at the end goes. It does not move the paragraph to the other side: that is done by [`TextBlock.Align`](#align-5), or by the direction of what the paragraph stands in ([`FlowDocument.Direction`](#direction-2), [`Directed`](#directed-class)).

#### `HeadingLevel`

```csharp
int? HeadingLevel { get; init; }
```

The level of the heading the text is, 1 to 6, or null (the default) for an ordinary paragraph. It changes nothing in how the text looks: it tells a screen reader, in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)), what the size and weight of the letters tell the eye. Start with 1 and do not skip a level on the way down.

#### `Hyphenator`

```csharp
IHyphenator? Hyphenator { get; init; }
```

Where words may be hyphenated when they do not fit; null breaks only at soft hyphens (U+00AD) and a compound's own hyphen.

#### `KeepSpaces`

```csharp
bool KeepSpaces { get; init; }
```

Keeps every space as it is written, also at the start of a line, for text laid out in columns with spaces such as a card terminal's receipt. A run of spaces stays with the word before it and a line may wrap after the run; spaces that would reach past the right edge there are left out. False by default: a run of spaces is one space, and a line starts with none.

#### `Language`

```csharp
string? Language { get; init; }
```

The language of the text as a BCP 47 tag such as "sv-FI", when it is not the document's ([`PdfDocument.Language`](API-Arkki-Pdf#language)); null (the default) for the document's. A screen reader pronounces the paragraph by it. Used in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)).

#### `MinLinesAtBreak`

```csharp
int MinLinesAtBreak { get; init; }
```

The fewest lines of the paragraph that may stand alone at the bottom of a page or at the top of the next when it splits (widow and orphan control). With 2, a paragraph never leaves a single line behind or sends a single line on, and one of three lines or fewer moves whole. The default, 1, splits after any line.

#### `SpaceAfter`

```csharp
double SpaceAfter { get; init; }
```

Space below the paragraph, in points, when a [`Column`](#column-class) stacks another element below it. The larger of this and the space before the element below is used. None is left at the bottom of a column or a page.

#### `SpaceBefore`

```csharp
double SpaceBefore { get; init; }
```

Space above the paragraph, in points, when a [`Column`](#column-class) stacks it below another element. Two neighbours' spaces do not add up: the larger of this and the space after the element above is used. None is left at the top of a column or a page.

#### `Spans`

```csharp
IReadOnlyList<TextSpan> Spans { get; }
```

The runs of text and their styles.

#### `Style`

```csharp
TextStyle Style { get; }
```

The first span's style, which sets line spacing.

#### `TabStops`

```csharp
IReadOnlyList<TabStop> TabStops { get; init; }
```

Where a tab character ('\t') in the text moves to: the first stop to the right of the text before it. With a left-aligned stop the text after the tab starts there; with a right-aligned one it ends there, as far as the next tab or the end of the line. A tab with no stop to its right is a space. A line with a tab is set from the left edge whatever the paragraph's alignment. With no stops (the default) a tab is not handled at all: it is a character like any other, which most fonts have no glyph for.

#### `Text`

```csharp
string Text { get; }
```

The whole text.

### Methods

#### `Layout`

```csharp
override LayoutResult Layout(double width, double height)
```

Lays the element out in the space offered (points). Returns what fits as a fragment and, when not all of it fits, the rest to continue on the next page.

## TextDirection enum

```csharp
public enum TextDirection
```

Which way text runs, and with it which side of a page or a table its content starts from.

| Value | Meaning |
|---|---|
| `Auto` | As the content around it; where nothing says, each paragraph runs the way of its first letter: from right to left when that is Hebrew or Arabic, and else from left to right. |
| `LeftToRight` | From left to right, as in English. |
| `RightToLeft` | From right to left, as in Arabic and Hebrew. |

[All types](#types)

## TextField class

```csharp
public sealed class TextField : FieldElement
```

A text field the reader types in, as wide as its place, with its label above.

```csharp
new TextField("notes") { Label = new TextBlock("Notes", body), Lines = 4 }
```

[All types](#types) · Members: [`FontSize`](#fontsize-2), [`Height`](#height-5), [`Lines`](#lines), [`MaxLength`](#maxlength), [`Value`](#value-3)

### Constructors

```csharp
TextField(string name, string value = "")
```

- `name`: The field's name in the form.
- `value`: The text in it from the start.

### Properties

#### `FontSize`

```csharp
double FontSize { get; init; }
```

The size of the text typed in it, in points; 10 by default, and 0 sizes the text to the field.

#### `Height`

```csharp
double Height { get; init; }
```

The height of the field without its label, in points; by default what its lines need.

#### `Lines`

```csharp
int Lines { get; init; }
```

How many lines the field shows; with more than one (the default) the reader can also type several and long lines wrap.

#### `MaxLength`

```csharp
int MaxLength { get; init; }
```

The most characters it takes; 0 (the default) for no limit.

#### `Value`

```csharp
string Value { get; }
```

The text in the field from the start.

## TextPosition enum

```csharp
public enum TextPosition
```

Where text sits on its line: on the baseline, or smaller and raised or lowered.

| Value | Meaning |
|---|---|
| `Normal` | On the baseline, at the style's size. |
| `Superscript` | Smaller and raised: the 2 of "m²", a footnote mark. |
| `Subscript` | Smaller and lowered: the 2 of "H₂O". |

[All types](#types)

## TextSpan record

```csharp
public sealed record TextSpan
```

A run of text in one style, for paragraphs that mix styles: `new TextBlock([new("Due ", body), new("today", body with { Bold = true })])`.

[All types](#types) · Members: [`ActualText`](#actualtext), [`Expansion`](#expansion), [`Language`](#language-1), [`Link`](#link), [`LinkDescription`](#linkdescription), [`Style`](#style-2), [`Text`](#text-1)

### Constructors

```csharp
TextSpan(string Text, TextStyle Style)
```

- `Text`: The text of the run.
- `Style`: How the run looks.

### Properties

#### `ActualText`

```csharp
string? ActualText { get; init; }
```

What a screen reader says in place of the span's text: "yes" for a tick, "minus 3" for "−3". The text is still what is seen and copied. Null (the default) for the text itself. Keep such a span short enough to stay on one page.

#### `Expansion`

```csharp
string? Expansion { get; init; }
```

What an abbreviation stands for, such as "value added tax" for "VAT": a screen reader can say it in full. Null (the default) for none.

#### `Language`

```csharp
string? Language { get; init; }
```

The language of the span when it is not the paragraph's, as a tag such as "sv" or "en-GB": a screen reader then says the words as that language says them. Null (the default) for the language around it. Used in a tagged document.

**Throws** `ArgumentException`: The value is not a language tag.

#### `Link`

```csharp
Uri? Link { get; init; }
```

The address the text opens when clicked, e.g. `new TextSpan("arkki.dev", body) { Link = new Uri("https://arkki.dev") }`. The link covers exactly the span's text, on every line it wraps to. It must be an absolute URI.

#### `LinkDescription`

```csharp
string? LinkDescription { get; init; }
```

What a screen reader says of the link instead of its text, for a text that says little by itself such as "here"; null (the default) for the text. Used in a tagged document ([`PdfDocument.Tagged`](API-Arkki-Pdf#tagged)) and only with a [`TextSpan.Link`](#link).

#### `Style`

```csharp
TextStyle Style { get; init; }
```

How the run looks.

#### `Text`

```csharp
string Text { get; init; }
```

The text of the run.

## TextStyle record

```csharp
public sealed record TextStyle
```

How text looks: the font family, size in points, weight, slant, colour and line height (a multiple of the size).

[All types](#types) · Members: [`Bold`](#bold-1), [`Family`](#family), [`Font`](#font), [`Ink`](#ink), [`InkColor`](#inkcolor), [`Italic`](#italic-1), [`Kerning`](#kerning), [`Ligatures`](#ligatures), [`LineAdvance`](#lineadvance), [`LineHeight`](#lineheight), [`Position`](#position-1), [`Size`](#size-2), [`Strikethrough`](#strikethrough), [`Underline`](#underline)

### Constructors

```csharp
TextStyle(
    FontFamily Family,
    double Size = 9,
    bool Bold = false,
    Color? Ink = null,
    double LineHeight = 1.25,
    bool Italic = false)
```

- `Family`: The fonts to draw with.
- `Size`: The font size in points.
- `Bold`: True to draw with the family's bold face.
- `Ink`: The colour of the text; null for black.
- `LineHeight`: The distance between baselines as a multiple of the size.
- `Italic`: True to draw with the family's italic face (its upright one when it has none).

### Properties

#### `Bold`

```csharp
bool Bold { get; init; }
```

True to draw with the family's bold face.

#### `Family`

```csharp
FontFamily Family { get; init; }
```

The fonts to draw with.

#### `Font`

```csharp
PdfFont Font { get; }
```

The face this style draws with. A character it lacks is drawn with a face of the family's [`FontFamily.Fallbacks`](#fallbacks).

#### `Ink`

```csharp
Color? Ink { get; init; }
```

The colour of the text; null for black.

#### `InkColor`

```csharp
Color InkColor { get; }
```

The text colour (black when [`TextStyle.Ink`](#ink) is null).

#### `Italic`

```csharp
bool Italic { get; init; }
```

True to draw with the family's italic face (its upright one when it has none).

#### `Kerning`

```csharp
bool Kerning { get; init; }
```

Applies the font's pair kerning (its GPOS `kern` feature, or its `kern` table), so that pairs such as "AV" and "To" sit closer. Off by default: kerning changes the width of text, and with it where lines break.

#### `Ligatures`

```csharp
bool Ligatures { get; init; }
```

Replaces letter groups such as "fi" and "fl" with the font's standard ligatures (its GSUB `liga` feature). The text still searches and copies as its letters. Off by default, like [`TextStyle.Kerning`](#kerning).

#### `LineAdvance`

```csharp
double LineAdvance { get; }
```

Distance from one baseline to the next, in points.

#### `LineHeight`

```csharp
double LineHeight { get; init; }
```

Line height as a multiple of the size.

#### `Position`

```csharp
TextPosition Position { get; init; }
```

Sets the text as a superscript ("m²", a footnote mark) or a subscript: smaller and moved off the baseline. The line keeps its height.

#### `Size`

```csharp
double Size { get; init; }
```

Font size in points.

#### `Strikethrough`

```csharp
bool Strikethrough { get; init; }
```

Draws a line through the text, placed and sized as the font says.

#### `Underline`

```csharp
bool Underline { get; init; }
```

Draws a line under the text, placed and sized as the font says.

## VAlign enum

```csharp
public enum VAlign
```

Vertical alignment of content that is shorter than the space it sits in, such as a table's row.

| Value | Meaning |
|---|---|
| `Top` | At the top of the space. |
| `Middle` | Centred between the top and the bottom of the space. |
| `Bottom` | At the bottom of the space. |

[All types](#types)
