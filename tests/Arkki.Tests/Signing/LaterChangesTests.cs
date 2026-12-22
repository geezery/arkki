using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>What was done to a file after its signatures, judged: what is allowed, what is not, and files made to deceive.</summary>
internal static class LaterChangesTests
{
    public static void Run()
    {
        var pki = new TestPki();
        Allowed(pki);
        Levels(pki);
        Locks(pki);
        Pages(pki);
        FieldTricks(pki);
        DocumentTricks(pki);
        PreparedTraps(pki);
        NotPlain(pki);
        ObjectStreams(pki);
        Comments(pki);
        Oversized(pki);
        Robust(pki);
        ReviewedTraps(pki);
    }

    /// <summary>Ways around the rules that a review of 1.2.0 found before it was released; each one was Permitted.</summary>
    private static void ReviewedTraps(TestPki pki)
    {
        // A page whose content is a list object: the store of validation data names the content as a certificate.
        byte[] listed = Certified(pki, PdfCertificationLevel.NoChanges, file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 4 0 R >>", "[5 0 R]", HandMadePdf.Stream("", "BT (Price 100) Tj ET")));
        Verdict("page content changed and named in the validation data", PdfLaterChanges.NotPermitted, Update(listed, u =>
        {
            u.PutStream(5, "", "BT (Price 999) Tj ET"u8);
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "DSS", new PdfDict([new("Certs", new PdfRef(5, 0))])));
        }), "Object 5");
        Verdict("page content changed and named in an extension", PdfLaterChanges.NotPermitted, Update(listed, u =>
        {
            u.PutStream(5, "", "BT (Price 999) Tj ET"u8);
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "Extensions", new PdfDict([new("ESIC", new PdfRef(4, 0))])));
        }));
        Verdict("honest validation data", PdfLaterChanges.Permitted, Update(listed, u =>
        {
            int certs = u.Reserve();
            u.Put(certs, Encoding.Latin1.GetBytes("[(certificate)]"));
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "DSS", new PdfDict([new("Certs", new PdfOutputRef(certs))])));
        }));

        // Object 0, which the page names, given a value.
        byte[] zero = Certified(pki, PdfCertificationLevel.NoChanges, file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents [4 0 R 0 0 R] >>", HandMadePdf.Stream("", "BT (Price 100) Tj ET")));
        string forged = "0 0 obj\n<< /Length 18 >>\nstream\nBT (FORGED) Tj ET\nendstream\nendobj\n";
        Verdict("object 0 given a value", PdfLaterChanges.Unknown, Raw(zero, forged, $"0 1\n{zero.Length:D10} 00000 n \n"), "number 0");

        // A new generation of the page's content: deleted for readers that follow generations.
        byte[] c = Certified(pki, PdfCertificationLevel.NoChanges, file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 4 0 R >>", HandMadePdf.Stream("", "BT (Price 100) Tj ET")));
        string same = "4 1 obj\n<< /Length 20 >>\nstream\nBT (Price 100) Tj ET\nendstream\nendobj\n";
        Verdict("the same content under a new generation", PdfLaterChanges.Unknown, Raw(c, same, $"4 1\n{c.Length:D10} 00001 n \n"), "generation");
        Verdict("a header whose generation the cross-reference does not give", PdfLaterChanges.Unknown,
            Raw(c, same.Replace("4 1 obj", "4 7 obj"), $"4 1\n{c.Length:D10} 00001 n \n"), "generation");

        // Keys written with escapes that hide an action in a comment.
        byte[] open = Certified(pki, PdfCertificationLevel.FormFillingAndAnnotations);
        Verdict("a link whose action key is escaped", PdfLaterChanges.NotPermitted, Annotate(open, "<< /Subtype /Link /Rect [0 0 9 9] /#41 << /S /JavaScript /JS (x) >> >>"), "no comment");
        Verdict("a note whose additional actions key is escaped", PdfLaterChanges.NotPermitted, Annotate(open, "<< /Subtype /Text /Rect [0 0 9 9] /A#41 << /O << /S /JavaScript /JS (x) >> >> >>"), "no comment");
        Verdict("a link whose next action key is escaped", PdfLaterChanges.NotPermitted,
            Annotate(open, "<< /Subtype /Link /Rect [0 0 9 9] /A << /S /URI /URI (https://example.com) /N#65xt << /S /JavaScript /JS (x) >> >> >>"), "no comment");

        // A certification written with escaped names still certifies.
        byte[] hidden = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 4 0 R >>", HandMadePdf.Stream("", "BT (Price 100) Tj ET"));
        byte[] signed = PdfSigner.Sign(hidden, pki.Signer, new PdfSignatureOptions { FieldName = "Author", SigningTime = Time });
        Check("the escaped-name file is signed", PdfSignatureVerifier.Verify(signed).Single().IsIntact);

        // An odd signature somewhere does not make every other verdict unknown.
        byte[] breached = Annotate(Certified(pki), "<< /Type /Annot /Subtype /Text /Rect [10 10 30 30] /Contents (x) >>");
        Verdict("a breach is still told", PdfLaterChanges.NotPermitted, breached);
    }

    private static readonly DateTimeOffset Time = FieldLockTests.Time;

    private static byte[] Certified(TestPki pki, PdfCertificationLevel level = PdfCertificationLevel.FormFilling, PdfFieldLock? fieldLock = null, byte[]? file = null) =>
        PdfSigner.Sign(file ?? FieldLockTests.Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "Author", Certification = level, FieldLock = fieldLock, SigningTime = Time });

    private static PdfSignatureInfo First(byte[] pdf) => PdfSignatureVerifier.Verify(pdf).OrderBy(s => s.FieldName == "Author" ? 0 : 1).First();

    private static string Show(PdfSignatureInfo s) => $"{s.LaterChanges}: {string.Join(" ", s.LaterChangeProblems)}";

    private static void Verdict(string name, PdfLaterChanges expected, byte[] pdf, string? says = null)
    {
        PdfSignatureInfo s = First(pdf);
        Check(name, s.IsIntact && s.LaterChanges == expected && (says is null || s.LaterChangeProblems.Any(p => p.Contains(says))), Show(s));
        Check(name + ": problems are told exactly when there are some", s.LaterChangeProblems.Count > 0 == expected is PdfLaterChanges.NotPermitted or PdfLaterChanges.Unknown, Show(s));
    }

    /// <summary>Appends an update made by hand.</summary>
    private static byte[] Update(byte[] pdf, Action<IncrementalUpdate> change)
    {
        var update = new IncrementalUpdate(PdfReader.Open(pdf), pdf);
        change(update);
        return update.Write(out _);
    }

    private static PdfDict Dict(IncrementalUpdate u, int number) => (PdfDict)u.Reader.GetObject(number)!;

    private static int Field(byte[] pdf, string name) => PdfReader.Open(pdf).GetFormFields().Single(f => f.Name == name).ObjectNumber;

    /// <summary>Replaces some entries of an object; null removes one.</summary>
    private static byte[] Edit(byte[] pdf, int number, params (string Key, string? Value)[] entries) => Update(pdf, u =>
    {
        PdfDict d = Dict(u, number);
        foreach (var (key, value) in entries)
        {
            d = value is null ? new PdfDict([.. d.Entries.Where(e => e.Key != key)])
                : IncrementalUpdate.With(d, key, new PdfParser(Encoding.Latin1.GetBytes(value)).ReadObject());
        }
        u.Put(number, u.Reader.GenerationOf(number), d);
    });

    private static int Page(byte[] pdf) => PdfReader.Open(pdf).Pages[0].Ref.Number;
    private static int Root(byte[] pdf) => ((PdfRef)PdfReader.Open(pdf).Trailer.Get("Root")!).Number;

    private static void Allowed(TestPki pki)
    {
        byte[] certified = Certified(pki);
        Verdict("nothing after the signature", PdfLaterChanges.None, certified);
        Verdict("a line break after it is nothing", PdfLaterChanges.None, [.. certified, (byte)'\n']);

        byte[] filled = PdfForm.Fill(certified, f => { f.SetValue("buyer.name", "Maija"); f.SetChecked("agree", true); });
        Verdict("fields filled in", PdfLaterChanges.Permitted, filled);
        byte[] again = PdfForm.Fill(filled, f => f.SetValue("buyer.name", "Ville"));
        Verdict("filled in again", PdfLaterChanges.Permitted, again);
        byte[] signed = PdfSigner.Sign(again, pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature", SigningTime = Time });
        Verdict("and signed in the field made for it", PdfLaterChanges.Permitted, signed);
        byte[] added = PdfSigner.Sign(signed, pki.Signer, new PdfSignatureOptions
        {
            FieldName = "Witness", SigningTime = Time, Appearance = new PdfSignatureAppearance { X = 300, Y = 500, Width = 150, Height = 40 },
        });
        Verdict("and by one more in a new field", PdfLaterChanges.Permitted, added);
        byte[] lasting = PdfSigner.AddDocumentTimestampAsync(PdfSigner.AddValidationDataAsync(added, pki.Revocation(), new X509Certificate2Collection(pki.Root)).GetAwaiter().GetResult(), pki.TimestampAuthority()).GetAwaiter().GetResult();
        Verdict("and validation data and a timestamp", PdfLaterChanges.Permitted, lasting);
        byte[] twice = PdfSigner.AddDocumentTimestampAsync(PdfSigner.AddValidationDataAsync(lasting, pki.Revocation(), new X509Certificate2Collection(pki.Root)).GetAwaiter().GetResult(), pki.TimestampAuthority()).GetAwaiter().GetResult();

        var all = PdfSignatureVerifier.Verify(twice);
        Check("every signature on the way is intact and judged", all.Count == 5 && all.All(s => s.IsIntact)
            && all.Single(s => s.CoversWholeDocument).LaterChanges == PdfLaterChanges.None && all.Where(s => !s.CoversWholeDocument).All(s => s.LaterChanges == PdfLaterChanges.Permitted), string.Join("\n", all.Select(Show)));
        Check("each version is a prefix of the next", new[] { certified, filled, again, signed, added, lasting }.All(v => twice.AsSpan().StartsWith(v)));
        Equal("judging twice gives the same", string.Join("|", all.Select(Show)), string.Join("|", PdfSignatureVerifier.Verify(twice).Select(Show)));
        SignedFormFillTests.PyHankoChanges(signed, pki, "judged as permitted", ["Author ENTIRE_REVISION FORM_FILLING True", "buyer.signature ENTIRE_FILE NONE True"]);

        // A form another program made, filled here after signing.
        byte[] other = PdfForm.Fill(PdfSigner.Sign(TestData.Pdf("form-pypdf"), pki.Signer, new PdfSignatureOptions { FieldName = "Author" }), f => { f.SetValue("name", "x"); f.SetChecked("agree", true); });
        Verdict("another program's form", PdfLaterChanges.Permitted, other);

        // A file without a form: the signature brings one, and so does the next.
        byte[] plain = Certified(pki, file: SigningTests.SampleDocument());
        Verdict("a second signature on a file without fields", PdfLaterChanges.Permitted, PdfSigner.Sign(plain, pki.EcSigner, new PdfSignatureOptions { FieldName = "Second" }));

        byte[] broken = [.. filled];
        broken[200] ^= 1;
        PdfSignatureInfo b = PdfSignatureVerifier.Verify(broken)[0];
        Check("a signature that is not intact judges nothing", !b.IsIntact && b.LaterChanges == PdfLaterChanges.Unknown && b.LaterChangeProblems.Count == 1);
    }

    private static void Levels(TestPki pki)
    {
        byte[] closed = Certified(pki, PdfCertificationLevel.NoChanges);
        byte[] lasting = PdfSigner.AddDocumentTimestampAsync(PdfSigner.AddValidationDataAsync(closed, pki.Revocation(), new X509Certificate2Collection(pki.Root)).GetAwaiter().GetResult(), pki.TimestampAuthority()).GetAwaiter().GetResult();
        Verdict("no changes allowed: validation data and a timestamp are none", PdfLaterChanges.Permitted, lasting);
        Verdict("no changes allowed: filling", PdfLaterChanges.NotPermitted, Edit(closed, Field(closed, "buyer.name"), ("V", "(x)")), "'buyer.name' was filled in, and the document allows no changes");
        Verdict("no changes allowed: signing", PdfLaterChanges.NotPermitted, SignAnyway(closed, "buyer.signature"), "was signed");
        Verdict("no changes allowed: a new signature", PdfLaterChanges.NotPermitted, SignAnyway(closed, "New"), "'New' was added");
        Verdict("no changes allowed: NeedAppearances", PdfLaterChanges.NotPermitted, EditForm(closed, ("NeedAppearances", "true")), "/NeedAppearances");
        Verdict("form filling: NeedAppearances", PdfLaterChanges.Permitted, EditForm(Certified(pki), ("NeedAppearances", "true")));

        // An ordinary signature is judged as if filling, signing and commenting were allowed.
        byte[] ordinary = Certified(pki, PdfCertificationLevel.None);
        Verdict("not certified: filling", PdfLaterChanges.Permitted, PdfForm.Fill(ordinary, f => f.SetValue("buyer.name", "x")));
        Verdict("not certified: a page", PdfLaterChanges.NotPermitted, Edit(ordinary, Page(ordinary), ("Rotate", "180")), "Page 1 was changed (/Rotate)");
    }

    private static byte[] EditForm(byte[] pdf, params (string, string?)[] entries)
    {
        PdfReader reader = PdfReader.Open(pdf);
        if (reader.Catalog!.Get("AcroForm") is PdfRef r) return Edit(pdf, r.Number, entries);
        return Update(pdf, u =>
        {
            var form = (PdfDict)u.Catalog.Get("AcroForm")!;
            foreach (var (key, value) in entries)
                form = value is null ? new PdfDict([.. form.Entries.Where(e => e.Key != key)]) : IncrementalUpdate.With(form, key, new PdfParser(Encoding.Latin1.GetBytes(value)).ReadObject());
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "AcroForm", form));
        });
    }

    private static void Locks(TestPki pki)
    {
        byte[] filled = PdfForm.Fill(FieldLockTests.Contract(), f => f.SetValue("seller.name", "Oy"));
        byte[] locked = Certified(pki, fieldLock: PdfFieldLock.Only("seller"), file: filled);
        Verdict("a field no signature locked", PdfLaterChanges.Permitted, PdfForm.Fill(locked, f => f.SetValue("buyer.name", "x")));
        int seller = Field(locked, "seller.name");
        Verdict("a locked field", PdfLaterChanges.NotPermitted, Edit(locked, seller, ("V", "(Ab)")), "'seller.name' was filled in, but the signature 'Author' locked it");
        Verdict("a locked field given its value by a new object", PdfLaterChanges.NotPermitted, Update(locked, u =>
        {
            int value = u.Reserve();
            u.Put(value, "(Ab)"u8);
            u.Put(seller, 0, IncrementalUpdate.With(Dict(u, seller), "V", new PdfOutputRef(value)));
        }), "locked it");
        Verdict("a locked signature field", PdfLaterChanges.NotPermitted, SignAnyway(locked, "seller.signature"), "locked it");
        var appearance = (PdfRef)((PdfDict)((PdfDict)PdfReader.Open(locked).GetObject(seller)!).Get("AP")!).Get("N")!;
        Verdict("the look of a locked field", PdfLaterChanges.NotPermitted, Update(locked, u => u.PutStream(appearance.Number, "/Type /XObject /Subtype /Form /BBox [0 0 200 18]", "0 0 9 9 re f"u8)), "which the form field 'seller.name' uses");
        Verdict("the lock itself", PdfLaterChanges.NotPermitted, Edit(locked, Field(locked, "Author"), ("Lock", null)), "signed signature field 'Author' was changed");

        // The next signature locks more, which counts from then on.
        byte[] second = PdfSigner.Sign(locked, pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature", FieldLock = PdfFieldLock.All });
        Verdict("two signatures", PdfLaterChanges.Permitted, second);
        Verdict("a field the second signature locked", PdfLaterChanges.NotPermitted, Edit(second, Field(second, "buyer.name"), ("V", "(x)")), "'buyer.signature' locked it");
        Verdict("a new signature after everything was locked", PdfLaterChanges.NotPermitted, SignAnyway(second, "Late"), "'Late' was added, but");
        Verdict("a timestamp after everything was locked", PdfLaterChanges.Permitted, PdfSigner.AddDocumentTimestampAsync(second, pki.TimestampAuthority()).GetAwaiter().GetResult());

        // A value kept in an object of its own.
        byte[] apart = Certified(pki, fieldLock: PdfFieldLock.Only("a"), file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 0 R 5 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (a) /V 6 0 R /Rect [0 0 9 9] >>", "<< /Type /Annot /Subtype /Widget /FT /Tx /T (b) /V 7 0 R /Rect [0 0 9 9] >>", "(one)", "(two)"));
        Verdict("a locked field's value, in an object of its own", PdfLaterChanges.NotPermitted, Update(apart, u => u.Put(6, "(changed)"u8)), "which the form field 'a' uses");
        Verdict("an open field sharing the locked one's value", PdfLaterChanges.NotPermitted, Update(apart, u => { u.Put(6, "(changed)"u8); u.Put(5, 0, IncrementalUpdate.With(Dict(u, 5), "V", new PdfRef(6, 0))); }), "Object 6");
        Verdict("an open field's value in its own object", PdfLaterChanges.Permitted, Update(apart, u => { u.Put(7, "(new)"u8); u.Put(5, 0, IncrementalUpdate.With(Dict(u, 5), "M", new PdfString("D:2026"u8.ToArray(), false))); }));
    }

    private static void Pages(TestPki pki)
    {
        var doc = new PdfDocument();
        PdfPage first = doc.AddPage();
        first.Canvas.Text(doc.AddFont(TestData.Regular), 12, 72, 72, "Price 100");
        first.AddTextField("name", 72, 100, 200, 18);
        doc.AddPage();
        byte[] certified = Certified(pki, file: doc.ToArray());
        int page = Page(certified);
        var contents = ((PdfDict)PdfReader.Open(certified).GetObject(page)!).Get("Contents");
        int content = ((contents as PdfArray)?.Items[0] as PdfRef ?? (PdfRef)contents!).Number;
        Verdict("the page's content", PdfLaterChanges.NotPermitted, Update(certified, u => u.PutStream(content, "", "BT ET"u8)), "The content of a page");
        Verdict("the page's content while signing beside it", PdfLaterChanges.NotPermitted,
            Update(PdfSigner.Sign(certified, pki.EcSigner, new PdfSignatureOptions { FieldName = "B" }), u => u.PutStream(content, "", "BT ET"u8)), "The content of a page");
        Verdict("other content while adding a field", PdfLaterChanges.NotPermitted, Update(certified, u =>
        {
            int stream = u.Reserve(), field = u.Reserve();
            u.PutStream(stream, "", "BT ET"u8);
            u.Put(field, "<< /Type /Annot /Subtype /Widget /FT /Sig /T (B) /Rect [0 0 0 0] >>"u8);
            var annots = (PdfArray)u.Reader.Resolve(Dict(u, page).Get("Annots"))!;
            u.Put(page, 0, IncrementalUpdate.With(IncrementalUpdate.With(Dict(u, page), "Contents", new PdfOutputRef(stream)), "Annots", new PdfArray([.. annots.Items, new PdfOutputRef(field)])));
            var form = (PdfDict)u.Reader.Resolve(u.Catalog.Get("AcroForm"))!;
            u.SetCatalog(IncrementalUpdate.With(u.Catalog, "AcroForm", IncrementalUpdate.With(form, "Fields", new PdfArray([.. ((PdfArray)u.Reader.Resolve(form.Get("Fields"))!).Items, new PdfOutputRef(field)]))));
        }), "Page 1 was changed (/Contents)");
        int tree = ((PdfRef)PdfReader.Open(certified).Catalog!.Get("Pages")!).Number;
        Verdict("a page removed", PdfLaterChanges.NotPermitted, Edit(certified, tree, ("Kids", $"[{page} 0 R]"), ("Count", "1")), "The list of pages");
        Verdict("the page's resources", PdfLaterChanges.NotPermitted, Edit(certified, page, ("Resources", "<< >>")), "/Resources");
        Verdict("a script on the page", PdfLaterChanges.NotPermitted, Edit(certified, page, ("AA", "<< /O << /S /JavaScript /JS (x) >> >>")), "/AA");
        Verdict("the annotations of the page removed", PdfLaterChanges.NotPermitted, Edit(certified, page, ("Annots", "[]")), "removed from page 1");
    }

    private static void FieldTricks(TestPki pki)
    {
        byte[] c = Certified(pki);
        int buyer = Field(c, "buyer.name");
        Verdict("a field moved", PdfLaterChanges.NotPermitted, Edit(c, buyer, ("Rect", "[0 0 500 500]")), "more than its value (/Rect)");
        Verdict("a field renamed", PdfLaterChanges.NotPermitted, Edit(c, buyer, ("T", "(other)")), "(/T)");
        Verdict("a script on a field", PdfLaterChanges.NotPermitted, Edit(c, buyer, ("AA", "<< /K << /S /JavaScript /JS (x) >> >>")), "(/AA)");
        Verdict("a field turned into something else", PdfLaterChanges.NotPermitted, Update(c, u => u.Put(buyer, "(x)"u8)), "replaced by something else");
        Verdict("an empty signature field given a lock", PdfLaterChanges.NotPermitted, Edit(c, Field(c, "buyer.signature"), ("Lock", "<< /Action /All >>")), "without signing it");
        Verdict("a signature field given a value that is none", PdfLaterChanges.NotPermitted, Edit(c, Field(c, "buyer.signature"), ("V", "(signed!)")), "not a new signature");
        Verdict("the earlier signature removed", PdfLaterChanges.NotPermitted, PdfSigner.Sign(Update(c, u => { }), pki.EcSigner, new PdfSignatureOptions { FieldName = "B" }) is var two
            ? Edit(two, Field(two, "B"), ("V", null)) : [], "signed signature field 'B' was changed");
        Verdict("a text field added", PdfLaterChanges.NotPermitted, AddField(c, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (n) /Rect [0 0 9 9] >>"), "'n' is not a signature field");
        Verdict("an empty signature field added", PdfLaterChanges.Permitted, AddField(c, "<< /Type /Annot /Subtype /Widget /FT /Sig /T (n) /Rect [0 0 9 9] >>"));
        Verdict("a signature field with a script added", PdfLaterChanges.NotPermitted, AddField(c, "<< /Type /Annot /Subtype /Widget /FT /Sig /T (n) /Rect [0 0 9 9] /AA << >> >>"), "has a /AA");
        Verdict("a signature field with a name that is taken", PdfLaterChanges.NotPermitted, AddField(c, "<< /Type /Annot /Subtype /Widget /FT /Sig /T (agree) /Rect [0 0 9 9] >>"), "taken");
        Verdict("a field already in the file put into the form", PdfLaterChanges.NotPermitted, EditForm(c, ("Fields", FieldsAnd(c, $"{Page(c)} 0 R"))), "other than a new field");
        Verdict("the form's fields removed", PdfLaterChanges.NotPermitted, EditForm(c, ("Fields", $"[{Field(c, "Author")} 0 R]")), "removed from the form");
        Equal("a signature whose field is taken out of the form is not there any more", 0, PdfSignatureVerifier.Verify(EditForm(c, ("Fields", "[]"))).Count);
        Verdict("an XFA form added", PdfLaterChanges.NotPermitted, EditForm(c, ("XFA", "[]")), "/XFA");
        Verdict("the look of all fields", PdfLaterChanges.NotPermitted, EditForm(c, ("DR", "<< >>")), "resource");
    }

    private static string FieldsAnd(byte[] pdf, string more)
    {
        PdfReader r = PdfReader.Open(pdf);
        return "[" + string.Join(' ', ((PdfArray)r.Resolve(r.AcroForm!.Get("Fields"))!).Items.Select(i => $"{((PdfRef)i).Number} 0 R")) + " " + more + "]";
    }

    private static byte[] AddField(byte[] pdf, string field, string? signature = null) => Update(pdf, u =>
    {
        int number = u.Reserve();
        u.Put(number, Encoding.Latin1.GetBytes(field));
        if (signature is not null) u.Put(u.Reserve(), Encoding.Latin1.GetBytes(signature));
        var form = (PdfDict)u.Reader.Resolve(u.Catalog.Get("AcroForm"))!;
        PdfDict changed = IncrementalUpdate.With(form, "Fields", new PdfArray([.. ((PdfArray)u.Reader.Resolve(form.Get("Fields"))!).Items, new PdfOutputRef(number)]));
        if (u.Catalog.Get("AcroForm") is PdfRef r) u.Put(r.Number, 0, changed);
        else u.SetCatalog(IncrementalUpdate.With(u.Catalog, "AcroForm", changed));
    });

    /// <summary>What a program that ignores locks does: a signature dictionary (it signs nothing) in the field, or in a new one.</summary>
    private static byte[] SignAnyway(byte[] pdf, string name)
    {
        const string signature = "<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /ETSI.CAdES.detached /ByteRange [0 0 0 0] /Contents <00> >>";
        int next = ((PdfNumber)PdfReader.Open(pdf).Trailer.Get("Size")!).IntValue;
        PdfFormField? field = PdfReader.Open(pdf).GetFormFields().FirstOrDefault(f => f.Name == name);
        if (field is null)
        {
            // AddField takes the next number for the field; the signature gets the one after it.
            return AddField(pdf, $"<< /Type /Annot /Subtype /Widget /FT /Sig /T ({name}) /V {next + 1} 0 R /Rect [0 0 0 0] >>", signature);
        }
        return Update(pdf, u =>
        {
            int number = u.Reserve();
            u.Put(number, Encoding.Latin1.GetBytes(signature));
            u.Put(field.ObjectNumber, 0, IncrementalUpdate.With(Dict(u, field.ObjectNumber), "V", new PdfOutputRef(number)));
        });
    }

    private static void DocumentTricks(TestPki pki)
    {
        byte[] c = Certified(pki);
        int root = Root(c);
        Verdict("the certification taken away", PdfLaterChanges.NotPermitted, Edit(c, root, ("Perms", null)), "The catalog's /Perms was removed");
        Verdict("the certification replaced", PdfLaterChanges.NotPermitted, Edit(c, root, ("Perms", "<< >>")), "The catalog's /Perms was changed");
        Verdict("an action on opening", PdfLaterChanges.NotPermitted, Edit(c, root, ("OpenAction", "<< /S /JavaScript /JS (x) >>")), "/OpenAction was added");
        Verdict("attachments", PdfLaterChanges.NotPermitted, Edit(c, root, ("Names", "<< /EmbeddedFiles << /Names [] >> >>")), "/Names");
        Verdict("an extension named", PdfLaterChanges.Permitted, Edit(c, root, ("Extensions", "<< /ESIC << /BaseVersion /1.7 /ExtensionLevel 2 >> >>")));
        Verdict("a name written with escapes hides nothing", PdfLaterChanges.NotPermitted, Edit(c, root, ("Open#41ction", "<< >>")), "/Open#41ction");
        Verdict("another catalog", PdfLaterChanges.NotPermitted, NewRoot(c), "trailer's /Root");
        PdfReader r = PdfReader.Open(c);
        int info = ((PdfRef)r.Trailer.Get("Info")!).Number;
        Verdict("the document information", PdfLaterChanges.NotPermitted, Edit(c, info, ("Title", "(Other)")), "The document information");
        Verdict("an object nothing refers to", PdfLaterChanges.NotPermitted, Update(c, u => u.Put(u.Reserve(), "(x)"u8)), "was added");
        Verdict("the signature dictionary itself", PdfLaterChanges.NotPermitted,
            Edit(PdfSigner.Sign(c, pki.EcSigner, new PdfSignatureOptions { FieldName = "B" }), r.ObjectNumbers.First(n => r.GetObject(n) is PdfDict d && d.Get("ByteRange") is not null), ("Reason", "(x)")), "which the form field 'Author' uses");
        Verdict("an object freed", PdfLaterChanges.NotPermitted, Raw(c, "", $"{Page(c)} 1\n0000000000 00001 f \n"), "A page (object");
        Verdict("an object written again as it was", PdfLaterChanges.Permitted, Update(c, u => u.Put(info, 0, Dict(u, info))));
    }

    private static byte[] NewRoot(byte[] pdf)
    {
        PdfReader r = PdfReader.Open(pdf);
        int size = ((PdfNumber)r.Trailer.Get("Size")!).IntValue;
        var b = new ByteBuf();
        PdfSerializer.Write(b, r.Catalog!, IncrementalUpdate.MapRef);
        string body = $"{size} 0 obj\n{Encoding.Latin1.GetString(b.Span)}\nendobj\n";
        return Raw(pdf, body, $"{size} 1\n{pdf.Length:D10} 00000 n \n", root: size);
    }

    /// <summary>Appends bytes and a cross-reference as given.</summary>
    private static byte[] Raw(byte[] pdf, string body, string entries, string trailer = "", int? root = null, string afterTable = "")
    {
        PdfReader r = PdfReader.Open(pdf);
        string id = r.Trailer.Get("ID") is PdfArray ids ? "/ID [" + string.Join(' ', ids.Items.Select(i => $"<{Convert.ToHexString(((PdfString)i).Bytes)}>")) + "]" : "";
        string info = r.Trailer.Get("Info") is PdfRef infoRef ? $"/Info {infoRef.Number} 0 R" : "";
        string text = $"{body}xref\n{entries}trailer\n<< /Size {((PdfNumber)r.Trailer.Get("Size")!).IntValue + 5} /Root {root ?? Root(pdf)} 0 R {info} {id} "
            + $"/Prev {IncrementalUpdate.StartXref(pdf)} {trailer} >>\n{afterTable}startxref\n{pdf.Length + body.Length}\n%%EOF\n";
        return [.. pdf, .. Encoding.Latin1.GetBytes(text)];
    }

    /// <summary>Files made before signing so that an innocent change afterwards shows something else.</summary>
    private static void PreparedTraps(TestPki pki)
    {
        // Object 6 is the field's picture and also drawn on the page itself; 7 is not there, but the page draws it.
        byte[] trap = Certified(pki, file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DR 8 0 R >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 0 R] /Contents 5 0 R /Resources 8 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (a) /Rect [0 0 9 9] /AP << /N 6 0 R >> >>", HandMadePdf.Stream("", "/A Do /B Do"),
            HandMadePdf.Stream("/Subtype /Form /BBox [0 0 9 9]", ""), "null", "<< /XObject << /A 6 0 R /B 7 0 R >> /Font << >> >>"));
        Verdict("a field's picture that the page also draws", PdfLaterChanges.NotPermitted,
            Update(trap, u => { u.PutStream(6, "/Subtype /Form /BBox [0 0 9 9]", "f"u8); u.Put(4, 0, IncrementalUpdate.With(Dict(u, 4), "V", new PdfString("x"u8.ToArray(), false))); }), "Object 6");
        Verdict("a missing picture the page draws, brought by a field", PdfLaterChanges.NotPermitted,
            Update(trap, u => { u.PutStream(7, "/Subtype /Form /BBox [0 0 9 9]", "f"u8); u.Put(4, 0, IncrementalUpdate.With(Dict(u, 4), "AP", new PdfDict([new("N", new PdfRef(7, 0))]))); }), "Object 7");
        Verdict("fields' resources that are also the page's", PdfLaterChanges.NotPermitted, Edit(trap, 8, ("Pattern", "<< /P 5 0 R >>")), "Object 8");
        Verdict("the same field filled honestly", PdfLaterChanges.Permitted, Update(trap, u =>
        {
            int look = u.Reserve();
            u.PutStream(look, "/Subtype /Form /BBox [0 0 9 9]", "f"u8);
            u.Put(4, 0, IncrementalUpdate.With(IncrementalUpdate.With(Dict(u, 4), "V", new PdfString("x"u8.ToArray(), false)), "AP", new PdfDict([new("N", new PdfOutputRef(look))])));
        }));
        // The field dictionary doubles as the page's resources: its "AP" would be a font, a picture or anything.
        byte[] doubled = Certified(pki, file: HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [4 0 R] /Resources << /XObject 4 0 R >> >>", "<< /Type /Annot /Subtype /Widget /FT /Tx /T (a) /Rect [0 0 9 9] >>"));
        Verdict("a field that is also the page's list of pictures", PdfLaterChanges.NotPermitted, Edit(doubled, 4, ("V", "(x)")), "also uses it as something else");
    }

    /// <summary>Updates that programs may read in different ways are not judged at all.</summary>
    private static void NotPlain(TestPki pki)
    {
        byte[] c = Certified(pki);
        int buyer = Field(c, "buyer.name"), page = Page(c);
        Verdict("bytes after the end", PdfLaterChanges.Unknown, [.. c, .. "hello"u8], "after the last end-of-file");
        Verdict("an object the cross-reference does not list", PdfLaterChanges.Unknown, Raw(c, $"{page} 0 obj\n<< >>\nendobj\n", "0 0\n"), "outside the objects");
        Verdict("a comment with an object in it", PdfLaterChanges.Unknown, Raw(c, $"% {page} 0 obj << >> endobj\n", "0 0\n"), "outside the objects");
        Verdict("a cross-reference back to an older version", PdfLaterChanges.Unknown,
            PdfForm.Fill(c, f => f.SetValue("buyer.name", "x")) is var filled ? Raw(filled, "", $"{buyer} 1\n{PdfReader.Open(c).EntryOf(buyer).Offset:D10} 00000 n \n") : [], "older version");
        string twice = $"{buyer} 0 obj\n<< /V (a) /V (b) >>\nendobj\n";
        Verdict("a key given twice", PdfLaterChanges.Unknown, Raw(c, twice, $"{buyer} 1\n{c.Length:D10} 00000 n \n"), "read it differently");
        string wrongLength = $"{buyer} 0 obj\n<< /Length 2 >>\nstream\nabcdef\nendstream\nendobj\n";
        Verdict("a stream of another length than it says", PdfLaterChanges.Unknown, Raw(c, wrongLength, $"{buyer} 1\n{c.Length:D10} 00000 n \n"), "read it differently");
        Verdict("two cross-references", PdfLaterChanges.Unknown, Raw(c, "", "0 0\n", $"/XRefStm {IncrementalUpdate.StartXref(c)}"), "two cross-references");
        Verdict("something between the table and its end", PdfLaterChanges.Unknown, Raw(c, "", "0 0\n", afterTable: "9 0 obj null endobj\n"), "does not end");
        // The last update names the signed version as the one before it, and leaves out the update in between.
        byte[] between = PdfForm.Fill(c, f => f.SetValue("buyer.name", "x"));
        string skips = Encoding.Latin1.GetString(Raw(between, "", "0 0\n"));
        Verdict("an update that passes over another", PdfLaterChanges.Unknown,
            Encoding.Latin1.GetBytes(skips.Remove(skips.LastIndexOf("/Prev ", StringComparison.Ordinal)) + $"/Prev {IncrementalUpdate.StartXref(c)}" + skips[skips.LastIndexOf("  >>", StringComparison.Ordinal)..]), "outside the objects");
        Verdict("a truncated update", PdfLaterChanges.Unknown, PdfForm.Fill(c, f => f.SetValue("buyer.name", "x"))[..^40]);
    }

    private static void ObjectStreams(TestPki pki)
    {
        // A cross-reference stream and an object stream, by hand: a field filled, and then a page changed in the same way.
        byte[] c = Certified(pki);
        int buyer = Field(c, "buyer.name"), page = Page(c);
        Verdict("a field filled inside an object stream", PdfLaterChanges.Permitted, Packed(c, buyer, "V", "(x)"));
        Verdict("a page changed inside an object stream", PdfLaterChanges.NotPermitted, Packed(c, page, "Rotate", "180"), "Page 1 was changed (/Rotate)");
        Verdict("an object stream with more than the cross-reference tells", PdfLaterChanges.Unknown, Packed(c, buyer, "V", "(x)", hidden: page), "does not list");
        SigningTests.PyHanko(Packed(c, buyer, "V", "(x)"), pki, "filled inside an object stream", expectTimestamp: false);
    }

    private static byte[] Packed(byte[] pdf, int number, string key, string value, int hidden = 0)
    {
        PdfReader r = PdfReader.Open(pdf);
        var b = new ByteBuf();
        PdfSerializer.Write(b, IncrementalUpdate.With((PdfDict)r.GetObject(number)!, key, new PdfParser(Encoding.Latin1.GetBytes(value)).ReadObject()), IncrementalUpdate.MapRef);
        string body = Encoding.Latin1.GetString(b.Span), header = $"{number} 0 " + (hidden > 0 ? $"{hidden} {body.Length + 1} " : "");
        string data = header + body + (hidden > 0 ? " << >>" : "");
        int size = ((PdfNumber)r.Trailer.Get("Size")!).IntValue, container = size, xref = size + 1;
        string stream = $"{container} 0 obj\n<< /Type /ObjStm /N {(hidden > 0 ? 2 : 1)} /First {header.Length} /Length {data.Length} >>\nstream\n{data}\nendstream\nendobj\n";
        long at = pdf.Length + stream.Length;
        static byte[] Entry(int type, long offset, int index) => [(byte)type, (byte)(offset >> 24), (byte)(offset >> 16), (byte)(offset >> 8), (byte)offset, (byte)index];
        byte[] entries = [.. Entry(2, container, 0), .. Entry(1, pdf.Length, 0), .. Entry(1, at, 0)];
        string id = string.Join(' ', ((PdfArray)r.Trailer.Get("ID")!).Items.Select(i => $"<{Convert.ToHexString(((PdfString)i).Bytes)}>"));
        return [.. pdf, .. Encoding.Latin1.GetBytes(stream + $"{xref} 0 obj\n<< /Type /XRef /Size {xref + 1} /Index [{number} 1 {container} 2] /W [1 4 1] /Root {Root(pdf)} 0 R "
            + $"/Info {((PdfRef)r.Trailer.Get("Info")!).Number} 0 R /ID [{id}] /Prev {IncrementalUpdate.StartXref(pdf)} /Length {entries.Length} >>\nstream\n"), .. entries,
            .. Encoding.Latin1.GetBytes($"\nendstream\nendobj\nstartxref\n{at}\n%%EOF\n")];
    }

    private static byte[] Annotate(byte[] pdf, string annotation) => Update(pdf, u =>
    {
        int number = u.Reserve(), page = u.Reader.Pages[0].Ref.Number;
        u.Put(number, Encoding.Latin1.GetBytes(annotation));
        var annots = u.Reader.Resolve(Dict(u, page).Get("Annots")) as PdfArray;
        u.Put(page, 0, IncrementalUpdate.With(Dict(u, page), "Annots", new PdfArray([.. annots?.Items ?? [], new PdfOutputRef(number)])));
    });

    private static void Comments(TestPki pki)
    {
        const string note = "<< /Type /Annot /Subtype /Text /Rect [10 10 30 30] /Contents (Please check) >>";
        byte[] open = Certified(pki, PdfCertificationLevel.FormFillingAndAnnotations);
        byte[] noted = Annotate(open, note);
        Verdict("a comment where comments are allowed", PdfLaterChanges.Permitted, noted);
        Verdict("a comment on a file that is not certified", PdfLaterChanges.Permitted, Annotate(Certified(pki, PdfCertificationLevel.None), note));
        Verdict("a comment where only filling is allowed", PdfLaterChanges.NotPermitted, Annotate(Certified(pki), note), "An annotation was added to page 1");
        int number = ((PdfNumber)PdfReader.Open(open).Trailer.Get("Size")!).IntValue;
        Verdict("a comment changed", PdfLaterChanges.Permitted, Edit(noted, number, ("Contents", "(Checked)")));
        Verdict("a comment turned into a link", PdfLaterChanges.NotPermitted, Edit(noted, number, ("Subtype", "/Link")), $"bject {number}");
        PdfReader r = PdfReader.Open(noted);
        var annots = (PdfArray)r.Resolve(r.Pages[0].Dict.Get("Annots"))!;
        Verdict("a comment removed", PdfLaterChanges.Permitted, Edit(noted, Page(noted), ("Annots", "[" + string.Join(' ', annots.Items.SkipLast(1).Select(i => IncrementalUpdate.MapRef((PdfRef)i))) + "]")));
        Verdict("annotations in another order", PdfLaterChanges.NotPermitted, Edit(noted, Page(noted), ("Annots", "[" + string.Join(' ', annots.Items.Reverse<PdfValue>().Select(i => IncrementalUpdate.MapRef((PdfRef)i))) + "]")), "page 1");
        Verdict("a comment that runs a script", PdfLaterChanges.NotPermitted, Annotate(open, "<< /Subtype /Link /Rect [0 0 9 9] /A << /S /JavaScript /JS (x) >> >>"), "no comment");
        Verdict("a file as a comment", PdfLaterChanges.NotPermitted, Annotate(open, "<< /Subtype /FileAttachment /Rect [0 0 9 9] >>"), "no comment");
        Verdict("a field slipped in as a comment", PdfLaterChanges.NotPermitted, Annotate(open, "<< /Subtype /Widget /FT /Tx /T (x) /Rect [0 0 9 9] >>"), "no comment");
    }

    private static void Oversized(TestPki pki)
    {
        // Six hundred updates: more than any honest file has, and work that grows with the square of them.
        byte[] c = Certified(pki);
        var file = new MemoryStream();
        file.Write(c);
        long prev = IncrementalUpdate.StartXref(c);
        PdfReader r = PdfReader.Open(c);
        for (int i = 0; i < 600; i++)
        {
            long at = file.Position;
            file.Write(Encoding.ASCII.GetBytes($"xref\n0 0\ntrailer\n<< /Size {((PdfNumber)r.Trailer.Get("Size")!).IntValue} /Root {Root(c)} 0 R /Prev {prev} >>\nstartxref\n{at}\n%%EOF\n"));
            prev = at;
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Verdict("six hundred updates", PdfLaterChanges.Unknown, file.ToArray(), "too many updates");
        Check("refused in seconds", clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());
    }

    private static void Robust(TestPki pki)
    {
        // What follows a signature is mutated, so the signature stays intact and the judging runs: no mutation of the
        // update may end in anything but a verdict, and none that changes a page may be called permitted.
        byte[] c = Certified(pki);
        byte[] filled = PdfSigner.Sign(PdfForm.Fill(c, f => f.SetValue("buyer.name", "Maija")), pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature", SigningTime = Time });
        byte[] page = Edit(filled, Page(filled), ("Rotate", "90"));
        FuzzTests.RunOn("later changes", [filled[c.Length..], Packed(c, Field(c, "buyer.name"), "V", "(x)")[c.Length..]], tail => PdfSignatureVerifier.Verify([.. c, .. tail]));
        FuzzTests.RunOn("a page changed later", [page[filled.Length..]], tail =>
        {
            byte[] whole = [.. filled, .. tail];
            PdfReader r = PdfReader.Open(whole);
            foreach (PdfSignatureInfo s in PdfSignatureVerifier.Verify(whole))
                if (s.LaterChanges is PdfLaterChanges.Permitted or PdfLaterChanges.None && !s.CoversWholeDocument && r.PageCount > 0 && r.GetPageRotation(0) != 0 && s.IsIntact)
                    throw new InvalidOperationException($"a turned page was called {s.LaterChanges}");
        });
    }
}
