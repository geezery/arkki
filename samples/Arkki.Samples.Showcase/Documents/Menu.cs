using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A restaurant menu on a tall sheet: centred serif type, dish names with leaders to the price, ornaments drawn as curves
/// on a tinted page, and an opening page in one dark colour. The wine list is three tables whose prices line up.
/// </summary>
internal static class Menu
{
    private static readonly Color Pine = Color.FromHex("#1D3A32"), Cream = Color.FromHex("#FAF6EC"), Brass = Color.FromHex("#A67C37"), Ink = Color.FromHex("#2A2A26");
    private static readonly (double Width, double Height) Sheet = PageSize.Mm(140, 254);

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Spring menu", "Ravintola Kuusi", "en");
        var type = new Typeset(doc);
        var dish = new TextStyle(type.Serif, 12.5, Bold: true, Ink: Ink) { Kerning = true, Ligatures = true };
        var text = new TextStyle(type.Serif, 10, Ink: Color.FromHex("#5D5A50"), Italic: true, LineHeight: 1.3) { Kerning = true, Ligatures = true };
        var mark = new TextStyle(type.Sans, 12, Ink: Brass) { Position = TextPosition.Superscript };
        var head = new TextStyle(type.Display, 23, Ink: Pine) { Kerning = true };
        double width = Sheet.Width - Unit.Mm(40);
        TabStop[] price = [new TabStop(width, TabAlign.Right, " .")];

        Element Dish(string name, string marks, string about, string cost) => new Column(
            new TextBlock([new TextSpan(name, dish), new TextSpan(" " + marks, mark), new TextSpan("\t" + cost, dish with { Bold = false })]) { TabStops = price },
            new TextBlock(about, text)).Space(0, 11).KeepTogether();
        Element Course(string name) => new Column(new TextBlock(name, head, HAlign.Center) { HeadingLevel = 2 }, new Custom(16, (c, x, y, w) => Ornament(c, x + w / 2, y + 8, 34, Brass))).Space(10, 6).KeepWithNext();

        var cover = new FlowDocument
        {
            PageWidth = Sheet.Width, PageHeight = Sheet.Height, Margins = Margins.Mm(18, 70, 18, 18),
            PageBackground = (c, _) => Cover(c),
            Content = new Column(
                new TextBlock("Kuusi", new TextStyle(type.Display, 62, Ink: Cream), HAlign.Center) { HeadingLevel = 1 },
                new TextBlock("Spring menu\nMarch to May 2027", new TextStyle(type.Serif, 14, Ink: Color.FromHex("#E3CFA4"), Italic: true, LineHeight: 1.5), HAlign.Center) { SpaceBefore = 6 }),
        };
        var food = new Column(
            Course("To begin"),
            Dish("Perch from Lake Saimaa", "G", "lightly smoked, new potatoes, brown butter, dill", "16"),
            Dish("White asparagus", "V, G", "egg yolk, wild garlic, toasted hazelnuts", "15"),
            Dish("Reindeer heart", "L", "cured with spruce shoots, lingonberry, malt crisp", "17"),
            Course("The middle"),
            Dish("Arctic char", "G", "roe butter, cucumber, kohlrabi and horseradish", "34"),
            Dish("Lamb from Åland", "L, G", "shoulder cooked overnight, spring cabbage, anchovy", "36"),
            Dish("Morels and barley", "V", "slow-cooked barley, aged cheese, pickled ramsons", "29"),
            Course("To end"),
            Dish("Rhubarb", "G", "poached in its own juice, sorrel, white chocolate", "13"),
            Dish("Sour milk ice cream", "V, G", "honeycomb, birch syrup, sea salt", "12"),
            Dish("Three Finnish cheeses", "V", "rye crisps and spiced apple", "15"),
            new Column(
                new TextBlock("The whole spring", dish with { Size = 14, Ink = Cream }, HAlign.Center),
                new TextBlock("seven courses chosen by the kitchen, \u20AC82\nwith wines, \u20AC138", text with { Ink = Color.FromHex("#E3CFA4") }, HAlign.Center) { SpaceBefore = 3 })
                .Padding(14).Background(Pine, 4).Space(10).KeepTogether());

