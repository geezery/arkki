using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Forms and signatures in PDF/A files: a new file with fields of every kind, filling it and signing it, and the
/// refusal of a fill or a signature that would end the conformance. veraPDF checks each result in the --pdfa run.
/// </summary>
internal static class PdfAUpdateTests
{
    private static readonly string FontFile = Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf");

    public static void Run(bool validate = false)
    {
        var pki = new TestPki();
        foreach (PdfAProfile profile in (PdfAProfile[])[PdfAProfile.A2b, PdfAProfile.A3u, PdfAProfile.A2a, PdfAProfile.A3a]) Life(profile, pki, validate);
        NewFiles();
        Fills();
        Signatures(pki);
        Tags(pki);
        Claims();
    }

    /// <summary>A form with a field of every kind.</summary>
    private static byte[] Form(PdfAProfile profile, bool withSignature = true)
    {
        var doc = new PdfDocument { PdfA = profile, Language = "en", Info = { Title = "Form", CreationDate = TestData.Date }, Form = { FieldFont = TestData.Regular } };
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Tag(PdfTag.P, () =>
        {
            page.Canvas.Text(font, 12, 40, 40, "Name");
            page.AddTextField("name", 40, 50, 200, 18, "Ada").Description = "Name";
            page.AddTextField("notes", 40, 80, 200, 50, multiline: true).Description = "Notes";
            page.AddCheckBox("agree", 40, 140, 12).Description = "Agree";
            page.AddRadioButton("way", "post", 40, 160, 12, selected: true).Description = "Way";
            page.AddRadioButton("way", "courier", 60, 160, 12);
            page.AddComboBox("land", 40, 180, 120, 18, ["Suomi", "Norge"]).Description = "Country";
            page.AddListBox("extras", 40, 210, 120, 40, ["Wrap", "Insurance"], multiSelect: true).Description = "Extras";
            if (withSignature) page.AddSignatureField("sign", 40, 300, 200, 50).Description = "Signature";
        });
        return doc.ToArray();
    }

    private static byte[] Fill(byte[] pdf) => PdfForm.Fill(pdf, form =>
    {
        form.FieldFont = TestData.Regular;
        form.SetValue("name", "Žofia Ångström");
        form.SetValue("notes", "One\nTwo");
        form.SetChecked("agree", true);
        form.SetValue("way", "courier");
        form.SetValue("land", "Norge");
        form.SetValues("extras", ["Insurance"]);
    });

    private static PdfSignatureAppearance Look(double y = 400) => new()
    {
        X = 40, Y = y, Width = 200, Height = 60, Border = true, Font = File.ReadAllBytes(FontFile), Image = File.ReadAllBytes(TestData.LogoPath),
    };

    private static void Life(PdfAProfile profile, TestPki pki, bool validate)
    {
        string name = PdfAWriter.Name(profile);
        byte[] form = Form(profile), filled = Fill(form);
        byte[] signed = PdfSigner.Sign(filled, pki.Signer, new PdfSignatureOptions
        {
            FieldName = "sign", Certification = PdfCertificationLevel.FormFilling, FieldLock = PdfFieldLock.Only("name"),
            Appearance = new PdfSignatureAppearance { Font = File.ReadAllBytes(FontFile) },
        });
        byte[] twice = PdfSigner.Sign(signed, pki.Signer, new PdfSignatureOptions { FieldName = "Second" });
        byte[] visible = PdfSigner.Sign(Form(profile, withSignature: false), pki.Signer, new PdfSignatureOptions { FieldName = "New", Appearance = Look() });
        foreach (var (what, pdf) in new[] { ("a form", form), ("a filled form", filled), ("a certified form", signed), ("a form signed twice", twice), ("a form with a new visible signature", visible) })
        {
            string text = Encoding.Latin1.GetString(pdf);
            Check($"{name}, {what}: no standard font", !text.Contains("/Helvetica") && !text.Contains("/ZapfDingbats"));
            Check($"{name}, {what}: no digest method beside a certification", !text.Contains("/DigestMethod"));
            Check($"{name}, {what}: every field has an appearance", Widgets(PdfReader.Open(pdf)).All(w => w.Get("AP") is not null && w.Get("F") is not null));
            External.QpdfClean($"{name}, {what}", pdf);
            if (validate) PdfA3bTests.Validate($"{name}, {what}", pdf, name[6..]);
        }
        Equal($"{name}: the values are read back", "Žofia Ångström|courier|Norge", string.Join('|', PdfReader.Open(twice).GetFormFields().Where(f => f.Name is "name" or "way" or "land").Select(f => f.Value)));
        Check($"{name}: both signatures are intact", PdfSignatureVerifier.Verify(twice) is { Count: 2 } all && all.All(s => s.IsIntact));
        Check($"{name}: the claim is still there", PdfAClaim.Read(PdfReader.Open(twice))?.Name == name);
    }

