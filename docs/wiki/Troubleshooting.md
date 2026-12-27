# Troubleshooting

What goes wrong most often, what the message means, and what to do about it.

<!-- contents -->
**On this page:** [Exceptions and what they mean](#exceptions-and-what-they-mean) ·
[Threads](#threads) ·
[Text problems](#text-problems) ·
[Form problems](#form-problems) ·
[Signature problems](#signature-problems) ·
[Still stuck](#still-stuck)

## Exceptions and what they mean

Arkki fails early and says why. Bad arguments fail at once, and a file that
cannot be read fails with one of three exceptions, never with another one or a
hang.

| Exception | Meaning | What to do |
|---|---|---|
| `ArgumentException` and its kin (`ArgumentNullException`, `ArgumentOutOfRangeException`) | You passed something the method cannot use. The message names it. | Fix the call. |
| `InvalidDataException` | The file is not a PDF, or it is damaged beyond repair. | Get the file again; it is the file, not your code. |
| `PdfPasswordException` | The file is encrypted and the password does not open it. | Ask for the password, then pass it to `Open`. |
| `NotSupportedException` | The file, font or image uses a feature Arkki does not read. The message names the feature. | See the cases below. |
| `KeyNotFoundException` | A form has no field with the name you gave. | List `doc.Form.Fields` to see the names. |
| `InvalidOperationException` | The field is not of the kind the call is for, or a signature in the file has locked it; a PDF/A or PDF/UA document has something the standard does not allow; something that cannot break is taller than a page; or a redacted file did not pass its check. | See [[Forms]], [[Accessibility]], [[Diagnostics]] and [[Editing and Merging]]; the message says what is wrong. |

Catching the three reading failures apart:

```csharp
try
{
    PdfReader reader = PdfReader.Open(pdf, password);
    Console.WriteLine(reader.PageCount);
}
catch (PdfPasswordException) { Console.WriteLine("Wrong or missing password."); }
catch (InvalidDataException e) { Console.WriteLine($"Damaged file: {e.Message}"); }
catch (NotSupportedException e) { Console.WriteLine($"Not supported: {e.Message}"); }
```

### NotSupportedException cases you may meet

- **A font collection (.ttc).** Extract one font from the collection and load
  that.
- **An image that is neither PNG nor JPEG.** Convert it first.
- **A PDF encrypted with something other than the standard security handler**,
  such as a certificate.
- **Signing an encrypted PDF, or filling one with `PdfForm.Fill`.** Save it
  without encryption first.
- **Filling an XFA form with `PdfForm.Fill`.** The values would differ from the
  form's XML.
- **Redacting a page whose content is coded with a filter Arkki does not
  decode.** No file is returned.

### Hostile files

The reader is built for files you do not trust. A stream that decodes past
256 MB is refused. The test suite mutates every sample file thousands of times
and tries hand-made traps: deep nesting, reference cycles, huge counts and
lengths, and a decompression bomb.

## Threads

- Fonts (`TrueTypeFont`) and images (`PdfImage`) are immutable and safe to
  share across threads.
- A `PdfDocument` or a `PdfReader` is used by one thread at a time.
- Building many documents in parallel is fine: give each thread its own
  document and share the fonts and images.

```csharp
TrueTypeFont face = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
var results = new byte[100][];
Parallel.For(0, results.Length, i =>
{
    var doc = new PdfDocument();                 // one per thread
    PdfFont font = doc.AddFont(face);            // the parsed font is shared
    doc.AddPage().Canvas.Text(font, 12, 50, 50, $"Document {i}");
    results[i] = doc.ToArray();
});
```

## Text problems

**Italic text is not italic.**
Italic needs its own font file. Give the family one:
`new FontFamily(regular, bold, Italic: italic, BoldItalic: boldItalic)`.

**A letter is missing or shows as an empty box.**
The font has no glyph for it. Arkki uses only the fonts you gave and never falls
back to a system font. Give the family a fallback family that has the character
(`FontFamily.Fallbacks`, see [[Fonts Images Barcodes]]),
or set `doc.ThrowOnMissingGlyph = true` to get an exception that names the
character and the font instead of an empty box. Check with
`TrueTypeFont.HasGlyph`, and pick fonts that cover your text:

```csharp
TrueTypeFont face = TrueTypeFont.Load(File.ReadAllBytes("Inter-Regular.ttf"));
foreach (System.Text.Rune r in face.MissingCharacters("Łódź"))
    Console.WriteLine($"The font has no glyph for '{r}' (U+{r.Value:X4}).");
```

After a document is laid out, `doc.FontUsage` lists what each font drew and
the characters it lacked. See [[Diagnostics]].

**A table, heading or block jumps to the next page and leaves white space.**
Ask the layout why: `Console.WriteLine(flow.Diagnose())` names, for every
page, the element that moved, the room it needed and the room that was left.
See [[Diagnostics]].

**Arabic letters stand apart, or a page in Hebrew starts at the left.**
The font lacks the tables that join its letters, or
`FlowDocument.Direction` is not set; see
[[Right-to-left text|Right-to-Left-Text]]. Indic scripts are not supported.

**A tab in the text shows as an empty box.**
A paragraph handles tabs only when it has tab stops: set `TextBlock.TabStops`;
see [[Layout]].

**Lines break in other places after turning kerning on.**
Kerning and ligatures change the width of text. That is why they are off by
default; a document that must fit its pages as before leaves them off.

**Long words stick out or lines break badly.**
Put soft hyphens (U+00AD) in the text, or plug in your language's rules with
`IHyphenator`; see [[Layout]]. No hyphenation dictionaries ship with Arkki.

**An .otf font makes the file bigger than a .ttf.**
TrueType fonts are embedded as subsets of the glyphs used. OpenType fonts with
CFF outlines are subset as well since 1.4.0. One that is still embedded whole
has `doc.SubsetCffFonts = false` set, or outlines that Arkki cannot read.

**A tagged document is much bigger than an untagged one.**
Every paragraph and table cell has a tag of its own. Set
`doc.CompressObjects = true` to compress them; see [[Performance]].

## Form problems

**Text in a form field shows as question marks.**
Without a font of your own, the appearance Arkki draws for a field uses
Helvetica with the WinAnsi character set, which covers Western European text.
Other characters (Polish, Czech, Baltic, Greek, Cyrillic, Sámi and so on) are
kept in the field's value, so software that reads the form gets them right,
but they show as `?` on the page. Set `doc.Form.FieldFont` to a TrueType font
that has them, or `form.FieldFont` inside `PdfForm.Fill`; see [[Forms]].

**`SetValue` throws on a combo box.**
The value is not one of the field's `Options`, and the combo box is not
editable. Print `field.Options` to see what it takes.

**A radio button's value is refused when creating it.**
Values are plain names: ASCII letters, digits, `.`, `_` and `-`, and not `Off`.
Put the human-readable label next to the button as text.

**The signatures are broken after filling a signed form.**
`PdfDocument.Open` and a save write a new file. Fill a signed file with
`PdfForm.Fill`, which appends to it; see [[Forms]].

**A created field has no label.**
Fields draw their box only. Draw the label with the canvas; see [[Forms]].

## Signature problems

**The viewer says the signature is valid but not trusted.**
The viewer trusts certificates from CAs on its own lists (for Adobe, the AATL
or EU trusted lists). A certificate you issued yourself gives a valid but
untrusted signature.

**Signing a second time throws.**
The field name `Signature1` is taken by the first signature. Set
`PdfSignatureOptions.FieldName` to another name, or to the name of an empty
signature field the document has.

**A visible signature throws "needs a box".**
A new signature field has no size of its own: give the appearance a `Width`
and a `Height`. Only an existing signature field brings its own box.

**The text of a visible signature shows `?`.**
Without a font the text is drawn in Helvetica, which covers Western European
characters only. Set `PdfSignatureAppearance.Font` to a font file that has the
characters.

**The external signer is refused.**
"Not its certificate's signature of the hash" means the value does not verify
with the certificate: the key belongs to another certificate, or an RSA key
signed with other padding than PKCS #1 v1.5.

**Adding validation data throws.**
The message names the certificate. Either its issuer's certificate is not in
the file (pass intermediates and roots in `certificates`), or neither an OCSP
response nor a revocation list could be had for it.

**`Revocation` is `NotChecked` or `Unknown`.**
`NotChecked`: the file carries no revocation information; use `VerifyAsync`
with a revocation client, or add validation data to the file. `Unknown`: no
answer was found for some certificate, or the chain does not reach a root; pass
the missing issuer certificates.

## Still stuck

[Open an issue](https://github.com/geezery/arkki/issues) with the smallest code
that shows the problem, and the file if you can share it. Please do not attach
files that hold personal or confidential data.
