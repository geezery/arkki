using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A sheet of proofs: the first pages of other documents of the showcase as pictures, drawn by Arkki itself, and a part of
/// one of them at the resolution of a printer. A picture of a page is what a list of documents, a preview or a printer
/// without PDF needs.
/// </summary>
internal static class ProofSheet
{
    private static readonly Color Ink = Color.FromHex("#1B2430"), Muted = Color.FromHex("#657080"), Pale = Color.FromHex("#EEF1F4"), Teal = Color.FromHex("#0E7C7B");

    public static byte[] Build()
    {
        (string Title, byte[] Pdf)[] sources =
        [
            ("Annual report", AnnualReport.Build()), ("Quotation, Arabic", RightToLeft.BuildQuotation()), ("Energy report", EnergyReport.Build()),
            ("Engineering drawing", Datasheet.Build()), ("Diploma", Certificate.Build()), ("Conference programme", Programme.Build()),
        ];
        PdfDocument doc = Typeset.Document("Proof sheet", "Arkki.Samples.Showcase");
        var type = new Typeset(doc);
        var body = new TextStyle(type.Sans, 9, Ink: Ink, LineHeight: 1.45);
        var small = body with { Size = 7.5, Ink = Muted };

        // Each first page as a picture 420 pixels wide. The same file gives the same pixels on every machine.
        var proofs = new Row { Spacing = 14 };
        var rows = new List<Element>();
        for (int i = 0; i < sources.Length; i++)
        {
            PdfReader reader = PdfReader.Open(sources[i].Pdf);
            PdfPageImage picture = reader.RenderPage(0, new PdfRenderOptions { Width = 420 });
            string size = $"{reader.PageCount} {(reader.PageCount == 1 ? "page" : "pages")}  \u00B7  {picture.Width} \u00D7 {picture.Height} px at {picture.Dpi:0} dpi";
            proofs.Add(Len.Star(), new Column(
                new ImageBox(PdfImage.Load(picture.ToJpeg(86)), 150, 158, HAlign.Center) { Alt = $"The first page of the document {sources[i].Title}, as a picture" }.Padding(6).Background(Pale, 4),
                new TextBlock(sources[i].Title, body with { Bold = true }) { SpaceBefore = 5 },
                new TextBlock(size + (picture.IsComplete ? "" : "  \u00B7  something is missing"), small)));
            if (i % 3 != 2) continue;
            rows.Add(proofs);
            proofs = new Row { Spacing = 14 };
        }

        // A part of the drawing at 300 dots to the inch, as a printer wants it: the area is given in points.
        PdfPageImage detail = PdfReader.Open(sources[3].Pdf).RenderPage(0, new PdfRenderOptions { Dpi = 300, Area = new PdfBox(250, 160, 250, 100) });
        new FlowDocument
        {
            Margins = Margins.Mm(18, 16, 18, 16),
            Footer = p => new TextBlock($"Drawn by PdfReader.RenderPage  \u00B7  page {p.PageNumber} of {p.PageCount}", small, HAlign.Center),
            Content = new Column(
                new TextBlock("Proof sheet", body with { Size = 24, Bold = true, LineHeight = 1.2 }) { HeadingLevel = 1 },
                // A screen reader is told what the eye takes in at once: what "PDF" is short for, how the Finnish name is
                // said, and that the arrow means "to".
                new TextBlock([
                    new TextSpan("Six documents of this showcase, each opened as a finished ", body), new TextSpan("PDF", body) { Expansion = "Portable Document Format" },
                    new TextSpan(" file and its first page drawn as a picture: file ", body), new TextSpan("→", body) { ActualText = "to" }, new TextSpan(" pixels. Nothing else looked at the files: fonts, " +
                        "gradients, clipping and Arabic are drawn by ", body), new TextSpan("Arkki", body with { Italic = true }) { Language = "fi" }, new TextSpan(", the library that also wrote them.", body)]) { SpaceBefore = 4 },
                new Column([.. rows]) { Spacing = 16 }.Space(14),
                new Column(
                    new TextBlock("A detail for the printer", body with { Size = 14, Bold = true, Ink = Teal }) { HeadingLevel = 2 },
                    new TextBlock($"A part of the engineering drawing, 250 by 100 points, at 300 dots to the inch: {detail.Width} by {detail.Height} pixels, stored without loss.", body) { SpaceBefore = 3 },
                    new ImageBox(PdfImage.Load(detail.ToPng()), 490, 196) { Alt = "A part of the engineering drawing, enlarged: the flange and two of its bolt holes" }.Padding(6).Background(Pale, 4).Space(8)).Space(16).KeepTogether()),
        }.RenderTo(doc);
        return doc.ToArray();
    }
}
