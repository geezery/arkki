using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Filling a signed file as an incremental update: the signatures stay valid, and what they forbid is refused.
/// Checked by Arkki's verifier, and by pdfsig and pyHanko where they are installed.
/// </summary>
internal static class SignedFormFillTests
{
    public static void Run()
    {
        var pki = new TestPki();
        var roots = new X509Certificate2Collection(pki.Root);

        CertifiedContract(pki, roots);
        Refusals(pki);
        Locks();
        OtherFiles(pki, roots);
        BadFiles(pki);
    }

    /// <summary>A contract with one field of each kind and a place for the second party to sign.</summary>
    private static byte[] Contract()
    {
        var doc = new PdfDocument();
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage();
        page.Canvas.Text(font, 14, 72, 50, "Sopimus");
        page.AddTextField("buyer.name", 72, 72, 200, 18);
        page.AddTextField("buyer.notes", 72, 100, 300, 50, multiline: true);
        page.AddCheckBox("agree", 72, 160, 12);
        page.AddRadioButton("delivery", "post", 72, 180, 12, selected: true);
        page.AddRadioButton("delivery", "courier", 92, 180, 12);
        page.AddComboBox("country", 72, 200, 120, 18, ["Suomi", "Norge"]);
        page.AddListBox("extras", 72, 225, 120, 40, ["Gift wrap", "Insurance", "Express"], multiSelect: true);
        page.AddSignatureField("buyer.signature", 72, 300, 200, 50);
        return doc.ToArray();
    }