    private static IEnumerable<PdfDict> Widgets(PdfReader r) =>
        r.Resolve(r.Pages[0].Dict.Get("Annots")) is PdfArray a ? a.Items.Select(i => r.Resolve(i)).OfType<PdfDict>().Where(d => r.Resolve(d.Get("Subtype")) is PdfName { Decoded: "Widget" }) : [];

    private static void Refuses(string what, string reason, Action act)
    {
        string message = "";
        try { act(); }
        catch (InvalidOperationException e) { message = e.Message; }
        Check($"PDF/A: {what} is refused", message.Contains("PDF/A-") && message.Contains(reason), message);
    }

    private static void NewFiles()
    {
        PdfDocument Doc(PdfAProfile profile = PdfAProfile.A2b) => new() { PdfA = profile };
        Refuses("a new field in Helvetica", "FieldFont", () => { PdfDocument d = Doc(); d.AddPage().AddTextField("a", 1, 1, 90, 20); d.ToArray(); });
        Refuses("a field with a character the font lacks", "U+8ACB", () => { PdfDocument d = Doc(); d.Form.FieldFont = TestData.Regular; d.AddPage().AddTextField("a", 1, 1, 90, 20, "請"); d.ToArray(); });
        PdfDocument boxes = Doc();
        boxes.AddPage().AddCheckBox("a", 1, 1, 12, isChecked: true);
        Check("a form of check boxes needs no font", !Encoding.Latin1.GetString(boxes.ToArray()).Contains("/Type1"));
    }

    private static void Fills()
    {
        byte[] form = Form(PdfAProfile.A2b);
        Refuses("a fill in Helvetica", "Helvetica", () => PdfForm.Fill(form, f => f.SetValue("name", "Ada")));
        Refuses("a fill with a character the font lacks", "no glyph", () => PdfForm.Fill(form, f => { f.FieldFont = TestData.Regular; f.SetValue("name", "請"); }));
        byte[] allowed = PdfForm.Fill(form, f => { f.AllowBreakingPdfA = true; f.SetValue("name", "Ada"); });
        Check("PDF/A: a fill in Helvetica goes through when it is allowed", Encoding.Latin1.GetString(allowed).Contains("/Helvetica"));
        Check("PDF/A: buttons can be filled without a font", PdfForm.Fill(form, f => f.SetChecked("agree", true)).Length > form.Length);

        // A character that is no letter and has no glyph is drawn as the font's sign for a missing one, which PDF/A forbids.
        Refuses("a fill with a control character the font has no glyph for", "no glyph", () => PdfForm.Fill(form, f => { f.FieldFont = TestData.Regular; f.SetValue("name", "A\u0001B"); }));
        Refuses("a new field with such a character", "glyph", () => { var d = new PdfDocument { PdfA = PdfAProfile.A2b, Form = { FieldFont = TestData.Regular } }; d.AddPage().AddTextField("a", 1, 1, 90, 20, "A\u0001B"); d.ToArray(); });
        // A font that was given and never drawn with is not added to the file.
        byte[] ticked = PdfForm.Fill(form, f => { f.FieldFont = TestData.Regular; f.SetChecked("agree", true); });
        Check("PDF/A: a fill of buttons adds no font", !Encoding.Latin1.GetString(ticked, form.Length, ticked.Length - form.Length).Contains("/FontFile"));

        // Part 1, and a file whose output intent is for CMYK: made from an Arkki file by changing what it says of itself.
        Refuses("an embedded subset in part 1", "CIDSet", () => PdfForm.Fill(Edited(form, "<pdfaid:part>2", "<pdfaid:part>1"), f => { f.FieldFont = TestData.Regular; f.SetValue("name", "Ada"); }));
        PdfReader r = PdfReader.Open(form);
        var claim = PdfAClaim.Read(r)!;
        claim.Colors("a grey line", 1);
        claim.Colors("a red line", 3);
        Equal("grey and RGB are right with an RGB intent", 0, claim.Reasons.Count);
        claim.Colors("a cyan line", 4);
        Check("CMYK is not", claim.Reasons is [var only] && only.Contains("CMYK"));
    }

