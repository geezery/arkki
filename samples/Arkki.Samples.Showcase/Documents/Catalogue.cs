using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A product catalogue of lamps. Each lamp is drawn once on a page of its own and used as vector art on the cover, in the
/// contents and beside its texts; pictures are cropped to fill their boxes; the contents link to the pages; the price list has cells over
/// several rows and columns, old prices struck through and EAN-13 codes in its cells.
/// </summary>
internal static class Catalogue
{
    private static readonly Color Ink = Color.FromHex("#1E1E1C"), Muted = Color.FromHex("#77736A"), Clay = Color.FromHex("#B5532E"), Bone = Color.FromHex("#F4F0E8"), Line = Color.FromHex("#DDD6C8");

    private sealed record Lamp(string Name, string Kind, string Text, string Designer, string Size, string Light, Color Wall, Color Floor, Action<PdfCanvas, Color> Draw, (string Finish, Color Color, string Ean, string? Before, string Price)[] Variants);

    private static readonly Lamp[] Lamps =
    [
        new("Kaste", "Pendant", "A single drop of mouth-blown opal glass on a brass stem. The light falls evenly on the table and leaves the ceiling dark, which is what makes a room feel like evening.", "Aino Salmela, 2024", "\u00D8 32 x 44 cm, cord 250 cm", "E27, 11 W, 2700 K, 1055 lm", Color.FromHex("#C9B49A"), Color.FromHex("#8A6B4C"), Pendant,
            [("Opal and brass", Color.FromHex("#C39A4E"), "640555500101", "329.00", "279.00"), ("Opal and black", Color.FromHex("#2B2B2B"), "640555500102", null, "259.00")]),
        new("Hanki", "Table lamp", "A folded dome of sheet steel over a turned foot. The dome tilts by the touch of a finger and stays where it is put. A dimmer sits in the foot, with no switch on the cord.", "Studio Vire, 2026", "\u00D8 38 x 46 cm", "LED, 9 W, 2200 to 3000 K, 800 lm", Color.FromHex("#9FB0A6"), Color.FromHex("#5F7368"), Table,
            [("Chalk", Color.FromHex("#EFEBE2"), "640555500201", null, "189.00"), ("Clay", Color.FromHex("#B5532E"), "640555500202", null, "189.00"), ("Ink", Color.FromHex("#23313B"), "640555500203", "189.00", "149.00")]),
        new("Kurki", "Floor lamp", "Stands on one leg like the crane it is named for. The arm turns a full circle over a base of cast iron, so one lamp serves the sofa and the reading chair.", "Пётр Лебедев, 2025", "H 148 cm, reach 74 cm", "GU10, 6 W, 2700 K, 480 lm", Color.FromHex("#D9A58B"), Color.FromHex("#96573B"), Floor,
            [("Ink", Color.FromHex("#23313B"), "640555500301", null, "419.00"), ("Brass", Color.FromHex("#C39A4E"), "640555500302", null, "469.00")]),
    ];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Lumo, collection 2027", "Lumo Lighting", accessible: false);
        // The lamps are PDF graphics, which PDF/UA cannot vouch for: the pages are tagged all the same.
        doc.Tagged = true;
        doc.SubsetCffFonts = true;
        var type = new Typeset(doc);
        var art = Lamps.Select(l => l.Variants.Select(v => Art(l, v.Color)).ToArray()).ToArray();
        var rooms = Lamps.Select(l => Pictures.Studio(420, 420, l.Wall, l.Floor, 0.5, 0.35)).ToArray();
        PdfImage glow = Pictures.Glow(160, Color.FromHex("#FFE9B8"));

        Cover(doc.AddPage().Canvas, type, rooms[1], glow, art);
        PdfPage contents = doc.AddPage();
        var starts = new List<PdfPage>();
        for (int i = 0; i < Lamps.Length; i++)
        {
            int first = doc.Pages.Count;
            Product(type, Lamps[i], rooms[i], glow, art[i]).RenderTo(doc);
            starts.Add(doc.Pages[first]);
        }
        int prices = doc.Pages.Count;
        PriceList(type).RenderTo(doc);
        starts.Add(doc.Pages[prices]);
        Contents(contents, type, rooms, art, starts);
        for (int i = 0; i < Lamps.Length; i++) doc.Outline.Add(Lamps[i].Name, starts[i]);
        doc.Outline.Add("Prices", starts[^1]);

