using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>A till receipt for an 80 mm roll: the page is as long as the content, which is measured first.</summary>
internal static class Receipt
{
    private static readonly (string Name, string? Detail, decimal Price)[] Lines =
    [
        ("Sourdough loaf, rye", null, 5.40m), ("Cinnamon buns", "4 x 3.20", 12.80m), ("Oat milk 1 l", "2 x 2.35", 4.70m), ("Coffee, Guatemala 500 g", null, 13.90m),
        ("  Member price", null, -2.00m), ("Cloudberry jam", null, 8.95m), ("Paper bag", null, 0.25m),
    ];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Receipt 40-118", "Leipomo Aamu");
        doc.PrintAtActualSize = true;
        var type = new Typeset(doc);
        var body = new TextStyle(type.Mono, 8.5, Ink: Color.Black, LineHeight: 1.35);
        var small = body with { Size = 7 };
        const double Inner = 201; // 71 mm that the head prints
        TabStop[] price = [new TabStop(Inner, TabAlign.Right)];
        TextBlock Line(string left, string right, TextStyle? style = null) => new($"{left}\t{right}", style ?? body) { TabStops = price, KeepSpaces = true };
        Element Dashes() => new Custom(9, (c, x, y, w) =>
        {
            c.SetStrokeColor(Color.Black);
            c.SetLineWidth(0.6);
            c.SetDash(2.5, 2);
            c.Line(x, y + 4.5, x + w, y + 4.5);
        });

        var content = new Column(
            new Custom(44, (c, x, y, w) =>
            {
                // The sun over a loaf.
                double cx = x + w / 2;
                c.SetFillColor(Color.Black);
                Shapes.Ring(c, cx, y + 36, 17, 0, -0.25, 0.25, Color.Black);
                c.SetStrokeColor(Color.Black);
                c.SetLineWidth(2);
                c.SetLineCap(LineCap.Round);
                for (int i = 0; i < 7; i++)
                {
                    double a = (i - 3) * Math.PI / 7;
                    c.Line(cx + 22 * Math.Sin(a), y + 36 - 22 * Math.Cos(a), cx + 31 * Math.Sin(a), y + 36 - 31 * Math.Cos(a));
                }
            }),
            new TextBlock("Leipomo Aamu", new TextStyle(type.Display, 21, Ink: Color.Black), HAlign.Center) { HeadingLevel = 1 },
            new TextBlock("Hämeentie 34, 00530 Helsinki\nBusiness ID 3141592-7", small, HAlign.Center), Dashes());
        foreach (var (name, detail, amount) in Lines)
        {
            content.Add(Line(name, Typeset.Number(amount)));
            if (detail is not null) content.Add(new TextBlock($"   {detail}", small) { KeepSpaces = true });
        }
        decimal total = Lines.Sum(l => l.Price), net = Math.Round(total / 1.135m, 2);
        content.Add(Dashes()).Add(Line("TOTAL \u20AC", Typeset.Number(total), new TextStyle(type.Mono, 14, Ink: Color.Black)))
            .Add(Line("Card, contactless", Typeset.Number(total), small)).Add(Dashes())
            .Add(new TextBlock("VAT %\tNet\tVAT\tGross", small) { TabStops = [new TabStop(95, TabAlign.Right), new TabStop(145, TabAlign.Right), new TabStop(Inner, TabAlign.Right)] })
            .Add(new TextBlock($"13.5\t{Typeset.Number(net)}\t{Typeset.Number(total - net)}\t{Typeset.Number(total)}", small) { TabStops = [new TabStop(95, TabAlign.Right), new TabStop(145, TabAlign.Right), new TabStop(Inner, TabAlign.Right)] })
            .Add(Dashes()).Add(Line("1.3.2027 08:14", "Till 2 / Venla", small)).Add(new Spacer(6))
            .Add(new BarcodeBox(new Code128(), "400118270301", 170, 30, HAlign.Center) { Alt = "Barcode of the receipt" }).Add(new TextBlock("400118270301", small, HAlign.Center)).Add(new Spacer(8))
            .Add(new BarcodeBox(new QrCode(QrErrorCorrection.L), "https://aamu.example/r/400118", 62, 62, HAlign.Center) { Alt = "QR code of the receipt, for returns" })
            .Add(new TextBlock("Tell us how it tasted", body with { Underline = true }, HAlign.Center) { SpaceBefore = 4 })
            .Add(new TextBlock("Bread keeps best in the paper bag, cut side down.", small, HAlign.Center) { SpaceBefore = 3 });

        // Measured on a roll long enough for anything, then printed on just what it needs.
        FlowDocument Roll(double height) => new() { PageWidth = Unit.Mm(80), PageHeight = height, Margins = new Margins(12.9, 14, 12.9, 18), Content = content };
        double length = Roll(5000).Measure().LastPageUsed + 14 + 18 + 0.1;
        Roll(length).RenderTo(doc);
        return doc.ToArray();
    }
}
