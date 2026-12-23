using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Labels for a thermal printer, black on white at 100 by 150 mm: a parcel label with Code 128, a pallet label with GS1 Data
/// Matrix and ITF-14, and shelf labels with EAN-13. Every bar and module is a vector at its exact size.
/// </summary>
internal static class ShippingLabels
{
    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Labels for order 70418", "Pohjola Logistics");
        doc.SubsetCffFonts = true;
        var type = new Typeset(doc);
        for (int i = 1; i <= 2; i++) Parcel(doc.AddPage(PageSize.Mm(100, 150)).Canvas, type, i, 2);
        Pallet(doc.AddPage(PageSize.Mm(100, 150)).Canvas, type);
        Shelf(doc.AddPage(PageSize.Mm(100, 150)).Canvas, type);
        return doc.ToArray();
    }

    private static void Parcel(PdfCanvas c, Typeset type, int number, int of)
    {
        double w = c.Page.Width, m = Unit.Mm(4), r = w - m;
        FontFamily f = type.Condensed;
        c.SetFillColor(Color.Black);
        c.FillRect(m, m, w - 2 * m, 46);
        c.SetFillColor(Color.White);
        c.Text(f.Bold, 30, m + 10, m + 34, "EXPRESS", PdfTag.H1);
        c.TextRight(f.Bold, 13, r - 10, m + 21, "NEXT DAY", PdfTag.P);
        c.TextRight(f.Regular, 11, r - 10, m + 36, "before 12:00", PdfTag.P);
        c.SetFillColor(Color.Black);
        c.Text(f.Regular, 7.5, m, 74, "FROM", PdfTag.P);
        c.Text(f.Regular, 9, m + 34, 74, "Pohjola Logistics, Varastokatu 8, 33100 Tampere, FI", PdfTag.P);
        c.SetLineWidth(1.2);
        c.Line(m, 82, r, 82);
        c.Text(f.Regular, 7.5, m, 97, "TO", PdfTag.P);
        c.Text(f.Bold, 15, m + 34, 100, "Lindqvist Cykel AB", PdfTag.P);
        c.Text(f.Regular, 13, m + 34, 117, "Åke Lindqvist, +46 70 555 0143", PdfTag.P);
        c.Text(f.Regular, 13, m + 34, 133, "Storgatan 41 B", PdfTag.P);
        c.Text(f.Bold, 20, m + 34, 156, "SE-903 26  UMEÅ", PdfTag.P);
        c.Line(m, 168, r, 168);
        // The routing code is read by people from across the hall.
        c.Text(f.Bold, 52, m, 217, "UME 903", PdfTag.P);
        c.FillRoundedRect(r - 62, 178, 62, 42, 5);
        c.SetFillColor(Color.White);
        c.TextCentered(f.Bold, 26, r - 31, 208, $"{number}/{of}", PdfTag.P);
        c.SetFillColor(Color.Black);
        c.Line(m, 228, r, 228);
        foreach (var (x, label, value) in new[] { (m, "WEIGHT", number == 1 ? "12.4 kg" : "7.9 kg"), (m + 70, "SIZE", "60 x 40 x 32"), (m + 150, "ORDER", "70418"), (m + 206, "DATE", "01.03.27") })
        {
            c.Tag(PdfTag.P, () => { c.Text(f.Regular, 6.5, x, 238, label + " "); c.Text(f.Bold, 10.5, x, 251, value); });
        }
        c.Line(m, 259, r, 259);
        string serial = $"3643012345678900{number}";
        string code = $"00{serial}{CheckDigit(serial)}";
        c.Tag(PdfTag.Figure, $"Parcel code {code}", () => c.Barcode(new Code128().Encode(code), m + 10, 272, w - 2 * m - 20, 86));
        c.TextCentered(type.Mono.Regular, 11, w / 2, 372, $"(00) {code[2..]}", PdfTag.P);
        c.Tag(PdfTag.Figure, "Sorting code", () => c.Barcode(new DataMatrix().Encode($"FI70418-{number}-SE90326"), m, 382, 34, 34));
        c.Text(f.Regular, 7.5, m + 42, 394, "Leave with a neighbour: no.  Signature: yes.", PdfTag.P);
        c.Text(f.Regular, 7.5, m + 42, 404, "Contains no dangerous goods. Keep dry.", PdfTag.P);
    }

    /// <summary>The check digit of a GS1 number: every other digit counts three times, starting from the last.</summary>
    private static int CheckDigit(string digits)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++) sum += (digits[^(i + 1)] - '0') * (i % 2 == 0 ? 3 : 1);
        return (10 - sum % 10) % 10;
    }

    private static void Pallet(PdfCanvas c, Typeset type)
    {
        double w = c.Page.Width, m = Unit.Mm(4), r = w - m;
        FontFamily f = type.Condensed;
        c.SetLineWidth(1.6);
        c.StrokeRoundedRect(m, m, w - 2 * m, c.Page.Height - 2 * m, 8);
        c.Text(f.Bold, 24, m + 12, 46, "Oat drink, barista", PdfTag.H1);
        c.Text(f.Regular, 12, m + 12, 63, "12 x 1 l, 60 cases on a EUR pallet", PdfTag.P);
        void Field(double x, double y, string label, string value)
        {
            c.Tag(PdfTag.P, () => { c.Text(f.Regular, 7, x, y, label + " "); c.Text(f.Bold, 14, x, y + 16, value); });
        }
        Field(m + 12, 84, "GTIN", "16438200417303");
        Field(m + 12, 116, "BEST BEFORE", "30.11.2027");
        Field(m + 92, 116, "LOT", "L7061A");
        Field(m + 12, 148, "GROSS WEIGHT", "782 kg");
        Field(m + 92, 148, "STACK", "max. 2");
        // GS1 element strings: the product, the best before date and the lot in one symbol.
        c.Tag(PdfTag.Figure, "GS1 Data Matrix: GTIN 16438200417303, best before 30.11.2027, lot L7061A", () => c.Barcode(new DataMatrix { Gs1 = true }.Encode("(01)16438200417303(15)271130(10)L7061A"), r - 104, 76, 92, 92));
        c.Line(m, 180, r, 180);
        c.Tag(PdfTag.Figure, "ITF-14 code of the carton", () => c.Barcode(new Itf14().Encode("16438200417303"), m + 14, 194, w - 2 * m - 28, 96));
        c.TextCentered(type.Mono.Regular, 12, w / 2, 307, "1 64 38200 41730 3", PdfTag.P);
        c.Line(m, 320, r, 320);
        // Handling marks: this way up, and a glass.
        c.BeginTag(PdfTag.Figure, "This way up. Fragile.");
        c.SetLineWidth(3);
        c.SetLineJoin(LineJoin.Miter);
        foreach (double x in new[] { m + 34, m + 62 })
        {
            c.FillPolygon((x, 338), (x + 11, 354), (x - 11, 354));
            c.FillRect(x - 4, 353, 8, 28);
        }
        c.FillRect(m + 22, 388, 52, 4);
        c.MoveTo(m + 108, 338);
        c.LineTo(m + 140, 338);
        c.CurveTo(m + 141, 356, m + 134, 364, m + 126, 366);
        c.LineTo(m + 126, 384);
        c.LineTo(m + 138, 390);
        c.LineTo(m + 110, 390);
        c.LineTo(m + 122, 384);
        c.LineTo(m + 122, 366);
        c.CurveTo(m + 114, 364, m + 107, 356, m + 108, 338);
        c.ClosePath();
        c.Fill();
        c.EndTag();
        c.TextRight(f.Bold, 30, r - 14, 376, "D-14-3", PdfTag.P);
        c.TextRight(f.Regular, 8, r - 14, 392, "WAREHOUSE PLACE", PdfTag.P);
    }

    private static void Shelf(PdfCanvas c, Typeset type)
    {
        double w = c.Page.Width, tall = c.Page.Height / 3;
        FontFamily f = type.Condensed;
        (string Name, string Pack, string Price, string Unit, string Ean)[] shelf =
        [
            ("Rye bread, sliced", "500 g, 9 pieces", "2.19", "4.38 / kg", "640123400001"), ("Cloudberry jam", "310 g", "7.95", "25.65 / kg", "640123400002"), ("Filter coffee, dark", "450 g", "6.49", "14.42 / kg", "640123400003"),
        ];
        for (int i = 0; i < shelf.Length; i++)
        {
            double y = tall * i;
            var item = shelf[i];
            c.Text(f.Bold, 17, 14, y + 28, item.Name, PdfTag.H1);
            c.Text(f.Regular, 10, 14, y + 42, item.Pack, PdfTag.P);
            string[] price = item.Price.Split('.');
            double cents = f.Bold.Width(price[1], 26);
            // Big whole euros, small cents and the sign are one price when they are read.
            c.BeginTag(PdfTag.P);
            c.TextRight(f.Bold, 62, w - 17 - cents, y + 104, price[0]);
            c.TextRight(f.Bold, 26, w - 14, y + 78, price[1]);
            c.TextRight(f.Regular, 9, w - 14, y + 104, "\u20AC");
            c.EndTag();
            c.TextRight(f.Regular, 9, w - 14, y + 122, item.Unit, PdfTag.P);
            string ean = Ean13.WithCheckDigit(item.Ean);
            c.Tag(PdfTag.Figure, $"EAN code {ean}", () => c.Barcode(new Ean13().Encode(ean), 10, y + 58, 108, 52));
            c.TextCentered(type.Mono.Regular, 8, 64, y + 121, ean, PdfTag.P);
            if (i == 0) continue;
            c.SetLineWidth(0.5);
            c.SetDash(3, 3);
            c.Line(0, y, w, y);
            c.SetDash();
        }
    }
}
