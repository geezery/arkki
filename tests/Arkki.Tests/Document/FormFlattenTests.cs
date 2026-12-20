using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Flattening: fields become page content and leave the form, in this producer's files and in others'.</summary>
internal static class FormFlattenTests
{
    public static void Run()
    {
        CreatedFields();
        ImportedFields();
        NamedFields();
        HiddenAndBare();
        SignatureFields();
        MergedCopies();
        BadFiles();
    }

    /// <summary>An application with one field of each kind, filled.</summary>
    internal static PdfDocument Application()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 14, 72, 50, "Hakemus");
        page.AddTextField("applicant.name", 72, 72, 200, 18, "Maija Meikäläinen");
        page.AddTextField("applicant.email", 72, 100, 200, 18);
        page.AddCheckBox("agree", 72, 130, 12, isChecked: true);
        page.AddCheckBox("newsletter", 72, 150, 12);
        page.AddRadioButton("delivery", "post", 72, 170, 12, selected: true);
        page.AddRadioButton("delivery", "courier", 92, 170, 12);
        page.AddComboBox("country", 72, 190, 120, 18, ["Suomi", "Norge"], value: "Norge");
        page.AddListBox("extras", 72, 215, 120, 40, ["Gift wrap", "Insurance", "Express"], multiSelect: true);
        PdfPage second = doc.AddPage();
        second.AddRadioButton("delivery", "pickup", 72, 72, 12);
        second.AddTextField("notes", 72, 100, 300, 60, "Rivi 1\nRivi 2", multiline: true);
        return doc;
    }

    private static void CreatedFields()
    {
        PdfDocument doc = Application();
        doc.Form.SetValues("extras", ["Insurance"]);
        byte[] asForm = doc.ToArray();
        doc.Form.Flatten();
        Equal("flattened fields leave the form at once", 0, doc.Form.Fields.Count);
        Throws<KeyNotFoundException>("a flattened field cannot be filled", () => doc.Form.SetValue("applicant.email", "x"));
        byte[] flat = doc.ToArray();
        External.QpdfClean("flattened new form", flat);

        PdfReader reader = PdfReader.Open(flat);
        Equal("no fields are left", 0, reader.GetFormFields().Count);
        Check("the form itself is gone", reader.AcroForm is null);
        Check("no annotations are left", reader.Pages.All(p => p.Dict.Get("Annots") is null));
        string first = Painted(reader, 0), second = Painted(reader, 1);
        Check("the text field's value is page content", first.Contains("(Maija Meik\u00E4l\u00E4inen) Tj"), first);
        Check("the combo box shows its choice", first.Contains("(Norge) Tj"));
        Check("the list box shows its options", first.Contains("(Gift wrap) Tj") && first.Contains("(Insurance) Tj"));
        Check("the checked box keeps its tick and the unchecked has none", Count(first, "(4) Tj") == 1, Count(first, "(4) Tj").ToString());
        Check("the multiline field is on its own page", second.Contains("(Rivi 1) Tj") && second.Contains("(Rivi 2) Tj") && !first.Contains("(Rivi 1)"));
        Check("the page's own drawing is kept under the fields", reader.ExtractText(0).Contains("Hakemus"));
        // Eight widgets on the first page: two text fields, two check boxes, two radio buttons, the combo and the list.
        Equal("every field of the first page is painted once", 8, Count(PageContent(reader, 0), " Do Q"));
        Equal("and both of the second", 2, Count(PageContent(reader, 1), " Do Q"));
        Check("a field is painted at its box", PageContent(reader, 0).Contains("q 1 0 0 1 72 751.8898 cm /AkW1 Do Q"), PageContent(reader, 0));

        Check("flattening is repeatable: the same bytes again", flat.AsSpan().SequenceEqual(doc.ToArray()));
        Check("the unflattened file still had its fields", PdfReader.Open(asForm).GetFormFields().Count == 8);

        string? text = External.PopplerText(flat);
        if (text is not null) Check("poppler reads the flattened values as text", text.Contains("Maija Meikäläinen") && text.Contains("Norge") && text.Contains("Rivi 2"), text);
        string? py = External.PyPdf(flat, "r = pypdf.PdfReader(sys.argv[1])\nprint(len(r.get_fields() or {}), sum(len(p.get('/Annots', [])) for p in r.pages))");
        if (py is not null) Equal("pypdf finds no fields and no annotations", "0 0", py.Trim());

        // A field added after flattening is a field again, also under a name that was flattened.
        PdfDocument again = Application();
        again.Form.Flatten();
        again.Pages[0].AddTextField("applicant.name", 300, 72, 100, 18, "uusi");
        again.Pages[0].AddRadioButton("delivery", "drone", 300, 100, 12);
        Equal("fields added after flattening stay fields", "applicant.name,delivery", string.Join(",", PdfReader.Open(again.ToArray()).GetFormFields().Select(f => f.Name)));

        // A stamp that leaves a graphics state behind does not reach the fields.
        PdfDocument stamped = Application();
        stamped.Pages[0].Canvas.Save();
        stamped.Pages[0].Canvas.SetOpacity(0.1);
        stamped.Form.Flatten();
        string ops = PageContent(PdfReader.Open(stamped.ToArray()), 0);
        Check("the page's drawing is closed before the fields are painted", ops.StartsWith("q\n") && ops.IndexOf("\nQ\n", StringComparison.Ordinal) < ops.IndexOf(" Do Q", StringComparison.Ordinal), ops);
    }

    private static void ImportedFields()
    {
        // Another producer's form: filled here, then flattened in the same go.
        PdfDocument doc = PdfDocument.Open(TestData.Pdf("form-pypdf"));
        doc.Form.SetValue("name", "Uusi nimi");
        doc.Form.SetValue("customer.email", "a@b.fi");
        doc.Form.SetChecked("agree", true);
        doc.Form.Flatten();
        byte[] flat = doc.ToArray();
        External.QpdfClean("flattened pypdf form", flat);
        PdfReader reader = PdfReader.Open(flat);
        Equal("imported form: no fields are left", 0, reader.GetFormFields().Count);
        Check("imported form: the form and the widgets are gone", reader.AcroForm is null && reader.Pages[0].Dict.Get("Annots") is null);
        string painted = Painted(reader, 0);
        Check("imported form: the filled values are page content", painted.Contains("(Uusi nimi) Tj") && painted.Contains("(a@b.fi) Tj"), painted);
        string? text = External.PopplerText(flat);
        if (text is not null) Check("poppler reads the flattened pypdf form", text.Contains("Uusi nimi") && text.Contains("a@b.fi"), text);

        // A form saved by Arkki and opened again: its own appearances are painted, none is made anew.
        byte[] saved = Application().ToArray();
        PdfDocument reopened = PdfDocument.Open(saved);
        reopened.Form.SetValue("delivery", "pickup");
        reopened.Pages[0].Canvas.Line(0, 0, 20, 20);
        reopened.Form.Flatten();
        byte[] reflat = reopened.ToArray();
        External.QpdfClean("flattened reopened form", reflat);
        PdfReader again = PdfReader.Open(reflat);
        Equal("reopened form: no fields are left", 0, again.GetFormFields().Count);
        string first = Painted(again, 0);
        Check("reopened form: the stored appearances are painted", first.Contains("(Maija Meik\u00E4l\u00E4inen) Tj") && first.Contains("(Norge) Tj"), first);
        Check("reopened form: the stamp is still there", PageContent(again, 0).Contains(" l"));
        // The chosen radio button moved to the second page: its dot (a filled circle) is painted there and not on the first.
        Check("reopened form: the chosen radio button shows on its page", Painted(again, 1).Contains("f Q") && !first.Contains("f Q"), Painted(again, 1));
        Equal("reopened form: every widget of the first page is painted once", 8, Count(PageContent(again, 0), " Do Q"));
        string? reText = External.PopplerText(reflat);
        if (reText is not null) Check("poppler reads the reopened, flattened form", reText.Contains("Maija Meikäläinen") && reText.Contains("Rivi 2"), reText);

        // A page imported twice shows its fields on both copies.
        PdfReader source = PdfReader.Open(saved);
        var twice = new PdfDocument();
        twice.ImportPage(source, 1);
        twice.ImportPage(source, 1);
        twice.Form.Flatten();
        PdfReader both = PdfReader.Open(twice.ToArray());
        Check("a page imported twice is flattened twice", Painted(both, 0).Contains("(Rivi 1) Tj") && Painted(both, 1).Contains("(Rivi 1) Tj") && both.GetFormFields().Count == 0);
    }

    private static void NamedFields()
    {
        PdfDocument doc = Application();
        Throws<KeyNotFoundException>("an unknown name is refused", () => doc.Form.Flatten("agree", "nope"));
        Equal("and nothing was flattened", 8, doc.Form.Fields.Count);
        Throws<ArgumentException>("a null name is refused", () => doc.Form.Flatten("agree", null!));
        Throws<ArgumentNullException>("null names are refused", () => doc.Form.Flatten(null!));
        doc.Form.Flatten("applicant.name", "delivery", "applicant.name");
        byte[] partly = doc.ToArray();
        External.QpdfClean("partly flattened form", partly);
        PdfReader reader = PdfReader.Open(partly);
        Equal("the other fields stay", "applicant.email,agree,newsletter,country,extras,notes", string.Join(",", reader.GetFormFields().Select(f => f.Name)));
        Check("the named ones are painted", Painted(reader, 0).Contains("(Maija Meik\u00E4l\u00E4inen) Tj") && Count(PageContent(reader, 0), " Do Q") == 3);

        // The rest in a second round, on the file of the first: names of painted forms do not collide.
        PdfDocument rest = PdfDocument.Open(partly);
        rest.Form.SetValue("applicant.email", "maija@example.com");
        rest.Form.Flatten("applicant.email");
        byte[] more = rest.ToArray();
        PdfReader second = PdfReader.Open(more);
        Equal("second round: one more field is gone", "agree,newsletter,country,extras,notes", string.Join(",", second.GetFormFields().Select(f => f.Name)));
        var names = XObjectNames(second, 0);
        Check("second round: the painted forms have names of their own", names.Count == 5 && names.Distinct().Count() == 5, string.Join(" ", names));
        Check("second round: both rounds show", Painted(second, 0).Contains("(maija@example.com) Tj") && Painted(second, 0).Contains("(Maija Meik\u00E4l\u00E4inen) Tj"));
        External.QpdfClean("flattened in two rounds", more);

        // A field under a parent: the parent goes with its last field and stays while it has one.
        PdfDocument theirs = PdfDocument.Open(TestData.Pdf("form-pypdf"));
        theirs.Form.Flatten("customer.email");
        byte[] child = theirs.ToArray();
        Equal("flattening a child leaves the fields beside its parent", "name,agree", string.Join(",", PdfReader.Open(child).GetFormFields().Select(f => f.Name)));
        Check("the emptied parent is not written", !Encoding.Latin1.GetString(child).Contains("(customer)"));
        External.QpdfClean("pypdf form without the child field", child);
        PdfDocument keep = PdfDocument.Open(asTwoChildren());
        keep.Form.Flatten("customer.email");
        Equal("a parent keeps its other field", "customer.name", string.Join(",", PdfReader.Open(keep.ToArray()).GetFormFields().Select(f => f.Name)));

        static byte[] asTwoChildren()
        {
            var d = new PdfDocument();
            PdfPage p = d.AddPage();
            p.AddTextField("customer.name", 72, 72, 200, 18, "A");
            p.AddTextField("customer.email", 72, 100, 200, 18, "B");
            return d.ToArray();
        }
    }

    private static void HiddenAndBare()
    {
        var doc = new PdfDocument();
        PdfPage page = doc.AddPage();
        page.AddTextField("shown", 72, 72, 200, 18, "Shown value");
        page.AddTextField("hidden", 72, 100, 200, 18, "Hidden value");
        page.AddTextField("noview", 72, 130, 200, 18, "Print only value");
        page.AddTextField("bare", 72, 160, 200, 18, "Bare value");
        page.AddCheckBox("barebox", 72, 190, 12, isChecked: true);
        string raw = Encoding.Latin1.GetString(doc.ToArray());

        // The same file with two fields hidden and two without appearances; every edit keeps the length, so offsets hold.
        raw = SetFlags(raw, "Hidden value", "/F 2 ");      // Hidden
        raw = SetFlags(raw, "Print only value", "/F 32");  // NoView
        raw = Blank(raw, "Bare value");
        raw = BlankBox(raw);
        byte[] pdf = Encoding.Latin1.GetBytes(raw);
        Equal("the edited file still reads", 5, PdfReader.Open(pdf).GetFormFields().Count);

        PdfDocument open = PdfDocument.Open(pdf);
        open.Form.Flatten();
        byte[] flat = open.ToArray();
        External.QpdfClean("flattened form with hidden and bare fields", flat);
        PdfReader reader = PdfReader.Open(flat);
        string painted = Painted(reader, 0);
        Equal("hidden form: no fields are left", 0, reader.GetFormFields().Count);
        Check("a shown field is painted", painted.Contains("(Shown value) Tj"));
        Check("hidden fields are not painted", !painted.Contains("Hidden value") && !painted.Contains("Print only value"), painted);
        Check("a text field without an appearance gets one", painted.Contains("(Bare value) Tj"), painted);
        Check("a check box without an appearance gets its tick", painted.Contains("(4) Tj"), painted);
        Equal("three fields are painted", 3, Count(PageContent(reader, 0), " Do Q"));

        // /NeedAppearances: the stored appearance may be stale, so the value is drawn anew.
        string stale = Encoding.Latin1.GetString(Application().ToArray());
        stale = stale.Replace("(Maija Meik\u00E4l\u00E4inen) Tj", "(Stale appearance!) Tj").Replace("/DA (/Helv 0 Tf 0 g) >>", "/NeedAppearances true>>");
        Check("the stale file was made", stale.Contains("/NeedAppearances true") && stale.Contains("Stale appearance!"));
        PdfDocument needs = PdfDocument.Open(Encoding.Latin1.GetBytes(stale));
        needs.Form.Flatten();
        string fresh = Painted(PdfReader.Open(needs.ToArray()), 0);
        Check("a form that needs appearances is drawn from its values", fresh.Contains("(Maija Meik\u00E4l\u00E4inen) Tj") && !fresh.Contains("Stale appearance!"), fresh);

        // An appearance with a box and a matrix of its own is scaled and moved into the field's rectangle.
        string odd = Encoding.Latin1.GetString(OneField().ToArray());
        Check("the plain appearance is found", odd.Contains("/BBox [0 0 200 20] /Resources"));
        odd = odd.Replace("/BBox [0 0 200 20] /Resources", "/BBox [0 0 100 10] /Resources");
        PdfDocument scaled = PdfDocument.Open(Encoding.Latin1.GetBytes(odd));
        scaled.Form.Flatten();
        string scaledOps = PageContent(PdfReader.Open(scaled.ToArray()), 0);
        Check("an appearance half the size of its field is painted at twice its size", scaledOps.Contains("q 2 0 0 2 72 749.8898 cm /AkW1 Do Q"), scaledOps);

        static PdfDocument OneField()
        {
            var d = new PdfDocument();
            d.AddPage().AddTextField("one", 72, 72, 200, 20, "One");
            return d;
        }
    }

    /// <summary>Sets the annotation flags of the text field with this value, written as "/F 4 ", to five other characters.</summary>
    private static string SetFlags(string raw, string value, string flags)
    {
        int f = raw.IndexOf("/F 4 ", raw.IndexOf(HexOf(value), StringComparison.Ordinal), StringComparison.Ordinal);
        return raw[..f] + flags + raw[(f + 5)..];
    }

    /// <summary>Takes the appearance away from the text field with this value.</summary>
    private static string Blank(string raw, string value)
    {
        int at = raw.IndexOf(HexOf(value), StringComparison.Ordinal);
        Match ap = new Regex(@"/AP << /N \d+ 0 R >>").Match(raw, at);
        return raw[..ap.Index] + new string(' ', ap.Length) + raw[(ap.Index + ap.Length)..];
    }

    /// <summary>Takes both appearances away from the (only) check box.</summary>
    private static string BlankBox(string raw)
    {
        Match ap = Regex.Match(raw, @"/AP << /N << /Yes \d+ 0 R /Off \d+ 0 R >> >>");
        return raw[..ap.Index] + new string(' ', ap.Length) + raw[(ap.Index + ap.Length)..];
    }

    private static string HexOf(string value) => "/V <" + Convert.ToHexString(Encoding.ASCII.GetBytes(value)) + ">";

    private static void SignatureFields()
    {
        PdfDocument doc = Application();
        doc.Pages[0].AddSignatureField("approval", 72, 300, 200, 50);
        doc.Form.Flatten();
        Equal("flattening everything leaves the signature field", "approval", string.Join(",", doc.Form.Fields.Select(f => f.Name)));
        byte[] flat = doc.ToArray();
        External.QpdfClean("flattened form with a signature field", flat);
        var left = PdfReader.Open(flat).GetFormFields();
        Check("the signature field is still a field to sign", left.Count == 1 && left[0].Kind == PdfFieldKind.Signature);

        doc.Form.Flatten("approval");
        PdfReader reader = PdfReader.Open(doc.ToArray());
        Check("a signature field named is flattened too", reader.GetFormFields().Count == 0 && reader.AcroForm is null);
        Equal("its empty box is painted with the other fields", 9, Count(PageContent(reader, 0), " Do Q"));

        // The same through an opened file.
        PdfDocument open = PdfDocument.Open(flat);
        open.Form.Flatten();
        Equal("opened file: the signature field stays", 1, PdfReader.Open(open.ToArray()).GetFormFields().Count);
        open.Form.Flatten("approval");
        Equal("opened file: named, it goes", 0, PdfReader.Open(open.ToArray()).GetFormFields().Count);
    }

    private static void MergedCopies()
    {
        // A batch of filled copies of one form: the field names repeat, and every copy is flattened.
        byte[] One(string name)
        {
            PdfDocument d = PdfDocument.Open(TestData.Pdf("form-pypdf"));
            d.Form.SetValue("name", name);
            return d.ToArray();
        }
        PdfDocument batch = PdfDocument.Merge([One("First copy"), One("Second copy")]);
        batch.Form.Flatten();
        byte[] flat = batch.ToArray();
        External.QpdfClean("flattened batch", flat);
        PdfReader reader = PdfReader.Open(flat);
        Check("a merged batch has no fields left", reader.GetFormFields().Count == 0 && reader.AcroForm is null);
        Check("each copy shows its own value", Painted(reader, 0).Contains("(First copy) Tj") && Painted(reader, reader.PageCount / 2).Contains("(Second copy) Tj"));

        PdfDocument named = PdfDocument.Merge([One("First copy"), One("Second copy")]);
        named.Form.Flatten("name");
        Check("a name flattens the field in every copy", PdfReader.Open(named.ToArray()).GetFormFields().All(f => f.Name != "name"));
    }

    private static void BadFiles()
    {
        // Mutated forms, filled and flattened: a result or a documented exception, never a hang or another failure.
        byte[] seed = Application().ToArray();
        FuzzTests.RunOn("flatten: mutated forms", [seed, TestData.Pdf("form-pypdf"), TestData.Pdf("reportlab-form")], data =>
        {
            PdfDocument doc = PdfDocument.Open(data);
            if (doc.Pages.Count == 0) return; // nothing to save
            foreach (PdfFormField f in doc.Form.Fields.Where(f => f.Kind == PdfFieldKind.Text).Take(3)) doc.Form.SetValue(f.Name, "x");
            doc.Form.Flatten();
            doc.ToArray();
        });
    }

    // ---- reading what was painted ------------------------------------------------------------

    /// <summary>The page's content stream(s), decoded.</summary>
    internal static string PageContent(PdfReader reader, int page)
    {
        var sb = new StringBuilder();
        PdfValue? contents = reader.Resolve(reader.Pages[page].Dict.Get("Contents"));
        foreach (PdfValue part in contents is PdfArray a ? a.Items : [contents!])
            if (reader.Resolve(part) is PdfStream s) sb.Append(Encoding.Latin1.GetString(StreamDecoder.Decode(s, reader.Resolve)));
        return sb.ToString();
    }

    private static List<string> XObjectNames(PdfReader reader, int page) =>
        reader.Resolve(reader.Pages[page].Resources) is PdfDict resources && reader.Resolve(resources.Get("XObject")) is PdfDict x
            ? [.. x.Entries.Select(e => e.Key)]
            : [];

    /// <summary>What the page paints: its content and the content of every form its content paints with Do.</summary>
    internal static string Painted(PdfReader reader, int page)
    {
        string content = PageContent(reader, page);
        var sb = new StringBuilder(content);
        if (reader.Resolve(reader.Pages[page].Resources) is PdfDict resources && reader.Resolve(resources.Get("XObject")) is PdfDict x)
            foreach (var e in x.Entries)
                if (content.Contains($"/{e.Key} Do") && reader.Resolve(e.Value) is PdfStream s && s.Get("Subtype") is PdfName { Encoded: "Form" })
                    sb.Append('\n').Append(Encoding.Latin1.GetString(StreamDecoder.Decode(s, reader.Resolve)));
        return sb.ToString();
    }

    private static int Count(string text, string what) => text.Split(what).Length - 1;
}