        Element Wines(string name, params (string Wine, string Year, string Glass, string Bottle)[] wines)
        {
            var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Auto()), new TableColumn(Len.Auto(min: 34), HAlign.Right) { DecimalSeparator = '.' }, new TableColumn(Len.Auto(min: 34), HAlign.Right)])
                { CellPaddingX = 4, CellPaddingY = 4.6, RowRule = Color.FromHex("#E2D9C3") };
            table.SetHeader(new TextStyle(type.Sans, 7, Bold: true, Ink: Brass), name.ToUpperInvariant(), "", "12 cl", "Bottle");
            foreach (var wine in wines) table.AddRow(new TextStyle(type.Serif, 11, Ink: Ink), wine.Wine, wine.Year, wine.Glass, wine.Bottle);
            return table.Space(0, 14).KeepTogether();
        }
        var wine = new Column(
            Course("Wine"),
            Wines("Sparkling", ("Blanc de Blancs, Pierre Moncuit", "NV", "16", "92"), ("Crémant de Loire, Langlois", "2022", "11.5", "64"), ("Gooseberry sparkling, Alahovi", "2025", "9.5", "52")),
            Wines("White", ("Riesling Trocken, Dönnhoff", "2024", "12", "68"), ("Chablis, Domaine Pinson", "2023", "13.5", "78"), ("Grüner Veltliner Federspiel, Prager", "2024", "11", "62"), ("Assyrtiko, Gaia", "2024", "12.5", "71")),
            Wines("Red", ("Blaufränkisch, Moric", "2022", "12", "69"), ("Pinot Noir, Bründlmayer", "2021", "14.5", "84"), ("Barbera d\u2019Alba, G.D. Vajra", "2022", "11", "63")),
            Wines("Without alcohol", ("Spruce shoot and apple", "", "8.5", "38"), ("Sparkling tea, jasmine", "", "9", "44"), ("Sea buckthorn and verbena", "", "8.5", "38")),
            new TextBlock("G gluten-free, L lactose-free, V vegetarian. Ask us about allergens. Prices in euros, VAT included.", new TextStyle(type.Sans, 7.5, Ink: Color.FromHex("#7D786A")), HAlign.Center) { SpaceBefore = 14 });

        FlowDocument Inside(Element content) => new() { PageWidth = Sheet.Width, PageHeight = Sheet.Height, Margins = Margins.Mm(20, 17, 20, 15), PageBackground = (c, _) => Frame(c), Content = content };
        FlowDocument.RenderAll(doc, cover, Inside(food), Inside(wine));
        return doc.ToArray();
    }

    private static void Frame(PdfCanvas c)
    {
        double w = c.Page.Width, h = c.Page.Height;
        c.SetFillColor(Cream);
        c.FillRect(0, 0, w, h);
        c.SetStrokeColor(Brass);
        c.SetLineWidth(0.6);
        c.StrokeRect(20, 20, w - 40, h - 40);
        c.SetLineWidth(1.6);
        c.StrokeRect(24, 24, w - 48, h - 48);
    }

    private static void Cover(PdfCanvas c)
    {
        double w = c.Page.Width, h = c.Page.Height;
        c.SetFillColor(Pine);
        c.FillRect(0, 0, w, h);
        // A spruce wood: every tree is a stack of curved boughs, paler the further away it stands.
        double down = h - 842;
        foreach (var (x, line, size, tone) in new[] { (40.0, 760.0, 250.0, 0.10), (150.0, 775.0, 300.0, 0.14), (300.0, 770.0, 280.0, 0.12), (375.0, 785.0, 330.0, 0.17), (90.0, 830.0, 330.0, 0.22), (245.0, 850.0, 390.0, 0.30) })
        {
            double y = line + down;
            c.SetFillColor(Shapes.Mix(Pine, Brass, tone));
            for (int i = 0; i < 9; i++)
            {
                double top = y - size + size * 0.095 * i, reach = size * (0.035 + 0.03 * i), low = top + size * 0.2;
                c.MoveTo(x, top);
                c.CurveTo(x + reach * 0.25, top + size * 0.1, x + reach * 0.6, low - size * 0.03, x + reach, low);
                c.CurveTo(x + reach * 0.5, low - size * 0.02, x - reach * 0.5, low - size * 0.02, x - reach, low);
                c.CurveTo(x - reach * 0.6, low - size * 0.03, x - reach * 0.25, top + size * 0.1, x, top);
                c.ClosePath();
                c.Fill();
            }
        }
        c.SetStrokeColor(Brass);
        c.SetLineWidth(0.8);
        c.StrokeRect(20, 20, w - 40, h - 40);
        Ornament(c, w / 2, 176, 60, Brass);
    }

    private static void Ornament(PdfCanvas c, double x, double y, double reach, Color color)
    {
        c.Save();
        c.SetStrokeColor(color);
        c.SetFillColor(color);
        c.SetLineWidth(0.8);
        foreach (int side in new[] { -1, 1 })
        {
            c.MoveTo(x + side * 6, y);
            c.CurveTo(x + side * reach * 0.4, y - 7, x + side * reach * 0.6, y + 7, x + side * reach, y);
            c.Stroke();
            c.FillEllipse(x + side * reach - 1.4, y - 1.4, 2.8, 2.8);
        }
        c.FillPolygon((x, y - 4), (x + 4, y), (x, y + 4), (x - 4, y));
        c.Restore();
    }
}
