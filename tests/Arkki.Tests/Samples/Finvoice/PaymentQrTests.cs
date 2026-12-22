using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using Arkki.Samples.Finvoice;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The payment QR code: Finance Finland's worked example, what is left out, and the code read back from the form.</summary>
internal static class PaymentQrTests
{
    public static void Run()
    {
        // Example 1 of "Guidelines for the QR code in the Credit Transfer Forms" (July 2015).
        const string example = "BCD\n001\n1\nSCT\nOKOYFIHH\nAsiakas T. Meikäläinen\nFI7944052020036082\nEUR158.24\n\nRF07663321328510\n\nReqdExctnDt/2014-01-22";
        Equal("payment qr: the guideline's example", example,
            PaymentQr.TryBuild("FI79 4405 2020 0360 82", "okoyfihh", "Asiakas T. Meikäläinen", 158.24m, "RF07 6633 2132 8510", "not used", new DateOnly(2014, 1, 22)));

        string?[] Lines(string? text) => text?.Split('\n') ?? [];
        string? national = PaymentQr.TryBuild("FI2112345600000785", "NDEAFIHH", "Esimerkki Oy", 12.5m, "0000 1232", "Lasku 7", null);
        Equal("payment qr: a national reference loses its leading zeros", "1232", Lines(national)[9]);
        Equal("payment qr: empty lines at the end are left out", 10, Lines(national).Length);
        Equal("payment qr: the amount has two decimals and a point", "EUR12.50", Lines(national)[7]);

        string? message = PaymentQr.TryBuild("FI2112345600000785", null, "Esimerkki Oy", null, "1233", "Lasku 7\nkiitos", new DateOnly(2026, 12, 7));
        Equal("payment qr: version 002 without a BIC", "002", Lines(message)[1]);
        Equal("payment qr: no BIC", "", Lines(message)[4]);
        Equal("payment qr: no amount", "", Lines(message)[7]);
        Equal("payment qr: an invalid reference is left out", "", Lines(message)[9]);
        Equal("payment qr: the message takes its place, on one line", "Lasku 7 kiitos", Lines(message)[10]);
        Equal("payment qr: the due date", "ReqdExctnDt/2026-12-07", Lines(message)[11]);

        Equal("payment qr: an amount too large is left out", "", Lines(PaymentQr.TryBuild("FI2112345600000785", null, "E", 1_000_000_000m, "1232", null, null))[7]);
        Equal("payment qr: an amount of zero is left out", "", Lines(PaymentQr.TryBuild("FI2112345600000785", null, "E", 0m, "1232", null, null))[7]);
        Equal("payment qr: a long name is cut to 70 characters", 70, Lines(PaymentQr.TryBuild("FI2112345600000785", null, new string('N', 90), 1m, "1232", null, null))[5]!.Length);
        Check("payment qr: a foreign IBAN is fine", PaymentQr.TryBuild("SE4550000000058398257466", null, "Exempel AB", 1m, null, "Faktura 1", null) is not null);
        Check("payment qr: an invalid IBAN gives no code", PaymentQr.TryBuild("FI2112345600000786", null, "Esimerkki Oy", 1m, "1232", null, null) is null);
        Check("payment qr: no name gives no code", PaymentQr.TryBuild("FI2112345600000785", null, "  ", 1m, "1232", null, null) is null);
        string? largest = PaymentQr.TryBuild("FI7331313001000058", "NDEAFIHH", new string('N', 70), PaymentQr.MaxAmount, null, new string('m', 140), new DateOnly(2014, 1, 2));
        Check("payment qr: the largest contents fit", largest is not null && Encoding.UTF8.GetByteCount(largest) <= PaymentQr.MaxBytes);
        Check("payment qr: text that does not fit gives no code", PaymentQr.TryBuild("FI7331313001000058", "NDEAFIHH", new string('Ä', 70), 1m, null, new string('ö', 140), null) is null);

        // The form with both codes, read by another program: the QR code holds the payment, the bank barcode its 54 digits.
        var doc = new PdfDocument();
        var fonts = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        string barcode = BankBarcode.TryBuild("FI7944052020036082", 158.24m, "RF07663321328510", new DateOnly(2014, 1, 22))!;
        var giro = new GiroData { Reference = "RF07663321328510", Amount = 158.24m, DueDate = new DateOnly(2014, 1, 22), Barcode = barcode, PaymentQr = example };
        giro.Accounts.Add(new FinvoiceAccount("FI7944052020036082", "OKOYFIHH"));
        giro.PayeeLines.Add("Asiakas T. Meikäläinen");
        giro.MessageLines.Add("Laskun numero 1187");
        PdfPage page = doc.AddPage(PageSize.A4);
        GiroSlip.Draw(page.Canvas, PageSize.A4.Height, giro, new GiroStyle { Fonts = fonts });
        byte[] pdf = doc.ToArray();
        External.QpdfClean("giro with a payment qr", pdf);
        // 0.5 mm modules: the first dark run of a QR code is its finder, 7 modules or 9.9213 points wide and 1.4173 high.
        var plain = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        Check("payment qr: modules are 0.5 mm", Draw(plain, giro).Contains(" 9.9213 1.4173 re ", StringComparison.Ordinal));
        if (External.DecodeBarcodes(pdf, dpi: 300) is { } found)
        {
            Equal("giro: two codes are read", 2, found.Count);
            Check("giro: the payment qr reads back", found.Any(b => b.Format.Replace(" ", "").StartsWith("QR", StringComparison.OrdinalIgnoreCase) && Encoding.UTF8.GetString(b.Bytes) == example),
                string.Join(" | ", found.Select(b => b.Format + ": " + b.Text)));
            Check("giro: the bank barcode reads back", found.Any(b => b.Text == barcode), string.Join(" | ", found.Select(b => b.Format + ": " + b.Text)));
        }

        MessageClearOfTheCode();

        // The sample invoice has a payment QR with the invoice's own data.
        FinvoiceInvoice inv = TestData.LoadInvoice();
        string? fromInvoice = PaymentQr.TryBuild(inv.PaymentIban!, inv.EpiBic, inv.EpiBeneficiaryName ?? inv.Seller.Name, inv.PaymentAmount, inv.EpiReference, null, inv.PaymentDueDate);
        Equal("payment qr: the sample invoice", "BCD\n001\n1\nSCT\nNDEAFIHH\nEsimerkki Konepaja Oy\nFI2112345600000785\nEUR126600.07\n\n1004202611878\n\nReqdExctnDt/2026-12-07", fromInvoice);
    }

