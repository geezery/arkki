using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Text comes back out of Arkki's own files and other producers' files.</summary>
internal static class TextExtractionTests
{
    public static void Run()
    {
        Equal("text of an Arkki page", "Page 1 (2)\nFirst page", PdfReader.Open(TestData.Pdf("arkki-2pages")).ExtractText(0));
        Equal("text of a Ghostscript page", "Page 2 (2)\nSecond page", PdfReader.Open(TestData.Pdf("ghostscript")).ExtractText(1));
        Equal("text of a LibreOffice page", "Written by LibreOffice.\nÄäkköset: äöå ÄÖÅ.", PdfReader.Open(TestData.Pdf("libreoffice")).ExtractText(0));
        Equal("text of all pages", "Page 1 (2)\nFirst page\n\nPage 2 (2)\nSecond page", PdfReader.Open(TestData.Pdf("objstm")).ExtractText());

        // Cells on one line are separated by a space; mixed styles join without one.
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]);
        table.AddRow(style, "Machining", "258,00");
        new FlowDocument
        {
            Content = new Column(
                new TextBlock([new TextSpan("Due ", style), new TextSpan("today", style with { Bold = true }), new TextSpan(".", style)]),
                table),
        }.RenderTo(doc);
        Equal("table row and rich text read back", "Due today.\nMachining 258,00", PdfReader.Open(doc.ToArray()).ExtractText(0));
        CharacterCodes();
        CharacterRanges();
    }

    /// <summary>The text of a page that shows codes (in hexadecimal) in one font with this character map.</summary>
    private static string Shown(string font, string map, string codes) => PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
        $"<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 << {font} /ToUnicode 5 0 R >> >> >> /Contents 4 0 R >>",
        HandMadePdf.Stream("", $"BT /F1 10 Tf <{codes}> Tj ET"), HandMadePdf.Stream("", map))).ExtractText(0);

    /// <summary>How many bytes make a code is the font's to say. Many programs write the same codespace range for every font.</summary>
    private static void CharacterCodes()
    {
        Equal("a simple font's codes are one byte", "AB", Shown("/Subtype /TrueType",
            "1 begincodespacerange <0000> <FFFF> endcodespacerange 2 beginbfchar <01> <0041> <02> <0042> endbfchar", "0102"));
        Equal("Identity-H's codes are two bytes", "AB", Shown("/Subtype /Type0 /Encoding /Identity-H",
            "1 begincodespacerange <00> <FF> endcodespacerange 2 beginbfchar <0001> <0041> <0002> <0042> endbfchar", "00010002"));
    }

    private static void CharacterRanges()
    {
        const string font = "/Subtype /Type0 /Encoding /Identity-H";
        Equal("a range that runs over 256 characters", "Aā\u0141", Shown(font, "1 beginbfrange <0000> <FFFF> <0000> endbfrange", "004101010141"));
        Equal("a range from the middle of a block", "\u04FF\u0500", Shown(font, "1 beginbfrange <0010> <0011> <04FF> endbfrange", "00100011"));
        Equal("a range outside the basic plane", "\U0001F600\U0001F601", Shown(font, "1 beginbfrange <0010> <0011> <D83DDE00> endbfrange", "00100011"));
    }
}
