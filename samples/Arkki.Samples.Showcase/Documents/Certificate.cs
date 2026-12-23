using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Signing;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A diploma with an engraved border, a seal and a verification code. The signed one is signed with an elliptic curve key
/// that stays outside the library, as in a hardware module or a signing service, and carries a visible signature with a picture.
/// </summary>
internal static class Certificate
{
    private static readonly Color Ink = Color.FromHex("#1D2A44"), Gold = Color.FromHex("#B08D3C"), Pale = Color.FromHex("#E9DFC3");

    public static byte[] Build() => Build(toSign: false);

    private static byte[] Build(bool toSign)
    {
        PdfDocument doc = Typeset.Document("Diploma, Aino Virtanen", "Nordic Academy of Craft");
        // An archival file takes no form fields, and a signature a screen reader can find needs one.
        if (!toSign) doc.PdfA = PdfAProfile.A2b;
        var type = new Typeset(doc);
        PdfPage page = doc.AddPage(PageSize.Landscape(PageSize.A4));
        PdfCanvas c = page.Canvas;
        double w = page.Width, h = page.Height, middle = w / 2;
        Border(c, w, h);
        c.SetFillColor(Gold);
        c.TextCentered(type.Sans.Bold, 11, middle, 98, "NORDIC ACADEMY OF CRAFT", PdfTag.P);
        c.SetFillColor(Ink);
        c.TextCentered(type.Display.Regular, 58, middle, 164, "Diploma", PdfTag.H1);
        c.TextCentered(type.Serif.Italic!, 15, middle, 202, "This is to certify that", PdfTag.P);
        c.TextCentered(type.Display.Regular, 36, middle, 250, "Aino Virtanen", PdfTag.P);
        c.SetStrokeColor(Gold);
        c.SetLineWidth(0.8);
        c.Line(middle - 190, 264, middle + 190, 264);
        c.TextCentered(type.Serif.Regular, 14, middle, 292, "has completed the three-year programme and passed with distinction", PdfTag.P);
        c.TextCentered(type.Serif.Regular, 14, middle, 312, "the master's examination in", PdfTag.P);
        c.TextCentered(type.Display.Regular, 24, middle, 348, "Violin Making and Restoration", PdfTag.P);
        c.TextCentered(type.Serif.Regular, 12, middle, 378, "Ikaalinen, 1 March 2027", PdfTag.P);
        c.Tag(PdfTag.Figure, "Seal of the Nordic Academy of Craft", () => Seal(c, type, middle, 452));
        foreach (var (x, name, role) in new[] { (218.0, "Dr Elina Saarikko", "Rector"), (w - 218, "Tuomas Heikkilä", "Master of the workshop") })
        {
            c.SetStrokeColor(Ink);
            c.SetLineWidth(0.6);
            c.Line(x - 82, 476, x + 82, 476);
            c.SetFillColor(Ink);
            c.TextCentered(type.Serif.Bold, 11, x, 490, name, PdfTag.P);
            c.TextCentered(type.Serif.Italic!, 10, x, 503, role, PdfTag.P);
        }
        c.Tag(PdfTag.Figure, "QR code: check this diploma at academy.example/verify/2027-0318", () => c.Barcode(new QrCode(QrErrorCorrection.L).Encode("https://academy.example/verify/2027-0318"), 74, h - 118, 42, 42));
        c.Tag(PdfTag.P, () => c.TextRotated(type.Mono.Regular, 6, 124, h - 78, 90, "2027-0318"));
        if (toSign) c.Tag(PdfTag.P, () => page.AddSignatureField("rector", 136, 432, 164, 42).Description = "Signature of the rector");
        return doc.ToArray();
    }

    /// <summary>The diploma signed by the rector with a key that Arkki never sees.</summary>
    public static byte[] BuildSigned()
    {
        using var signer = new SigningService();
        return PdfSigner.SignAsync(Build(toSign: true), signer, new PdfSignatureOptions
        {
            FieldName = "rector", SignerName = "Dr Elina Saarikko", Reason = "Diploma granted", Location = "Ikaalinen", ContactInfo = "registry@academy.example",
            SigningTime = Typeset.Today, HashAlgorithm = HashAlgorithmName.SHA384, Certification = PdfCertificationLevel.NoChanges,
            Appearance = new PdfSignatureAppearance { X = 136, Y = 432, Width = 164, Height = 42, Border = false, Text = "Dr Elina Saarikko\nsigned electronically", Font = Faces.Bytes("Spectral-Italic.ttf"), FontSize = 9, Image = Pictures.Pen(240, 96, Color.FromHex("#22409A")) },
        }).GetAwaiter().GetResult();
    }

