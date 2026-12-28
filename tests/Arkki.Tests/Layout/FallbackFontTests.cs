using System.IO.Compression;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Fallback families for characters a font lacks, and the option that makes a missing glyph an error.</summary>
internal static class FallbackFontTests
{
    private const string Latin = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:-";

    /// <summary>Liberation Sans cut down to plain Latin letters: the text font of the tests, which lacks everything else.</summary>
    private static TrueTypeFont LatinOnly(string file, TrueTypeFont full) =>
        TrueTypeFont.Load(new FontBuilder(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", file))).WithOnly(Latin, full.GlyphIndex).Build());

    internal static readonly TrueTypeFont LatinRegular = LatinOnly("LiberationSans-Regular.ttf", TestData.Regular);
    internal static readonly TrueTypeFont LatinBold = LatinOnly("LiberationSans-Bold.ttf", TestData.Bold);

    private sealed class Fonts
    {
        public PdfDocument Doc { get; } = new() { Compression = CompressionLevel.NoCompression };
        public PdfFont Latin { get; }
        public PdfFont LatinBold { get; }
        public PdfFont Full { get; }
        public PdfFont FullBold { get; }
        public TextStyle Plain { get; }
        public TextStyle Body { get; }

        public Fonts()
        {
            Latin = Doc.AddFont(LatinRegular); LatinBold = Doc.AddFont(FallbackFontTests.LatinBold);
            Full = Doc.AddFont(TestData.Regular); FullBold = Doc.AddFont(TestData.Bold);
            var family = new FontFamily(Latin, LatinBold);
            Plain = new TextStyle(family, 10);
            Body = new TextStyle(family with { Fallbacks = [new FontFamily(Full, FullBold)] }, 10);
        }
    }

    public static void Run()
    {
        Check("the cut-down font has Latin letters only", LatinRegular.HasGlyph('a') && !LatinRegular.HasGlyph('Ж') && !LatinRegular.HasGlyph('ä') && !LatinRegular.HasGlyph('•'));
        Families();
        MissingGlyphs();
    }

    private static void Families()
    {
        var f = new Fonts();
        const string text = "Customer: Иван Петров, Αθήνα";
        var line = TextWrapper.Wrap([new TextSpan(text, f.Body)], 500)[0];
        Equal("the text is unchanged", text, string.Concat(line.Pieces.Select(p => p.Text)));
        Check("each character is set in the first font that has it",
            line.Pieces.All(p => p.Text.All(c => ReferenceEquals(p.Font, f.Latin) == LatinRegular.HasGlyph(c))) && line.Pieces.Count == 6,
            string.Join("|", line.Pieces.Select(p => p.Text)));
        Check("the width is the sum of the pieces in their fonts",
            Math.Abs(line.Pieces.Sum(p => p.Width) - (f.Latin.Width("Customer: ", 10) + f.Full.Width("Иван", 10) + f.Latin.Width(" ", 10) + f.Full.Width("Петров", 10) + f.Latin.Width(", ", 10) + f.Full.Width("Αθήνα", 10))) < 1e-9);
        var bold = TextWrapper.Wrap([new TextSpan("Яна", f.Body with { Bold = true })], 500)[0];
        Check("the fallback face has the style's weight", ReferenceEquals(bold.Pieces[0].Font, f.FullBold));
        Check("a style's own font is still its first font", ReferenceEquals(f.Body.Font, f.Latin));

        // Without fallbacks nothing is looked up: one piece in the style's font, as before.
        var plain = TextWrapper.Wrap([new TextSpan(text, f.Plain)], 500)[0];
        Check("without fallbacks the text is one piece in the style's font", plain.Pieces.Count == 1 && ReferenceEquals(plain.Pieces[0].Font, f.Latin));

        // The first family that has the character wins; a character none has stays in the style's font.
        var symbols = new FontFamily(f.FullBold, f.FullBold);
        var chained = new TextStyle(new FontFamily(f.Latin, f.LatinBold) { Fallbacks = [symbols, new FontFamily(f.Full, f.FullBold)] }, 10);
        Check("fallbacks are tried in order", ReferenceEquals(TextRuns.FontFor(chained, 'Ж'), f.FullBold));
        Check("a character no family has stays in the style's font", ReferenceEquals(TextRuns.FontFor(chained, '中'), f.Latin));
        var nested = new TextStyle(new FontFamily(f.Latin, f.LatinBold) { Fallbacks = [new FontFamily(f.Latin, f.LatinBold) { Fallbacks = [symbols] }] }, 10);
        Check("a fallback's own fallbacks are not tried", ReferenceEquals(TextRuns.FontFor(nested, 'Ж'), f.Latin));

        Check("two families of the same faces are still equal", new FontFamily(f.Latin, f.LatinBold) == new FontFamily(f.Latin, f.LatinBold));
        Throws<ArgumentNullException>("a null fallback list fails", () => _ = new FontFamily(f.Latin, f.LatinBold) { Fallbacks = null! });
        Throws<ArgumentException>("a null fallback family fails", () => _ = new FontFamily(f.Latin, f.LatinBold) { Fallbacks = [null!] });

        // On the page: wrapped, hyphenated, justified, underlined, in a list. Both fonts are embedded and the text reads back.
        string paragraph = string.Join(" ", Enumerable.Repeat("Invoice for Иван Петров from Αθήνα, total 12 €.", 8));
        new FlowDocument
        {
            Content = new Column(
                new TextBlock(paragraph, f.Body, HAlign.Justify),
                new TextBlock("Right: Жук", f.Body with { Underline = true }, HAlign.Right),
                new TextBlock("Sähkö­lasku­tus", f.Body),
                new ListBlock(f.Body).Add("bullet from the fallback font").Add("second → arrow")) { Spacing = 6 },
        }.RenderTo(f.Doc);
        byte[] pdf = f.Doc.ToArray();
        Check("with fallbacks no font is asked for a glyph it lacks", !f.Latin.HasMissingGlyph && !f.Full.HasMissingGlyph);
        Check("both fonts are used", f.Latin.IsUsed && f.Full.IsUsed);
        string read = PdfReader.Open(pdf).ExtractText(0);
        Check("text set in two fonts reads back", read.Contains("Иван Петров") && read.Contains("Αθήνα") && read.Contains("12 €") && read.Contains("Жук") && read.Contains("•") && read.Contains("→"), read);
        External.QpdfClean("fallback fonts", pdf);
        string? poppler = External.PopplerText(pdf);
        if (poppler is not null) Check("poppler reads the text set in two fonts", poppler.Contains("Иван Петров") && poppler.Contains("Sähkölaskutus") && poppler.Contains("• bullet"), poppler);

        // A hyphen at a break is set in a font that has one.
        var hyphenated = TextWrapper.Wrap([new TextSpan("aa Жук­Жук", f.Body)], f.Latin.Width("aa ", 10) + f.Full.Width("Жук", 10) + f.Latin.Width("-", 10) + 0.5);
        Equal("a word from the fallback font hyphenates", "aa Жук-|Жук", string.Join("|", hyphenated.Select(l => string.Concat(l.Pieces.Select(p => p.Text)))));
    }

    private static void MissingGlyphs()
    {
        // The default: an empty box, silently, as before.
        var f = new Fonts();
        Check("the default does not throw", !f.Doc.ThrowOnMissingGlyph);
        PdfCanvas canvas = f.Doc.AddPage().Canvas;
        canvas.Text(f.Latin, 10, 50, 50, "Жa");
        Check("a missing glyph is drawn as glyph 0 and remembered", f.Latin.HasMissingGlyph && Encoding.Latin1.GetString(f.Doc.ToArray()).Contains("<0000" + LatinRegular.GlyphIndex('a').ToString("X4") + ">"));

        // Asked for: the call that draws the character throws, and the page is as it was.
        f = new Fonts();
        f.Doc.ThrowOnMissingGlyph = true;
        canvas = f.Doc.AddPage().Canvas;
        canvas.Text(f.Latin, 10, 50, 50, "before");
        int length = canvas.Content.Length;
        ArgumentException? thrown = null;
        try { canvas.Text(f.Latin, 10, 50, 70, "Name: Жук"); } catch (ArgumentException e) { thrown = e; }
        Check("a missing glyph throws when asked to", thrown is not null);
        Check("the message names the character and the font", thrown is not null && thrown.Message.Contains("'Ж'") && thrown.Message.Contains("U+0416") && thrown.Message.Contains("LiberationSans"), thrown?.Message);
        Equal("nothing of the failed text is on the page", length, canvas.Content.Length);
        Throws<ArgumentException>("rotated text throws too", () => canvas.TextRotated(f.Latin, 10, 50, 70, 30, "Ж"));
        Throws<ArgumentException>("right-aligned text throws too", () => canvas.TextRight(f.Latin, 10, 50, 70, "Ж"));
        canvas.Text(f.Latin, 10, 50, 90, "after");
        Check("the font did not record a missing glyph", !f.Latin.HasMissingGlyph);
        byte[] pdf = f.Doc.ToArray();
        string read = PdfReader.Open(pdf).ExtractText(0);
        Check("the page is sound after the exception", read.Contains("before") && read.Contains("after") && !read.Contains("Name"), read);
        External.QpdfClean("a page after a refused character", pdf);
        try { canvas.Text(f.Latin, 10, 50, 70, "a\tb"); thrown = null; } catch (ArgumentException e) { thrown = e; }
        Check("a control character is named by its number", thrown is not null && thrown.Message.Contains("(U+0009)") && !thrown.Message.Contains('\t'), thrown?.Message);

        // In the layout engine a character is missing only when no family has it.
        f = new Fonts();
        f.Doc.ThrowOnMissingGlyph = true;
        new FlowDocument { Content = new TextBlock("Name: Жук", f.Body) }.RenderTo(f.Doc);
        Check("a character a fallback has does not throw", f.Doc.Pages.Count == 1);
        Throws<ArgumentException>("a character no family has throws", () => new FlowDocument { Content = new TextBlock("Done ✓", f.Body) }.RenderTo(f.Doc));
        Throws<ArgumentException>("without fallbacks the style's font decides", () => new FlowDocument { Content = new TextBlock("Name: Жук", f.Plain) }.RenderTo(f.Doc));
        Throws<ArgumentException>("kerned text throws too", () => new FlowDocument { Content = new TextBlock("AV ✓", f.Body with { Kerning = true }) }.RenderTo(f.Doc));
        Throws<ArgumentException>("a list marker throws too", () => new FlowDocument { Content = new ListBlock(f.Plain).Add("item") }.RenderTo(f.Doc));
    }
}
