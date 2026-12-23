using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Numbers, money and percentages in the manner of each language, whatever the machine is set to.</summary>
internal static class NumberStyleTests
{
    public static void Run()
    {
        Languages();
        Numbers();
        Money();
        Machine();
        OnPage();
        Refused();
    }

    // Written with plain spaces and a hyphen here, to be read; the real characters are checked in Numbers.
    private static string Plain(string s) => s.Replace('\u00A0', ' ').Replace('\u2212', '-');

    private static void Languages()
    {
        foreach (var (name, style, money, negative, percent) in new[]
        {
            ("Finnish", NumberStyle.Finnish, "1 234 567,80 €", "-0,50 €", "25,5 %"),
            ("Swedish", NumberStyle.Swedish, "1 234 567,80 kr", "-0,50 kr", "25,5 %"),
            ("Norwegian", NumberStyle.Norwegian, "kr 1 234 567,80", "kr -0,50", "25,5 %"),
            ("Danish", NumberStyle.Danish, "1.234.567,80 kr.", "-0,50 kr.", "25,5 %"),
            ("Estonian", NumberStyle.Estonian, "1 234 567,80 €", "-0,50 €", "25,5%"),
            ("German", NumberStyle.German, "1.234.567,80 €", "-0,50 €", "25,5 %"),
            ("English", NumberStyle.English, "€1,234,567.80", "-€0.50", "25.5%"),
        })
        {
            Equal($"{name}: money", money, Plain(style.Money(1234567.8m)));
            Equal($"{name}: a negative amount", negative, Plain(style.Money(-0.5m)));
            Equal($"{name}: a percentage", percent, Plain(style.Percent(25.5m)));
        }
    }

    private static void Numbers()
    {
        NumberStyle fi = NumberStyle.Finnish;
        Equal("spaces do not break and the minus is a minus", "\u22121\u00A0234,50\u00A0\u20AC", fi.Money(-1234.5m));
        Equal("zero", "0,00", fi.Number(0));
        Equal("whole numbers have no separator", "1 235", Plain(fi.Number(1234.5m, 0)));
        Equal("three digits stay together", "999", fi.Number(999, 0));
        Equal("four are parted", "1 000", Plain(fi.Number(1000, 0)));
        Equal("a rounded number can gain a group", "1 000,00", Plain(fi.Number(999.995m)));
        Equal("zeros at the end go", "2,5", fi.Number(2.500m, 0, 3));
        Equal("and the separator with them", "3", fi.Number(3.000m, 0, 3));
        Equal("but not the zeros of the whole", "100", fi.Number(100m, 0, 3));
        Equal("down to the fewest asked for", "2,50", fi.Number(2.5m, 2, 4));
        Equal("and no more than the most", "0,1235", fi.Number(0.12345m, 2, 4));
        Equal("halfway goes away from zero", "0,13 -0,13", Plain($"{fi.Number(0.125m)} {fi.Number(-0.125m)}"));
        Equal("or to even when asked", "0,12", (fi with { Rounding = MidpointRounding.ToEven }).Number(0.125m));
        Equal("nothing is minus zero", "0,00 €", Plain(fi.Money(-0.004m)));
        Equal("nor is a zero with a sign", "0,00", fi.Number(-0.00m));
        Equal("the largest number", "-79 228 162 514 264 337 593 543 950 335,00", Plain(fi.Number(decimal.MinValue)));
        Equal("all the decimals", "0,0000000000000000000000000001", fi.Number(0.0000000000000000000000000001m, 28));
        Equal("a style of one's own", "1'234.50", (NumberStyle.English with { GroupSeparator = "'" }).Number(1234.5m));
        Equal("and without groups", "1234,50", (fi with { GroupSeparator = "" }).Number(1234.5m));
        Equal("with a plain hyphen", "-1,00", (fi with { NegativeSign = "-" }).Number(-1));
        Check("equal styles are equal", fi with { Currency = "kr" } == NumberStyle.Swedish);
    }

    private static void Money()
    {
        Equal("another symbol", "£5.00", NumberStyle.English.Money(5, "£"));
        Equal("a code before the number has a space", "USD -5.00", Plain(NumberStyle.English.Money(-5, "USD")));
        Equal("and after it too", "5,00 SEK", Plain(NumberStyle.Finnish.Money(5, "SEK")));
        Equal("whole crowns", "kr 1 250", Plain(NumberStyle.Norwegian.Money(1250, decimals: 0)));
        Equal("no currency", "-5.00", Plain(NumberStyle.English.Money(-5, "")));
        Equal("a style without signs for negative numbers", "€5.00", (NumberStyle.English with { NegativeSign = "" }).Money(-5));
    }

    /// <summary>The culture of the thread, which a server sets for each request, changes nothing.</summary>
    private static void Machine()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        var odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        odd.NumberFormat = new NumberFormatInfo { NumberDecimalSeparator = "x", NumberGroupSeparator = "y", NegativeSign = "z", NumberGroupSizes = [2] };
        try
        {
            CultureInfo.CurrentCulture = odd;
            Equal("the machine's culture is not asked", "-1 234 567,80 €", Plain(NumberStyle.Finnish.Money(-1234567.8m)));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    private static void OnPage()
    {
        var doc = new PdfDocument { ThrowOnMissingGlyph = true };
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        NumberStyle fi = NumberStyle.Finnish;
        new TextBlock($"Yhteensä maksettavaa {fi.Money(-1234567.8m)}", body).DrawOn(doc.AddPage(200, 200).Canvas, 0, 0, 120);
        Check("an amount is not split at the end of a line", PdfReader.Open(doc.ToArray()).ExtractTextRuns(0).Any(r => Plain(r.Text).Contains("1 234 567,80 €")));

        var table = new Table([new TableColumn(Len.Pt(100), HAlign.Right) { DecimalSeparator = fi.DecimalSeparator }]);
        table.AddRow(body, fi.Number(1234.5m)).AddRow(body, fi.Number(2.125m, 0, 3));
        Check("a column lines up on the style's separator", table.DrawOn(doc.AddPage(200, 200).Canvas, 0, 0, 100) > 0);
    }

    private static void Refused()
    {
        NumberStyle fi = NumberStyle.Finnish;
        Throws<ArgumentOutOfRangeException>("decimals below zero", () => fi.Number(1, -1));
        Throws<ArgumentOutOfRangeException>("more decimals than a decimal has", () => fi.Money(1, decimals: 29));
        Throws<ArgumentOutOfRangeException>("the most below the fewest", () => fi.Percent(1, 3, 2));
        Throws<ArgumentNullException>("no separator is \"\", not null", () => _ = fi with { GroupSeparator = null! });
        Throws<ArgumentNullException>("nor is a currency null", () => _ = fi with { Currency = null! });
        Throws<ArgumentException>("a digit is no separator", () => _ = fi with { DecimalSeparator = '0' });
    }
}
