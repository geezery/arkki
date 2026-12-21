using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Which characters a font, a family with fallbacks, and a finished document can draw.</summary>
internal static class FontCoverageTests
{
    public static void Run()
    {
        // A font on its own: Liberation Sans has Latin, Greek and Cyrillic but no CJK and no check mark.
        IReadOnlyList<Rune> missing = TestData.Regular.MissingCharacters("Ääkköset Ωμέγα Жук 東京 東\n✓");
        Equal("missing characters, each once, in order", "東京✓", string.Concat(missing.Select(r => r.ToString())));
        Equal("nothing missing", 0, TestData.Regular.MissingCharacters("Hyvää päivää,\tMatti!").Count);
        Throws<ArgumentNullException>("null text", () => TestData.Regular.MissingCharacters(null!));

        // A family with a fallback: what the fallback draws and what nobody draws.
        var doc = new PdfDocument();
        PdfFont regular = doc.AddFont(TestData.Regular), bold = doc.AddFont(TestData.Bold);
        byte[] file = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));
        PdfFont latin = doc.AddFont(new FontBuilder(file).WithOnly("OK ", c => TestData.Regular.GlyphIndex(c)).Build());
        var family = new FontFamily(latin, latin) { Fallbacks = [new FontFamily(regular, bold)] };
        FontCoverage coverage = family.Coverage("OK Ж Ж 東");
        Equal("the fallback draws the Cyrillic letter once", "Ж", string.Concat(coverage.FromFallbacks.Select(c => c.Character.ToString())));
        Check("the fallback's face is named", coverage.FromFallbacks[0].Font == regular);
        Equal("no family draws the ideograph", "東", string.Concat(coverage.Missing.Select(r => r.ToString())));
        Check("an incomplete coverage says so", !coverage.IsComplete);
        Check("text in the family's own face is complete", family.Coverage("OK", bold: true).IsComplete);

        // A document: what each font drew, and what it lacked.
        doc.Info.CreationDate = TestData.Date;
        PdfPage page = doc.AddPage();
        page.Canvas.Text(regular, 12, 72, 72, "Abba 東");
        page.Canvas.Text(bold, 12, 72, 100, "B");
        IReadOnlyList<PdfFontUsage> usage = doc.FontUsage;
        Equal("only fonts that drew are listed", 2, usage.Count);
        Equal("drawn characters, in code point order", " Aab", usage[0].Characters.Replace("東", ""));
        Equal("the missing character is reported", "東", string.Concat(usage[0].MissingCharacters.Select(r => r.ToString())));
        Check("a TrueType font is a subset", usage[0].IsSubset && usage[0].GlyphCount == 4, usage[0].ToString());
        Equal("the bold font drew one glyph", 1, usage[1].GlyphCount);
        Check("ToString names the missing code point", usage[0].ToString().Contains("U+6771"), usage[0].ToString());
        doc.ToArray();
        Equal("the report stays after saving", 2, doc.FontUsage.Count);
    }
}
