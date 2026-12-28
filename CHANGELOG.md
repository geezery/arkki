# Changelog

All notable changes to Arkki. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the
project uses [semantic versioning](https://semver.org/).

## [1.4.1] - 2026-12-28

Checks: the tags of any file, two pictures of a page, an e-invoice with the place of each finding, and a hybrid invoice
whose two halves must agree. Arabic and Hebrew are shaped and read back right in more cases. Everything new is asked
for: a document is written byte for byte as by 1.4.0, apart from what is listed under Changed and Fixed, and the public
API only grew.

### Added

- `PdfReader.GetTagReport`: what a program can find wrong with the tags of a file, one of your own or one you received,
  as `PdfTagIssue`s with a `Kind`, the page and the way to the element (`Document > Table[2] > TR[1] > TH[3]`). It finds
  content that is neither tagged nor decoration, pictures and formulas without a description, headings that skip a
  level, rows, cells and list items in the wrong place, header cells without a scope, tags the role map does not
  explain, links, fields and notes outside the tags or without a description, tags and a parent tree that do not lead
  to their content, and a missing title or language. `PdfTagReport.PdfUAPart` is what the file claims. What Arkki writes
  as PDF/UA-1 comes out clean. It is not a validator of that standard: fonts and contrast are not looked at, and
  whether the tags say the right things takes a person.
- `PdfPageImage.Compare`: two pictures of a page compared, for a test that holds what a document looks like, or a
  check that what came back is what was sent. `PdfImageDifference` has the number of pixels that differ, the `Areas`
  where they are, in the page's coordinates so that `ExtractText(page, area)` gives the words that changed, and
  `ToPng`, the first picture with the differences in red. A `tolerance` forgives small differences of colour.
- `InvoiceIssue.Term` and `InvoiceIssue.Path`: a finding of `InvoiceXml.Check` says where it is. `Term` is the business
  term or group of EN 16931 that the rule names, such as BT-112; `Path` is the member of the `Invoice` to look at, such
  as `Lines[2].UnitPrice` or `Totals.VatBreakdown[0].Tax`. Every rule of the standard, of Peppol and of XRechnung gives
  both; Arkki's own and those of the Finvoice writer give the path where there is one.
- `InvoicePdf.Check`: where the halves of a hybrid invoice (Factur-X, ZUGFeRD 2) do not agree. Errors for the file: no
  invoice inside or one under another name, an attachment that does not say what it is, no claim of PDF/A-3, metadata
  without the four properties or naming another file or profile than the XML. Warnings for what the XML says and the
  text of the pages does not show: the number, the amount to pay however its thousands and decimals are written, and
  an account.
- `InvoiceXml.SpecificationOf`: what a message of a format says it follows. A message of another release, which is
  still read, is told apart by comparing it with `InvoiceMessage.Specification`.
- `PdfReader.GetXmpMetadata`: the XMP packet of a file, where it claims its standards.
- `InvoiceXml.Check` refuses a direct debit in Peppol (PEPPOL-EN16931-R061): the model has no place for the mandate,
  and the message went out for the receiver to refuse.

### Changed

- `PdfDocument.Language` chooses a font's forms for a language written from right to left (ar, fa, ur, sd, ks, ps, ku,
  ug, ms, pa, he, yi), when the font has them: with `"ur"`, Amiri and IBM Plex Sans Arabic draw the Urdu shapes of ۴, ۶
  and ۷, and with `"he"`, IBM Plex Sans Hebrew draws its Hebrew sheqel sign. Set the language before text is measured.
  A document without a language, with another language, or with a font that has nothing for it is written byte for
  byte as before.
- `ExtractTextRuns` may cut the runs of a line with Hebrew or Arabic at other places: a pair of brackets stays with its
  Latin words, and a sign with its number.
- `InvoiceXml.Check` names the rule of the very amount. An amount with more than two decimals was told by the rule of
  another amount; each now has its own (BR-DEC-01 to BR-DEC-28). The rate and the registration of a kind of tax on a
  discount or a charge of the invoice were told by the rule of a line (BR-S-05, BR-S-02); they are now BR-S-06 and -03
  for a discount and BR-S-07 and -04 for a charge, and the same in every category. Code that looks for a rule by its
  name may need the new one.

### Fixed

The first five change the bytes of documents that have such text, and of no other.

- Hebrew with vowel signs: a dagesh or the dot of shin that follows a vowel sign, which is the order Unicode normalizes
  to, was shaped where it was typed. In fonts that place them only next to the letter, such as Liberation Sans, the
  dagesh was drawn beside its letter and the dot at the wrong end of the shin, which reads as sin. Marks are now put
  in the order fonts are made for before they are shaped.
- Arabic: a shadda typed after two vowel signs, a hamza typed after a vowel, and a madda over another mark were shaped
  where they were typed. They now go where Unicode Technical Report 53 puts them.
- A letter whose marks were typed in Unicode's order, fatha then shadda, was read back with the two the other way
  round, so `SearchText` did not find the word. Such a letter is now told with its marks in the order they were typed.
- A zero-width joiner between two Arabic letters was passed over by the font's rules, so lam, joiner, alef became the
  lam-alef the joiner asks not to make. They are now two joined letters.
- A mark on a letter that a font divides into two glyphs, as Amiri does a lam before a keheh, hung from the second
  glyph. It now hangs from the first unless the font has a place for it on the second.
- `ExtractText`, `GetTextLines` and `SearchText`: a number after Arabic letters was read with its signs on the wrong
  side: `15%` as `%15`, `10-20` as `20-10`, `2026-12-28` as `28-12-2026`. They are read as written.
- A line from right to left whose first word ends in `!`, `.`, `:` or the like and has a Latin word after it was read
  from left to right.
- A long web or e-mail address in an Arabic or Hebrew sentence turned the sentence around on a page with little other
  text.
- Brackets beside other punctuation, a pair of brackets around Latin words or a number at the end of a Latin phrase,
  and a plus or minus before a number written between U+2066 and U+2069 were read at the wrong side.
- An `/ActualText` of marks alone was passed over when a file was read.
- The amount of an invoice line was compared with its quantity and price after they were rounded, which let through an
  amount two and a half cents off that Peppol refuses. It is now compared before rounding (PEPPOL-EN16931-R120,
  ARKKI-LINE-NET).
- Interest on late payment went missing without a word outside Finvoice whenever the invoice had any payment terms.
  The warning ARKKI-LATE-INTEREST now stays until the terms have the number.
- A reason for no tax that no message carries was dropped without a word: one for a kind of tax with a rate, for a kind
  that is not on the invoice, or a second for one kind. It is now the warning ARKKI-EXEMPTION.
- Finvoice names a link with one text, and the identifier of an attachment that also has a description was dropped
  without a word. It is now the warning ARKKI-FINVOICE-ATTACHMENT.

## [1.4.0] - 2026-12-28

Pages as pictures, Arabic and Hebrew, SVG, and e-invoices in a package of their own. Files from other producers are read
further, and keep their tags and their PDF/A conformance when they are changed. The public API only grew, and a new
document that uses none of this is written byte for byte as by 1.3.1; what changed for opened files is under Changed.

### Added

- `PdfReader.GetReadReport`: what of a document's text could not be read, as `PdfReadIssue`s: characters whose font does
  not say what they are, with the font's name and their number, content that could not be decoded, and
  pictures in a coding Arkki does not read (JBIG2, JPEG 2000, progressive JPEG).
