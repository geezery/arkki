using Arkki.Pdf.Barcodes;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>ITF-14: the check digit, the interleaved bars and the bearer bars.</summary>
internal static class Itf14Tests
{
    public static void Run()
    {
        // GTIN-14 0001234567890 5: the GS1 General Specifications' check digit calculation.
        Equal("itf-14 check digit", "00012345678905", Itf14.WithCheckDigit("0001234567890"));
        Equal("itf-14 accepts a right check digit", "00012345678905", Itf14.WithCheckDigit("00012345678905"));
        Throws<ArgumentException>("itf-14 rejects a wrong check digit", () => Itf14.WithCheckDigit("00012345678906"));
        Throws<ArgumentException>("itf-14 rejects letters", () => new Itf14().Encode("000123456789A"));
        Throws<ArgumentException>("itf-14 rejects 12 digits", () => new Itf14().Encode("000123456789"));
        Throws<ArgumentException>("itf-14 rejects an empty text", () => new Itf14().Encode(""));
        Throws<ArgumentNullException>("itf-14 rejects null", () => new Itf14().Encode(null!));

        BarcodeMatrix m = new Itf14().Encode("0001234567890");
        // Start 4 narrow, seven pairs of 3 narrow + 2 wide bars and as many spaces, stop wide + 2 narrow;
        // a narrow element is 2 modules, a wide one 5, and each margin is 10 narrow elements.
        Equal("itf-14 width", 2 * 20 + 4 * 2 + 7 * 2 * (3 * 2 + 2 * 5) + 5 + 2 + 2, m.Columns);
        Equal("itf-14 rows", 8, m.Rows);
        Equal("itf-14 holds its own quiet zone", 0, m.QuietZone);
        Check("itf-14 bearer bars run the whole width", Row(m, 0).All(c => c == '1') && Row(m, 7).All(c => c == '1'));
        string bars = Row(m, 1);
        Check("itf-14 bars are the same on every row", Enumerable.Range(1, 6).All(y => Row(m, y) == bars));
        Equal("itf-14 left margin", new string('0', 20), bars[..20]);
        Equal("itf-14 right margin", new string('0', 20), bars[^20..]);
        Equal("itf-14 start", "11001100", bars[20..28]);
        // The pair 0 0: both digits are narrow narrow wide wide narrow, the first in the bars, the second in the spaces.
        Equal("itf-14 first pair", "1100" + "1100" + "1111100000" + "1111100000" + "1100", bars[28..60]);
        // The last pair 0 5: bars narrow narrow wide wide narrow, spaces wide narrow wide narrow narrow.
        Equal("itf-14 last pair", "1100000" + "1100" + "1111100000" + "1111100" + "1100", bars[^61..^29]);
        Equal("itf-14 stop", "111110011", bars[^29..^20]);
        Check("itf-14 encodes the check digit it is given", Row(new Itf14().Encode("00012345678905"), 1) == bars);
    }

    private static string Row(BarcodeMatrix m, int y)
    {
        var chars = new char[m.Columns];
        for (int x = 0; x < m.Columns; x++) chars[x] = m[x, y] ? '1' : '0';
        return new string(chars);
    }
}
