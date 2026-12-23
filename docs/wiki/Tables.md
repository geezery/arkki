# Tables

A `Table` is the workhorse of business documents: invoice lines, statements,
price lists, reports. This page covers everything a table can do; [[Layout]]
shows a first table in a few lines.

The examples take a document `doc`, a `FontFamily` named `fonts` and a
`TextStyle` named `body` as given, as made in [[Getting Started]], and
`bold` is `body with { Bold = true }`. Every example on this page is
compiled and run by the test suite.

<!-- contents: full -->
- [How a table breaks over pages](#how-a-table-breaks-over-pages)
- [Columns: fixed, shares and automatic widths](#columns-fixed-shares-and-automatic-widths)
- [Numbers lined up on the decimal separator](#numbers-lined-up-on-the-decimal-separator)
- [Header, rows and cells](#header-rows-and-cells)
- [Striped rows](#striped-rows)
- [Groups of rows: headers that follow, subtotals that stay](#groups-of-rows-headers-that-follow-subtotals-that-stay)
- [Totals carried from page to page](#totals-carried-from-page-to-page)
- [Rows taller than a page](#rows-taller-than-a-page)
- [Finding out why a row moved](#finding-out-why-a-row-moved)
- [Tables in templates](#tables-in-templates)
- [Performance](#performance)

## How a table breaks over pages

A table breaks **between rows**. A row that does not fit in what is left of a
page moves to the next page whole, under the repeated header. Several things
keep rows together on purpose:

| What | Stays together |
|---|---|
| A cell made with `SpanRows(n)` | The rows it spans |
| `RowStyle.KeepWithNext = n` | The row and the `n` rows after it |
| A group's header (`AddGroup`) | The header and the group's first row |
| A group's closing row (`EndGroup(style, cells)`) | The closing row and the group's last row |

On a page that is already empty, a keep that cannot be met is given up rather
than leaving a page blank forever. Only a row taller than a whole page breaks
inside, between the lines of its cells ([below](#rows-taller-than-a-page)).

## Columns: fixed, shares and automatic widths

Each `TableColumn` has a width and an alignment for text added as strings:

| Width | Means |
|---|---|
| `Len.Pt(72)`, `Len.Mm(25)` | Exactly this wide |
| `Len.Star()`, `Len.Star(2)` | A share of what the other columns leave; a weight of 2 takes twice as much as 1 |
| `Len.Auto()` | As wide as its widest cell, padding included, measured over the whole table |
| `Len.Auto(min, max)` | The same, held between a smallest and a largest width |
| `Len.Star() with { Min = …, Max = … }` | A share held between limits |

A limit belongs to a share or an automatic width. On a fixed width it is an
error, `ArgumentException` in code and `InvalidDataException` in a template:
set the fixed width itself instead.

<!-- snippet: tables-auto-columns -->
```csharp
// The code column is as wide as its longest code, the amount column as wide as its widest amount,
// and the description takes the rest, but never less than 40 mm.
var table = new Table([
        new TableColumn(Len.Auto()),
        new TableColumn(Len.Star() with { Min = Unit.Mm(40) }),
        new TableColumn(Len.Auto(min: Unit.Mm(20)), HAlign.Right)])
    .SetHeader(bold, "Code", "Description", "Amount");
table.AddRow(body, "A-1", "Hex bolts M8 × 40, zinc plated", "12,40");
table.AddRow(body, "WX-20410", "Washers", "1 250,00");
```

How the widths are worked out, in order:

1. Fixed columns take their width.
2. Automatic columns want the width of their widest cell without wrapping,
   held between their `Min` and `Max`. The header, the `Footer` and `Opening`
   rows and the groups' continued rows count, so a carried total fits; cells
   spanning several columns do not.
3. If the automatic columns and the shares' minimums do not fit in what the
   fixed columns leave, every automatic column gives up width **in proportion to
   what it can spare above its minimum**, and its text wraps.
4. The shares divide what is left by weight. A share that would pass its
   `Min` or `Max` is held there and the others divide the rest again.

An automatic column is measured once over every row, so it is the same width
on every page of the table. Text, images, barcodes and the containers that
hold them (`Box`, `Column`, `Row`, `ListBlock`, and a nested `Table`) report
their natural width; an element written outside the library counts as zero, so
give its column a `Min`.

`Row` takes the same widths for its cells: 
`new Row().Add(Len.Auto(), new ImageBox(logo, 120, 40))` makes the first cell as
wide as the logo.

A table without automatic or limited columns lays out exactly as in earlier
versions, byte for byte.

## Numbers lined up on the decimal separator

`DecimalSeparator` lines the numbers of a column up the way a decimal tab
does: the separators stand one above the other, and a number without one ends
where they are.

<!-- snippet: tables-decimal -->
```csharp
var amounts = new Table([
    new TableColumn(Len.Star()),
    new TableColumn(Len.Mm(35), HAlign.Right) { DecimalSeparator = ',' }]);
amounts.AddRow(body, "Hourly work", "1 280,5");
amounts.AddRow(body, "Travel", "45");
amounts.AddRow(body, "Materials", "312,125");
// The commas stand one above the other; "45" ends where they are.
```

- It applies to body rows, group rows, the `Footer` and the `Opening`, for
  cells that are one line of text in one style (what `AddRow(TextStyle,
  string[])` makes, or a `TextBlock` you pass with a single span).
- The widest fraction among the body rows ends at the cell's right edge;
  the header and other cells keep the column's `Align`.
- Cells are text: write the numbers with a
  [`NumberStyle`](Layout#numbers-and-money) or your own code, with the separator
  your readers expect. A total in the footer with more decimals than the body
  rows reaches past the others' right edge.
- The separator is the **last** occurrence of the character. Signs, brackets,
  grouping and units need no rule of their own: `-1 234,50`, `(12,5)`,
  `12,50 €` and `1,5 %` line up, since only the widths on either side of the
  separator count.
- **A number wider than its column wraps** like any text and loses the
  alignment. Give number columns `Len.Auto()` (with a `Min` if you like), so
  they are as wide as their widest number; `Diagnose` reports what overflows.
- Cells spanning several columns are not aligned.
- In a template the separator may come from the data, so one template serves
  languages that write `,` and `.`: `"decimal": "{{separator}}"`. The value is
  checked to be one visible character when the template is bound.

## Header, rows and cells

<!-- snippet: tables-basics -->
```csharp
var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
    .SetHeader(bold, "Item", "Amount");          // repeated on every page
table.HeaderRule = Color.Black;
table.RowRule = Color.Gray(0.85);
table.AddRow(body, "Machining", "258,00");       // text cells, aligned as their columns say
table.AddRow(new TextBlock("Delivered to site", body).SpanColumns(2));
```

A cell is any element: a paragraph, an image, a barcode, a nested table. The
wrappers below can be combined on one cell, in any order:

| Wrapper | Does |
|---|---|
| `.SpanColumns(n)` | The cell covers `n` columns |
| `.SpanRows(n)` | The cell covers its row and the `n - 1` below; those rows leave its columns out |
| `.CellFill(background, border)` | A background and a border for this cell alone |

A `RowStyle` gives one row a background, rules above and below, its own
padding, a minimum height, a vertical alignment and `KeepWithNext`. The
table's `VerticalAlign` places cells shorter than their row: at the top (the
default), in the middle or at the bottom.

For the whole table, `CellPaddingX` (3 points) and `CellPaddingY` (2.5) set the
space inside the cells, `RuleWidth` (0.4) the thickness of the rules, and
`HeaderBackground` the fill behind the header. `HeaderStyle`, `FooterStyle` and
`OpeningStyle` give those rows a `RowStyle`. A row with a style of its own does
not get the table's `RowRule`. `RowHeader = true` on a column tells a screen
reader that its cells name their rows; see [[Accessibility]].

## Striped rows

`Stripes` gives the body rows two backgrounds that alternate. Either may be
null for no fill:

<!-- snippet: tables-stripes -->
```csharp
// Every second line on a light grey, counted by the line's place in the table, so the
// colours do not jump where a page breaks; each group starts again with the first colour.
var lines = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)])
{
    Stripes = new RowStripes(First: null, Second: Color.Gray(0.94)),
};
for (int i = 1; i <= 40; i++) lines.AddRow(body, $"Line {i}", $"{i},00");
```

The rules:

- **Which rows count.** Body rows only. The header, the footer and opening
  rows, and a group's header and closing rows keep their own style and are not
  counted.
- **Over pages.** A row is counted by its place in the table, not on the page,
  so it keeps its colour wherever the page breaks, and a row split over two
  pages has one colour on both.
- **Groups.** Counting starts again after each group's header, so every group
  opens with `First`.
- **What wins.** A `CellFill` background, then the row's own
  `RowStyle.Background`, then the stripe. A row with a background of its own
  still counts, so the rows after it keep their colours.
- **Cells spanning rows.** The cell keeps the stripe of its first row over its
  whole height.
- **Templates.** `"stripes": { "first": …, "second": … }` on the table. Rows a
  `"when"` leaves out are not counted; repeated rows are counted as they come.

Stripes are plain fills, so PDF/A documents may have them. A table without
`Stripes` is drawn exactly as before.

## Groups of rows: headers that follow, subtotals that stay

A report is often a table of groups: each customer with their lines and a
subtotal. `AddGroup` starts a group with a header row and `EndGroup` closes
it, with or without a closing row:

<!-- snippet: tables-groups -->
```csharp
var report = new Table([
        new TableColumn(Len.Star()),
        new TableColumn(Len.Mm(30), HAlign.Right) { DecimalSeparator = ',' }])
    .SetHeader(bold, "Item", "Amount");
foreach (var (customer, lines, subtotal) in customers)
{
    // The header stays with the group's first line and is repeated, as "(continued)", on later pages.
    report.AddGroup(bold, customer, $"{customer} (continued)",
        new RowStyle(Background: Color.Gray(0.93)));
    foreach (var (item, amount) in lines) report.AddRow(body, item, amount);
    // The subtotal stays on the page of the group's last line.
    report.EndGroup(new RowStyle(RuleAbove: Color.Black),
        new TextBlock("Subtotal", bold), new TextBlock(subtotal, bold));
}
```

What a group guarantees:

- **The header never stands alone** at the bottom of a page: it moves to the
  next page with the group's first row.
- **The group is named again** at the top of every page it goes on to, under
  the table's header and its `Opening` row. The repeated row is the
  `continued` cells you give, or the header itself.
- **The closing row stays with the group's last row.**

`AddGroup(TextStyle, string, string?, RowStyle?)` makes a header of one line
spanning the whole table; `AddGroup(RowStyle?, Element[], Element[]?)` takes
any cells. Group headers and closing rows may leave columns at the right empty,
like the table's header. A group cannot start or close while a cell spanning
rows still covers rows to come, and groups do not nest.

Group headers and closing rows are body rows: they count in `RowCount` and in
the `TablePart` numbers below.

## Totals carried from page to page

`Footer` builds a row for the bottom of each page's part of the table, and
`Opening` one for the top, under the header. Both get a `TablePart` and
return the cells, or `null` for none. Here `statement` is a table of
payments and `Sum(n)` the application's own sum of the first `n` amounts, as
finished text:

<!-- snippet: tables-carried -->
```csharp
statement.Footer = part => part.IsLast
    ? [new TextBlock("Total", bold), new TextBlock(Sum(part.RowsThrough), bold, HAlign.Right)]
    : [new TextBlock("Carried forward", body), new TextBlock(Sum(part.RowsThrough), body, HAlign.Right)];
statement.Opening = part => part.IsFirst
    ? null
    : [new TextBlock("Brought forward", body), new TextBlock(Sum(part.RowsBefore), body, HAlign.Right)];
```

`RowsThrough` is the number of body rows that have started by the end of the
part and `RowsBefore` the number that started on earlier parts, so the total
carried forward on one page is the total brought forward on the next. The
functions are called more than once for a part, the first time before its rows
are known: a footer's height may depend on `IsLast` but not on `RowsThrough`,
and an opening row's height may depend on `RowsBefore` only.

## Rows taller than a page

A row taller than an empty page, such as a work order line with a long
description, splits between the lines of its cells and goes on under the
repeated header (and the repeated group header). Each cell continues where it
stopped; a cell that is done stays empty. This happens in a `FlowDocument`,
which tells the table how tall a page is.

## Finding out why a row moved

`FlowDocument.Diagnose()` says, for every page, which row of which table
the next page starts at and why: it split, it moved whole and needed more room
than was left, or it stayed with the rows it is kept with. See [[Diagnostics]].

## Tables in templates

[[Templates]] have the same: `"width": "auto"`, `"minWidth"`, `"maxWidth"` and
`"decimal": ","` on a column, `"stripes"`, `{"group": {...}}` entries among the
rows, and `"carriedForward"` and `"broughtForward"` in place of `Footer` and
`Opening`. Those two stand only where a page break divides the table, so a
closing total is an ordinary last row.

## Performance

A 50 000-row table lays out to about a thousand pages in about a second on a
small machine, and the cost grows linearly with the rows. Automatic columns
measure each cell once more. Repeated headers, openings, footers and group
headers are laid out again on each page they appear on; keep them light.