- The stream filters LZW, ASCII85, ASCIIHex, RunLength, CCITT fax (Group 3 and 4) and sequential JPEG, wherever a stream is
  read: page content, attachments, fonts, cross-references. TIFF predictors of every sample size.
- Redaction blanks a CCITT fax image, one stored with LZW or RunLength, and a JPEG inside another filter in the area
  only. They were removed whole. A page whose content is in one of these filters can be redacted; it was refused.
- Form fields in PDF/A documents, when `PdfForm.FieldFont` is set.
- A PDF/A file stays PDF/A when it is filled with `PdfForm.Fill` or signed with `PdfSigner`.
- The tags of an opened tagged file are kept when it is edited, merged, split, stamped, flattened or redacted. Before, the
  new file had none. Only what belongs to the kept pages comes along; names and ids that two merged files use for
  different things are told apart. Redaction leaves out the elements whose content went, and the alternative texts,
  replacement texts and titles of those that lost some of it.
- `PdfDocument.Tagged` can be set on an opened tagged file: what is drawn on its pages, and new pages, are then added to
  its tags. A file without tags is saved exactly as before.
- A new visible signature in a tagged file that has no signature yet is added to the tags.
- `PdfGraphic.FromSvg`: an SVG file as a vector graphic, for the canvas, `ImageBox` and templates, also in PDF/A and
  PDF/UA-1 documents. It draws shapes, paths, transformations, gradients, patterns, clipping, masks, opacity, markers,
  style sheets, PNG and JPEG pictures inside the file, and text in the fonts of `SvgOptions`. A file that uses anything
  else, such as a filter, is refused with the element and line named.
- A new package, `Arkki.Pdf.Invoicing`: e-invoices from one `Invoice`. `InvoiceXml` writes, reads and checks Finvoice 3.0,
  Peppol BIS Billing 3.0, XRechnung 3.0 (UBL and CII) and Factur-X / ZUGFeRD 2, by the rules of EN 16931 and of each
  format. `InvoicePdf.Render` prints the invoice in Finnish, Swedish, English or German with its payment codes, and
  `InvoicePdf.Embed` puts the message inside a PDF/A-3 file. It depends on `Arkki.Pdf` only, and sends nothing.
- Text from right to left: Arabic, Persian, Urdu and Hebrew, with joined letters, ligatures, vowel signs in their places
  and mixed directions by the Unicode Bidirectional Algorithm, everywhere text is drawn or measured.
  `FlowDocument.Direction`, `TextBlock.Direction` and `element.Direction(...)` turn paragraphs, tables, rows, lists, tab
  stops and fields around; templates have `"direction"` and the element `directed`.
- For screen readers: `TextSpan.Language`, `ActualText` and `Expansion` (a part of a paragraph in another language, read
  as something else, or short for something); `Table.Caption` and `Table.Summary`; `FlowDocument.BookmarkHeadings`, which
  makes bookmarks of the headings; `PdfTagOptions` and `PdfHeaderScope` for tags by hand (`BeginTag(tag, options)`,
  `Tag(tag, options, draw)`): a language, a text in place of the content, the scope and spans of a table's cells; and the
  tags `Note`, `Reference`, `BlockQuote`, `Quote`, `Code`, `Formula`, `TOC`, `TOCI`, `Part` and `Art`. Templates have
  the keys for all of them.
- `PdfPage.AddRadioButton` takes a `label`: the name a screen reader says for a button placed by hand, after the
  group's description. It is written in a tagged document; the words are not drawn.
- `PdfFormField.Required`, `Required` on the form fields of the layout and `"required"` in templates: a field that
  must be filled, which a screen reader says with the field's name.
- `PdfReader.RenderPage`: a page of any ordinary PDF as a picture, as PNG, JPEG or pixels, the same on every machine.
  `PdfRenderOptions` sets the resolution or width, the background, a part of the page, whether annotations are drawn, a
  limit for the size, and `FindFont`, which gives fonts the file only names. `PdfPageImage.Issues` lists what could not
  be drawn as the file has it: replaced fonts, missing characters, and pictures in JBIG2, JPEG 2000 or progressive JPEG.
  The work and the memory a page may take are limited, and a `CancellationToken` stops a drawing.
  The package has letters of its own for fonts that are not in the file, and is about 100 kB larger for them.

### Changed

- The boxes of text in one of the 14 standard fonts, such as Helvetica, are as wide as the font's letters also when the file
  gives no widths.
- `PdfRedactionResult.RemovedFromDocument` no longer lists "Structure tree" for a file whose tags are kept.
- Filling or signing a PDF/A file in a way that would end its conformance is refused with `InvalidOperationException`,
  whose message lists the reasons. `PdfForm.AllowBreakingPdfA` and `PdfSignatureOptions.AllowBreakingPdfA` allow it.
- Text extraction reads fonts without a ToUnicode map, or with one that leaves characters out: from the encoding and its
  differences (Standard, WinAnsi, MacRoman, Symbol, ZapfDingbats), from glyph names by the Adobe Glyph List, from the
  character map, names or encoding of the embedded font program (TrueType, CFF, Type 1), and from the predefined
  Unicode CMaps. Before, such a simple font was read as Latin-1, which could give wrong text, and other characters
  were left out without a word.
- Hebrew and Arabic are read, and found by `SearchText`, in the order they are written in; before, their letters came in
  the order they stand on the page. Such text is now drawn from right to left on the canvas too, by the direction of its
  first letter, and the invisible characters that steer directions (U+200E, U+202A to U+202E, U+2066 to U+2069) are obeyed and not drawn.
- A character that nothing in the file identifies is now U+FFFD in `ExtractText`, `ExtractTextRuns`, `GetTextLines` and
  `SearchText`, where it was a Latin-1 guess or missing.
- `PdfDocument.SubsetCffFonts` is true by default: an OpenType font with CFF outlines is embedded with only the glyphs
  the document draws, as a TrueType font always was. A line of text in Source Sans 3 is a file of 9 kB where it was
  203 kB. Set it to false for the whole font. This changes the bytes of every document that has such a font and set
  nothing.
- A PDF/UA-1 document refuses words, pictures and bar codes drawn on the canvas with no tag open and outside every
  artifact scope, with an `InvalidOperationException` that names the page and the text. Before, they were written as
  decoration without a word, so no screen reader said them and no validator could tell. Put them in `canvas.Tag(...)`,
  or in `canvas.Artifact(...)` when they are decoration; lines and fills need neither.
- Tagged documents say more: in a table with groups each cell names its headers, the group's among them (`/Headers`,
  with ids); each `RadioButtonField` is named by its own label; struck-out words say so; what the layout draws as
  decoration says its kind (header, footer, background, repeated row); a tagged document with a title shows it in the
  window (it was only with `PdfUA1`). What is drawn and tagged on a page of an opened file is read with that page; it was
  read after the last page.
- A link's `LinkDescription` is now also the name of the link in the tags (`/Alt`), which is where a screen reader takes
  it from; it was in the annotation only. A link with no words of its own in the tags, such as one in a footer, is named
  by what its annotation says. A list with `ListMarker.None` is tagged as a list without markers, where it said
  bullets. These change the bytes of tagged documents that have such links or lists, and of no other.
