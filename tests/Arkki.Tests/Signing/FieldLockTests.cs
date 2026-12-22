using System.Security.Cryptography.X509Certificates;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Signatures that lock form fields: what they write, what can be filled afterwards, and that everyone's signature holds.</summary>
internal static class FieldLockTests
{
    // Within the validity of the certificates TestPki makes, which starts a day before the test runs.
    internal static readonly DateTimeOffset Time = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds());

    public static void Run()
    {
        // A form nested deeper than locks are looked for is refused, so a lock deep inside cannot go unseen.
        string deep = string.Concat(Enumerable.Range(1, 40).Select(i => $"<< /T (f{i}) /Kids [ ")) + "<< /T (leaf) /FT /Tx >>" + string.Concat(Enumerable.Repeat(" ] >>", 41));
        byte[] tower = HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [ 4 0 R ] >> >>", HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>", "<< /T (f0) /Kids [ " + deep + " ] >>");
        Throws<InvalidDataException>("a form nested past the lock limit is refused when filled", () => PdfForm.Fill(tower, f => { }));

        var pki = new TestPki();
        TwoParties(pki);
        Scopes(pki);
        WhatIsWritten(pki);
        Refusals(pki);
        FuzzTests.RunOn("signing with a lock", [Contract()], data => // a file that cannot be signed is refused as an argument
        {
            try { PdfSigner.Sign(data, pki.Signer, new PdfSignatureOptions { FieldName = "seller.signature", FieldLock = PdfFieldLock.All }); }
            catch (ArgumentException) { }
        });
    }

    /// <summary>A contract where each party has a name to fill and a place to sign.</summary>
    internal static byte[] Contract()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        PdfPage page = doc.AddPage();
        page.AddTextField("seller.name", 72, 72, 200, 18);
        page.AddTextField("buyer.name", 72, 100, 200, 18);
        page.AddCheckBox("agree", 72, 130, 12);
        page.AddSignatureField("seller.signature", 72, 200, 200, 50);
        page.AddSignatureField("buyer.signature", 72, 300, 200, 50);
        return doc.ToArray();
    }

    private static bool CanFill(byte[] pdf, string name)
    {
        try { PdfForm.Fill(pdf, f => { if (name == "agree") f.SetChecked(name, true); else f.SetValue(name, "x"); }); return true; }
        catch (InvalidOperationException) { return false; }
    }

    private static string Open(byte[] pdf) => string.Join(",", ((string[])["seller.name", "buyer.name", "agree"]).Where(n => CanFill(pdf, n)));

    private static bool StartsWith(byte[] longer, byte[] shorter) => longer.Length > shorter.Length && longer.AsSpan(0, shorter.Length).SequenceEqual(shorter);

    private static void TwoParties(TestPki pki)
    {
        // The seller fills its part and signs, locking it; the buyer fills the rest and signs, locking everything.
        byte[] filled = PdfForm.Fill(Contract(), f => f.SetValue("seller.name", "Myyjä Oy"));
        byte[] sold = PdfSigner.Sign(filled, pki.Signer, new PdfSignatureOptions
        {
            FieldName = "seller.signature", Certification = PdfCertificationLevel.FormFilling, FieldLock = PdfFieldLock.Only("seller.name"), SigningTime = Time,
        });
        Equal("the locked field refuses, the others do not", "buyer.name,agree", Open(sold));
        byte[] answered = PdfForm.Fill(sold, f => { f.SetValue("buyer.name", "Ostaja Ky"); f.SetChecked("agree", true); });
        byte[] bought = PdfSigner.Sign(answered, pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature", FieldLock = PdfFieldLock.All, SigningTime = Time });
        Equal("after the last signature nothing can be filled", "", Open(bought));

        Check("each step leaves the bytes before it alone", StartsWith(sold, filled) && StartsWith(answered, sold) && StartsWith(bought, answered));
        var both = PdfSignatureVerifier.Verify(bought, new X509Certificate2Collection(pki.Root));
        Check("both signatures hold", both.Count == 2 && both.All(s => s.IsIntact && s.ChainTrusted == true), string.Join("; ", both.Select(s => s.Problem)));
        Equal("the certification reads back beside the lock", PdfCertificationLevel.FormFilling, both.Single(s => s.FieldName == "seller.signature").Certification);
        var values = PdfReader.Open(bought).GetFormFields().ToDictionary(f => f.Name);
        Check("the locked values are as signed", values["seller.name"].Value == "Myyjä Oy" && values["buyer.name"].Value == "Ostaja Ky");

        External.QpdfClean("signed with locks", bought);
        SigningTests.PdfSigs(bought, "signed with locks", 2);
        SigningTests.PyHanko(bought, pki, "signed with locks", expectTimestamp: false);

        // pyHanko's view of the changes, with a check box locked. pyHanko (0.38) calls every later change a breach when
        // a locked text field has an appearance older than the signature, although nothing touched it: its rule for
        // appearances replaced in place takes "not changed in the signed revision" for "changed after it".
        byte[] agreed = PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions
        {
            FieldName = "seller.signature", Certification = PdfCertificationLevel.FormFilling, FieldLock = PdfFieldLock.Only("agree"),
        });
        byte[] named = PdfForm.Fill(agreed, f => f.SetValue("buyer.name", "Ostaja Ky"));
        SignedFormFillTests.PyHankoChanges(PdfSigner.Sign(named, pki.EcSigner, new PdfSignatureOptions { FieldName = "buyer.signature", FieldLock = PdfFieldLock.All }), pki, "a locked check box",
            ["seller.signature ENTIRE_REVISION FORM_FILLING True", "buyer.signature ENTIRE_FILE NONE True"]);
    }

    private static void Scopes(TestPki pki)
    {
        byte[] Signed(PdfFieldLock? fieldLock) => PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "New", FieldLock = fieldLock });
        Equal("no lock", "seller.name,buyer.name,agree", Open(Signed(null)));
        Equal("all", "", Open(Signed(PdfFieldLock.All)));
        Equal("only some", "seller.name", Open(Signed(PdfFieldLock.Only("buyer.name", "agree"))));
        Equal("a group's name stands for its fields", "buyer.name,agree", Open(Signed(PdfFieldLock.Only("seller"))));
        Equal("all but some", "buyer.name", Open(Signed(PdfFieldLock.AllExcept("buyer"))));

        var doc = new PdfDocument();
        doc.AddPage().AddTextField("nimi (ä) \u20AC", 72, 72, 200, 18);
        byte[] odd = PdfSigner.Sign(doc.ToArray(), pki.Signer, new PdfSignatureOptions { FieldLock = PdfFieldLock.Only("nimi (ä) \u20AC") });
        Throws<InvalidOperationException>("a name with letters of every kind", () => PdfForm.Fill(odd, f => f.SetValue("nimi (ä) \u20AC", "x")));
        Check("and the signature holds", PdfSignatureVerifier.Verify(odd)[0].IsIntact);
    }

    private static void WhatIsWritten(TestPki pki)
    {
        byte[] Sign(byte[] pdf, string field, PdfFieldLock? fieldLock) =>
            PdfSigner.Sign(pdf, pki.Signer, new PdfSignatureOptions { FieldName = field, FieldLock = fieldLock, SigningTime = Time });
        foreach (string field in (string[])["seller.signature", "New"])
        {
            byte[] signed = Sign(Contract(), field, PdfFieldLock.AllExcept("buyer.name"));
            PdfReader reader = PdfReader.Open(signed);
            var dict = (PdfDict)reader.GetObject(reader.GetFormFields().Single(f => f.Name == field).ObjectNumber)!;
            var fieldLock = reader.Resolve(dict.Get("Lock")) as PdfDict;
            Check($"{field}: the field's lock is an object of its own", dict.Get("Lock") is PdfRef && fieldLock!.IsType("SigFieldLock") && fieldLock.Get("Action") is PdfName { Encoded: "Exclude" });
            Check($"{field}: the signature says it too, with the document as its data",
                Encoding.Latin1.GetString(signed).Contains("/TransformMethod /FieldMDP /DigestMethod /SHA256 /Data 1 0 R /TransformParams << /Type /TransformParams /Action /Exclude /Fields [(buyer.name)] /V /1.2 >>")
                || Encoding.Latin1.GetString(signed).Contains($"/Data {((PdfRef)reader.Trailer.Get("Root")!).Number} 0 R"));
            Check($"{field}: signing twice gives the same bytes", signed.AsSpan().SequenceEqual(Sign(Contract(), field, PdfFieldLock.AllExcept("buyer.name"))));
        }
        string plain = Encoding.Latin1.GetString(Sign(Contract(), "New", null));
        Check("without a lock nothing is written about one", !plain.Contains("/Lock") && !plain.Contains("/Reference"));
    }

    private static void Refusals(TestPki pki)
    {
        Throws<ArgumentException>("no names", () => PdfFieldLock.Only());
        Throws<ArgumentException>("an empty name", () => PdfFieldLock.AllExcept("a", ""));
        Throws<ArgumentNullException>("null names", () => PdfFieldLock.Only(null!));
        Throws<ArgumentException>("a field the document does not have", () => PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldLock = PdfFieldLock.Only("sellr.name") }));
        Throws<ArgumentException>("part of a name is no group", () => PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldLock = PdfFieldLock.Only("sell") }));

        // Signing against an earlier signature.
        byte[] Next(byte[] pdf, string field) => PdfSigner.Sign(pdf, pki.EcSigner, new PdfSignatureOptions { FieldName = field });
        byte[] all = PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "seller.signature", FieldLock = PdfFieldLock.All });
        Throws<InvalidOperationException>("a locked signature field is not signed", () => Next(all, "buyer.signature"));
        Throws<InvalidOperationException>("nor is a new one added when everything is locked", () => Next(all, "New"));
        Throws<ArgumentException>("a field that is signed already is told as such", () => Next(all, "seller.signature"));
        byte[] closed = PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "seller.signature", Certification = PdfCertificationLevel.NoChanges });
        Throws<InvalidOperationException>("a document that allows no changes is not signed", () => Next(closed, "buyer.signature"));
        try { Next(closed, "New"); Check("nor in a new field", false); }
        catch (InvalidOperationException e) { Check("the refusal says which field and why", e.Message.Contains("'New'") && e.Message.Contains("allows no changes"), e.Message); }
        foreach (byte[] pdf in (byte[][])[all, closed])
        {
            byte[] stamped = PdfSigner.AddDocumentTimestampAsync(pdf, pki.TimestampAuthority()).GetAwaiter().GetResult();
            Check("a document timestamp is always allowed", PdfSignatureVerifier.Verify(stamped).All(s => s.IsIntact && s.LaterChanges is PdfLaterChanges.None or PdfLaterChanges.Permitted));
        }
        byte[] open = PdfSigner.Sign(Contract(), pki.Signer, new PdfSignatureOptions { FieldName = "seller.signature", FieldLock = PdfFieldLock.AllExcept("buyer") });
        Check("a field left open is signed", PdfSignatureVerifier.Verify(Next(open, "buyer.signature")).All(s => s.IsIntact));

        // A field another program made with a lock of its own.
        byte[] planned = SignedFormFillTests.LockFile(null, "/Lock << /Type /SigFieldLock /Action /Include /Fields [(b) (a)] >>");
        byte[] Sign(PdfFieldLock fieldLock) => PdfSigner.Sign(planned, pki.Signer, new PdfSignatureOptions { FieldName = "sig", FieldLock = fieldLock });
        Throws<ArgumentException>("another lock than the field's own", () => Sign(PdfFieldLock.All));
        Throws<ArgumentException>("other names than the field's own", () => Sign(PdfFieldLock.Only("a")));
        Check("the same one is fine", PdfSignatureVerifier.Verify(Sign(PdfFieldLock.Only("a", "b")))[0].IsIntact);
    }
}