        // Page numbers go on last, when the number of pages is known, each linked back to the contents.
        for (int i = 2; i < doc.Pages.Count; i++)
        {
            PdfPage page = doc.Pages[i];
            page.Canvas.SetFillColor(Muted);
            page.Canvas.Text(type.Condensed.Regular, 8.5, 48, page.Height - 28, "LUMO 2027");
            page.Canvas.TextRight(type.Condensed.Bold, 8.5, page.Width - 48, page.Height - 28, $"{i + 1}");
            page.AddLink(page.Width - 78, page.Height - 42, 40, 22, contents);
        }
        return doc.ToArray();
    }

    /// <summary>The lamp as a page of its own, which is then placed as a graphic.</summary>
    private static PdfGraphic Art(Lamp lamp, Color color)
    {
        var sheet = new PdfDocument { Info = { CreationDate = Typeset.Today } };
        lamp.Draw(sheet.AddPage(200, 300).Canvas, color);
        return PdfGraphic.Load(sheet.ToArray());
    }

    private static void Pendant(PdfCanvas c, Color metal)
    {
        c.SetStrokeColor(Ink);
        c.SetLineWidth(1.4);
        c.Line(100, 0, 100, 92);
        c.SetFillColor(metal);
        c.FillRoundedRect(93, 88, 14, 42, 3);
        Shape(c, Color.FromHex("#FFFDF6"), 100, 128, (136, 134, 158, 178, 158, 214), (158, 250, 132, 268, 100, 268), (68, 268, 42, 250, 42, 214), (42, 178, 64, 134, 100, 128));
        Shape(c, Color.FromHex("#F1E6CF"), 158, 214, (158, 250, 132, 268, 100, 268), (68, 268, 42, 250, 42, 214), (52, 244, 76, 252, 100, 252), (124, 252, 148, 244, 158, 214));
    }

    private static void Table(PdfCanvas c, Color steel)
    {
        Color dark = Shapes.Mix(steel, Color.Black, 0.28);
        c.SetFillColor(dark);
        c.FillEllipse(58, 270, 84, 20);
        c.SetFillColor(steel);
        c.FillEllipse(58, 264, 84, 20);
        c.FillRoundedRect(94, 158, 12, 116, 5);
        c.SetFillColor(Color.FromHex("#FFF2CF"));
        c.FillEllipse(18, 148, 164, 26);
        Shape(c, steel, 10, 160, (14, 92, 56, 62, 100, 62), (144, 62, 186, 92, 190, 160), (160, 146, 40, 146, 10, 160));
        Shape(c, Shapes.Mix(steel, Color.White, 0.28), 34, 128, (44, 92, 72, 74, 100, 72), (74, 80, 56, 100, 48, 128));
    }

    private static void Floor(PdfCanvas c, Color metal)
    {
        c.SetFillColor(Shapes.Mix(metal, Color.Black, 0.3));
        c.FillEllipse(102, 280, 72, 15);
        c.SetFillColor(metal);
        c.FillEllipse(102, 276, 72, 15);
        c.SetStrokeColor(metal);
        c.SetLineWidth(4.5);
        c.SetLineCap(LineCap.Round);
        c.MoveTo(138, 282);
        c.LineTo(138, 70);
        c.CurveTo(138, 14, 60, 10, 52, 66);
        c.Stroke();
        c.SetFillColor(Color.FromHex("#FFF2CF"));
        c.FillEllipse(20, 104, 64, 13);
        Shape(c, metal, 52, 60, (68, 62, 82, 84, 84, 112), (66, 105, 38, 105, 20, 112), (22, 84, 36, 62, 52, 60));
    }

    private static void Shape(PdfCanvas c, Color color, double x, double y, params (double X1, double Y1, double X2, double Y2, double X, double Y)[] curves)
    {
        c.SetFillColor(color);
        c.MoveTo(x, y);
        foreach (var k in curves) c.CurveTo(k.X1, k.Y1, k.X2, k.Y2, k.X, k.Y);
        c.ClosePath();
        c.Fill();
    }

    private static void Cover(PdfCanvas c, Typeset type, PdfImage room, PdfImage glow, PdfGraphic[][] art)
    {
        double w = c.Page.Width, h = c.Page.Height;
        // The room is square and the page is not: it is drawn as high as the page and cut at the sides.
        c.Save();
        c.ClipRect(0, 0, w, h);
        c.Image(room, (w - h) / 2, 0, h, h);
        c.Restore();
        c.Image(glow, 20, 260, 420, 420);
        c.Graphic(art[1][1], 90, 360, 240, 360);
        c.Graphic(art[0][0], 370, 0, 170, 255);
        c.SetFillColor(Color.White);
        c.Text(type.Display.Regular, 96, 44, 330, "Lumo", PdfTag.H1);
        c.Text(type.Condensed.Regular, 15, 50, 60, "COLLECTION 2027", PdfTag.P);
        c.TextRight(type.Condensed.Regular, 11, w - 46, h - 40, "Lamps for the dark half of the year", PdfTag.P);
    }

    private static void Contents(PdfPage page, Typeset type, PdfImage[] rooms, PdfGraphic[][] art, List<PdfPage> starts)
    {
        PdfCanvas c = page.Canvas;
        c.SetFillColor(Bone);
        c.FillRect(0, 0, page.Width, page.Height);
        c.SetFillColor(Ink);
        c.Text(type.Display.Regular, 40, 48, 104, "Three lamps", PdfTag.H1);
        c.Text(type.Serif.Italic!, 13, 49, 128, "and every one of them can be repaired", PdfTag.P);
        for (int i = 0; i < Lamps.Length; i++)
        {
            double y = 168 + i * 178;
            c.Image(rooms[i], 48, y, 150, 150);
            c.Graphic(art[i][^1], 73, y, 100, 150);
            c.SetFillColor(Ink);
            c.Text(type.Display.Regular, 28, 222, y + 42, Lamps[i].Name, PdfTag.H2);
            c.SetFillColor(Muted);
            c.Text(type.Condensed.Regular, 12, 223, y + 62, Lamps[i].Kind, PdfTag.P);
            c.Text(type.Serif.Regular, 11, 223, y + 96, Lamps[i].Size, PdfTag.P);
            c.Text(type.Serif.Regular, 11, 223, y + 113, Lamps[i].Light, PdfTag.P);
            c.SetFillColor(Clay);
            c.TextRight(type.Display.Regular, 28, page.Width - 48, y + 42, $"{PageNumber(starts[i])}", PdfTag.P);
            c.SetStrokeColor(Line);
            c.Line(222, y + 150, page.Width - 48, y + 150);
            // The whole row is the link, not only the number.
            c.Link(48, y, page.Width - 96, 150, starts[i]);
        }
        c.SetFillColor(Ink);
        c.Text(type.Display.Regular, 28, 222, 744, "Prices", PdfTag.H2);
        c.SetFillColor(Clay);
        c.TextRight(type.Display.Regular, 28, page.Width - 48, 744, $"{PageNumber(starts[^1])}", PdfTag.P);
        c.Link(222, 716, page.Width - 270, 40, starts[^1]);

        // The contents are page 2 and each lamp has one page.
        int PageNumber(PdfPage target) => starts.IndexOf(target) + 3;
    }

    private static FlowDocument Product(Typeset type, Lamp lamp, PdfImage room, PdfImage glow, PdfGraphic[] art)
    {
        var body = new TextStyle(type.Serif, 12, Ink: Ink, LineHeight: 1.5) { Kerning = true, Ligatures = true };
        var small = new TextStyle(type.Condensed, 9.5, Ink: Muted);
        var facts = new Table([new TableColumn(Len.Pt(58)) { RowHeader = true }, new TableColumn(Len.Star())]) { CellPaddingX = 0, CellPaddingY = 4, RowRule = Line };
        foreach (var (name, value) in new[] { ("Design", lamp.Designer), ("Size", lamp.Size), ("Light", lamp.Light), ("Repair", "Every part sold for ten years \u2713") })
            facts.AddRow(new TextBlock(name, small with { Bold = true, Ink = Clay }), new TextBlock(value, new TextStyle(type.Sans, 9, Ink: Ink)));
        var finishes = new Row { Spacing = 14 };
        for (int i = 0; i < lamp.Variants.Length; i++)
        {
            // A close-up of the shade: the lower part of the drawing is cropped away and the rest fills the box.
            var picture = new Column(
                new ImageBox(art[i], 160, 90) { Fit = ImageFit.Cover, AspectRatio = 1.7, Crop = new ImageCrop(0, 0.15, 0, 0.25), Anchor = ImageAnchor.Center, Alt = $"{lamp.Name} in {lamp.Variants[i].Finish}" }.Background(lamp.Wall),
                new TextBlock(lamp.Variants[i].Finish, small with { Bold = true, Ink = Ink }) { SpaceBefore = 5 },
                new TextBlock($"\u20AC{lamp.Variants[i].Price}", small));
            finishes.Add(Len.Star(), picture);
        }
        for (int i = lamp.Variants.Length; i < 3; i++) finishes.Add(Len.Star(), new Spacer(1));
        return new FlowDocument
        {
            Margins = new Margins(48, 0, 48, 54),
            PageBackground = (c, _) =>
            {
                c.Save();
                c.ClipRect(0, 0, c.Page.Width, 430);
                c.Image(room, 0, -120, c.Page.Width, c.Page.Width);
                c.Image(glow, 130, 60, 330, 330);
                c.Graphic(art[0], c.Page.Width / 2 - 135, 14, 270, 405);
                c.Restore();
            },
            Content = new Column(
                new Spacer(452),
                new Row { Spacing = 34 }
                    .Add(Len.Star(1.25), new Column(
                        new TextBlock(lamp.Kind.ToUpperInvariant(), small with { Bold = true, Ink = Clay }),
                        new TextBlock(lamp.Name, new TextStyle(type.Display, 44, Ink: Ink, LineHeight: 1.1)) { HeadingLevel = 1 },
                        new TextBlock(lamp.Text, body) { SpaceBefore = 8 }))
                    .Add(Len.Star(), new Column(new Spacer(14), facts)),
                finishes.Space(22)),
        };
    }

    private static FlowDocument PriceList(Typeset type)
    {
        var cell = new TextStyle(type.Condensed, 10.5, Ink: Ink);
        var head = cell with { Bold = true, Ink = Color.White, Size = 9.5 };
        var table = new Table([new TableColumn(Len.Star(1.3)) { RowHeader = true }, new TableColumn(Len.Star(1.1)), new TableColumn(Len.Pt(112)), new TableColumn(Len.Pt(58), HAlign.Right), new TableColumn(Len.Pt(58), HAlign.Right)])
            { HeaderBackground = Ink, CellPaddingX = 8, CellPaddingY = 7, RowRule = Line, VerticalAlign = VAlign.Middle };
        table.SetHeader(head, "Lamp", "Finish", "EAN", "Before", "Price, \u20AC");
        foreach (Lamp lamp in Lamps)
        {
            for (int i = 0; i < lamp.Variants.Length; i++)
            {
                var v = lamp.Variants[i];
                string ean = Ean13.WithCheckDigit(v.Ean);
                Element code = new Column(new BarcodeBox(new Ean13(), ean, 92, 24, HAlign.Center) { Decorative = true }, new TextBlock(ean, new TextStyle(type.Mono, 6.5), HAlign.Center) { SpaceBefore = 2 });
                Element finish = new TextBlock(v.Finish, cell), price = new TextBlock(v.Price, cell with { Bold = true, Ink = v.Before is null ? Ink : Clay }, HAlign.Right);
                Element before = v.Before is null ? new TextBlock("", cell) : new TextBlock(v.Before, cell with { Strikethrough = true, Ink = Muted }, HAlign.Right);
                // The name is one cell beside all the finishes.
                if (i == 0) table.AddRow(new RowStyle(RuleAbove: Ink, RuleBelow: Line), new Column(new TextBlock(lamp.Name, new TextStyle(type.Display, 20, Ink: Ink)), new TextBlock(lamp.Kind, cell with { Ink = Muted })).CellFill(Bone).SpanRows(lamp.Variants.Length), finish, code, before, price);
                else table.AddRow(finish, code, before, price);
            }
        }
        table.AddRow(new RowStyle(Background: Bone), new TextBlock("Spare parts: shades from \u20AC49, cords \u20AC19, dimmers \u20AC24. Ask your dealer or write to parts@lumo.example.", cell with { Ink = Muted }).SpanColumns(5));
        return new FlowDocument
        {
            Margins = new Margins(48, 60, 48, 60),
            Content = new Column(
                new TextBlock("Prices", new TextStyle(type.Display, 36, Ink: Ink)) { HeadingLevel = 1 },
                new TextBlock("Valid from 1 March 2027. Recommended retail prices, VAT 25.5 % included.", new TextStyle(type.Serif, 11.5, Ink: Muted, Italic: true)) { SpaceBefore = 4, SpaceAfter = 18 },
                table),
        };
    }
}