    private static void CertifiedContract(TestPki pki, X509Certificate2Collection roots)
    {
        byte[] contract = Contract();
        byte[] certified = PdfSigner.Sign(contract, pki.Signer, new PdfSignatureOptions { FieldName = "Seller", Certification = PdfCertificationLevel.FormFilling });

        byte[] filled = PdfForm.Fill(certified, form =>
        {
            Equal("the form of the file is handed over", 6, form.Fields.Count(f => f.Kind != PdfFieldKind.Signature));
            form.SetValue("buyer.name", "Maija Meikäläinen");
            form.SetValue("buyer.notes", "Rivi 1\nRivi 2");
            form.SetChecked("agree", true);
            form.SetValue("country", "Norge");
        });
        Check("filling appends: the signed file is a prefix of the result", filled.Length > certified.Length && filled.AsSpan(0, certified.Length).SequenceEqual(certified));
        External.QpdfClean("certified and filled", filled);

        var sigs = PdfSignatureVerifier.Verify(filled, roots);
        Equal("filled: one signature", 1, sigs.Count);
        Check("filled: the certification is intact", sigs[0].IsIntact && sigs[0].ChainTrusted == true, sigs[0].Problem);
        Check("filled: it no longer covers the whole file", !sigs[0].CoversWholeDocument);
        Equal("filled: the certification level reads back", PdfCertificationLevel.FormFilling, sigs[0].Certification);

        var values = PdfReader.Open(filled).GetFormFields().ToDictionary(f => f.Name);
        Equal("filled: text", "Maija Meikäläinen", values["buyer.name"].Value);
        Equal("filled: multiline text", "Rivi 1\nRivi 2", values["buyer.notes"].Value);
        Check("filled: check box", values["agree"].IsChecked);
        Equal("filled: the untouched radio group keeps its choice", "post", values["delivery"].Value);
        Equal("filled: combo box", "Norge", values["country"].Value);
        Check("filled: the untouched list box has no value", values["extras"].Values.Count == 0);
        string update = Encoding.Latin1.GetString(filled, certified.Length, filled.Length - certified.Length);
        Check("filled: the new appearance is in the update", update.Contains("(Maija Meik\u00E4l\u00E4inen) Tj") && update.Contains("/Prev "), update);
        Check("filled: only fields, widgets and appearances were written", !update.Contains("/Type /Catalog") && !update.Contains("/Type /Page"));
        Check("filling is repeatable: the same bytes again", filled.AsSpan().SequenceEqual(PdfForm.Fill(certified, f =>
        {
            f.SetValue("buyer.name", "Maija Meikäläinen");
            f.SetValue("buyer.notes", "Rivi 1\nRivi 2");
            f.SetChecked("agree", true);
            f.SetValue("country", "Norge");
        })));
        Check("nothing set: the file comes back as it was", ReferenceEquals(certified, PdfForm.Fill(certified, _ => { })));

        string? text = External.PopplerText(filled);
        if (text is not null) Check("poppler shows the filled value", text.Contains("Maija Meikäläinen"), text);
        string? py = External.PyPdf(filled, "f = pypdf.PdfReader(sys.argv[1]).get_fields()\nprint(f['buyer.name'].get('/V'), f['agree'].get('/V'), f['country'].get('/V'))");
        if (py is not null) Equal("pypdf reads the filled values", "Maija Meikäläinen /Yes Norge", py.Trim());

        // The second party signs in its field; both signatures hold.
        byte[] countersigned = PdfSigner.Sign(filled, pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature" });
        External.QpdfClean("certified, filled and countersigned", countersigned);
        var both = PdfSignatureVerifier.Verify(countersigned, roots);
        Equal("countersigned: two signatures", 2, both.Count);
        PdfSignatureInfo seller = both.Single(s => s.FieldName == "Seller"), buyer = both.Single(s => s.FieldName == "buyer.signature");
        Check("countersigned: the certification is still intact", seller.IsIntact && !seller.CoversWholeDocument && seller.ChainTrusted == true, seller.Problem);
        Check("countersigned: the new signature is intact and covers the whole file", buyer.IsIntact && buyer.CoversWholeDocument && buyer.ChainTrusted == true, buyer.Problem);
        Equal("countersigned: the values are still there", "Maija Meikäläinen", PdfReader.Open(countersigned).GetFormFields().First(f => f.Name == "buyer.name").Value);

        // A second round of filling after the second signature keeps both: a radio group and a list box this time.
        byte[] amended = PdfForm.Fill(countersigned, form =>
        {
            form.SetValue("delivery", "courier");
            form.SetValues("extras", ["Insurance", "Express"]);
        });
        var later = PdfSignatureVerifier.Verify(amended, roots);
        Check("amended: both signatures are intact, neither covers the whole file", later.Count == 2 && later.All(s => s.IsIntact && !s.CoversWholeDocument));
        var amendedValues = PdfReader.Open(amended).GetFormFields().ToDictionary(f => f.Name);
        Equal("amended: the radio group took its value", "courier", amendedValues["delivery"].Value);
        Equal("amended: the list box took both values", "Insurance,Express", string.Join(",", amendedValues["extras"].Values));
        string states = Encoding.Latin1.GetString(amended, countersigned.Length, amended.Length - countersigned.Length);
        Check("amended: the buttons show the new choice", states.Contains("/AS /courier") && states.Contains("/AS /Off"), states);
        External.QpdfClean("amended after two signatures", amended);
        string? amendedPy = External.PyPdf(amended, "f = pypdf.PdfReader(sys.argv[1]).get_fields()\nprint(f['delivery'].get('/V'), f['extras'].get('/V'))");
        if (amendedPy is not null) Equal("pypdf reads the amended values", "/courier ['Insurance', 'Express']", amendedPy.Trim());

        // ---- external validators ----
        SigningTests.PdfSigs(filled, "certified and filled", 1);
        SigningTests.PdfSigs(countersigned, "certified, filled and countersigned", 2);
        SigningTests.PyHanko(filled, pki, "certified and filled", expectTimestamp: false);
        SigningTests.PyHanko(countersigned, pki, "certified, filled and countersigned", expectTimestamp: false);
        SigningTests.PdfSigs(amended, "amended after two signatures", 2);
        SigningTests.PyHanko(amended, pki, "amended after two signatures", expectTimestamp: false);
        // pyHanko also classifies what was appended after a signature. Its rules know fields that are their own widget
        // (text, check box, choice); a change to a radio group's buttons, which are objects of their own, it does not
        // classify as form filling whoever makes it, so the amended file is not put to this check.
        PyHankoChanges(filled, pki, "certified and filled", ["Seller ENTIRE_REVISION FORM_FILLING True"]);
        PyHankoChanges(countersigned, pki, "certified, filled and countersigned",
            ["Seller ENTIRE_REVISION FORM_FILLING True", "buyer.signature ENTIRE_FILE NONE True"]);
    }

    private static void Refusals(TestPki pki)
    {
        byte[] contract = Contract();

        // A certification that allows no changes locks every field.
        byte[] closed = PdfSigner.Sign(contract, pki.Signer, new PdfSignatureOptions { Certification = PdfCertificationLevel.NoChanges });
        Throws<InvalidOperationException>("no changes allowed: a text field refuses", () => PdfForm.Fill(closed, f => f.SetValue("buyer.name", "x")));
        Throws<InvalidOperationException>("no changes allowed: a check box refuses", () => PdfForm.Fill(closed, f => f.SetChecked("agree", true)));
        Throws<InvalidOperationException>("no changes allowed: a choice refuses", () => PdfForm.Fill(closed, f => f.SetValues("extras", ["Express"])));
        try { PdfForm.Fill(closed, f => f.SetValue("buyer.name", "x")); }
        catch (InvalidOperationException e) { Check("the refusal says which field and why", e.Message.Contains("'buyer.name'") && e.Message.Contains("allows no changes"), e.Message); }
        Check("no changes allowed: reading the form is fine", ReferenceEquals(closed, PdfForm.Fill(closed, f => _ = f.Fields.Count)));

        // The other levels, and a signature that certifies nothing, allow filling.
        foreach (PdfCertificationLevel level in new[] { PdfCertificationLevel.None, PdfCertificationLevel.FormFilling, PdfCertificationLevel.FormFillingAndAnnotations })
        {
            byte[] signed = PdfSigner.Sign(contract, pki.Signer, new PdfSignatureOptions { Certification = level });
            byte[] filled = PdfForm.Fill(signed, f => f.SetValue("buyer.name", "x"));
            Check($"{level}: filling keeps the signature intact", PdfSignatureVerifier.Verify(filled)[0].IsIntact);
        }

        // Arguments and files that cannot be filled this way.
        Throws<ArgumentNullException>("a null file is refused", () => PdfForm.Fill(null!, _ => { }));
        Throws<ArgumentNullException>("a null action is refused", () => PdfForm.Fill(contract, null!));
        Throws<KeyNotFoundException>("an unknown field is refused", () => PdfForm.Fill(contract, f => f.SetValue("nope", "x")));
        Throws<ArgumentException>("an unknown option is refused", () => PdfForm.Fill(contract, f => f.SetValue("country", "Sverige")));
        Throws<InvalidOperationException>("flattening is not an update", () => PdfForm.Fill(contract, f => f.Flatten()));
        Throws<InvalidDataException>("a file that is no PDF is refused", () => PdfForm.Fill("not a pdf"u8.ToArray(), _ => { }));
        var encrypted = new PdfDocument { Encryption = new PdfEncryption("pw") };
        encrypted.AddPage().AddTextField("a", 10, 10, 100, 18);
        Throws<NotSupportedException>("an encrypted file is refused", () => PdfForm.Fill(encrypted.ToArray(), f => f.SetValue("a", "x")));
        byte[] xfa = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(LockFile(null, null)).Replace("/SigFlags 3", "/XFA []    "));
        Throws<NotSupportedException>("an XFA form is refused", () => PdfForm.Fill(xfa, f => f.SetValue("a", "x")));
        var openly = new PdfDocument { Encryption = new PdfEncryption("", "owner") };
        openly.AddPage().AddTextField("a", 10, 10, 100, 18);
        Throws<NotSupportedException>("an encrypted file with an empty password is refused too", () => PdfForm.Fill(openly.ToArray(), f => f.SetValue("a", "x")));
    }

