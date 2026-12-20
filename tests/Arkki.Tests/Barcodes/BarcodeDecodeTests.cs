using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Every symbology read back by another program: the page is rendered by poppler and decoded by zxing-cpp, so the
/// encoder, the quiet zone and the drawing are all checked by something Arkki did not write.
/// </summary>
internal static class BarcodeDecodeTests
{
    public static void Run()
    {
        Decodes("code 128", "CODE128", new Code128(), "A-1187", 200, 50);
        Decodes("code 128 digits", "CODE128", new Code128(), "00123456", 200, 50);
        Decodes("ean-13", "EAN13", new Ean13(), "400638133393", 150, 60, expected: "4006381333931");
        Decodes("qr code", "QRCODE", new QrCode(), "https://example.com/contracts/7", 100, 100);

        Decodes("itf-14", "ITF", new Itf14(), "0001234567890", 300, 90, expected: "00012345678905");
        Decodes("itf-14 with its check digit", "ITF", new Itf14(), "15400141288763", 280, 60);

        Decodes("data matrix", "DATAMATRIX", new DataMatrix(), "Arkki 1.1 / Data Matrix");
        Decodes("data matrix digits", "DATAMATRIX", new DataMatrix(), "123456");
        Decodes("data matrix latin-1", "DATAMATRIX", new DataMatrix(), "Äänekoski, Åland & Österbotten: 5 % à 3,50");
        Decodes("data matrix with four regions", "DATAMATRIX", new DataMatrix(), Lines(70));
        Decodes("data matrix with interleaved blocks", "DATAMATRIX", new DataMatrix(), Lines(500));
        Decodes("data matrix 144", "DATAMATRIX", new DataMatrix(), Lines(1400));
        // A GS1 symbol comes back with the identifier ]d2 and its element string as it was given.
        Decodes("gs1 data matrix", "DATAMATRIX", new DataMatrix { Gs1 = true }, "(01)09506000134352(17)271231(10)A1B2", identifier: "]d2", asText: true);
        Decodes("gs1 data matrix with a separator", "DATAMATRIX", new DataMatrix { Gs1 = true }, "(01)09506000134352(10)A1B2(21)XYZ9(17)271231", identifier: "]d2", asText: true);

        Decodes("pdf417", "PDF417", new Pdf417(), "PDF417");
        Decodes("pdf417 text", "PDF417", new Pdf417(), "Arkki Oy, Satamakatu 1 B 12, 00160 Helsinki; 12,5 kg (2/3) <fragile> {a|b} \"q\" 'w' a@b.c ~x_y`z\\ [ok]?!");
        Decodes("pdf417 lines", "PDF417", new Pdf417(), "Line one\r\nLine two\tand a tab\nLine three");
        Decodes("pdf417 numeric", "PDF417", new Pdf417(), "00370123456789012345" + new string('9', 44) + "1");
        Decodes("pdf417 bytes", "PDF417", new Pdf417(), "éèêëàâ");
        Decodes("pdf417 mixed", "PDF417", new Pdf417(), "Äänekoski 44100; ref 1234567890123456 é OK ÅÄÖåäö x");
        Decodes("pdf417 one column", "PDF417", new Pdf417 { Columns = 1 }, "Narrow label 123");
        Decodes("pdf417 thirty columns", "PDF417", new Pdf417 { Columns = 30 }, Lines(300));
        Decodes("pdf417 level 0", "PDF417", new Pdf417 { ErrorCorrectionLevel = 0 }, "No room for damage");
        Decodes("pdf417 level 8", "PDF417", new Pdf417 { ErrorCorrectionLevel = 8 }, "Half of it may be torn off");
        Decodes("pdf417 full", "PDF417", new Pdf417(), Lines(1200));

        // The canvas draws the same symbol at a position; the caller leaves the quiet zone.
        var doc = new PdfDocument();
        BarcodeMatrix matrix = new Pdf417().Encode("Drawn on the canvas");
        doc.AddPage().Canvas.Barcode(matrix, 60, 80, matrix.Columns * 1.5, matrix.Rows * 1.5);
        Read("pdf417 on the canvas", "PDF417", doc.ToArray(), "Drawn on the canvas", null, false);
    }

    /// <summary>Text of about <paramref name="length"/> characters with upper and lower case, digits and punctuation.</summary>
    private static string Lines(int length)
    {
        var sb = new StringBuilder();
        for (int i = 1; sb.Length < length; i++) sb.Append($"Parcel {i:000}: 12,5 kg, Satamakatu {i} B; ");
        return sb.ToString(0, length).TrimEnd();
    }

    private static void Decodes(string name, string format, IBarcodeSymbology symbology, string text, double width = 0, double height = 0,
        string? expected = null, string? identifier = null, bool asText = false)
    {
        BarcodeMatrix matrix = symbology.Encode(text);
        // Two-dimensional symbols get a box of their own proportions, with modules of 1.5 points.
        if (width == 0) (width, height) = ((matrix.Columns + 2 * matrix.QuietZone) * 1.5, (matrix.Rows + 2 * matrix.QuietZone) * 1.5);
        var doc = new PdfDocument();
        new FlowDocument { Content = new BarcodeBox(matrix, width, height) }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("barcode " + name, pdf);
        Read(name, format, pdf, expected ?? text, identifier, asText);
    }

    private static void Read(string name, string format, byte[] pdf, string expected, string? identifier, bool asText)
    {
        if (External.DecodeBarcodes(pdf) is not { } found) return;
        Equal($"{name}: one barcode is read", 1, found.Count);
        if (found.Count != 1) return;
        // zxing-cpp's names differ between versions: "Data Matrix" and "DataMatrix", "EAN-13" and "EAN13".
        string read = found[0].Format.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        Check($"{name}: read as {format}", read.StartsWith(format, StringComparison.Ordinal), found[0].Format);
        if (asText) Equal($"{name}: text", expected, found[0].Text);
        else Equal($"{name}: bytes", Convert.ToHexString(Encoding.Latin1.GetBytes(expected)), Convert.ToHexString(found[0].Bytes));
        if (identifier is not null) Equal($"{name}: symbology identifier", identifier, found[0].Identifier);
    }
}