    private static void Border(PdfCanvas c, double w, double h)
    {
        c.SetFillColor(Color.FromHex("#FDFBF5"));
        c.FillRect(0, 0, w, h);
        // Waves that run round the frame, each a little out of step with the last: the look of an engraved banknote.
        c.SetLineWidth(0.35);
        for (int wave = 0; wave < 10; wave++)
        {
            c.SetStrokeColor(Shapes.Mix(Gold, Pale, wave / 12.0));
            double phase = wave * Math.PI / 5;
            Wave(c, 36, 36, w - 36, 36, 0, 1, phase);
            Wave(c, 36, h - 36, w - 36, h - 36, 0, 1, phase);
            Wave(c, 36, 36, 36, h - 36, 1, 0, phase);
            Wave(c, w - 36, 36, w - 36, h - 36, 1, 0, phase);
        }
        c.SetFillColor(Color.FromHex("#FDFBF5"));
        foreach (var (x, y) in new[] { (36.0, 36.0), (w - 36, 36), (36, h - 36), (w - 36, h - 36) })
        {
            c.FillEllipse(x - 19, y - 19, 38, 38);
            Rosette(c, x, y, 17, 7, 0.4);
        }
        c.SetStrokeColor(Gold);
        c.SetLineWidth(1.2);
        c.StrokeRect(58, 58, w - 116, h - 116);
        c.SetLineWidth(0.4);
        c.StrokeRect(62, 62, w - 124, h - 124);
    }

    private static void Wave(PdfCanvas c, double x1, double y1, double x2, double y2, double dx, double dy, double phase)
    {
        const int Steps = 160;
        var points = new (double X, double Y)[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            double t = i / (double)Steps, swing = 11 * Math.Sin(t * 40 * Math.PI + phase);
            points[i] = (x1 + (x2 - x1) * t + dx * swing, y1 + (y2 - y1) * t + dy * swing);
        }
        Shapes.Smooth(c, points);
        c.Stroke();
    }

    /// <summary>A flower of one unbroken line.</summary>
    private static void Rosette(PdfCanvas c, double x, double y, double radius, int petals, double width)
    {
        c.SetStrokeColor(Gold);
        c.SetLineWidth(width);
        for (int ring = 0; ring < 3; ring++)
        {
            var points = new (double X, double Y)[petals * 12 + 1];
            for (int i = 0; i < points.Length; i++)
            {
                double a = 2 * Math.PI * i / (points.Length - 1), r = radius * (0.72 + 0.28 * Math.Cos(petals * a + ring * 2 * Math.PI / 3));
                points[i] = (x + r * Math.Sin(a), y - r * Math.Cos(a));
            }
            Shapes.Smooth(c, points);
            c.Stroke();
        }
    }

    private static void Seal(PdfCanvas c, Typeset type, double x, double y)
    {
        // Ribbons under a serrated disc.
        c.SetFillColor(Color.FromHex("#7C1F2D"));
        c.FillPolygon((x - 26, y + 20), (x - 6, y + 28), (x - 18, y + 82), (x - 26, y + 70), (x - 40, y + 74));
        c.FillPolygon((x + 26, y + 20), (x + 6, y + 28), (x + 18, y + 82), (x + 26, y + 70), (x + 40, y + 74));
        var teeth = new (double, double)[72];
        for (int i = 0; i < teeth.Length; i++)
        {
            double a = 2 * Math.PI * i / teeth.Length, r = i % 2 == 0 ? 44 : 40;
            teeth[i] = (x + r * Math.Sin(a), y - r * Math.Cos(a));
        }
        c.SetFillColor(Gold);
        c.FillPolygon(teeth);
        c.SetFillColor(Pale);
        c.FillEllipse(x - 34, y - 34, 68, 68);
        Rosette(c, x, y, 31, 12, 0.5);
        c.SetFillColor(Pale);
        c.FillEllipse(x - 17, y - 17, 34, 34);
        c.SetFillColor(Ink);
        c.TextCentered(type.Display.Regular, 20, x, y + 7, "NA");
    }

    /// <summary>Stands for a hardware module or a remote service: it is given a hash and gives back a signature.</summary>
    private sealed class SigningService : IExternalSigner, IDisposable
    {
        private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        public X509Certificate2 Certificate { get; }

        public SigningService()
        {
            var request = new CertificateRequest("CN=Dr Elina Saarikko, O=Nordic Academy of Craft, C=FI", _key, HashAlgorithmName.SHA384);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, critical: true));
            using X509Certificate2 made = request.CreateSelfSigned(Typeset.Today.AddYears(-1), Typeset.Today.AddYears(2));
            Certificate = X509CertificateLoader.LoadCertificate(made.RawData);
        }

        public Task<byte[]> SignHashAsync(byte[] hash, HashAlgorithmName hashAlgorithm, CancellationToken cancellationToken = default) =>
            Task.FromResult(_key.SignHash(hash, DSASignatureFormat.Rfc3279DerSequence));

        public void Dispose()
        {
            _key.Dispose();
            Certificate.Dispose();
        }
    }
}
