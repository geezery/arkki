using Arkki.Pdf;
using Arkki.Pdf.Barcodes;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A boarding pass and a concert ticket, each on a sheet of its own size and drawn on the canvas alone: rounded shapes, transparency, a
/// perforated stub, rotated text, and PDF417, QR and Data Matrix codes.
/// </summary>
internal static class BoardingPass
{
    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Boarding pass AK 417 and a concert ticket", "Aurora Air");
        var type = new Typeset(doc);
        Pass(doc.AddPage(PageSize.Mm(210, 84)).Canvas, type);
        Ticket(doc.AddPage(PageSize.Landscape(PageSize.DL)).Canvas, type);
        return doc.ToArray();
    }

    private static void Pass(PdfCanvas c, Typeset type)
    {
        Color night = Color.FromHex("#14213D"), sun = Color.FromHex("#FCA311"), grey = Color.FromHex("#7A8499"), paper = Color.FromHex("#EEF1F6");
        double w = c.Page.Width, h = c.Page.Height, stub = w - 158;
        c.SetFillColor(paper);
        c.FillRect(0, 0, w, h);
        c.SetFillColor(Color.White);
        c.FillRoundedRect(12, 12, w - 24, h - 24, 12);
        // The head of the card: a rounded band squared off below.
        c.SetFillColor(night);
        c.FillRoundedRect(12, 12, w - 24, 44, 12);
        c.FillRect(12, 36, w - 24, 20);
        c.SetFillColor(sun);
        c.FillPolygon((30, 42), (44, 24), (49, 24), (43, 36), (54, 34), (57, 30), (60, 30), (58, 38), (42, 42));
        c.SetFillColor(Color.White);
        c.Text(type.Sans.Bold, 14, 70, 39, "AURORA AIR", PdfTag.H1);
        c.TextRight(type.Sans.Regular, 9, stub - 18, 38, "BOARDING PASS  \u00B7  ECONOMY", PdfTag.P);
        // The codes of the airports are said as the towns they stand for.
        void Airport(double x, string code, string town) => c.Tag(PdfTag.P, new PdfTagOptions { Expansion = town }, () => c.Text(type.Sans.Bold, 38, x, 104, code));
        c.Text(type.Sans.Bold, 11, stub + 16, 38, "AK 417", PdfTag.P);

        void Field(double x, double y, string label, string value, double size = 12, Color? ink = null)
        {
            c.BeginTag(PdfTag.P);
            c.SetFillColor(grey);
            c.Text(type.Sans.Regular, 6.5, x, y, label + " ");
            c.SetFillColor(ink ?? night);
            c.Text(type.Sans.Bold, size, x, y + size + 2, value);
            c.EndTag();
        }
        // Where from and where to, with the route between them.
        c.SetFillColor(night);
        Airport(30, "HEL", "Helsinki");
        double to = stub - 18 - type.Sans.Bold.Width("LIS", 38);
        Airport(to, "LIS", "Lisbon");
        c.SetFillColor(grey);
        c.Text(type.Sans.Regular, 8.5, 31, 118, "Helsinki, 07:35", PdfTag.P);
        c.TextRight(type.Sans.Regular, 8.5, stub - 18, 118, "Lisbon, 10:20", PdfTag.P);
        double from = 30 + type.Sans.Bold.Width("HEL", 38) + 14, end = to - 14, middle = (from + end) / 2;
        c.SetStrokeColor(sun);
        c.SetLineWidth(1.6);
        c.SetLineCap(LineCap.Round);
        c.SetDash(0.1, 5);
        c.MoveTo(from, 98);
        c.CurveTo(from + 50, 68, end - 50, 68, end, 98);
        c.Stroke();
        c.SetDash();
        c.SetFillColor(sun);
        c.FillEllipse(from - 3, 95, 6, 6);
        c.FillEllipse(end - 3, 95, 6, 6);
        c.SetFillColor(night);
        c.FillPolygon((middle + 12, 75.5), (middle - 2, 71), (middle - 8, 63), (middle - 11, 63), (middle - 7, 73), (middle - 12, 74), (middle - 15, 71), (middle - 17, 71), (middle - 15, 75.5),
            (middle - 17, 80), (middle - 15, 80), (middle - 12, 77), (middle - 7, 78), (middle - 11, 88), (middle - 8, 88), (middle - 2, 80));

        Field(30, 140, "PASSENGER", "VIRTANEN / AINO MS");
        Field(200, 140, "DATE", "14 MAR 2027");
        Field(290, 140, "BOOKING", "X7KQ2P");
        c.SetFillColor(Color.FromHex("#FFF1D6"));
        c.FillRoundedRect(22, 168, stub - 40, 46, 7);
        Field(32, 182, "GATE", "28", 19);
        Field(100, 182, "BOARDING", "07:05", 19, Color.FromHex("#B45F00"));
        Field(200, 182, "SEAT", "14A", 19);
        Field(290, 182, "GROUP", "2", 19);

        // The stub is torn along the dashes; the half circles at its ends are the colour of the sheet.
        c.SetStrokeColor(Color.FromHex("#B8C0CF"));
        c.SetLineWidth(1);
        c.SetLineCap(LineCap.Butt);
        c.SetDash(4, 4);
        c.Line(stub, 62, stub, h - 22);
        c.SetDash();
        c.SetFillColor(paper);
        c.FillEllipse(stub - 8, h - 20, 16, 16);
        BarcodeMatrix code = new Pdf417 { Columns = 4, ErrorCorrectionLevel = 3 }.Encode("M1VIRTANEN/AINO       EX7KQ2P HELLISAK 0417 073Y014A0028 100");
        c.SetFillColor(Color.Black);
        c.Tag(PdfTag.Figure, "Boarding code, read at the gate", () => c.Barcode(code, stub + 10, 62, 128, 62));
        Field(stub + 16, 140, "PASSENGER", "VIRTANEN / A", 10);
        Field(stub + 16, 168, "SEAT", "14A", 15);
        Field(stub + 66, 168, "GATE", "28", 15);
        c.SetFillColor(grey);
        c.Tag(PdfTag.P, new PdfTagOptions { ActualText = "From Helsinki to Lisbon on 14 March at 07:35", Language = "en-GB" },
            () => c.Text(type.Sans.Regular, 6.5, stub + 16, h - 26, "HEL \u2192 LIS   14 MAR   07:35"));
        c.Tag(PdfTag.P, () => c.TextRotated(type.Mono.Regular, 6, w - 18, h - 30, 90, "ETKT 105 2417 339 028"));
    }

    private static void Ticket(PdfCanvas c, Typeset type)
    {
        Color plum = Color.FromHex("#2B0A3D"), rose = Color.FromHex("#C9184A"), gold = Color.FromHex("#F2C879");
        double w = c.Page.Width, h = c.Page.Height, stub = w - 150;
        Shapes.Gradient(c, 0, 0, w, h, plum, rose);
        // Rings of light over one another.
        c.Save();
        c.ClipRect(0, 0, stub, h);
        for (int i = 0; i < 9; i++)
        {
            c.SetOpacity(0.05 + i * 0.012);
            c.SetFillColor(i % 2 == 0 ? gold : Color.White);
            double r = 210 - i * 22;
            c.FillEllipse(stub - 130 - r, h / 2 + 30 - r, 2 * r, 2 * r);
        }
        c.Restore();
        c.SetFillColor(gold);
        c.Text(type.Sans.Bold, 8.5, 30, 38, "SIBELIUS HALL  \u00B7  LAHTI SYMPHONY ORCHESTRA", PdfTag.P);
        c.SetFillColor(Color.White);
        c.Text(type.Display.Regular, 40, 29, 88, "The Firebird", PdfTag.H1);
        c.Text(type.Serif.Italic!, 13, 31, 110, "Stravinsky, Saariaho and Rautavaara", PdfTag.P);
        c.SetStrokeColor(gold);
        c.SetLineWidth(0.8);
        c.Line(31, 126, 200, 126);
        c.Text(type.Sans.Bold, 13, 31, 150, "Saturday 20 March 2027", PdfTag.P);
        c.Text(type.Sans.Regular, 10, 31, 165, "Doors 18:00, concert 19:00. No admittance during the music.", PdfTag.P);
        foreach (var (x, label, value) in new[] { (31.0, "BLOCK", "B"), (91.0, "ROW", "7"), (151.0, "SEAT", "21"), (211.0, "PRICE", "\u20AC48.00") })
        {
            c.SetStrokeColor(gold);
            c.StrokeRoundedRect(x, 188, 52, 38, 5);
            c.BeginTag(PdfTag.P);
            c.SetFillColor(gold);
            c.Text(type.Sans.Regular, 6, x + 7, 199, label + " ");
            c.SetFillColor(Color.White);
            c.Text(type.Sans.Bold, value.Length > 3 ? 11 : 17, x + 7, 219, value);
            c.EndTag();
        }
        c.SetFillColor(Color.White);
        c.FillRect(stub, 0, w - stub, h);
        c.SetFillColor(rose);
        for (double y = 6; y < h; y += 12) c.FillEllipse(stub - 3, y - 3, 6, 6);
        c.SetFillColor(Color.Black);
        c.Tag(PdfTag.Figure, "QR code of the ticket, read at the door", () => c.Barcode(new QrCode(QrErrorCorrection.Q).Encode("https://tickets.example/v/8F3K-22MD-917Q"), stub + 27, 22, 96, 96));
        c.TextCentered(type.Mono.Regular, 8, stub + 75, 134, "8F3K-22MD-917Q", PdfTag.P);
        c.SetFillColor(plum);
        c.TextCentered(type.Display.Regular, 15, stub + 75, 160, "The Firebird", PdfTag.P);
        c.TextCentered(type.Sans.Regular, 8, stub + 75, 174, "20.3.2027 19:00", PdfTag.P);
        c.TextCentered(type.Sans.Bold, 10, stub + 75, 190, "B  \u00B7  7  \u00B7  21", PdfTag.P);
        c.SetFillColor(Color.Black);
        c.Tag(PdfTag.Figure, "Data Matrix code of the cloakroom", () => c.Barcode(new DataMatrix().Encode("8F3K22MD917Q"), stub + 58, 198, 34, 34));
    }
}
