# Migrating from PDFsharp and MigraDoc

Arkki began as the replacement for PDFsharp and MigraDoc in a production
application, when the last MIT-licensed release (6.2) became the last one
that application could use. This page maps what you know from them to Arkki,
and lists the differences that matter when you move a code base.

<!-- contents -->
**On this page:** [Before you start: four differences](#before-you-start-four-differences) ·
[PDFsharp: drawing](#pdfsharp-drawing) ·
[PDFsharp: existing files](#pdfsharp-existing-files) ·
[MigraDoc: documents](#migradoc-documents) ·
[MigraDoc: tables](#migradoc-tables) ·
[What you gain, and what to watch](#what-you-gain-and-what-to-watch)

The names on the left are those of PDFsharp and MigraDoc 6.x. Nothing here
claims that one library is better than the other at what it does; it is a
dictionary.

## Before you start: four differences

1. **Fonts are bytes.** There is no font resolver and no font lookup by name.
   Load each font file once (`TrueTypeFont.Load(bytes)`), add it to each
   document (`doc.AddFont(face)`), and give the size where you draw. A missing
   character is an empty box, never a silent substitution
   ([[Diagnostics]] finds them).
2. **Styles are values, not a stylesheet.** MigraDoc's `Document.Styles`
   become `TextStyle` records you hold in variables: `body with { Bold = true }`.
   Templates add named styles if you want them in data ([[Templates]]).
3. **Coordinates are the same.** Both put (0, 0) at the top-left with y down,
   in points. PDFsharp's `XUnit.FromMillimeter` is `Unit.Mm`.
4. **Fields are code.** MigraDoc's page fields (`AddPageField`,
   `AddNumPagesField`) are a function of the page in Arkki:
   `Header = page => new TextBlock($"{page.PageNumber} / {page.PageCount}", body)`.

## PDFsharp: drawing

| PDFsharp | Arkki |
|---|---|
| `new PdfDocument()` | `new PdfDocument()` |
| `document.AddPage()`, `page.Size = PageSize.A4` | `doc.AddPage(PageSize.A4)`, `doc.AddPage(width, height)` |
| `XGraphics.FromPdfPage(page)` | `page.Canvas` |
| `new XFont("Name", 10, XFontStyleEx.Bold)` | `PdfFont bold = doc.AddFont(boldFace)`; the size goes with each call |
| `gfx.DrawString(text, font, XBrushes.Black, x, y)` | `canvas.Text(font, 10, x, y, text)` (the baseline at y) |
| `XStringFormats.TopLeft` | `canvas.Text(font, 10, x, y, text, TextAnchor.Top)` |
| `XStringFormats.TopRight` / centred | `canvas.TextRight(…)`, `canvas.TextCentered(…)` |
| `gfx.MeasureString(text, font).Width` | `font.Width(text, size)` |
| `gfx.DrawLine(pen, x1, y1, x2, y2)` | `canvas.SetStrokeColor(c); canvas.SetLineWidth(w); canvas.Line(x1, y1, x2, y2)` |
| `gfx.DrawRectangle(brush, x, y, w, h)` | `canvas.SetFillColor(c); canvas.FillRect(x, y, w, h)` |
| `gfx.DrawRectangle(pen, …)` | `canvas.StrokeRect(…)`, `StrokeRoundedRect(…, radius)` |
| `gfx.DrawEllipse`, `DrawPolygon`, `XGraphicsPath` | `FillEllipse`/`StrokeEllipse`, `FillPolygon`, `MoveTo`/`LineTo`/`CurveTo` and `Fill`/`Stroke` |
| `XPen.DashStyle` | `canvas.SetDash(3, 2)` |
| `gfx.DrawImage(XImage.FromFile(path), x, y, w, h)` | `canvas.Image(PdfImage.Load(bytes), x, y, w, h)` |
| A PDF page as `XPdfForm` | `PdfGraphic.Load(pdfBytes, pageIndex)`, `canvas.Graphic(g, x, y, w, h)` |
| `gfx.RotateAtTransform(degrees, point)` for rotated text | `canvas.TextRotated(font, size, x, y, -degrees, text)`: Arkki turns counter-clockwise, PDFsharp clockwise |
| `gfx.Save()`, `gfx.Restore(state)` | `canvas.Save()`, `canvas.Restore()` |
| `gfx.IntersectClip(rect)` | `canvas.ClipRect(x, y, w, h)` (until `Restore`) |
| `XColor.FromArgb(r, g, b)` | `new Color(r / 255.0, g / 255.0, b / 255.0)`, `Color.FromHex("#1a3c6e")`, `Color.Gray(0.5)` |
| Semi-transparent brush | `canvas.SetOpacity(0.2)` |
| `page.AddWebLink(rect, url)` | `canvas.Link(x, y, w, h, new Uri(url))` |
| `document.Save(path)` | `doc.Save(stream)` or `File.WriteAllBytes(path, doc.ToArray())` |

Barcodes are built in: `canvas.Barcode(new Code128().Encode("A-1187"), x, y, w, h)`
and also QR Code, Data Matrix, PDF417, EAN-13 and ITF-14
([[Fonts Images Barcodes]]).

## PDFsharp: existing files

| PDFsharp | Arkki |
|---|---|
| `PdfReader.Open(path, PdfDocumentOpenMode.Modify)` | `PdfDocument.Open(bytes)` (or `Open(stream)`) |
| `PdfReader.Open(path, PdfDocumentOpenMode.Import)` and `output.AddPage(page)` | `PdfDocument.Merge(files)`, `PdfDocument.ExtractPages(pdf, 0, 1)`, or `doc.ImportPage` |
| `document.Pages.RemoveAt(i)`, `page.Rotate = 90` | `doc.RemovePageAt(i)`, `doc.Pages[i].Rotation = 90`, `doc.MovePage(from, to)` |
| `XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append)` | `doc.Pages[i].Canvas` on an opened file draws over the page |
| `document.Outlines.Add(title, page)` | `doc.Outline.Add(title, page)` |
| `document.Info.Title` | `doc.Info.Title` |
| `document.SecuritySettings.UserPassword = …` | `doc.Encryption = new PdfEncryption(user, owner, permissions)` (AES-256) |
| `PdfReader.Open(path, password, …)` | `PdfDocument.Open(bytes, password)`, `PdfReader.Open(bytes, password)` |
| Text extraction by walking content streams | `reader.ExtractText(page)`, `ExtractTextRuns`, `SearchText`, `GetTextLines` ([[Reading]]) |
| `document.AcroForm.Fields["name"]` and `field.Value = new PdfString(…)` | `doc.Form.SetValue("name", "…")`, which also draws the field's appearance |
| Filling a signed file | `PdfForm.Fill(pdf, form => …)` appends an update, so signatures stay valid |
| A black rectangle drawn over text | `PdfRedactor.Redact(pdf, plan => plan.Text("…"))`, which removes the text itself ([[Editing and Merging]]) |
| Digital signatures (`PdfSharp.Pdf.Signatures`) | The `Arkki.Pdf.Signing` package: PAdES B-B to B-LTA and verification ([[Encryption and Signing]]) |

## MigraDoc: documents

| MigraDoc | Arkki |
|---|---|
| `new Document()`, `document.AddSection()` | `new FlowDocument { Content = … }`; several sections: `FlowDocument.RenderAll(doc, first, second)` |
| `section.PageSetup.PageFormat`, `Orientation`, `LeftMargin` | `PageWidth`, `PageHeight` (`PageSize.Landscape(PageSize.A4)`), `Margins = Margins.Mm(left, top, right, bottom)` |
| `section.Headers.Primary.AddParagraph()` | `Header = page => element` |
| `section.PageSetup.DifferentFirstPageHeaderFooter` | `Header = page => page.PageNumber == 1 ? first : other` |
| `AddPageField()`, `AddNumPagesField()` | `page.PageNumber`, `page.PageCount` |
| `section.AddParagraph("text")` | `new TextBlock("text", body)` |
| `paragraph.AddFormattedText("x", TextFormat.Bold)` | `new TextBlock([new("Due ", body), new("today", body with { Bold = true })])` |
| `paragraph.Format.Alignment = ParagraphAlignment.Justify` | `new TextBlock(text, body, HAlign.Justify)` |
| `paragraph.Format.SpaceBefore`, `SpaceAfter` | `TextBlock.SpaceBefore`, `SpaceAfter` (the larger of two neighbours wins); around any other element `.Space(before, after)` |
| `paragraph.Format.KeepWithNext`, `KeepTogether` | `new KeepWithNext(element)`, `new KeepTogether(element)` |
| `paragraph.Format.WidowControl` | `TextBlock.MinLinesAtBreak = 2` |
| `paragraph.Format.AddTabStop("16cm", TabAlignment.Right, TabLeader.Dots)` | `TabStops = [new TabStop(Unit.Mm(160), TabAlign.Right, ".")]` |
| `paragraph.AddHyperlink(url, HyperlinkType.Web)` | `new TextSpan("text", body) { Link = new Uri(url) }` |
| `section.AddPageBreak()` | `new PageBreak()` |
| `section.AddImage(path)` with `Width`, `LockAspectRatio` | `new ImageBox(image, maxWidth, maxHeight)`; `Fit = ImageFit.Cover` to fill a frame |
| `TextFrame` at an absolute position | The canvas: `PageBackground`, `PageOverlay`, `LastPageOverlay`, or a page of its own |
| Bulleted and numbered lists (styles with `ListInfo`) | `new ListBlock(body, ListMarker.Number).Add("…")` |
| `PdfDocumentRenderer { Document = doc }.RenderDocument()` | `flow.RenderTo(pdfDocument)` |
| Rendering twice to know the page count | Not needed: drawing happens after pagination; `flow.Measure()` tells the count without drawing |

## MigraDoc: tables

| MigraDoc | Arkki |
|---|---|
| `table.AddColumn(Unit.FromCentimeter(3))` | `new TableColumn(Len.Mm(30))`; also `Len.Star()` for a share and `Len.Auto()` for the content's width |
| `column.Format.Alignment = ParagraphAlignment.Right` | `new TableColumn(width, HAlign.Right)` |
| A right tab to line up decimals | `new TableColumn(width, HAlign.Right) { DecimalSeparator = ',' }` |
| `row.HeadingFormat = true` | `table.SetHeader(…)`: repeated on every page |
| `row.Cells[i].AddParagraph(text)` | `table.AddRow(body, "a", "b")`, or `AddRow(elements)` for any content |
| `cell.MergeRight = 1` | `.SpanColumns(2)` |
| `cell.MergeDown = 1` | `.SpanRows(2)` |
| `row.KeepWith = 2` | `new RowStyle(KeepWithNext: 2)` |
| `row.Shading.Color`, `row.Borders.Bottom` | `new RowStyle(Background: …, RuleBelow: …)` |
| `cell.Shading.Color` | `.CellFill(background, border)` |
| `row.VerticalAlignment` | `RowStyle.VerticalAlign`, `Table.VerticalAlign` |
| `table.SetEdge(…)`, `Borders` | `HeaderRule`, `RowRule`, `RuleWidth`, row and cell rules |
| A group header that repeats on the next page | `table.AddGroup(bold, "Customer A", "Customer A (continued)")`, then `EndGroup` with a subtotal |
| "Carried forward" totals by hand | `table.Footer` and `table.Opening` with `TablePart` |

## What you gain, and what to watch

- **Licensing.** MPL-2.0 for every feature, in closed-source and commercial
  products alike.
- **Determinism.** The same input gives the same bytes; set
  `doc.Info.CreationDate` when you compare outputs.
- **No platform code.** No GDI+, no `System.Drawing`, no font resolver to
  register per platform.
- **Text shaping.** Arabic and Hebrew are shaped and set from right to left,
  see [[Right-to-left text|Right-to-Left-Text]]. Indic scripts are not
  supported.
- **Watch: fonts embed as subsets.** A form that people type into needs a
  font with the letters they will type; see `PdfForm.FieldFont` in [[Forms]].
- **Watch: one thread per document.** Share fonts and images across
  threads, not a `PdfDocument`.

Moving a whole application? Port one document at a time, and compare the
text of the old and the new file with `PdfReader.ExtractText` in a test: the
layouts will differ slightly (line breaks, spacing), the content should not.
