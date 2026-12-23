# Glossary

The PDF words this wiki uses, explained for someone who has never read the
specification (ISO 32000).

**Annotation.** Something that sits on a page but is not part of its drawing:
a comment, a highlight, a link, a form field's box. Viewers can hide, move or
print annotations separately from the page.

**Appearance (stream).** The drawing a viewer shows for an annotation, such as
a form field with its value. Arkki writes one for every field it fills, so the
value shows the same in every viewer.

**Approval signature.** An ordinary signature: "I approve this". Compare
*certification*.

**Art box, bleed box, crop box, media box, trim box.** The five page boxes.
The *media box* is the whole sheet; the *crop box* what a viewer shows; the
*bleed box* where printing may run over for trimming; the *trim box* the
finished page after trimming; the *art box* the meaningful content. Unset
boxes default to the crop box, which defaults to the media box.

**B-B, B-T, B-LT, B-LTA.** The PAdES baseline levels: a basic signature, one
with a trusted timestamp, one with the validation data to check it later, and
one whose whole file is timestamped again so it stays checkable for decades.

**Certification (DocMDP).** A signature, the first in a file, that also says
which later changes are allowed: none, filling forms and signing, or also
commenting. Adobe Acrobat marks a certified document with a blue ribbon.

**Content stream.** The drawing instructions of a page: text, lines, images.
The canvas writes them.

**Cross-reference table (xref).** The index at the end of a PDF that says
where each object starts. A damaged one is rebuilt by scanning the file.
With `CompressObjects` it is a compressed stream, a *cross-reference stream*.

**Destination.** A place in a document: a page and a position on it. A
*named destination* has a name, so links from outside can point at
`#chapter-3`.

**Document timestamp.** A timestamp over the whole file, not over a signer's
signature, used for B-LTA.

**DSS (document security store).** Where a file keeps the certificates,
revocation lists and OCSP responses needed to check its signatures later.

**Embedded file (attachment).** A file kept inside the PDF, such as the XML
of an electronic invoice.

**FieldMDP (field lock).** A signature's statement that some form fields may
no longer change.

**Flattening.** Painting form fields into the page so they are no longer
fields: a filled form becomes a finished paper.

**Form XObject.** A piece of drawing defined once and placed anywhere, any
number of times: Arkki's page graphics and field appearances are these.

**Glyph.** The shape of a character in a font. A character a font has no glyph
for is drawn as the font's empty box (*.notdef*).

**Incremental update.** Changes appended after the existing bytes of a file,
with their own cross-reference section, so everything before stays as it was.
Signing and filling signed forms use them.

**Kerning.** Moving particular pairs of letters (such as "AV") closer
together, as the font designer specified.

**Ligature.** One glyph for several letters, such as "ﬁ". Text with ligatures
still searches and copies as its letters.

**Object.** The unit a PDF is made of: a number, a text, a list, a dictionary
or a stream, with a number of its own so other objects can refer to it.

**Object stream.** Many small objects compressed together (PDF 1.5). Arkki
reads them always and writes them when `CompressObjects` is set.

**OCSP, CRL.** The two ways to ask whether a certificate has been revoked: a
live answer from a responder (OCSP) or a published list (CRL).

**Outline.** The bookmarks panel: a tree of titles that jump to pages.

**PAdES.** The European standard for signatures in PDF (ETSI EN 319 142), one
of the signature formats the EU's eIDAS rules refer to.

**Page label.** The number a viewer shows for a page, such as "iv" or "A-1",
which can differ from its position in the file.

**PDF/A.** PDF for archiving: everything needed to show the file is inside it,
with no encryption and no dependence on outside resources. Arkki writes
PDF/A-2 and PDF/A-3, the latter with attachments such as an invoice's XML, at
level b (the pages look the same), u (the text can be read out as well) or a
(tagged too).

**PDF/UA.** The standard for accessible PDF (ISO 14289): tagged, with a title, a
language and descriptions of the pictures. Arkki writes PDF/UA-1. See
[[Accessibility]].

**Point.** The unit of length in PDF and in Arkki: 1/72 of an inch, about
0.353 mm.

**Revision.** The state of a file after one save or one incremental update. A
signature covers the revisions up to its own.

**Soft mask.** The transparency of an image, stored as a second, grey image.

**Subset (font).** A font program cut down to the glyphs a document uses,
which is what Arkki embeds for TrueType fonts, and for OpenType fonts with CFF
outlines when `SubsetCffFonts` or PDF/A is set.

**Tagged PDF.** A PDF that also says what each mark on its pages is, such as a
heading, a table cell or decoration, so that a screen reader can read it.

**ToUnicode map.** The table that turns a font's glyph numbers back into
letters, so text can be searched and copied.

**XFA.** An older, XML-based form technology that some PDF files carry instead
of, or beside, ordinary form fields. Arkki reads the ordinary fields.
`PdfForm.Fill` refuses an XFA form; a file opened with `PdfDocument.Open` is
saved with its ordinary fields only.

**XMP.** The XML metadata inside a PDF: title, author, dates, and for PDF/A
and Factur-X, the facts those standards require.
