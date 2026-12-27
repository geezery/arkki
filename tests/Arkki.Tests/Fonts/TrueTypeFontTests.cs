using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>TrueType parsing.</summary>
internal static class TrueTypeFontTests
{
    public static void Run()
    {
        var regular = TestData.Regular;
        Equal("font units per em", 2048, regular.UnitsPerEm);
        Check("font has Finnish, Estonian, Latvian and Lithuanian letters", "äöåÄÖÅõšžŠŽāēģķļņūąčęėįų€".All(c => regular.HasGlyph(c)));
        Equal("font postscript name", "LiberationSans", regular.PostScriptName);
        Check("a TrueType font is not CFF", !regular.IsCff);

        // Damaged files fail with a clear error, never an index exception.
        byte[] file = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));
        Throws<InvalidDataException>("an empty font file is rejected", () => TrueTypeFont.Load([]));
        Throws<InvalidDataException>("a truncated font file is rejected", () => TrueTypeFont.Load(file[..2000]));
        Throws<InvalidDataException>("a non-font file is rejected", () => TrueTypeFont.Load(new byte[100]));
        Throws<NotSupportedException>("a font collection is refused with a reason", () => TrueTypeFont.Load([.. "ttcf"u8, .. new byte[100]]));
        var rng = new Random(7);
        int bad = 0;
        for (int i = 0; i < 300; i++)
        {
            byte[] mutated = (byte[])file.Clone();
            for (int j = 0; j < 8; j++) mutated[rng.Next(12, Math.Min(mutated.Length, 400))] = (byte)rng.Next(256);
            try { TrueTypeFont.Load(mutated); }
            catch (InvalidDataException) { }
            catch (NotSupportedException) { }
            catch (Exception e) { bad++; Console.WriteLine("  mutated font: " + e.GetType().Name + " " + e.Message); }
        }
        Equal("mutated font headers fail only with InvalidDataException", 0, bad);
        DamagedAnywhere(file);

        CffFont();
    }

    /// <summary>
    /// A font damaged anywhere, not only in its header, and then used: laid out with kerning and ligatures, and subset
    /// when the document is saved. Each load either fails with a documented exception or gives a font that saves.
    /// Glyph locations out of order once made the subset fail with ArgumentOutOfRangeException at save time.
    /// </summary>
    private static void DamagedAnywhere(byte[] file)
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n * 2 : 300;
        var rng = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int s) ? s : 11);
        const string sample = "Ääkköset ÅÉÜ fi fl ffi AVATAR Ωμέγα Жук 0123 ĄČĘĖĮŠŲŪŽ";
        int bad = 0;
        for (int i = 0; i < iterations; i++)
        {
            byte[] m = (byte[])file.Clone();
            for (int k = rng.Next(1, 20); k > 0; k--) m[rng.Next(12, m.Length)] = (byte)rng.Next(256);
            try
            {
                TrueTypeFont face = TrueTypeFont.Load(m);
                var doc = new PdfDocument();
                var style = new Arkki.Pdf.Layout.TextStyle(new Arkki.Pdf.Layout.FontFamily(doc.AddFont(face), doc.AddFont(face)), 10) { Kerning = true, Ligatures = true };
                new Arkki.Pdf.Layout.FlowDocument { Content = new Arkki.Pdf.Layout.TextBlock(sample, style) }.RenderTo(doc);
                doc.ToArray();
            }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException) { }
            catch (Exception e) { if (bad++ < 3) Console.WriteLine("  damaged font: " + e.GetType().Name + " " + e.Message); }
        }
        Equal($"{iterations} fonts damaged anywhere load and save, or fail with a documented exception", 0, bad);

        // The case that failed: a glyph location before the one of the glyph before it.
        byte[] reversed = (byte[])file.Clone();
        int locaAt = TableOffset(file, "loca");
        reversed[locaAt + 2] = 0xFF; reversed[locaAt + 3] = 0xFF; // glyph 1 starts far beyond glyph 2
        Throws<InvalidDataException>("glyph locations out of order are refused when the font is loaded", () => TrueTypeFont.Load(reversed));
    }

    /// <summary>The bytes of one table of a font file.</summary>
    internal static byte[] Table(byte[] font, string tag)
    {
        int offset = TableOffset(font, tag), record = 12;
        while (System.Text.Encoding.ASCII.GetString(font, record, 4) != tag) record += 16;
        return font.AsSpan(offset, font[record + 12] << 24 | font[record + 13] << 16 | font[record + 14] << 8 | font[record + 15]).ToArray();
    }

    private static int TableOffset(byte[] font, string tag)
    {
        int count = (font[4] << 8) | font[5];
        for (int i = 0; i < count; i++)
        {
            int rec = 12 + i * 16;
            if (System.Text.Encoding.ASCII.GetString(font, rec, 4) == tag)
                return (font[rec + 8] << 24) | (font[rec + 9] << 16) | (font[rec + 10] << 8) | font[rec + 11];
        }
        throw new InvalidOperationException(tag);
    }

    /// <summary>An OpenType font with CFF outlines is embedded whole when no subset is asked for.</summary>
    private static void CffFont()
    {
        TrueTypeFont otf = TrueTypeFont.Load(CffSubsetTests.NameKeyedFile);
        Check("an OTTO font is CFF", otf.IsCff);
        Check("CFF font maps letters", otf.HasGlyph('A') && otf.HasGlyph('ä'));
        // The whole font, which is embedded as the OpenType file it is; a subset, the default, is a bare CFF table.
        var doc = new PdfDocument { SubsetCffFonts = false };
        PdfFont font = doc.AddFont(otf);
        doc.AddPage().Canvas.Text(font, 14, 50, 80, "CFF Ääkköset 123");
        byte[] pdf = doc.ToArray();
        External.QpdfClean("CFF font", pdf);
        string? text = External.PopplerText(pdf);
        if (text is not null) Check("CFF font text extracts", text.Contains("CFF Ääkköset 123"), text);
        var fonts = External.Run("pdffonts", pdf, "{file}");
        if (fonts is not null) Check("CFF font is embedded as an OpenType CID font", fonts.Value.Output.Contains("CID Type 0C (OT)") && fonts.Value.Output.Contains(" yes "), fonts.Value.Output);
        var px = External.Render(pdf);
        if (px is not null) Check("CFF font draws ink", px.Value.Rgb.Count(b => b < 128) > 100);
    }
}
