using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>EAN-13, Code 128 as a symbology, QR code and drawing barcodes.</summary>
internal static class BarcodeTests
{
    public static void Run()
    {
        Equal("ean-13 check digit", "4006381333931", Ean13.WithCheckDigit("400638133393"));
        Equal("ean-13 accepts a right check digit", "4006381333931", Ean13.WithCheckDigit("4006381333931"));
        Throws<ArgumentException>("ean-13 rejects a wrong check digit", () => Ean13.WithCheckDigit("4006381333932"));
        Throws<ArgumentException>("ean-13 rejects letters", () => new Ean13().Encode("40063813339A"));
        BarcodeMatrix ean = new Ean13().Encode("400638133393");
        Equal("ean-13 is 95 modules", 95, ean.Columns);
        Equal("ean-13 starts with a guard", "101", Row(ean)[..3]);
        Equal("ean-13 centre guard", "01010", Row(ean)[45..50]);
        // First digit 4 gives parity LGLLGG; the second digit 0 in set L is 0001101.
        Equal("ean-13 first left digit", "0001101", Row(ean)[3..10]);

        BarcodeMatrix b = new Code128().Encode("Arkki");
        Equal("code 128 set B width", 7 * 11 + 13, b.Columns);
        BarcodeMatrix c = new Code128().Encode("1234");
        Equal("code 128 picks set C for digits", 4 * 11 + 13, c.Columns);
        Throws<ArgumentException>("code 128 rejects non-ASCII", () => new Code128().Encode("ä"));

        BarcodeMatrix hello = new QrCode(QrErrorCorrection.Q).Encode("HELLO WORLD");
        Equal("qr version 1 is 21 modules", 21, hello.Columns);
        Equal("qr quiet zone", 4, hello.QuietZone);
        Check("qr finder corners are dark", hello[0, 0] && hello[20, 0] && hello[0, 20] && !hello[20, 20]);
        Equal("qr grows with the text", 25, new QrCode(QrErrorCorrection.H).Encode("HELLO WORLD HELLO").Columns);
        Equal("qr version 40", 177, new QrCode(QrErrorCorrection.L).Encode(new string('x', 2953)).Columns);
        Throws<ArgumentException>("qr rejects text that does not fit", () => new QrCode(QrErrorCorrection.L).Encode(new string('x', 2954)));

        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        new FlowDocument
        {
            Content = new Column(
                new BarcodeBox(new QrCode(), "https://example.com/contracts/7", 80, 80),
                new BarcodeBox(new Ean13(), "400638133393", 120, 40)),
        }.RenderTo(doc);
        byte[] pdf = doc.ToArray();
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "barcodes.pdf"), pdf);
        string content = System.Text.Encoding.Latin1.GetString(pdf);
        Check("barcodes draw as filled rectangles", content.Contains(" re ") && content.Contains("f\n"));
        Equal("barcode box takes its size", LayoutStatus.None, new BarcodeBox(new Ean13(), "400638133393", 120, 40).Layout(200, 30).Status);
        Pinned();
        Indexer();
        LongQrText();
    }

    /// <summary>
    /// QR and Data Matrix symbols of many sizes, with one block of error correction and with many, module for module
    /// as they were before both codes shared one Reed-Solomon class.
    /// </summary>
    private static void Pinned()
    {
        (string Name, BarcodeMatrix Matrix, string Sha)[] symbols =
        [
            ("qr L, a digit", new QrCode(QrErrorCorrection.L).Encode("1"), "AECD7D2B317DA065"),
            ("qr Q, alphanumeric", new QrCode(QrErrorCorrection.Q).Encode("HTTPS://EXAMPLE.COM/A/B/C/D"), "00E107921550CD45"),
            ("qr H, 100 bytes", new QrCode(QrErrorCorrection.H).Encode(new string('x', 100)), "E0A3BBC94426819F"),
            ("qr M, 300 letters", new QrCode(QrErrorCorrection.M).Encode(string.Concat(Enumerable.Range(0, 300).Select(i => (char)('a' + i % 26)))), "68CCE25925D2321C"),
            ("qr 40-L", new QrCode(QrErrorCorrection.L).Encode(new string('7', 7089)), "FE2AA600BC6723EC"),
            ("data matrix 10", new DataMatrix().Encode("123456"), "2A51064906FA7D03"),
            ("data matrix 52", new DataMatrix().Encode(new string('A', 204)), "68595EE2304BCF29"),
            ("data matrix 120", new DataMatrix().Encode(new string('B', 1050)), "380FD01521BC38D8"),
            ("data matrix 144", new DataMatrix().Encode(new string('C', 1558)), "BA6B160919273F6A"),
        ];
        foreach (var (name, matrix, sha) in symbols)
        {
            var modules = new char[matrix.Columns * matrix.Rows];
            for (int y = 0; y < matrix.Rows; y++)
                for (int x = 0; x < matrix.Columns; x++) modules[y * matrix.Columns + x] = matrix[x, y] ? '1' : '0';
            string found = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(modules)))[..16];
            Equal($"{name}: the same modules", sha, found);
        }
    }

    /// <summary>A module outside the symbol is refused, for either number: a column too far right once read the next row.</summary>
    private static void Indexer()
    {
        var m = new BarcodeMatrix(3, 2, quietZone: 0) { [1, 1] = true };
        Check("a module inside is read", m[1, 1] && !m[0, 1]);
        Throws<ArgumentOutOfRangeException>("a column past the right edge", () => _ = m[3, 0]);
        Throws<ArgumentOutOfRangeException>("a negative column", () => _ = m[-1, 1]);
        Throws<ArgumentOutOfRangeException>("a row past the bottom", () => _ = m[0, 2]);
        Throws<ArgumentOutOfRangeException>("a negative row", () => _ = m[0, -1]);
        Throws<ArgumentOutOfRangeException>("setting a column past the edge", () => m[3, 0] = true);
        Check("the refused write did not set the next row", !m[0, 1]);
    }

    /// <summary>A text longer than any QR code holds is refused by its length, before it is encoded.</summary>
    private static void LongQrText()
    {
        Equal("7 089 digits fit", 177, new QrCode(QrErrorCorrection.L).Encode(new string('7', 7089)).Columns);
        Throws<ArgumentException>("7 090 digits do not", () => new QrCode(QrErrorCorrection.L).Encode(new string('7', 7090)));
        string huge = new('x', 10_000_000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Throws<ArgumentException>("ten million letters are refused", () => new QrCode().Encode(huge));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Check("without being turned into bits first", allocated < 1_000_000, $"{allocated} bytes allocated");
    }

    private static string Row(BarcodeMatrix m)
    {
        var chars = new char[m.Columns];
        for (int x = 0; x < m.Columns; x++) chars[x] = m[x, 0] ? '1' : '0';
        return new string(chars);
    }
}
