# Forms

Arkki reads, fills and creates PDF form fields (AcroForm): text fields, check
boxes, radio buttons, combo boxes and list boxes. A filled field gets a new
appearance, so its value shows in every viewer, not only in the ones that redraw
fields themselves. A filled form can be flattened into a finished paper, and a
signed file can be filled without breaking its signatures.

<!-- contents -->
**On this page:** [Read the fields of any file](#read-the-fields-of-any-file) ·
[Fill a form](#fill-a-form) ·
[Flatten a form](#flatten-a-form) ·
[Fill a signed file](#fill-a-signed-file) ·
[Create fields](#create-fields) ·
[Forms in PDF/A](#forms-in-pdfa) ·
[Limits](#limits)

## Read the fields of any file

```csharp
foreach (PdfFormField f in PdfReader.Open(pdf).GetFormFields())
    Console.WriteLine($"{f.Name} ({f.Kind}) = {f.Value}");
```

A field is known by its full name, with parent names joined by dots:
`customer.email`.

| Property | What it tells you |
|---|---|
| `Name` | The full name |
| `Kind` | `Text`, `CheckBox`, `RadioButton`, `Choice`, `PushButton`, `Signature` or `Unknown` |
| `Value` | The text of a text field, the chosen option of a combo or list box, the chosen button of a radio group, `"Off"` for a check box that is not checked, `null` when there is none |
| `Values` | Every chosen option of a list box that allows several; otherwise `Value` alone |
| `IsChecked` | True for a check box or radio group that is on |
| `Options` | The choices of a combo or list box, or the values of a radio group's buttons |
| `IsComboBox` | True for a drop-down list, false for a list box |
| `IsEditable` | True for a combo box that also takes text that is not among its options |
| `IsMultiSelect` | True for a list box in which several options can be chosen |
| `ReadOnly` | True when the form does not let a user change the field |

## Fill a form

Open the file as a document, set values by field name, and save:

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("application.pdf"));

doc.Form.SetValue("customer.name", "Maija Meikäläinen");   // a text field
doc.Form.SetChecked("agree", true);                         // a check box
doc.Form.SetValue("delivery", "courier");                   // a radio group, by the button's value
doc.Form.SetValue("country", "Norge");                      // a combo or list box, by the option
doc.Form.SetValues("extras", ["Gift wrap", "Insurance"]);   // a list box that takes several

File.WriteAllBytes("filled.pdf", doc.ToArray());
```

- `SetValue` on a radio group takes one of the group's `Options`; `"Off"`
  chooses none.
- `SetValue` on a combo or list box takes one of its `Options`. An editable
  combo box (`IsEditable`) takes any text.
- `SetValues` chooses several options of a list box with `IsMultiSelect`, one
  option of any other combo or list box, and clears the choice when given
  none.
- Some forms store another value than the text the reader sees (the option
  shows "Suomi", the form stores "fi"). `Options` holds the visible texts.
  You can set either; the stored one is what ends up in `Value`.

To look before you fill, `doc.Form.Fields` lists the fields and
`doc.Form.Find(name)` returns one or `null`:

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("application.pdf"));
PdfFormField? country = doc.Form.Find("country");
if (country is { Kind: PdfFieldKind.Choice })
    Console.WriteLine(string.Join(", ", country.Options));
```

### When a value is refused

| You did | You get |
|---|---|
| Named a field the form does not have | `KeyNotFoundException` |
| Gave a radio group a value none of its buttons has | `ArgumentException`, naming the buttons |
| Gave a combo or list box a value that is not an option | `ArgumentException`, naming the options |
| Gave several values to a field that takes one | `InvalidOperationException` |
| Called `SetChecked` on something that is not a check box, or `SetValues` on something that is not a combo or list box | `InvalidOperationException` |
| Set a value on a push button or a signature field | `InvalidOperationException` |
| Filled a field that a signature has locked, with `PdfForm.Fill` | `InvalidOperationException`, naming the field and the signature |

## Flatten a form

Flattening turns the fields into ordinary page content: what each field shows
is painted into its page, and the field leaves the form. The saved file is a
finished paper with nothing to edit.

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("application.pdf"));
doc.Form.SetValue("customer.name", "Maija Meikäläinen");
doc.Form.SetChecked("agree", true);

doc.Form.Flatten();                                  // every field
File.WriteAllBytes("application-final.pdf", doc.ToArray());
```

`Flatten(names)` flattens the named fields and leaves the others as fields:

```csharp
var doc = PdfDocument.Open(File.ReadAllBytes("application.pdf"));
doc.Form.Flatten("customer.name", "agree");
```

- Fill first. A flattened field is gone from `doc.Form` at once, so setting it
  afterwards throws `KeyNotFoundException`. Fields added or imported after the
  call are not flattened.
- The fields are painted over the page's own content and over anything you drew
  on its canvas, as a viewer shows them.
- A field that is hidden, or shown only in print, is removed without being
  painted.
- A text field, combo box or list box without an appearance gets one first, in
  `Form.FieldFont`, or in Helvetica when none is set, as for a filled field. The same happens in a form that tells
  viewers to draw the values themselves (`/NeedAppearances`), because the
  appearances stored in such a file may be stale.
- **Signature fields stay** when you flatten everything: an empty one is still
  there to be signed afterwards. Name a signature field in `Flatten(names)` to
  flatten it too. That leaves its empty box on the page, or for a signed field
  the picture of the signature, which is then only a picture: saving an opened
  file writes a new file, and no signature made on the old one is valid in it.
- An unknown name throws `KeyNotFoundException` and flattens nothing.
- In an opened tagged file (see [[Accessibility]]) a flattened field stays readable
  to a screen reader. New fields of a document with `Tagged` set cannot be
  flattened: saving throws `InvalidOperationException`.
- In a file merged from several forms, a name flattens the field in every one
  of them.

## Fill a signed file

`PdfDocument.Open` followed by a save writes a new file, so every signature the
file had stops being valid. `PdfForm.Fill` appends the new values to the file
as an incremental update instead. The bytes the signatures cover stay as they
were, and the signatures stay valid:

```csharp
byte[] contract = File.ReadAllBytes("certified-contract.pdf");

byte[] filled = PdfForm.Fill(contract, form =>
{
    form.SetValue("buyer.name", "Maija Meikäläinen");
    form.SetChecked("agree", true);
    form.SetValue("delivery", "courier");
});

File.WriteAllBytes("filled-contract.pdf", filled);
```

This is how the next party fills a contract that its author certified with
`PdfCertificationLevel.FormFilling`, and then signs it in turn with
`PdfSigner` (see [[Encryption and Signing]]). Both signatures verify; the first
no longer covers the whole file, as after any later signature.

The action gets the file's form and uses `SetValue`, `SetChecked` and
`SetValues` as above. What the file's signatures forbid is refused when you set
the value, with `InvalidOperationException`:

| The file has | Refused |
|---|---|
| A certification that allows no changes (`PdfCertificationLevel.NoChanges`) | Every field |
| A signature that locked fields (FieldMDP, or a signed field's `/Lock`) | The locked fields; a lock that names a parent covers the fields under it |
| Any other signature, or none | Nothing |

- When the action sets nothing, `Fill` returns the bytes it was given.
- An encrypted file, and an XFA form, end in `NotSupportedException`.
- The update holds only the changed fields and their new appearances; an
  unsigned file can be filled this way too, when the rest of it must stay byte
  for byte as it was.
- A PDF/A file stays PDF/A: see [below](#forms-in-pdfa).
- Flattening rewrites pages, which an update cannot do: `Flatten` inside the
  action throws `InvalidOperationException`.
- Some validators classify what was appended after a signature. A change to a
  radio group touches its buttons, which are objects of their own, and
  pyHanko's default rules do not count that as form filling, whoever made the
  change. The signature itself stays intact.

## Create fields

There are two ways: as elements of the layout, which place the fields and their
labels for you, or at exact points of a page.

### Fields in the layout

<!-- snippet: forms-layout -->
```csharp
TextStyle small = body with { Size = 8, Bold = true };
var form = new Column(
    new TextField("customer.name") { Label = new TextBlock("Name", small) },
    new ComboBoxField("country", ["Finland", "Sweden"]) { Label = new TextBlock("Country", small) },
    new TextField("notes") { Label = new TextBlock("Notes", small), Lines = 4, MaxLength = 400 },
    // The buttons of a group share one description: what is asked, not what each button says.
    new RadioButtonField("plan", "basic") { Label = new TextBlock("Basic", body), Description = "Plan" },
    new RadioButtonField("plan", "pro") { Label = new TextBlock("Pro", body) },
    new CheckBoxField("terms") { Label = new TextBlock("I accept the terms of delivery", body) },
    new SignatureField("buyer") { Label = new TextBlock("Signature", small) })
{ Spacing = 8 };
new FlowDocument { Content = form }.RenderTo(doc);
```

`TextField`, `CheckBoxField`, `RadioButtonField`, `ComboBoxField`,
`ListBoxField` and `SignatureField` go wherever an element goes: a column, a
row, a box or the cell of a table.

- `Label` stands above the field, and beside a check box or a radio button. The
  two never part at a page break, and a screen reader reads them as one
  paragraph.
- The label is also what a screen reader says for the field; `Description` says
  something else. A field without a label, as in a table under a column heading,
  needs a `Description` in a PDF/UA document. So does a group of radio buttons.
- A field is as wide as there is room. Its height comes from `Lines` and
  `FontSize`, or from the options of a list box, unless you set `Height`.
- `Background` is a colour behind the field, for one that stands on a coloured
  box. The field's border stays as it is.
- A field exists once, so an element with a field cannot be drawn twice: not in
  the header or footer of a document of several pages, nor in the header of a
  table.
- In a JSON template they are elements too: see
  [form fields in templates](Templates#form-fields).

The rest of this section places fields by hand.

Fields are added to a page at a position in points from the page's top-left
corner. Each method returns the `PdfFormField`.

### Text fields and check boxes

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.AddTextField("customer.name", x: 50, y: 100, width: 200, height: 18);
page.AddTextField("notes", x: 50, y: 130, width: 300, height: 60,
    value: "Line 1\nLine 2", fontSize: 9, multiline: true);
page.AddTextField("code", x: 50, y: 200, width: 60, height: 18, maxLength: 6);
page.AddCheckBox("newsletter", x: 50, y: 230, size: 12, isChecked: true);
```

In a multiline field, a line longer than the field is wide wraps, also when the
field is filled later.

A font size of 0 sizes a text field's text to its box. A check box's value is
`"Yes"` when checked and `"Off"` when not.

### Radio buttons

Buttons added with the same group name form one field. The first button of a
name creates the group, and the buttons can lie on any pages of the document:

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.AddRadioButton("plan", "basic", x: 50, y: 100, size: 12, selected: true);
page.AddRadioButton("plan", "pro", x: 50, y: 120, size: 12);
PdfFormField plan = page.AddRadioButton("plan", "enterprise", x: 50, y: 140, size: 12);

Console.WriteLine(plan.Value);                       // basic
Console.WriteLine(string.Join(", ", plan.Options));  // basic, pro, enterprise
```

- A button's value is a plain name: ASCII letters, digits, `.`, `_` and `-`,
  and not `Off`. It is the value the form holds, not a label; draw the label
  next to the button yourself, or use a `RadioButtonField`.
- `label: "Basic"` after the size names a button for a screen reader, which says
  it after the group's `Description`. The words are not drawn, and they are
  written in a tagged document only (see [[Accessibility]]).
- A value appears once in a group.
- `readOnly: true` on any button locks the whole group.

### Combo boxes

A combo box is a drop-down list showing the chosen option:

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.AddComboBox("language", x: 50, y: 100, width: 120, height: 18,
    ["Suomi", "Svenska", "English"], value: "Suomi");
page.AddComboBox("title", x: 50, y: 130, width: 120, height: 18,
    ["Mr", "Ms"], value: "Dr", editable: true);
```

With `editable: true` the reader can also type text that is not an option, and
`value` can be such text.

### List boxes

A list box shows its options in a box. Make the box tall enough for them: a row
is 1.25 times the font size.

```csharp
var doc = new PdfDocument();
PdfPage page = doc.AddPage();

page.AddListBox("size", x: 50, y: 100, width: 120, height: 40, ["S", "M", "L"], value: "M");

page.AddListBox("days", x: 50, y: 160, width: 120, height: 40, ["Mon", "Tue", "Wed"], multiSelect: true);
doc.Form.SetValues("days", ["Mon", "Wed"]);
```

Options are distinct, and a `value` given at creation is one of them.

### Labels and borders

A created field draws its own thin grey border. One added to a page has no label:
draw it with the canvas. The [fields of the layout](#fields-in-the-layout) have one.

```csharp
var doc = new PdfDocument();
PdfFont font = doc.AddFont(File.ReadAllBytes("Inter-Regular.ttf"));
PdfPage page = doc.AddPage();

page.Canvas.Text(font, 10, 50, 96, "Email");
page.AddTextField("email", x: 50, y: 100, width: 200, height: 18);
```

### Descriptions for screen readers

`Description` is what a screen reader says for a field, and a viewer shows it
when the pointer rests on it. The fields of an opened file have it too, when
the file gives one, but there it cannot be changed: setting it throws
`InvalidOperationException`. An accessible form needs one for every field; see
[[Accessibility]].

```csharp
page.AddTextField("email", 50, 100, 200, 18).Description = "Your email address";
```

### Fields that must be filled

`Required` marks a field that must be filled before the form is sent. A screen
reader then says "required" with the field's name, which an asterisk in a label
does not do. Nothing is drawn for it, so say it in the label as well: a sign
that only sight or only hearing gets is half a sign. Layout fields have the
same property, a template the key `required`, and one button of a radio group
that has it makes the whole group required. A field of an opened file tells
what the file says.

```csharp
page.AddTextField("email", 50, 100, 200, 18).Required = true;
var name = new TextField("name") { Label = new TextBlock("Name (required)", body), Required = true };
```

### Field text in any language: a TrueType font

By default the appearance of a field is drawn in Helvetica with the WinAnsi
character set: Latin letters including å, ä, ö, é, ü, Š, Ž and the euro sign, but
not Ł, Č, Ř and most other Central European letters, nor Greek, Cyrillic or most
of the Sámi letters. Other characters are stored in the field's value but show as
`?` in the appearance. Give the form a TrueType font, and text fields, combo
boxes and list boxes draw their values in it:

<!-- snippet: forms-field-font -->
```csharp
doc.Form.FieldFont = regular;   // a TrueTypeFont; Helvetica when it is not set
PdfPage page = doc.AddPage();
page.AddTextField("signer", 72, 100, 240, 20, "Łukasz Żółkiewski");
```

The font is embedded once, as a subset of the glyphs the values use, so the
value looks the same in every viewer and in print. Fields created in the
document also name it as the font a person types in. A viewer that lets a
person type a letter the subset lacks draws that letter in a font of its own
choosing; fill the form again with Arkki to embed it.

Filling a file that is signed works the same way, inside the fill:

<!-- snippet: forms-fill-field-font -->
```csharp
byte[] filled = PdfForm.Fill(contract, form =>
{
    form.FieldFont = regular;
    form.SetValue("signer", "Šárka Dvořáková");
});
```

A fill draws the new appearances in the font and leaves the field's typing
font as the file had it, so the update holds nothing but values and their
appearances: what a certification that allows form filling permits. Check
boxes and radio buttons are not affected. A form without a `FieldFont` is
written exactly as before.

## Forms in PDF/A

A new PDF/A document can have form fields of every kind, and an existing PDF/A
file can be filled and stay PDF/A. PDF/A wants every font embedded, so both need
a `FieldFont` when a field shows text:

<!-- snippet: forms-pdfa -->
```csharp
var archive = new PdfDocument { PdfA = PdfAProfile.A2b, Form = { FieldFont = regular } };
archive.AddPage().AddTextField("signer", 72, 100, 240, 20);
byte[] archived = archive.ToArray();

byte[] stillPdfA = PdfForm.Fill(archived, form =>
{
    form.FieldFont = regular;   // without it: InvalidOperationException, which says why
    form.SetValue("signer", "Šárka Dvořáková");
});
```

A fill that would end the conformance is refused with
`InvalidOperationException`, and the message lists every reason: text in
Helvetica, a character the font does not have, colours the file's output intent
gives no meaning, or a font subset in PDF/A-1, where Arkki cannot write one.
Check boxes and radio buttons use the file's own appearances and need nothing.
Set `form.AllowBreakingPdfA = true` inside the action to fill all the same: the
file then still says it is PDF/A, and is not.

`PdfDocument.Open` and a save write a new file that makes no PDF/A claim. Use
`PdfForm.Fill` to keep it.

## Limits

- **Field text is Western European unless you give a font.** Without
  `Form.FieldFont`, appearances are drawn in Helvetica with the WinAnsi
  character set, as above. See [[Troubleshooting]].
- **Radio button values are plain ASCII names**, as above.
- **Not included:** push buttons, JavaScript actions, calculated fields and
  XFA forms. Push buttons are read (their `Kind` says so) but have no value to
  set. Field locks are obeyed when filling; a signature can create them, see
  [[Encryption and Signing]].
- **Signature fields** are read, and an empty one is created with
  `page.AddSignatureField(name, x, y, width, height)`: a framed box that marks
  where a signature goes. It has no value to set; it is signed by its name with
  the Arkki.Pdf.Signing package. See [[Encryption and Signing]].