    /// <summary>
    /// The file with a colour profile that says it is for CMYK. The profile is stored as it is, in one block of a zlib
    /// stream, so four letters of its header are changed and the sum that ends the stream is counted again.
    /// </summary>
    private static byte[] WithIntentForCmyk(byte[] pdf)
    {
        byte[] copy = Edited(pdf, "mntrRGB XYZ ", "mntrCMYKXYZ ");
        int start = copy.AsSpan().IndexOf("mntrCMYKXYZ "u8) - 12, length = copy[start] << 24 | copy[start + 1] << 16 | copy[start + 2] << 8 | copy[start + 3];
        uint a = 1, b = 0;
        foreach (byte x in copy.AsSpan(start, length)) { a = (a + x) % 65521; b = (b + a) % 65521; }
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(copy.AsSpan(start + length), b << 16 | a);
        return copy;
    }

    /// <summary>The file with a text of the same length in the place of another.</summary>
    private static byte[] Edited(byte[] pdf, string from, string to)
    {
        byte[] copy = (byte[])pdf.Clone();
        int at = copy.AsSpan().IndexOf(Encoding.ASCII.GetBytes(from));
        Encoding.ASCII.GetBytes(to).CopyTo(copy, at);
        return copy;
    }

    private static void Signatures(TestPki pki)
    {
        byte[] form = Form(PdfAProfile.A3b);
        Refuses("a visible signature in Helvetica", "Helvetica", () => PdfSigner.Sign(form, pki.Signer, new PdfSignatureOptions { FieldName = "sign" }));
        Refuses("a signature with a character the font lacks", "every drawn glyph", () => PdfSigner.Sign(form, pki.Signer, new PdfSignatureOptions
            { FieldName = "sign", Appearance = new PdfSignatureAppearance { Text = "請", Font = File.ReadAllBytes(FontFile) } }));
        Check("PDF/A: a signature in Helvetica goes through when it is allowed", PdfSignatureVerifier.Verify(PdfSigner.Sign(form, pki.Signer,
            new PdfSignatureOptions { FieldName = "sign", AllowBreakingPdfA = true })).Single().IsIntact);
        // An output intent for CMYK: black text, which names no colour space, is as right there as with one for RGB.
        var plain = new PdfDocument { PdfA = PdfAProfile.A2b, Compression = System.IO.Compression.CompressionLevel.NoCompression, Language = "en", Info = { Title = "Paper", CreationDate = TestData.Date } };
        plain.AddPage();
        byte[] forPrint = WithIntentForCmyk(plain.ToArray());
        Equal("the file made for the test has an intent for CMYK", "PDF/A-2b", PdfAClaim.Read(PdfReader.Open(forPrint))?.Name);
        var words = new PdfSignatureAppearance { X = 40, Y = 400, Width = 200, Height = 60, Font = File.ReadAllBytes(FontFile) };
        string refused = "";
        try { PdfSigner.Sign(forPrint, pki.Signer, new PdfSignatureOptions { FieldName = "New", Appearance = words }); }
        catch (InvalidOperationException e) { refused = e.Message; }
        Equal("PDF/A: a signature of black text is right with an intent for CMYK", "", refused);
        Refuses("a signature with a picture in RGB under such an intent", "RGB", () => PdfSigner.Sign(forPrint, pki.Signer, new PdfSignatureOptions { FieldName = "New", Appearance = Look() }));
        // Level u: every glyph stands for a character, in parts 2 and 3 as in part 1.
        Refuses("a signature at level u with a glyph that stands for no character", "glyph", () => PdfSigner.Sign(Form(PdfAProfile.A3u), pki.Signer,
            new PdfSignatureOptions { FieldName = "sign", Appearance = new PdfSignatureAppearance { Text = "A\uFEFFB", Font = File.ReadAllBytes(FontFile) } }));
        // Part 1, with a drawing of SVG that has text: its font is a subset as any other, without the list part 1 wants.
        byte[] first = Edited(form, "<pdfaid:part>3", "<pdfaid:part>1");
        PdfGraphic letters = PdfGraphic.FromSvg("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"50\" height=\"20\"><text y=\"15\">Ok</text></svg>", new SvgOptions().AddFont("Sans", TestData.Regular));
        PdfGraphic shapes = PdfGraphic.FromSvg("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"50\" height=\"20\"><rect width=\"9\" height=\"9\"/></svg>");
        PdfSignatureOptions Drawn(PdfGraphic g) => new() { FieldName = "sign", Appearance = new PdfSignatureAppearance { Text = "", Draw = (_, canvas) => canvas.Graphic(g, 0, 0, 50, 20) } };
        Refuses("text of an SVG drawing in a signature of part 1", "CIDSet", () => PdfSigner.Sign(first, pki.Signer, Drawn(letters)));
        Check("PDF/A: shapes of an SVG drawing in a signature of part 1 are right", PdfSignatureVerifier.Verify(PdfSigner.Sign(first, pki.Signer, Drawn(shapes))).Single().IsIntact);
        // Level a, signed before: the tags are no longer touched, and the new box would not be in them.
        byte[] tagged = PdfSigner.Sign(Form(PdfAProfile.A2a), pki.Signer, new PdfSignatureOptions { FieldName = "First" });
        Refuses("a new visible field in a signed file of level a", "tags", () => PdfSigner.Sign(tagged, pki.Signer, new PdfSignatureOptions { FieldName = "New", Appearance = Look() }));
    }