- Faster, with less memory, and the same bytes: a table lays out in about two thirds of the time and allocates a third of
  what it did (50 000 rows: 143 MB where it was 419), for text that fits its cell on one line is no longer gone through
  word by word. Reading a file allocates about half: a buffer made for every compressed stream is now borrowed. A page
  picture is written as PNG in half the time, and saving a tagged document allocates half.
- A document with `CompressObjects` writes the appearance of form fields that look alike once, as does a fill of a file
  whose objects are packed; a redaction of such a file is packed again, and is no longer half as large again as its
  source. Files without packed objects are written as before.

## [1.3.1] - 2026-12-23

Form fields and numbers in the layout and in JSON templates, smaller tagged documents, and a gallery of finished
documents. Everything new is opt-in: a document that uses none of it is written byte for byte as by 1.3.0, apart from
the form fields repaired under Fixed, and the public API only grew.

### Added

- `PdfDocument.CompressObjects`: the objects that describe the document (pages, links, form fields, the tags of a
  tagged document) are written in compressed object streams with a cross-reference stream (PDF 1.5). A tagged table of
  40 rows is then 19 kB and not 46, and one of 5 000 rows 0.6 MB and not 3.9. Works with PDF/A, PDF/UA, encryption,
  forms and signatures. False by default: a document that does not ask for it is written byte for byte as before.
- Form fields as elements of the layout: `TextField`, `CheckBoxField`, `RadioButtonField`, `ComboBoxField`,
  `ListBoxField` and `SignatureField`. They stand in columns, rows, boxes and table cells like any other element, stay
  with their `Label` at a page break, and in a tagged document the label is read with the field and describes it.
- `NumberStyle`: numbers, money and percentages as they are written in Finnish, Swedish, Norwegian, Danish, Estonian,
  German and English, or in a style of your own. `NumberStyle.Finnish.Money(1234.5m)` is 1 234,50 € on every machine,
  whatever its culture settings.
- Form fields in templates: `textField`, `checkBox`, `radioButton`, `comboBox`, `listBox` and `signatureField`, also
  made from the data with `"repeat"`. What a form would refuse, such as a name used twice, is found when the template is
  bound, with its place. `DocumentTemplate.From` writes the fields of a tree built in code.
- Numbers in templates: `{{total:money}}`, `{{quantity:number 0-3}}` and `{{vat:percent}}`, written as `"numbers": "fi"` in
  the template or `TemplateResources.Numbers` says. `TemplateData.Set(name, decimal)` sets a number, and
  `"decimal": "auto"` lines a column up on the separator. Without a format a number prints as before.
- `Element.DrawOn(canvas, x, y, width, height)`: draws one element, such as a table or a paragraph, at a place on a page
  drawn by hand, and returns the height it took.
- `PdfCanvas.Tag(tag, draw)` and `Tag(tag, alt, draw)`: what a piece of code draws is one paragraph, heading or described
  picture to a screen reader, in one call that always ends its tag; `Artifact(draw)` does the same for decoration.
  `Text`, `TextRight` and `TextCentered` take a `PdfTag` as their last argument.
- `TemplateData.Parse(json)`: the data of a template read from JSON. Lists of objects are for `"repeat"`, and an object
  inside an object gives names with a point, such as `{{customer.name}}`.