    /// <summary>
    /// Field locks, which Arkki reads but does not write: files made by hand, with signature dictionaries that only
    /// say what they lock.
    /// </summary>
    private static void Locks()
    {
        static string[] Filled(byte[] pdf, params string[] names)
        {
            var done = new List<string>();
            foreach (string name in names)
            {
                try { PdfForm.Fill(pdf, f => f.SetValue(name, "x")); done.Add(name); }
                catch (InvalidOperationException) { }
            }
            return [.. done];
        }
        string[] all = ["a", "b", "group.c", "group.d"];
        const string include = "/Reference [<< /Type /SigRef /TransformMethod /FieldMDP /TransformParams << /Type /TransformParams /Action /Include /Fields [(a) (group)] /V /1.2 >> >>]";
        const string exclude = "/Reference [<< /Type /SigRef /TransformMethod /FieldMDP /TransformParams << /Type /TransformParams /Action /Exclude /Fields [(a)] /V /1.2 >> >>]";
        const string everything = "/Reference [<< /Type /SigRef /TransformMethod /FieldMDP /TransformParams << /Type /TransformParams /Action /All /V /1.2 >> >>]";

        Equal("no signature: every field can be filled", "a,b,group.c,group.d", string.Join(",", Filled(LockFile(null, null), all)));
        Equal("an empty signature field's lock is only a plan", "a,b,group.c,group.d", string.Join(",", Filled(LockFile(null, "/Lock << /Type /SigFieldLock /Action /All >>"), all)));
        Equal("a signature without locks allows filling", "a,b,group.c,group.d", string.Join(",", Filled(LockFile("", null), all)));
        Equal("Include locks the named fields, and those under a named parent", "b", string.Join(",", Filled(LockFile(include, null), all)));
        Equal("Exclude locks all but the named", "a", string.Join(",", Filled(LockFile(exclude, null), all)));
        Equal("All locks every field", "", string.Join(",", Filled(LockFile(everything, null), all)));
        Equal("a signed field's own lock counts", "a,group.c,group.d", string.Join(",", Filled(LockFile("", "/Lock << /Type /SigFieldLock /Action /Include /Fields [(b)] >>"), all)));
        Equal("a lock's permission 1 allows no changes", "", string.Join(",", Filled(LockFile("", "/Lock << /Type /SigFieldLock /Action /Include /Fields [(b)] /P 1 >>"), all)));
        Equal("a certification with no changes, by hand", "",
            string.Join(",", Filled(LockFile("/Reference [<< /TransformMethod /DocMDP /TransformParams << /P 1 >> >>]", null), all)));
        try { PdfForm.Fill(LockFile(include, null), f => f.SetValue("group.c", "x")); }
        catch (InvalidOperationException e) { Check("the refusal names the signature that locked the field", e.Message.Contains("'group.c'") && e.Message.Contains("'sig'") && e.Message.Contains("locked"), e.Message); }

        byte[] ok = PdfForm.Fill(LockFile(include, null), f => f.SetValue("b", "free"));
        Equal("a field the lock leaves out is filled", "free", PdfReader.Open(ok).GetFormFields().First(f => f.Name == "b").Value);
        External.QpdfClean("filled beside a field lock", ok);
    }