    private static void Tags(TestPki pki)
    {
        byte[] signed = PdfSigner.Sign(Form(PdfAProfile.A2a, withSignature: false), pki.Signer, new PdfSignatureOptions { FieldName = "New", Appearance = Look() });
        PdfReader r = PdfReader.Open(signed);
        PdfDict widget = Widgets(r).Last(), root = (PdfDict)r.Resolve(r.Catalog!.Get("StructTreeRoot"))!;
        int key = ((PdfNumber)widget.Get("StructParent")!).IntValue;
        var numbers = NameTree.ReadNumbers(r, root.Get("ParentTree"));
        PdfDict? element = r.Resolve(numbers.Single(n => n.Key == key).Value) as PdfDict;
        Check("a new visible signature is tagged as a form field", r.Resolve(element?.Get("S")) is PdfName { Decoded: "Form" }
            && r.Resolve(element!.Get("K")) is PdfDict kid && kid.Get("Obj") is PdfRef obj && ReferenceEquals(r.Resolve(obj), widget)
            && r.Resolve(root.Get("ParentTreeNextKey")) is PdfNumber next && next.IntValue == key + 1);
        Check("and its parent lists it", r.Resolve(((PdfDict)r.Resolve(element!.Get("P"))!).Get("K")) is PdfArray kids && ReferenceEquals(r.Resolve(kids.Items[^1]), element));
    }

    private static void Claims()
    {
        PdfAClaim? Of(string xmp) => PdfAClaim.Read(PdfReader.Open(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R >>", HandMadePdf.Stream("/Type /Metadata /Subtype /XML", xmp))));
        const string head = "<x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'><rdf:Description xmlns:i='http://www.aiim.org/pdfa/ns/id/'";
        const string tail = "</rdf:RDF></x:xmpmeta>";
        Equal("a claim written as attributes", "PDF/A-1b", Of(head + " i:part='1' i:conformance='B'/>" + tail)?.Name);
        Equal("a claim of part 4, which has no level", "PDF/A-4", Of(head + "><i:part>4</i:part></rdf:Description>" + tail)?.Name);
        Check("no claim, a part that does not exist, and metadata that is no XML", Of(head + "/>" + tail) is null && Of(head + " i:part='9'/>" + tail) is null && Of("<x") is null);
        Equal("a claim as elements comes before one as attributes", "PDF/A-2U", Of(head + " i:part='1'><i:part> 2 </i:part><i:conformance>u</i:conformance></rdf:Description>" + tail)?.Name.ToUpperInvariant());
        // Read as a tree, elements nested by the hundred thousand ended the process when the part's text was asked for.
        string deep = head + "><i:part>" + string.Concat(Enumerable.Repeat("<a>", 200_000)) + "1" + string.Concat(Enumerable.Repeat("</a>", 200_000)) + "</i:part></rdf:Description>" + tail;
        Check("metadata nested without end claims nothing", Of(deep) is null);
    }
}
