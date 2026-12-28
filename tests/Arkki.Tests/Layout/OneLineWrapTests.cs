using System.IO.Compression;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Text of one span that fits on one line is not gone through word by word. The short way must give the very line the long
/// way gives, so each text is wrapped both ways: by itself, and cut into two spans of the same style, which the short way
/// does not take.
/// </summary>
internal static class OneLineWrapTests
{
    public static void Run()
    {
        var doc = new PdfDocument { Compression = CompressionLevel.NoCompression };
        var family = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        var latin = new FontFamily(doc.AddFont(FallbackFontTests.LatinRegular), doc.AddFont(FallbackFontTests.LatinBold));
        TextStyle plain = new(family, 10), shaped = plain with { Kerning = true, Ligatures = true }, mixed = new(latin with { Fallbacks = [family] }, 10);
        string[] texts =
        [
            "Product 17, a longish description on one line", "AVAVAV To. AV, Wa fi ffl", "one", "a b", "1 234,50", "work-order 12", "Жук and beetle", "ääkköset",
            " leading", "trailing ", "two  spaces", "a\nb", "soft\u00ADhyphen", "tab\there", "שלום עולם", "",
        ];
        int same = 0, compared = 0;
        var wrong = new List<string>();
        foreach (TextStyle style in (TextStyle[])[plain, shaped, mixed, plain with { Bold = true }])
            foreach (string text in texts)
            {
                double natural = text.Length == 0 ? 10 : TextRuns.Width(style, text.Replace("\u00AD", ""));
                // Far too narrow, a hair too narrow, exactly, a hair wider, a little wider, and no limit at all.
                foreach (double width in (double[])[natural * 0.4, natural - 0.0005, natural, natural + 0.0005, natural + 0.02, natural + 3, natural * 2 + 50, double.MaxValue])
                {
                    compared++;
                    string whole = Said(TextWrapper.Wrap([new TextSpan(text, style)], width));
                    int cut = text.Length / 2;
                    string parts = Said(TextWrapper.Wrap([new TextSpan(text[..cut], style), new TextSpan(text[cut..], style)], width));
                    if (whole == parts) same++;
                    else if (wrong.Count < 4) wrong.Add($"'{text}' at {width:0.####}: {whole} / {parts}");
                }
            }
        Equal("one line: the short way gives the lines of the long way", compared, same);
        Check("one line: nothing differs", wrong.Count == 0, string.Join("; ", wrong));
        // And it is taken: a line that fits is one piece of the whole text, also with fallbacks at hand.
        Equal("one line: one piece", "1:1:Product 17, a longish description on one line", Shape(TextWrapper.Wrap([new TextSpan(texts[0], mixed)], 500)));
    }

    private static string Shape(List<WrappedLine> lines) => $"{lines.Count}:{lines[0].Pieces.Count}:{lines[0].Pieces[0].Text}";

    /// <summary>Everything a line says: its pieces with their fonts and widths, and its marks.</summary>
    private static string Said(List<WrappedLine> lines) => string.Join(" | ", lines.Select(l =>
        string.Join("+", l.Pieces.Select(p => $"[{p.Text}]{p.Font.Face.PostScriptName}{(p.Style.Bold ? "b" : "")}{p.Width:0.######}")) +
        $" {l.EndsParagraph} {l.HasTab} {l.HangingSpaces} {l.SplitsWord} {l.AddedHyphen}"));
}