    /// <summary>
    /// A one-page form by hand: text fields a, b, group.c and group.d, and a signature field "sig". With
    /// <paramref name="signature"/> the field is signed by a dictionary with these extra entries; <paramref name="fieldEntries"/>
    /// are extra entries of the signature field itself.
    /// </summary>
    internal static byte[] LockFile(string? signature, string? fieldEntries)
    {
        string Text(string name, int y, string parent = "") =>
            $"<< /Type /Annot /Subtype /Widget /FT /Tx /T ({name}) {parent}/Rect [50 {y} 250 {y + 18}] /F 4 /P 3 0 R /DA (/Helv 10 Tf 0 g) >>";
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R 6 0 R 9 0 R] /SigFlags 3 >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Annots [4 0 R 5 0 R 7 0 R 8 0 R 9 0 R] >>",
            Text("a", 700),
            Text("b", 670),
            "<< /T (group) /Kids [7 0 R 8 0 R] >>",
            Text("c", 640, "/Parent 6 0 R "),
            Text("d", 610, "/Parent 6 0 R "),
            $"<< /Type /Annot /Subtype /Widget /FT /Sig /T (sig) /Rect [0 0 0 0] /F 132 /P 3 0 R {fieldEntries}{(signature is null ? "" : " /V 10 0 R")} >>",
        };
        if (signature is not null) objects.Add($"<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /ETSI.CAdES.detached /ByteRange [0 0 0 0] /Contents <00> {signature} >>");

        var b = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(b.Length);
            b.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }
        int xref = b.Length;
        b.Append("xref\n0 ").Append(objects.Count + 1).Append("\n0000000000 65535 f \n");
        foreach (int o in offsets) b.Append(o.ToString("D10")).Append(" 00000 n \n");
        b.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
        return Encoding.Latin1.GetBytes(b.ToString());
    }

    private static void OtherFiles(TestPki pki, X509Certificate2Collection roots)
    {
        // Another producer's form, signed here and then filled: fields under a parent, values replaced.
        byte[] signed = PdfSigner.Sign(TestData.Pdf("form-pypdf"), pki.Signer);
        byte[] filled = PdfForm.Fill(signed, form =>
        {
            form.SetValue("name", "Uusi nimi");
            form.SetValue("customer.email", "a@b.fi");
            form.SetChecked("agree", true);
        });
        var s = PdfSignatureVerifier.Verify(filled, roots)[0];
        Check("pypdf form: the signature is intact after filling", s.IsIntact && !s.CoversWholeDocument, s.Problem);
        var back = PdfReader.Open(filled).GetFormFields().ToDictionary(f => f.Name);
        Check("pypdf form: the values are filled", back["name"].Value == "Uusi nimi" && back["customer.email"].Value == "a@b.fi" && back["agree"].IsChecked);
        External.QpdfClean("signed pypdf form, filled", filled);
        SigningTests.PdfSigs(filled, "signed pypdf form, filled", 1);
        SigningTests.PyHanko(filled, pki, "signed pypdf form, filled", expectTimestamp: false);
        string? py = External.PyPdf(filled, "f = pypdf.PdfReader(sys.argv[1]).get_fields()\nprint(f['name'].get('/V'), f['customer.email'].get('/V'), f['agree'].get('/V'))");
        if (py is not null) Check("pypdf reads the values filled into its form", py.Contains("Uusi nimi a@b.fi /Yes"), py);

        // An unsigned file is filled the same way, and a file without an identifier gets the same one every time.
        byte[] plain = PdfForm.Fill(TestData.Pdf("reportlab-form"), f => f.SetValue("customer", "Updated"));
        var plainFields = PdfReader.Open(plain).GetFormFields().ToDictionary(f => f.Name);
        Check("an unsigned form is filled by an update too", plainFields["customer"].Value == "Updated" && plainFields["reference"].Value == "A-123");
        External.QpdfClean("ReportLab form filled by an update", plain);
        byte[] byHand = LockFile(null, null);
        Check("a file without an identifier is filled the same way twice",
            PdfForm.Fill(byHand, f => f.SetValue("a", "x")).AsSpan().SequenceEqual(PdfForm.Fill(byHand, f => f.SetValue("a", "x"))));

        // A file whose cross-reference is a stream, with its fields in object streams, gets a stream update.
        byte[] streamed = TestData.Pdf("objstm");
        var withField = PdfDocument.Open(streamed);
        withField.Pages[0].AddTextField("added", 300, 300, 100, 18);
        byte[]? packed = Qpdf(withField.ToArray(), "--object-streams=generate");
        if (packed is not null)
        {
            byte[] packedSigned = PdfSigner.Sign(packed, pki.Signer);
            byte[] packedFilled = PdfForm.Fill(packedSigned, f => f.SetValue("added", "in a stream"));
            Check("object-stream file: the signature is intact after filling", PdfSignatureVerifier.Verify(packedFilled, roots)[0].IsIntact);
            Equal("object-stream file: the value is filled", "in a stream", PdfReader.Open(packedFilled).GetFormFields().First(f => f.Name == "added").Value);
            External.QpdfClean("object-stream file, signed and filled", packedFilled);
            SigningTests.PdfSigs(packedFilled, "object-stream file, signed and filled", 1);
            SigningTests.PyHanko(packedFilled, pki, "object-stream file, signed and filled", expectTimestamp: false);
        }
    }

    private static void BadFiles(TestPki pki)
    {
        byte[] certified = PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling });
        const string locked = "/Reference [<< /Type /SigRef /TransformMethod /FieldMDP /TransformParams << /Action /Include /Fields [(a) (group)] >> >>]";
        FuzzTests.RunOn("fill: mutated signed forms", [certified, LockFile(locked, "/Lock << /Action /Exclude /Fields [(b)] /P 2 >>"), TestData.Pdf("form-pypdf")], data =>
            PdfForm.Fill(data, form =>
            {
                foreach (PdfFormField f in form.Fields)
                {
                    // A lock is the file's to state; what must not happen is any other failure.
                    try
                    {
                        switch (f.Kind)
                        {
                            case PdfFieldKind.Text: form.SetValue(f.Name, "x"); break;
                            case PdfFieldKind.CheckBox: form.SetChecked(f.Name, true); break;
                            case PdfFieldKind.RadioButton or PdfFieldKind.Choice when f.Options.Count > 0: form.SetValue(f.Name, f.Options[0]); break;
                        }
                    }
                    catch (InvalidOperationException) { }
                }
            }));
    }

    /// <summary>Runs qpdf on the file and returns what it writes; null when qpdf is not installed.</summary>
    private static byte[]? Qpdf(byte[] pdf, params string[] options)
    {
        if (External.Run("qpdf", pdf, "--version") is null) return null;
        string input = Path.Combine(Path.GetTempPath(), $"arkki-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(input, pdf);
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("qpdf") { RedirectStandardOutput = true, UseShellExecute = false };
            foreach (string a in (string[])[.. options, input, "-"]) psi.ArgumentList.Add(a);
            var output = new MemoryStream();
            using var p = System.Diagnostics.Process.Start(psi)!;
            p.StandardOutput.BaseStream.CopyTo(output);
            p.WaitForExit();
            return output.ToArray();
        }
        finally { File.Delete(input); }
    }

    /// <summary>
    /// pyHanko's view of what happened after each signature: how much of the file it covers, what kind of change
    /// followed it, and whether that change is one the document's certification allows.
    /// </summary>
    internal static void PyHankoChanges(byte[] pdf, TestPki pki, string name, string[] expected)
    {
        if (!External.HasPythonModule(pdf, "pyhanko.sign.validation")) return;
        string rootPath = Path.Combine(Path.GetTempPath(), $"arkki-root-{Guid.NewGuid():N}.pem");
        File.WriteAllText(rootPath, pki.RootPem);
        try
        {
            const string script = """
import sys
from asn1crypto import pem, x509
from pyhanko.pdf_utils.reader import PdfFileReader
from pyhanko.sign.validation import validate_pdf_signature
from pyhanko_certvalidator import ValidationContext
root = x509.Certificate.load(pem.unarmor(open(sys.argv[2], 'rb').read())[2])
with open(sys.argv[1], 'rb') as f:
    for s in PdfFileReader(f).embedded_signatures:
        vc = ValidationContext(trust_roots=[root], allow_fetching=False, revocation_mode='soft-fail')
        st = validate_pdf_signature(s, vc)
        level = st.modification_level
        print(s.field_name, st.coverage.name, level.name if level is not None else None, st.docmdp_ok and st.bottom_line)
""";
            var r = External.Run("python3", pdf, "-c", script, "{file}", rootPath);
            if (r is null) return;
            string[] lines = r.Value.StandardOutput.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
            Check($"{name}: pyHanko finds only changes the certification allows", r.Value.Exit == 0 && lines.SequenceEqual(expected), r.Value.Output);
        }
        finally { File.Delete(rootPath); }
    }
}