- [A gallery](https://geezery.github.io/arkki/gallery.html) of some forty documents, with the code and the templates that
  make them (`samples/Arkki.Samples.Showcase`, `docs/showcase`). A test holds that every public member is used in a sample.

### Fixed

- A signature field laid out in a place of no width stopped the document while it was drawn. A field is now at least a
  point wide.
- A long line in a multiline text field was drawn on one line and cut off at the edge of the field when Arkki made its
  appearance. It now wraps, as it does in a viewer.
- `PdfFontUsage.IsSubset` was false for every font with CFF outlines. It now says what the file holds: true when
  `PdfDocument.SubsetCffFonts` or PDF/A makes the font a subset, and for a font that is always embedded as one because
  its character ids are not its glyph numbers.

### Documentation

- The whole wiki read against the code and corrected: wrong and missing statements, examples that left a name
  undefined, code lines that ran out of the page, contents lists on the long pages, and links the wiki did not show.
- The API reference links every type and member it mentions, gives each member a heading, shows the text of inherited
  members, and writes `this`, `required`, `abstract`, tuple names, constants and flag values in the signatures.
- XML comments say which exceptions, defaults and units they left out.

## [1.3.0] - 2026-12-23

Documents that a screen reader can read and an archive can take, and redaction that removes instead of covering.
Everything new is opt-in: a document that uses none of it is written byte for byte as by 1.2.2, apart from the font
repaired under Fixed, and the public API only grew.

### Added

- `ElementExtensions.Space(before, after)` and `Spaced`: space above and below any element a column or a list stacks,
  under the rules paragraphs have (the larger of two neighbours' spaces, none at the top or bottom of a page).
  Templates take `"spaceBefore"` and `"spaceAfter"` on every element.
- `TextBlock.KeepSpaces`: every space keeps its width, for text laid out in columns with spaces, such as a card
  terminal's receipt. Templates take `"keepSpaces"`.
- `Box.MinHeight`, `Box.VerticalAlign` and the modifier `MinHeight(points, align)`: a box at least so tall, with its
  content at the top, in the middle or at the bottom. Templates take `"minHeight"` and `"verticalAlign"` on a box.
- `PdfDocument.SubsetCffFonts`: an OpenType font with CFF outlines (.otf) is embedded with only the glyphs the
  document draws, as TrueType fonts are. One line of text in Source Sans 3 is 9 kB instead of 203 kB. Off by default,
  so files are written as before; PDF/A always subsets.
- `PdfDocument.PdfA` with the profiles `PdfAProfile.A2b`, `A2u`, `A3b` and `A3u`. `PdfA3b` stays and means `A3b`.
- PDF/A documents may have links, in the text and on the page, and fonts with CFF outlines.
- Tagged PDF. `PdfDocument.Tagged` writes a structure tree from the layout, so that a screen reader can read the
  document: paragraphs, headings (`TextBlock.HeadingLevel`), lists, tables with their header cells
  (`TableColumn.RowHeader` for row headings), links (`TextSpan.LinkDescription`), pictures and barcodes (`Alt`, or
  `Decorative`), form fields and a paragraph's own language (`TextBlock.Language`). What goes on over pages is one
  element, and repeated headers, page headers and footers, rules and backgrounds are decoration.
- `PdfDocument.PdfUA1`: a tagged document checked against PDF/UA-1 (ISO 14289-1) at save. What the standard does not
  allow and Arkki can see is refused with a message that says what to set.
- `PdfAProfile.A2a` and `A3a`: PDF/A of level A, alone or together with `PdfUA1`.
- `PdfCanvas.BeginTag`, `EndTag`, `BeginArtifact` and `EndArtifact` with `PdfTag`: tags for what is drawn by hand.
- `PdfFormField.Description`: what a screen reader says for a field; read from existing files too.
- `PdfRedactor.Redact` removes what lies in marked areas of an existing file from the file itself: glyphs leave their
  strings (text no one sees too, and text in forms), images in samples or sequential JPEG are blanked block by block
  with their masks and others removed whole, paths are cut at the area's edge, and annotations and form fields go with
  their values. `PdfRedactionPlan` marks areas by place, or every place a text is written (`Text`), and keeps the
  document information, bookmarks or attachments by name; everything else that could repeat removed words (XMP metadata,
  named destinations, signatures, the structure tree, earlier revisions, resources no content names) is absent. The new
  file is read back and checked before it is returned, and a page that cannot be read exactly fails the call.
  `PdfRedactionResult` reports what went from each area.
- Templates take `"heading"`, `"language"`, `"linkDescription"`, `"alt"`, `"decorative"` and `"rowHeader"`.
- The invoice sample makes an accessible invoice with `--accessible`: PDF/UA-1 and PDF/A-3a at once, with its credit
  transfer form tagged field by field.
- `THIRD-PARTY-NOTICES.md`, also in the package: the PDF417 codeword patterns come from ZXing and Barcode4J
  (Apache License 2.0), the sRGB profile from Compact ICC Profiles (CC0 1.0).

### Changed

- Binding a template takes about a third less time: a text looks no further once all its keys are read.

### Fixed

- A CID-keyed CFF font whose character ids are not its glyph numbers, as in many Chinese, Japanese and Korean fonts
  that were cut down from a larger one, was embedded whole, and viewers that follow the font's own table drew wrong
  characters or none. Such a font is now always embedded as a subset that numbers its glyphs in order.
- The Finvoice sample's payment QR code no longer covers the end of the message on the credit transfer form: the
  message wraps beside the code.

## [1.2.2] - 2026-12-22

The first 1.2 release; 1.2.0 and 1.2.1 were prepared but never published, and everything they hold is here.

The reader learns what received files hold (text across runs, annotations, page labels, destinations, page boxes and
what they could make a viewer do) and takes limits of the application's own; signatures can lock fields and say
whether later changes were allowed; form fields write any language; tables size columns to their content, line
numbers up, keep groups of rows together and stripe their rows; templates get themes with colours, sizes and font
roles, shared parts and a decimal separator from the data; a layout says why each page ended, where every element
landed and what is too wide; and the documentation gains a generated API reference and examples that are compiled
and run. Everything new is opt-in: a document or template that uses none of it is written byte for byte as by 1.1.0,
which a corpus of documents in the tests proves against the 1.1.0 source.

Before the release every part of the library was audited by the text of Ponytail's `ponytail-audit`. The audit found
63 problems, 19 of them serious; 60 are fixed and 3 were refused with a reason (an identifier made of the content
would change every file's bytes, `Table.Layout` is one job, and the test folders stay as they are). One of them is a
security hole in signature verification in 1.0.0 to 1.1.0 (see Security).

A few behaviours change on purpose: signing a field that an earlier signature locked fails instead of breaking that
signature; with `TrustedRoots` given, the time-stamping authority's root must be among them; NaN, infinity and null
are refused at the call; and what was wrong before is refused (a form nested more than 32 deep when filled, a lock of
more than 100 000 fields, a barcode module outside its symbol). See Changed.

### Added

- `PdfForm.FieldFont`: text fields, combo boxes and list boxes draw their values in a TrueType font, embedded once
  as a subset, instead of Helvetica's Western European characters, in new files, in opened files and in the
  appearances `PdfForm.Fill` appends. Created fields also type in it; a fill leaves a field's typing font as it was,
  so it stays within what form filling allows.
- `TrueTypeFont.MissingCharacters`, `FontFamily.Coverage` (`FontCoverage`) and `PdfDocument.FontUsage`
  (`PdfFontUsage`): which characters a font lacks, which a fallback family draws, and what each font of a document
  drew and lacked.
- `ImageBox.Fit = ImageFit.Cover` fills the box and cuts off the overflow; `ImageBox.Crop` (`ImageCrop`) cuts
  fractions off each side first. Templates take `"fit"` and `"crop"`.
- `Len.Auto` sizes a table column, or a `Row` cell, to its content, measured once over the whole table; `Len.Min`
  and `Len.Max` hold a share or an automatic width between limits.
- `TableColumn.DecimalSeparator` lines numbers up on ',' or '.' in the body, footer and opening rows.
- `Table.AddGroup` and `Table.EndGroup`: groups of rows whose header stays with the first row and is repeated (or a
  "continued" row) on the pages the group goes on to, and whose closing row, such as a subtotal, stays with the last.
- Templates: `"auto"`, `"minWidth"`, `"maxWidth"` and `"decimal"` on table columns, and `{"group": {...}}` rows.
- `TemplateTheme`: named colours and sizes a template uses as `"@name"` wherever a colour, a length or a number goes;
  a template may give defaults under `"theme"`, and `TemplateResources.Theme` overrides them for each brand or tenant.
- Template parts: an element kept once and used by name with `{"type": "part"}`, from the template's own `"parts"` or
  the application's `TemplateResources.AddPart`, with `"with"` for values of its own. A part that uses itself is
  refused, and parts count against the element limit.
- `FlowDocument.Diagnose` (`LayoutReport`, `PageReport`, `PageBreakStep`, `PageBreakKind`): each page's room and use,
  and why it ended: what split or moved, at which row or line, the height it needed and the room left.
- `PdfReaderOptions`: limits stricter than the reader's own, for a service that takes files from anywhere. It
  limits the bytes one stream and all streams together may decode to, the objects, the pages, the nesting and the
  characters of a page, and carries the password. `PdfReader.Open` and `PdfDocument.Open` take it. A file over a
  limit is refused with `InvalidDataException` that names the limit.
- `PdfDocument.Open(Stream)`.
- `PdfReader.SearchText` finds text the page draws in several pieces or wraps onto the next line, on one page or in the
  whole document, and gives each match a box for every line it touches. `PdfTextSearchOptions` ignores case and
  character forms (ligatures, full-width digits) and asks for whole words. `FindText` stays as it was.
- `PdfReader.GetTextLines`: a page's text as lines in reading order. `ExtractText(pageIndex, PdfBox)`: the text
  inside a rectangle of the page.
- `PdfReader.GetAnnotations`: a page's comments, marked text, links and form field places, with their text, author,
  date, colour, flags, the boxes they mark, the comment they reply to, and the address or place a link opens.
- `PdfReader.GetActiveContent`: a report of what a file could make a viewer do (scripts, programs to start, addresses,
  form submission, media, embedded files, XFA, data kept elsewhere), with the place and the trigger of each. Every
  object is looked at, names written with escapes are recognised, and a part that cannot be read makes the report
  incomplete instead of clean. Nothing is run.
- `PdfReader.GetPageLabels` ("iv", "A-1"), `GetNamedDestinations` (the places links name, with page and position) and
  `GetPageBoxes` (media, crop, bleed, trim and art box, with the standard's defaults).
- A file opened with `PdfDocument.Open` keeps its page labels and named destinations when it is saved. A page keeps
  its label when pages are moved or removed; a name whose page is removed goes with it.
- `PdfSignatureOptions.FieldLock`: a signature can lock all form fields, the named ones or all but the named
  (`PdfFieldLock.All`, `Only`, `AllExcept`; FieldMDP), also together with a certification. `PdfForm.Fill` already
  refused to change locked fields.
- `PdfSignatureInfo.LaterChanges` tells whether what was added to a file after a signature is allowed by its
  signatures: `None`, `Permitted`, `NotPermitted` or `Unknown`, with the reasons in `LaterChangeProblems`. Every
  update is compared with the version before it, object by object, against a list of what is allowed.
- Documentation: `docs/wiki/API-*.md`, an API reference of every public type and member generated from the code and
  kept in step with it by a test; wiki examples that are compiled and run by the tests; new pages on tables,
  diagnostics, reading files, the security model, a cookbook, concepts, performance, migrating from PDFsharp and
  MigraDoc, and a glossary.
- `Table.Stripes` (`RowStripes`): backgrounds that alternate over the body rows, counted by the row's place in the
  table so the colours hold across page breaks, and starting again in each group. Templates take `"stripes"`.
- `TemplateTheme.SetFont` and `"font": "@role"`: a theme maps a font role to a font the application supplies; a
  template's `"theme"` takes `"fonts"`. `TemplateTheme.Parse` and `ToJson` keep a theme as JSON, in the form of a
  template's `"theme"` block, with the same checks and messages.
- `"decimal": "{{separator}}"`: a column's decimal separator from the data, so one template serves languages that
  write `,` and `.`.
- `FlowDocument.Diagnose` reports where every element landed (`PageReport.Elements`: `ElementBox` with page area,
  depth, place and size) and what is wider than its room, in points (`PageReport.Overflows`: `LayoutOverflow`),
  including decimal numbers that had to wrap. It follows a page break through rows, boxes, keeps, lists and table
  cells, and tells of keeps given up (`PageBreakKind.KeepGivenUp`), lines moved by `MinLinesAtBreak`
  (`KeptLines`), and widows and orphans (`PageBreakStep.LeavesWidow`, `LeavesOrphan`).
- `FlowDocument.DiagnoseAll` reports on the sections of `RenderAll`, with page numbers over the whole document.
- `ImageBox.AspectRatio` and `ImageBox.Anchor` (`ImageAnchor`; `"aspectRatio"`, `"anchor"` in templates): a frame that
  keeps its shape in a column of any width, and which part of the picture it shows.
- A performance suite of six large layouts in the tests; `--perf` runs it alone at full size.
- `Arkki.Samples.Report`: an account statement of several pages from one template and a shared letterhead part, with
  groups, automatic and decimal columns, stripes, carried totals and two companies' themes.
- Documentation: the template format's version rule (it stays 1 while keys only add) and the release that first
  reads each key; striped rows, numbers that wrap and the separator from the data; font roles, a theme stored as
  data, and what a theme cannot change.
- `PdfVerificationOptions.ReaderOptions` and `PdfSignatureOptions.ReaderOptions` open the file with the application's
  password and limits, as `PdfReader.Open` does; the verifier opens every earlier version of the file with them too.
  Null keeps the built-in limits. An encrypted file still cannot be signed.

### Changed

- Links, form fields and barcodes refuse NaN and infinite numbers at the call, and barcodes refuse null, instead of
  writing them into the file.
- With `PdfVerificationOptions.TrustedRoots` given, include the time-stamping authority's root: a timestamp proves a
  time only when its authority chains to one of the roots.
- Positional records (`Color`, `TextStyle`, `TextSpan`, `FontFamily`, `Len`, `RowStyle`) document their parameters.
- `PdfSigner` refuses with `InvalidOperationException` to sign a field an earlier signature locked, and to sign a
  document certified with no changes allowed. It used to make a file whose earlier signature no longer stood.
  Document timestamps and validation data can still be added.
- A mistake inside a part names the place the part is used as well as the place inside it; the element-limit message
  names parts as well as repeats.
- The exception for something that cannot break and is taller than a page names the element, its height and the page.
- In a layout report, a table row that splits is `KeepGivenUp` instead of `Split`; the step after it names the cell.
- A long paragraph no longer reads its whole text at every page break: the words of a break note are made only by
  `Diagnose`, which cut the memory of a 1 000 000-character paragraph's layout by more than half.
- Each public type is in a file of its own, and the reader's form-field walk is a reader class of its own.
- Loading the cross-reference is a class of its own (`CrossReferenceLoader`), and so is the save pipeline
  (`DocumentSaver`): both internal, with the same behaviour and the same bytes.
- `CONTRIBUTING.md` says no library file is longer than 500 lines, and that a partial class divides one job by topic
  and never holds a second job. A test checks the line limit and the one-type-per-file rule, so CI fails on every push that breaks them.
- A form lock (FieldMDP or a field's `/Lock`) that names more than 100 000 fields is refused with
  `InvalidDataException` instead of being cut at 100 000; the verifier reports the later changes as `Unknown`.
- `BarcodeMatrix[x, y]` throws `ArgumentOutOfRangeException` for a column or row outside the symbol; a column past the
  right edge returned a module of the next row.
- `QrCode.Encode` refuses a text longer than 7 089 characters at once, with the same `ArgumentException`, instead of
  encoding it first.
- `HttpRevocationClient` treats an answer longer than 32 MB, or longer than the client's
  `MaxResponseContentBufferSize` when that is lower, as no answer, and tries the next address.

### Security

- **`PdfSignatureVerifier` accepted a forged file as intact, covering the whole document.** It checked only that the
  gap the `/ByteRange` leaves unsigned begins with `<` and ends with `>`. Anyone holding a signed file could widen the
  gap in a new signature dictionary and put new pages, that dictionary and a cross-reference inside it: the signed
  bytes did not change and the signed `startxref` pointed at the new cross-reference, so the file showed other
  content while `IsIntact` and `CoversWholeDocument` were true. The gap must now hold exactly the hex string of the
  signature's `/Contents` and nothing else. Versions 1.0.0 to 1.1.0 are affected; signing is not.
- With `PdfVerificationOptions.TrustedRoots` given, a timestamp counts as proof of time only when its authority
  chains to one of them. A timestamp from an authority anyone could make proved a time before a revocation, so a
  certificate revoked before the signing passed. A caller who gives only the signer's root no longer gets a proven
  time from another authority; a revocation after signing then counts as `Revoked`.
- One revocation answer that says revoked is enough: the first list or OCSP answer in the file used to decide, so an
  older "good" list could hide a revocation. A list that covers only part of the certificates (a delta list, one for
  authorities only, some reasons only, another part's address) no longer makes a certificate not on it `Good`.
- `PadesLevel.BaselineLTA` is reported only when the document timestamp covers the validation data.
- `LaterChanges` is `Unknown`, not `Permitted`, for an update that lists an object twice, which readers may take
  either way.
- Small hostile files no longer keep the verifier or a form fill busy: a field list that contains itself, a
  signature field with thousands of widgets, a lock that names many fields; at most 500 signatures of a file are
  checked, and the rest are reported as not intact, with the reason.
- Small crafted files can no longer keep the reader busy for minutes or fill the memory: overlapping objects, huge
  dictionaries, shared page and name tree nodes, shared streams, character maps, texts and form fields. A
  cross-reference of more than 10 000 000 objects is refused.
- Saving many attachments or dotted field names takes linear time; 40 000 attachments took 11 seconds.

### Fixed

- A damaged file that is rebuilt gives the newest version of its compressed objects, and the compressed objects of
  hybrid files are found.
- Text extraction follows the font's code length and character ranges longer than 256, and keeps the documented
  limit of 4 000 000 characters on a page.
- A number too large for an object number no longer ends in `OverflowException`.
- AES-128 files without `/Length`, and files with permissions written as an unsigned number, open with the right
  password.
- A title with control characters no longer stops saving with XMP metadata or PDF/A.
- Merged forms keep the fonts of every file, not only the first one's.
- A form whose fields nest more than 32 deep is refused when filled (`InvalidDataException`), so a lock deeper than
  that cannot go unseen.
- A repeated attachment name never gets a key already in use.
- Filling a form or signing a file whose trailer `/Size` is too small gave new objects the numbers of old ones, which
  replaced them (a page's content, for example). New objects now come after the highest number in the file.
- With `EncryptMetadata` off, the metadata stream was written encrypted while the file said it was plain, so readers
  got unreadable metadata.
- Text strings are read in PDFDocEncoding: dashes, quotes, the euro sign and some letters in titles, bookmarks and
  field values came out as control characters.
- Adding validation data to a store another program made dropped its `/VRI` entries. Validation data for an encrypted
  file is refused with `NotSupportedException`, as signing is, instead of being written unencrypted.
- An OCSP responder that does not know the certificate no longer counts as an answer, so the revocation list is
  asked for and the file reaches B-LT.
- A signature field keeps its object's generation; a new field cannot take the name of a field group; a signature box
  that is not a number is refused; a limit passed while reading validation data is reported.
- A stream with decoding parameters no image has (`/Columns 0`, a negative number) could hang the reader or fail
  with an undocumented exception, and an object stream claiming billions of objects could exhaust the memory. Both
  are treated as damage.
- A page break inside a cell of a `Row` made pagination add pages without end, so a template could hang `RenderTo`.
  The break now ends one page, as elsewhere. The bug was as old as rows that break.
- A coordinate of 1e36 or more, which the canvas takes as finite, made saving fail with `IndexOutOfRangeException`.
- A font whose glyph locations were out of order or past its glyph data loaded, and then made saving fail with
  `ArgumentOutOfRangeException` while it was subset. `TrueTypeFont.Load` refuses it with `InvalidDataException`.
- AES-256 files of revision 5 (Adobe's extension level 3 to PDF 1.7) open with their password; they were checked
  with revision 6's password hash and the right password was refused.
- A damaged encrypted file with object streams is rebuilt: the scan sets up decryption before it reads the streams.
- Files encrypted with RC4 or AES-128 (revisions 2 to 4) open with a password that has characters such as € or –,
  which the standard encodes in PDFDocEncoding; they were encoded as Latin-1 and the right password was refused.
- A certificate on hold is good again when a newer list or OCSP answer says so; a revocation for any other reason
  stays revoked.
- An OCSP answer from a delegated responder counts only if the responder's certificate was valid when the answer was
  made.
- When a file's document security store lists more than 2 000 certificates, lists or responses of one kind, the
  result's `Problem` says so, instead of the signature coming out unknown or untrusted with no reason.
- When two merged forms use one font name for different fonts, the later font gets a new name and its fields type in
  it; the first form's font was used for both.
- An incremental update, such as a visible signature's appearance, copies a chain of objects of any length; one
  deeper than 256 was refused.
- Search no longer slows down on pages with millions of matches, and drawing thousands of different images no
  longer compares every pair. QR codes and Data Matrix share one Reed-Solomon implementation; every symbol is module
  for module the same.

### Tests

- Fonts damaged anywhere, not only in their header, are loaded and used through layout, kerning, ligatures and the
  subset; damaged images that load are also drawn and saved, in PDF/A mode every second time.
- Traps for small hostile files in the reader, the writer and the verifier, each a file that hung, crashed or was
  misjudged before its fix.
- `--scenarios` measures six workloads (an invoice, a grouped table, a template, text extraction, merging, signing);
  the restructuring after the audit costs no more than 2 % in any of them.

## [1.1.0] - 2026-12-20

Tables that split and carry totals, text and font features, canvas paths, a PDF page as a graphic, form
flattening and fills of signed files, more of the reader, templates as data and more barcodes; and the fixes
found on the way and by moving a production application's documents to Arkki 1.0.0.

### Added

- Templates as data: `DocumentTemplate` reads a document layout from JSON (the page set-up, styles, header,
  footer and the element tree) and `Bind` fills it with `TemplateData` into the same `FlowDocument` code
  builds. Texts take `{{name}}` placeholders, a `"repeat"` entry is read for each item of a list (table rows,
  column children, list items), an element with `"when"` is present only when its value is, and `{{page}}`
  and `{{pages}}` work in the header and footer. A table's `"carriedForward"` and `"broughtForward"` rows
  show, between two pages, the values of the last repeated row before the break. Fonts, images, page graphics,
  styles and hyphenators are named in the template and supplied through `TemplateResources`, which also takes
  the page background and the overlays; a template never names a file. A link in a text is limited to
  `https`, `http`, `mailto` and `tel`. A template
  is untrusted input: mistakes fail with `InvalidDataException` and a JSON path, and size, nesting and
  repeats are bounded. `Validate` checks a template without data, and `DocumentTemplate.From` writes a tree
  built in code as a template.
- A table row taller than an empty page splits between the lines of its cells and continues on the next page
  under the repeated header. A row that fits on an empty page still moves there whole, as before.
- `Table.Footer` and `Table.Opening`: a row at the bottom and at the top of each page's part of a table, built
  from a `TablePart` that tells how many rows have started so far, for a total carried forward and brought
  forward. `FooterStyle` and `OpeningStyle` style them.
- `SpanRows`: a table cell that covers several rows (`RowSpan`), the mirror of `SpanColumns`. Rows joined by
  such a cell stay on one page, and a rule between them stops at the cell.
- Vertical alignment (`VAlign`: top, middle, bottom) of cells shorter than their row: `Table.VerticalAlign`,
  `RowStyle.VerticalAlign` for one row, and `Row.VerticalAlign`. The top stays the default.
- `FlowDocument.RenderAll` renders several flows as the sections of one document, each with its own page
  size, margins, header and footer, while `PageNumber` and `PageCount` run over all of them.
- `FlowDocument.Measure` paginates a flow without drawing it and returns a `FlowMeasure`: the page count, the
  height used on the last page and the room left on it.
- `TextBlock.SpaceBefore` and `SpaceAfter`: space between paragraphs in a `Column`, where the larger of two
  neighbours' spaces is used, not their sum.
- `FlowDocument.FooterGap` sets the space above the footer apart from `HeaderGap`; unset, it is `HeaderGap` as before.
- `PdfCanvas.Text`, `TextRight` and `TextCentered` take a `TextAnchor`, to place text by its top edge
  instead of its baseline.
- Paths on the canvas: `MoveTo`, `LineTo`, `CurveTo` and `ClosePath` build a path that `Fill`, `Stroke` or
  `FillAndStroke` paints. Shapes: `FillEllipse`, `StrokeEllipse`, `FillRoundedRect`, `StrokeRoundedRect`,
  `FillPolygon` and `StrokePolygon`. Stroke style: `SetDash`, `SetLineCap` (`LineCap`) and `SetLineJoin`
  (`LineJoin`).
- `Box.CornerRadius` rounds a box's background and border; the `Background` and `Border` modifiers take a radius.
- `PdfGraphic`: a page of an existing PDF as a vector graphic, for a letterhead or a logo kept as a PDF.
  `PdfGraphic.Load(pdf, pageIndex, password)` makes an immutable object that documents and threads share;
  `PdfCanvas.Graphic` draws it into a rectangle and `ImageBox` places it in the flow. It is shown as a viewer
  shows the page (rotation, crop box), and a document stores it once however many pages draw it. PDF/A-3b mode
  refuses it, as it refuses imported pages.
- `FlowDocument.PageBackground` draws on every page before its content, the mirror of `PageOverlay`.
- Interlaced PNG images are decoded; before, `PdfImage.Load` refused them with `NotSupportedException`.
- `TextStyle.Underline` and `Strikethrough`, placed and sized by the font's `post` and `OS/2` tables
  (`TrueTypeFont.UnderlinePosition`, `UnderlineThickness`, `StrikeoutPosition`, `StrikeoutThickness`), with
  sound values for a font that gives none.
- `TextStyle.Position`: superscript and subscript (`TextPosition`), smaller and moved off the baseline without
  changing the line's height.
- `TextSpan.Link`: a span of a paragraph that opens a URI, clickable over exactly its text on every line it
  wraps to.
- `TextBlock.TabStops`: a tab character moves to the next `TabStop`, left- or right-aligned (`TabAlign`), with
  an optional leader such as a row of dots. Without stops a tab is handled as before.
- `TextBlock.MinLinesAtBreak`: the fewest lines of a paragraph left at the bottom of a page and carried to the
  top of the next (widow and orphan control). The default, 1, is the behaviour so far.
- `TextStyle.Kerning` and `TextStyle.Ligatures`: pair kerning from the font's GPOS `kern` feature (both pair
  formats, extension lookups) or its `kern` table, and standard ligatures from the GSUB `liga` feature. A
  ligature keeps its letters in the ToUnicode map, so the text still searches and copies. Both are off by
  default, because they change where lines break; `PdfCanvas.Text` and `PdfFont.Width` never kern.
- `FontFamily.Fallbacks`: families to try, in order, for a character the family's own face lacks, in the same
  weight and slant. List markers use them too.
- `PdfDocument.ThrowOnMissingGlyph`: drawing a character no font has a glyph for throws an `ArgumentException`
  that names the character and the font, instead of drawing the font's empty box.
- **Barcodes**: `DataMatrix` (ECC 200 in the smallest square size that holds the text, and GS1 DataMatrix from
  an element string such as `(01)09506000134352(10)A1B2` with `Gs1 = true`), `Pdf417` (text, byte and numeric
  compaction; `ErrorCorrectionLevel` and `Columns` are chosen from the data unless set) and `Itf14` (a GTIN-14
  with its check digit and bearer bars). They draw and lay out like the other symbologies. CI reads every
  symbology back from a rendered page with zxing-cpp.
- The Finvoice sample prints a payment QR code on the credit transfer form: the EPC code for a SEPA credit
  transfer, placed and filled as Finance Finland's guideline says. The sample's output changes with it.
- `PdfForm.Flatten()` turns the fields of a form into ordinary page content and removes them, so a filled
  application goes on as a finished paper; `Flatten(names)` does it for the named fields. Signature fields
  stay unless named. A text or choice field without an appearance gets one first, and hidden fields are
  removed without being drawn.
- `PdfForm.Fill(pdf, fill)` fills the form of an existing file by appending an incremental update, so the
  signatures in the file stay valid: a contract certified with form filling allowed can be filled and
  signed by the next party. A certification that allows no changes and fields a signature has locked
  refuse with `InvalidOperationException`; encrypted files and XFA forms end in `NotSupportedException`.
- **Reading attachments**: `PdfReader.GetAttachments` lists a file's embedded files with their name, description,
  MIME type and relationship; `PdfAttachment.Data` decodes the bytes when first read.
- **Reading bookmarks**: `PdfReader.GetBookmarks` gives the outline as a tree of `PdfBookmarkInfo`: title, target
  page, position on it, and the bookmarks underneath. Named destinations and go-to actions are followed.
- **Text with positions**: `PdfReader.ExtractTextRuns` gives a page's text as runs (`PdfTextRun`) with their boxes
  in the canvas's coordinates, and `PdfReader.FindText` finds a string and returns its boxes, to place a
  signature field next to the words "Signature:", for example.
- `PdfAttachment.Relationship` (`PdfAttachmentRelationship`: source, data, alternative, supplement, unspecified)
  sets what an attached file is to the document. Unset, a file is written as before: data in PDF/A-3b, unspecified
  otherwise.
- **Custom XMP properties**: `PdfDocument.AddXmpSchema` adds a namespace and prefix, `PdfXmpSchema.Set` its text
  properties. In PDF/A-3b mode Arkki also writes the extension schema description PDF/A requires for them.
- A Factur-X / ZUGFeRD sample (`samples/Arkki.Samples.FacturX`): the sample invoice as a hybrid PDF/A-3 with
  Cross Industry Invoice XML inside, built on the two hooks above. veraPDF checks it in CI.

### Changed

- A JPEG is drawn the way its EXIF orientation says, as viewers show it, and `PdfImage.Width` and `Height`
  report the size as shown. Before, a photo taken with a phone held upright came out on its side. This changes
  the output for JPEG files whose orientation is not 1; the image data is still passed through untouched.
- Packing checks the public API of both packages against the last release with the .NET SDK's package
  validation, in CI and in the release workflow: a public member that went away or changed fails the build.
- Signing a file that has no identifier (`/ID`) gives it one made of the file's own bytes instead of random
  bytes, so signing such a file with a fixed time and key is repeatable.
- `PdfReader.ExtractText` also reads text inside form XObjects, and follows character spacing, word spacing and
  horizontal scaling when it works out where text ended.

### Fixed

- A PDF/A-3b document's XMP metadata was written with the platform's line ending, so the same document came out
  as different bytes on Windows than on Linux and macOS. It is now written with line feeds everywhere: files made
  on Linux and macOS are unchanged, files made on Windows change by those bytes.
- `PdfDocument.Open` dropped a file's attachments and bookmarks when it was saved. They are now carried over:
  listed in `Attachments` and `Outline`, and written with the pages. A bookmark keeps the way its destination fits
  the page, its colour, style and action; an attachment's stream is copied as stored. A bookmark whose page was
  removed is dropped, as a new one is.
- Content that was asked to stay whole but cannot fit on an empty page no longer ends in
  `InvalidOperationException`; the keeps are given up as a last resort, only as far as needed. A heading kept
  with a block that cannot share a page with it stays where it is and the block starts the next page. A
  `KeepTogether`, a `Row` or a table row taller than a page breaks where it can, starting where it is. Table
  rows kept with the next ones stay when together they are taller than a page. A paragraph whose
  `MinLinesAtBreak` no page can satisfy breaks anyway. Only what cannot break at all, such as an image, a
  `Custom` or one line of text taller than the page, still throws.
- `FlowDocument` leaves no empty page behind: a page that only white space fitted on, above something that
  needs a page of its own, is no longer made, and the space is dropped as at the bottom of a page.
- Content that filled a page and could leave nothing for `LastPageReserve` made `RenderTo` add pages without
  end. The content now keeps its page and the reserved area gets the next one.
- `Table.AddRow` and `SetHeader` with more texts than columns fail with `ArgumentException` instead of
  `IndexOutOfRangeException`, and a null cell fails when it is added.
- `KeepWithNext` looks past white space, such as a `Spacer`, to the next element with content, and the space
  moves to the next page with the kept element. Before, a heading followed by a spacer could still end a page.
- A kept element that can split now leaves only its last line to go on with the next element, instead of
  moving whole. What continues on the next page, after a split or when nothing fitted, still keeps with the
  next element; before, the wrapper was lost.
- Stamping a file that Arkki itself wrote: an image, a font, an opacity or a page graphic drawn on such a page
  got a resource name the page already used (`/AkI1` twice in one dictionary), so the page's own image or
  font, or the stamp's, was lost. The stamp's resource now takes a name that is free on that page. Stamps on
  pages without such a clash are written byte for byte as before.
- A file made of tens of thousands of objects that each reference the next ended the process with a stack
  overflow when it was read or its pages were imported; it now fails with `InvalidDataException`.
- A PNG whose header claims more pixels than its data can hold is refused before memory is allocated for it.
- Attachments whose names mix plain ASCII with other letters, such as `invoice.xml` and `liite ä.txt`, were
  listed in an order that is right by the keys' bytes but wrong as text, because the two kinds of name were
  written in different encodings; qpdf reported the name tree as unsorted and repaired it. When one name needs
  UTF-16, every key of the tree is now written in it. Files whose attachment names are all ASCII are unchanged.
- A long `Column` over many pages cost its length times its page count, because each page copied the children
  that were left: a hundred thousand page breaks took over twenty seconds and now take a tenth of one.

## [1.0.0] - 2026-12-08

The first stable release: PDF/A-3b for new documents, and fixes found by porting a production invoice
from another library to Arkki and by testing on macOS.

### Added

- `PdfCanvas.TextCentered` draws text centred on a point, next to `Text` and `TextRight`.
- `PdfDocument.PdfA3b` saves new invoices and reports with XMP metadata, an sRGB output intent,
  and optional associated XML data. CI validates example output with veraPDF.

### Changed

- A table header's `RowStyle` that sets no background or no rule below now keeps the table's
  `HeaderBackground` and `HeaderRule`; before, giving the header any style dropped both.

### Fixed

- Signature verification skips unreadable issuer candidates when building a revocation path,
  including certificates that macOS loads but cannot use.

## [1.0.0-rc.2] - 2026-11-24

Signatures grow from the baseline to the whole of PAdES: visible, long-term, and with keys held elsewhere.

### Added

- **Visible signatures**: `PdfSignatureOptions.Appearance` draws the signature on its page with a default
  description or your own text, an image, a border, an embedded font, or a canvas to draw on.
- **Signature fields**: `PdfPage.AddSignatureField` creates an empty signature field, and `PdfSigner` signs
  an existing empty field by its name, in Arkki's own forms and in other programs'.
- **Certification signatures**: `PdfSignatureOptions.Certification` (DocMDP) with the three permission levels.
- **External keys**: `IExternalSigner` and `PdfSigner.SignAsync(pdf, signer, …)` for smart cards, HSMs, key
  vaults and signing services; RSA (PKCS #1 v1.5) and ECDSA.
- **Long-term validation**: `PdfSigner.AddValidationDataAsync` stores certificates, OCSP responses and
  revocation lists in the document security store (PAdES B-LT), fetched through `IRevocationClient` /
  `HttpRevocationClient`; `PdfSigner.AddDocumentTimestampAsync` adds a document timestamp (B-LTA).
- **Verification**: revocation checking with the file's own data and, with `PdfSignatureVerifier.VerifyAsync`,
  fetched data; the levels `BaselineLT` and `BaselineLTA`; document timestamps; `IsVisible`,
  `Certification`, `IsDocumentTimestamp` and `Revocation` on `PdfSignatureInfo`.

### Changed

- `PdfSignatureOptions.FieldName` naming an existing empty signature field now signs that field; before, any
  existing field of the name was an error. A field of another kind, or one already signed, still is.
- `PdfSignatureVerifier.Verify` lists document timestamps too (`IsDocumentTimestamp`), and reports a
  signature whose certificate was revoked in `Revocation` and `Problem`.

### Known limits

- Not included in signing: RSA-PSS with external signers, signature policies, judging the freshness of
  revocation information, locking fields with a signature (FieldMDP), checking that changes after a
  certification stay within what it allows, and signing encrypted files.

## [1.0.0-rc.1] - 2026-11-24

The first release candidate. Arkki is a general-purpose PDF library for .NET 10 in pure managed code.

### Added

- **Creating documents**: a writer with deterministic output; a paginating layout engine (text blocks with
  mixed styles, left/right/centred/justified alignment, soft-hyphen and pluggable hyphenation, lists, tables
  with repeated headers, column spans, cell fills and borders, rows, columns, boxes, padding, keep-together,
  keep-with-next and page breaks); headers and footers with page numbers; an immediate-mode canvas.
- **Paper sizes**: A0–A7, B4, B5, C4–C6, DL, Letter, Legal, Tabloid, Executive, landscape and custom sizes.
- **Fonts**: TrueType embedding with subsetting; OpenType CFF fonts embedded whole; ToUnicode maps so text
  can be copied and searched.
- **Images**: PNG (with transparency as a soft mask) and JPEG, stored in the smallest lossless form and
  embedded once per document.
- **Barcodes**: Code 128, EAN-13 and QR code as vectors, with an extension point for other symbologies.
- **Reading**: cross-reference tables and streams, object streams, incremental updates, repair of damaged
  cross-references, text extraction, metadata, form fields, encrypted files (RC4 and AES, all standard
  security handler revisions).
- **Editing**: open a PDF and stamp over its pages, insert, remove, move and rotate pages, merge files,
  extract and split pages.
- **Forms**: read, fill and create text fields, check boxes, radio button groups, combo boxes and list boxes
  (single and multiple choice); fields are filled by name and get appearances that show in every viewer. A dotted
  name ("customer.name") is written as a field tree.
- **Links, bookmarks and attachments**: URL and in-document links, a nested outline, embedded files.
- **Encryption**: AES-256 (revision 6) with user and owner passwords and permissions.
- **Signing** (`Arkki.Pdf.Signing`): PAdES B-B and B-T signatures as incremental updates, RFC 3161
  timestamps through `ITimestampClient` / `HttpTimestampClient`, and a verifier for integrity, coverage,
  PAdES attributes, timestamps and the certificate chain.

### Security and robustness

- Damaged or hostile files end in `InvalidDataException`, `PdfPasswordException` or `NotSupportedException`;
  the reader is fuzz-tested with mutated files and hand-made traps (deep nesting, cycles, oversized counts,
  decompression bombs: a stream decoding past 256 MB is refused).
- Public methods validate their arguments.

### Known limits

- Not included: tagged PDF / PDF/UA, PDF/A, right-to-left and complex-script shaping, rendering to images,
  SVG, CFF font subsetting, visible signature appearances, long-term validation (PAdES B-LT/B-LTA),
  revocation checking, and signing with external devices or services.
- A `PdfDocument` or `PdfReader` is used by one thread at a time; fonts and images can be shared.

[1.4.1]: https://github.com/geezery/arkki/releases/tag/v1.4.1
[1.4.0]: https://github.com/geezery/arkki/releases/tag/v1.4.0
[1.3.1]: https://github.com/geezery/arkki/releases/tag/v1.3.1
[1.3.0]: https://github.com/geezery/arkki/releases/tag/v1.3.0
[1.2.2]: https://github.com/geezery/arkki/releases/tag/v1.2.2
[1.1.0]: https://github.com/geezery/arkki/releases/tag/v1.1.0
[1.0.0]: https://github.com/geezery/arkki/releases/tag/v1.0.0
[1.0.0-rc.2]: https://github.com/geezery/arkki/releases/tag/v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/geezery/arkki/releases/tag/v1.0.0-rc.1