    /// <summary>The message wraps beside the code and keeps its 2 mm, and uses the whole box below it.</summary>
    private static void MessageClearOfTheCode()
    {
        const string words = "Laskun numero / Fakturanummer 20261187 ja muuta tietoa maksajalle, joka jatkuu koodin alapuolelle asti, vaikka koodi onkin iso";
        const double centre = 111.76, right = 203.20, bottom = 57.15; // the message box in mm: its sides, and its lower edge from the top of the form
        string longWord = new('8', 120);
        foreach (string message in new[] { words, longWord })
            foreach (bool withCode in new[] { true, false })
            {
                string? code = withCode ? PaymentQr.TryBuild("FI2112345600000785", "NDEAFIHH", "Esimerkki Konepaja Oy", 126600.07m, "1004202611878", null, new DateOnly(2026, 12, 7)) : null;
                var giro = new GiroData { PaymentQr = code };
                giro.MessageLines.Add(message);
                var doc = new PdfDocument();
                Draw(doc, giro);
                double top = PageSize.A4.Height - Unit.Mm(GiroSlip.HeightMm), side = code is null ? 0 : Unit.Mm(new QrCode(QrErrorCorrection.M).Encode(code).Columns * 0.5);
                double codeLeft = Unit.Mm(right - 2) - side, codeBottom = top + Unit.Mm(2) + side;
                var lines = PdfReader.Open(doc.ToArray()).ExtractTextRuns(0).Where(r => r.X > Unit.Mm(centre + 2.9) && r.Y < top + Unit.Mm(bottom - 2) && r.Y > top && Math.Abs(r.FontSize - 10) < 0.01).ToList();
                string of = $"{(message == words ? "words" : "one long word")}, {(withCode ? "with" : "without")} the code";
                Check($"giro message: all of it is printed: {of}", string.Concat(lines.Select(l => l.Text)).Replace(" ", "") == message.Replace(" ", ""), string.Join("|", lines.Select(l => l.Text)));
                double End(PdfTextRun r) => r.X + r.Width * r.Text.TrimEnd().Length / r.Text.Length;
                Check($"giro message: 2 mm clear of the code: {of}", !withCode || lines.All(l => l.Y > codeBottom || End(l) < codeLeft - Unit.Mm(2) + 1), string.Join("|", lines.Select(l => l.Text)));
                Check($"giro message: within the form: {of}", lines.All(l => End(l) < Unit.Mm(right)));
            }
    }

    private static string Draw(PdfDocument doc, GiroData giro)
    {
        var fonts = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        GiroSlip.Draw(doc.AddPage(PageSize.A4).Canvas, PageSize.A4.Height, giro, new GiroStyle { Fonts = fonts });
        return Encoding.Latin1.GetString(doc.ToArray());
    }
}
