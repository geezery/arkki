using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Signing;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A form an archive keeps: PDF/A-2a and PDF/UA-1 at once, with its fields in an embedded font. Filled and signed it is
/// still both, for a fill or a signature that would end that is refused and not written.
/// </summary>
internal static class RecordsRequest
{
    private static readonly Color Ink = Color.FromHex("#22262E"), Wine = Color.FromHex("#7A2E3A"), Pale = Color.FromHex("#F6F1EA"), Muted = Color.FromHex("#6B6459");

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Request for records", "City Archives of Kaleva");
        doc.PdfA = PdfAProfile.A2a;
        // PDF/A wants every font in the file, also the one a viewer writes the fields in.
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        var body = new TextStyle(type.Sans, 9.5, Ink: Ink, LineHeight: 1.45);
        var small = body with { Size = 8, Ink = Muted };
        var kit = new FormKit(type.Sans, Ink);

        Element Part(string title, params Element[] content) => new Column(
            new TextBlock(title, body with { Size = 12, Bold = true, Ink = Wine }) { HeadingLevel = 2 },
            new Column(content) { Spacing = 8 }.Space(7)).Padding(14, 12, 14, 13).Background(Pale, 5).Space(0, 10).KeepTogether();

        new FlowDocument
        {
            Margins = Margins.Mm(20, 18, 20, 16),
            Footer = p => new TextBlock($"City Archives of Kaleva  \u00B7  form R-3  \u00B7  kept for good as PDF/A-2a  \u00B7  page {p.PageNumber} of {p.PageCount}", small, HAlign.Center),
            Content = new Column(
                new TextBlock("City Archives of Kaleva", small with { Bold = true, Ink = Wine }),
                new TextBlock("Request for records", new TextStyle(type.Serif, 26, Bold: true, Ink: Ink, LineHeight: 1.2)) { HeadingLevel = 1 },
                new TextBlock("Ask for copies of records in our keeping. The request itself is kept, so this form is an archival file: it can be read in fifty " +
                    "years as it is read today, and by a screen reader.", body) { SpaceBefore = 4 },
                new Spacer(12),
                Part("Who asks",
                    kit.Text("Name (required)", "name", description: "Your name", required: true),
                    FormKit.Beside(kit.Text("Email", "email", description: "Your email address"), kit.Text("Phone", "phone", maxLength: 20, description: "Your phone number"))),
                Part("What is asked for",
                    kit.Choice("Kind of record", "kind", ["Building permit and drawings", "School report", "Minutes of the city council", "Parish register", "Photograph"], description: "The kind of record you ask for"),
                    kit.Text("Describe the record: whom or what it is about, and the years", "what", lines: 4, maxLength: 400, description: "What the record is about, and from which years"),
                    kit.Check("I need copies that the archive certifies", "certified", description: "Tick if you need certified copies"),
                    kit.Check("The copies can be sent by email", "byEmail", on: true, description: "Tick if the copies can be sent by email")),
                Part("Signature",
                    FormKit.Beside(kit.Text("Place and date", "place", description: "Place and date of signing"), kit.Signature("Signature", "signature", 46, description: "Your signature")))),
        }.RenderTo(doc);
        return doc.ToArray();
    }

    /// <summary>Filled and signed, each as an update after the file: what the archive stamped PDF/A stays PDF/A.</summary>
    public static byte[] BuildSigned()
    {
        byte[] filled = PdfForm.Fill(Build(), form =>
        {
            form.FieldFont = Faces.Sans;
            form.AllowBreakingPdfA = false; // the default, said aloud: a fill that would end PDF/A throws
            form.SetValue("name", "Åsa Lindqvist-Järvelä");
            form.SetValue("email", "asa.lindqvist@example.fi");
            form.SetValue("phone", "+358 50 555 0142");
            form.SetValue("kind", "Building permit and drawings");
            form.SetValue("what", "Rantakatu 14, the wooden house built in 1923: the building permit, the facade drawings, and the permit for the sauna added in the 1950s.");
            form.SetChecked("certified", true);
            form.SetValue("place", "Kaleva, 1 March 2027");
        });
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Åsa Lindqvist-Järvelä, C=FI", key, HashAlgorithmName.SHA256);
        using X509Certificate2 certificate = request.CreateSelfSigned(Typeset.Today.AddYears(-1), Typeset.Today.AddYears(2));
        return PdfSigner.Sign(filled, certificate, new PdfSignatureOptions
        {
            FieldName = "signature", SigningTime = Typeset.Today, Reason = "Request for records",
            // The words of the appearance are in an embedded font too; in Helvetica the signing would be refused.
            Appearance = new PdfSignatureAppearance { Text = "Åsa Lindqvist-Järvelä\n1 March 2027", Font = Faces.Bytes("IBMPlexSans-Regular.ttf"), FontSize = 9, Image = Pictures.Pen(240, 96, Color.FromHex("#22409A")) },
        });
    }
}
